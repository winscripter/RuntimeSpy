// Copyright (C) 2023-2026, RuntimeSpy
//
//  This file is part of RuntimeSpy.
//
//  RuntimeSpy is free software: you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation, either version 3 of the License, or
//  (at your option) any later version.
//
//  RuntimeSpy is distributed in the hope that it will be useful,
//  but WITHOUT ANY WARRANTY, without even the implied warranty of
//  MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
//  GNU General Public License for more details.
//
//  You should have received a copy of the GNU General Public License
//  along with RuntimeSpy. If not, see <https://www.gnu.org/licenses/>.
//

using Microsoft;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Projection;
using Microsoft.VisualStudio.Utilities;
using RuntimeSpy.Text.Buffers;
using RuntimeSpy.Text.Storage;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RuntimeSpy.Text.Projection {
    /// <summary>
    /// A snapshot of a projection or elision buffer: its text is the text of its source spans, one after the other.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every source span is a span of a snapshot of a source buffer, taken when this snapshot was made.
    /// A <em>seam</em> is a position where one non-empty source span ends and the next begins; any empty
    /// source spans between them are on the seam too. A position on a seam maps to several source
    /// positions, and <see cref="PositionAffinity"/> picks one: <see cref="PositionAffinity.Predecessor"/> the
    /// one after the character before the position, <see cref="PositionAffinity.Successor"/> the one before the
    /// character after it.
    /// </para>
    /// </remarks>
    public abstract class ProjectionSnapshotBase : TextSnapshot, IProjectionSnapshot {
        readonly ProjectionBufferBase buffer;
        readonly SnapshotSpan[] spans;
        readonly int[] starts;
        readonly ReadOnlyCollection<ITextSnapshot> sourceSnapshots;
        readonly Dictionary<ITextSnapshot, int[]> spansBySnapshot = new();

        private protected ProjectionSnapshotBase(ProjectionBufferBase buffer, TextVersion version, IContentType contentType, TextRope text, SnapshotSpan[] spans)
            : base(buffer, version, contentType, text) {
            this.buffer = buffer;
            this.spans = spans;
            starts = new int[spans.Length + 1];
            List<ITextSnapshot> snapshots = new();
            Dictionary<ITextSnapshot, List<int>> indices = new();
            for (int i = 0; i < spans.Length; i++) {
                starts[i + 1] = starts[i] + spans[i].Length;
                ITextSnapshot source = spans[i].Snapshot;
                if (!indices.TryGetValue(source, out List<int>? list)) {
                    list = new List<int>();
                    indices[source] = list;
                    snapshots.Add(source);
                }
                list.Add(i);
            }
            foreach (KeyValuePair<ITextSnapshot, List<int>> entry in indices) {
                // In source order, which MapFromSourceSnapshot(SnapshotSpan) promises.
                entry.Value.Sort((a, b) => spans[a].Start.Position.CompareTo(spans[b].Start.Position));
                spansBySnapshot[entry.Key] = entry.Value.ToArray();
            }
            sourceSnapshots = snapshots.AsReadOnly();
        }

        /// <summary>
        /// Gets the number of source spans.
        /// </summary>
        public int SpanCount => spans.Length;

        /// <summary>
        /// Gets the snapshots of the source buffers, in the order they first appear.
        /// </summary>
        public ReadOnlyCollection<ITextSnapshot> SourceSnapshots => sourceSnapshots;

        IProjectionBufferBase IProjectionSnapshot.TextBuffer => buffer;

        internal SnapshotSpan[] Spans => spans;

        internal ProjectionBufferBase ProjectionBuffer => buffer;

        /// <summary>
        /// Gets the snapshot of a source buffer that this snapshot was made from.
        /// </summary>
        /// <param name="textBuffer">The source buffer.</param>
        /// <returns>Its snapshot, or <see langword="null"/> if it is not a source buffer of this snapshot.</returns>
        public ITextSnapshot? GetMatchingSnapshot(ITextBuffer textBuffer) {
            Requires.NotNull(textBuffer, nameof(textBuffer));
            foreach (ITextSnapshot snapshot in sourceSnapshots) {
                if (ReferenceEquals(snapshot.TextBuffer, textBuffer)) {
                    return snapshot;
                }
            }
            return null;
        }

        /// <summary>
        /// Gets the source spans.
        /// </summary>
        /// <returns>The source spans, in order.</returns>
        public ReadOnlyCollection<SnapshotSpan> GetSourceSpans() => Array.AsReadOnly(spans);

        /// <summary>
        /// Gets some of the source spans.
        /// </summary>
        /// <param name="startSpanIndex">The index of the first one.</param>
        /// <param name="count">How many.</param>
        /// <returns>The source spans, in order.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The range is outside the source spans.</exception>
        public ReadOnlyCollection<SnapshotSpan> GetSourceSpans(int startSpanIndex, int count) {
            if (startSpanIndex < 0 || startSpanIndex > spans.Length) {
                throw new ArgumentOutOfRangeException(nameof(startSpanIndex));
            }
            if (count < 0 || (startSpanIndex + count) > spans.Length) {
                throw new ArgumentOutOfRangeException(nameof(count));
            }
            SnapshotSpan[] result = new SnapshotSpan[count];
            Array.Copy(spans, startSpanIndex, result, 0, count);
            return Array.AsReadOnly(result);
        }

        /// <summary>
        /// Maps a position to a source buffer, asking the edit resolver (if any) where an insertion would go when it is on a seam.
        /// </summary>
        /// <param name="position">The position.</param>
        /// <returns>The source position.</returns>
        public SnapshotPoint MapToSourceSnapshot(int position) {
            CheckHasSpans();
            CheckPosition(position);
            return buffer.ChooseInsertionPoint(this, position, GetCandidates(position)).Point;
        }

        /// <summary>
        /// Maps a position to a source buffer.
        /// </summary>
        /// <param name="position">The position.</param>
        /// <param name="affinity">Which source span to use on a seam.</param>
        /// <returns>The source position.</returns>
        /// <exception cref="InvalidOperationException">The snapshot has no source spans.</exception>
        public SnapshotPoint MapToSourceSnapshot(int position, PositionAffinity affinity) {
            CheckHasSpans();
            CheckPosition(position);
            int index = FindSpan(position, affinity);
            return spans[index].Start + (position - starts[index]);
        }

        /// <summary>
        /// Maps a position to every source position it corresponds to: one, or several on a seam.
        /// </summary>
        /// <param name="position">The position.</param>
        /// <returns>The source positions, in the order of the source spans.</returns>
        public ReadOnlyCollection<SnapshotPoint> MapToSourceSnapshots(int position) {
            CheckPosition(position);
            List<Candidate> candidates = GetCandidates(position);
            SnapshotPoint[] points = new SnapshotPoint[candidates.Count];
            for (int i = 0; i < points.Length; i++) {
                points[i] = candidates[i].Point;
            }
            return Array.AsReadOnly(points);
        }

        /// <summary>
        /// Maps a span to the parts of source spans it covers.
        /// </summary>
        /// <param name="span">The span.</param>
        /// <returns>The source spans, in projection order. For an empty span, the empty source spans at its position.</returns>
        public virtual ReadOnlyCollection<SnapshotSpan> MapToSourceSnapshots(Span span) => MapToSourcePieces(span).AsReadOnly();

        /// <summary>
        /// Maps a source position to this snapshot.
        /// </summary>
        /// <param name="point">A position in one of <see cref="SourceSnapshots"/>.</param>
        /// <param name="affinity">Which source span to use when the position is on the edge of two.</param>
        /// <returns>The position, or <see langword="null"/> when no source span holds the source position.</returns>
        /// <exception cref="ArgumentException"><paramref name="point"/> is not in one of <see cref="SourceSnapshots"/>.</exception>
        public SnapshotPoint? MapFromSourceSnapshot(SnapshotPoint point, PositionAffinity affinity) {
            int[] indices = GetSpansOf(point.Snapshot, nameof(point));
            int found = -1;
            foreach (int i in indices) {
                SnapshotSpan s = spans[i];
                if (point.Position < s.Start.Position || point.Position > s.End.Position) {
                    continue;
                }
                bool hasBefore = point.Position > s.Start.Position;
                bool hasAfter = point.Position < s.End.Position;
                if (found < 0) {
                    found = i;
                }
                if ((affinity == PositionAffinity.Predecessor && hasBefore) || (affinity == PositionAffinity.Successor && hasAfter)) {
                    found = i;
                    break;
                }
            }
            return found < 0 ? null : new SnapshotPoint(this, starts[found] + (point.Position - spans[found].Start.Position));
        }

        /// <summary>
        /// Maps a source span to the parts of this snapshot it covers.
        /// </summary>
        /// <param name="span">A span in one of <see cref="SourceSnapshots"/>.</param>
        /// <returns>The spans, in the order of the source, not normalized.</returns>
        /// <exception cref="ArgumentException"><paramref name="span"/> is not in one of <see cref="SourceSnapshots"/>.</exception>
        public ReadOnlyCollection<Span> MapFromSourceSnapshot(SnapshotSpan span) {
            int[] indices = GetSpansOf(span.Snapshot, nameof(span));
            List<Span> result = new();
            foreach (int i in indices) {
                SnapshotSpan s = spans[i];
                int from = Math.Max(s.Start.Position, span.Start.Position);
                int to = Math.Min(s.End.Position, span.End.Position);
                bool include = span.IsEmpty
                    // An empty span maps into every source span it is in or at the edge of.
                    ? s.Start.Position <= span.Start.Position && span.Start.Position <= s.End.Position
                    // A non-empty span maps to what it overlaps, and to the empty source spans strictly inside it.
                    : from < to || (s.IsEmpty && span.Start.Position < s.Start.Position && s.Start.Position < span.End.Position);
                if (include) {
                    int start = starts[i] + (from - s.Start.Position);
                    result.Add(new Span(start, to - from));
                }
            }
            return result.AsReadOnly();
        }

        /// <summary>
        /// Maps a span to the parts of source spans it covers, without any fill-in.
        /// </summary>
        internal List<SnapshotSpan> MapToSourcePieces(Span span) {
            if (span.End > Length) {
                throw new ArgumentOutOfRangeException(nameof(span));
            }
            List<SnapshotSpan> pieces = new();
            if (span.IsEmpty) {
                foreach (Candidate c in GetCandidates(span.Start)) {
                    pieces.Add(new SnapshotSpan(c.Point, 0));
                }
                return pieces;
            }
            for (int i = FirstSpanEndingAtOrAfter(span.Start); i < spans.Length && starts[i] <= span.End; i++) {
                int s = starts[i];
                int e = starts[i + 1];
                int from = Math.Max(s, span.Start);
                int to = Math.Min(e, span.End);
                if (from < to || (s == e && span.Start < s && s < span.End)) {
                    pieces.Add(new SnapshotSpan(spans[i].Start + (from - s), to - from));
                }
            }
            return pieces;
        }

        /// <summary>
        /// Gets the source spans a position is in or at the edge of.
        /// </summary>
        internal List<Candidate> GetCandidates(int position) {
            List<Candidate> candidates = new();
            for (int i = FirstSpanEndingAtOrAfter(position); i < spans.Length && starts[i] <= position; i++) {
                candidates.Add(new Candidate(i, spans[i].Start + (position - starts[i]), position == starts[i], position == starts[i + 1]));
            }
            return candidates;
        }

        /// <summary>
        /// Gets where a source span starts in this snapshot.
        /// </summary>
        internal int GetSpanStart(int index) => starts[index];

        /// <summary>
        /// Finds the span holding the character before (<see cref="PositionAffinity.Predecessor"/>) or after
        /// (<see cref="PositionAffinity.Successor"/>) a position, falling back to the other side at the ends.
        /// </summary>
        int FindSpan(int position, PositionAffinity affinity) {
            bool predecessor = affinity == PositionAffinity.Predecessor ? position > 0 : position == Length && position > 0;
            if (Length == 0) {
                return 0;
            }
            // The span holding character position - 1 or position.
            int character = predecessor ? position - 1 : position;
            int lo = 0;
            int hi = spans.Length - 1;
            while (lo < hi) {
                int mid = lo + ((hi - lo) / 2);
                if (starts[mid + 1] <= character) {
                    lo = mid + 1;
                } else {
                    hi = mid;
                }
            }
            return lo;
        }

        /// <summary>
        /// Finds the first span whose end is at or after a position.
        /// </summary>
        int FirstSpanEndingAtOrAfter(int position) {
            int lo = 0;
            int hi = spans.Length;
            while (lo < hi) {
                int mid = lo + ((hi - lo) / 2);
                if (starts[mid + 1] < position) {
                    lo = mid + 1;
                } else {
                    hi = mid;
                }
            }
            return lo;
        }

        int[] GetSpansOf(ITextSnapshot snapshot, string parameter) {
            if (snapshot == null || !spansBySnapshot.TryGetValue(snapshot, out int[]? indices)) {
                throw new ArgumentException("The snapshot is not a source snapshot of this projection snapshot.", parameter);
            }
            return indices;
        }

        void CheckPosition(int position) {
            if (position < 0 || position > Length) {
                throw new ArgumentOutOfRangeException(nameof(position));
            }
        }

        void CheckHasSpans() {
            if (spans.Length == 0) {
                throw new InvalidOperationException("The projection snapshot has no source spans.");
            }
        }

        /// <summary>
        /// A source span that a projection position is in or at the edge of.
        /// </summary>
        internal readonly struct Candidate {
            public Candidate(int spanIndex, SnapshotPoint point, bool atStart, bool atEnd) {
                SpanIndex = spanIndex;
                Point = point;
                AtStart = atStart;
                AtEnd = atEnd;
            }

            public int SpanIndex { get; }

            public SnapshotPoint Point { get; }

            public bool AtStart { get; }

            public bool AtEnd { get; }
        }
    }
}
