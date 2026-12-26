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
using Microsoft.VisualStudio.Text.Differencing;
using Microsoft.VisualStudio.Text.Projection;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RuntimeSpy.Text.DifferenceBuffers {
    /// <summary>
    /// One comparison of a difference buffer: its left, right and inline snapshots, and the differences between them.
    /// </summary>
    /// <remarks>
    /// The spans of <see cref="LineDifferences"/> are line numbers of the left and right snapshots, and its word
    /// differences (see <see cref="IHierarchicalDifferenceCollection.GetContainedDifferences"/>) have positions of
    /// those snapshots. Matched text shows in the inline snapshot from the right snapshot.
    /// </remarks>
    sealed class SnapshotDifference : ISnapshotDifference {
        readonly DifferenceBuffer buffer;
        DifferenceTrackingSpanCollection? spans;

        public SnapshotDifference(
            DifferenceBuffer buffer,
            ITextSnapshot left,
            ITextSnapshot right,
            IProjectionSnapshot inline,
            IHierarchicalDifferenceCollection lineDifferences,
            StringDifferenceOptions options,
            IReadOnlyList<SnapshotLineTransform> transforms,
            IReadOnlyList<IgnoreDifferencePredicate> predicates) {
            this.buffer = buffer;
            LeftBufferSnapshot = left;
            RightBufferSnapshot = right;
            InlineBufferSnapshot = inline;
            LineDifferences = lineDifferences;
            DifferenceOptions = options;
            SnapshotLineTransforms = transforms;
            IgnoreDifferencePredicates = predicates;
        }

        public IDifferenceBuffer DifferenceBuffer => buffer;

        public ITextSnapshot LeftBufferSnapshot { get; }

        public ITextSnapshot RightBufferSnapshot { get; }

        /// <summary>
        /// Gets the inline snapshot. While <see cref="IDifferenceBuffer.SnapshotDifferenceChanging"/> is raised for
        /// this comparison, it is still the inline snapshot of the previous one.
        /// </summary>
        public IProjectionSnapshot InlineBufferSnapshot { get; internal set; }

        public StringDifferenceOptions DifferenceOptions { get; }

        public IEnumerable<SnapshotLineTransform> SnapshotLineTransforms { get; }

        public IEnumerable<IgnoreDifferencePredicate> IgnoreDifferencePredicates { get; }

        public IHierarchicalDifferenceCollection LineDifferences { get; }

        public IDifferenceTrackingSpanCollection DifferenceSpans => spans ??= new DifferenceTrackingSpanCollection(this);

        public int FindMatchOrDifference(SnapshotPoint point, out Match? match, out Difference? difference) {
            SnapshotPoint p = ToSource(point);
            bool isLeft = ReferenceEquals(p.Snapshot, LeftBufferSnapshot);
            int line = p.GetContainingLine().LineNumber;
            IList<Difference> differences = LineDifferences.Differences;
            for (int i = 0; i < differences.Count; i++) {
                Span lines = isLeft ? differences[i].Left : differences[i].Right;
                if (line < lines.Start) {
                    difference = null;
                    match = FindMatch(line, isLeft);
                    return i;
                }
                if (line < lines.End) {
                    difference = differences[i];
                    match = null;
                    return i;
                }
            }
            difference = null;
            match = FindMatch(line, isLeft);
            return differences.Count;
        }

        public SnapshotPoint MapToInlineSnapshot(SnapshotPoint point) => MapToInlineSnapshot(point, PositionAffinity.Successor);

        public SnapshotPoint MapToInlineSnapshot(SnapshotPoint point, PositionAffinity positionAffinity) {
            SnapshotPoint p = TranslateToSnapshot(point);
            if (ReferenceEquals(p.Snapshot, InlineBufferSnapshot)) {
                return p;
            }
            SnapshotPoint? mapped = FromSource(p, positionAffinity);
            if (!mapped.HasValue && ReferenceEquals(p.Snapshot, LeftBufferSnapshot)) {
                // Matched text shows from the right side.
                mapped = FromSource(CrossMap(p, RightBufferSnapshot, DifferenceMappingMode.LineColumn), positionAffinity);
            }
            return mapped ?? new SnapshotPoint(InlineBufferSnapshot, 0);
        }

        public SnapshotPoint MapToSourceSnapshot(SnapshotPoint inlinePoint) {
            SnapshotPoint p = TranslateToSnapshot(inlinePoint);
            Requires.Argument(ReferenceEquals(p.Snapshot, InlineBufferSnapshot), nameof(inlinePoint), "The point is not in the inline buffer.");
            return ToSource(p);
        }

        public SnapshotPoint MapToSnapshot(SnapshotPoint point, ITextSnapshot target, DifferenceMappingMode mode) {
            Requires.NotNull(target, nameof(target));
            ITextSnapshot destination = Resolve(target);
            SnapshotPoint p = TranslateToSnapshot(point);
            SnapshotPoint result;
            if (ReferenceEquals(p.Snapshot, destination)) {
                result = p;
            } else if (ReferenceEquals(destination, InlineBufferSnapshot)) {
                result = MapToInlineSnapshot(p);
            } else {
                SnapshotPoint source = ReferenceEquals(p.Snapshot, InlineBufferSnapshot) ? ToSource(p) : p;
                result = ReferenceEquals(source.Snapshot, destination) ? source : CrossMap(source, destination, mode);
            }
            return ReferenceEquals(result.Snapshot, target) ? result : result.TranslateTo(target, PointTrackingMode.Negative);
        }

        public SnapshotSpan MapToSnapshot(Difference difference, ITextSnapshot target) {
            Requires.NotNull(difference, nameof(difference));
            Requires.NotNull(target, nameof(target));
            ITextSnapshot destination = Resolve(target);
            SnapshotSpan result;
            if (ReferenceEquals(destination, LeftBufferSnapshot)) {
                result = LineSpan(LeftBufferSnapshot, difference.Left);
            } else if (ReferenceEquals(destination, RightBufferSnapshot)) {
                result = LineSpan(RightBufferSnapshot, difference.Right);
            } else {
                List<Span> pieces = new();
                pieces.AddRange(FromSource(LineSpan(LeftBufferSnapshot, difference.Left)));
                pieces.AddRange(FromSource(LineSpan(RightBufferSnapshot, difference.Right)));
                result = pieces.Count == 0
                    ? new SnapshotSpan(MapToInlineSnapshot(LineSpan(RightBufferSnapshot, difference.Right).Start), 0)
                    : new SnapshotSpan(InlineBufferSnapshot, Span.FromBounds(pieces.Min(s => s.Start), pieces.Max(s => s.End)));
            }
            return ReferenceEquals(result.Snapshot, target) ? result : result.TranslateTo(target, SpanTrackingMode.EdgeExclusive);
        }

        public SnapshotPoint TranslateToSnapshot(SnapshotPoint point) {
            Requires.Argument(point.Snapshot != null, nameof(point), "The point has no snapshot.");
            ITextBuffer source = point.Snapshot.TextBuffer;
            if (ReferenceEquals(source, LeftBufferSnapshot.TextBuffer)) {
                return point.TranslateTo(LeftBufferSnapshot, PointTrackingMode.Negative);
            }
            if (ReferenceEquals(source, RightBufferSnapshot.TextBuffer)) {
                return point.TranslateTo(RightBufferSnapshot, PointTrackingMode.Negative);
            }
            if (ReferenceEquals(source, InlineBufferSnapshot.TextBuffer)) {
                return point.TranslateTo(InlineBufferSnapshot, PointTrackingMode.Negative);
            }
            // A point of a base buffer maps up through the read-only projection that wraps it.
            foreach (ITextSnapshot wrapped in new[] { LeftBufferSnapshot, RightBufferSnapshot }) {
                if (wrapped is IProjectionSnapshot projection) {
                    ITextSnapshot? baseSnapshot = projection.GetMatchingSnapshot(source);
                    if (baseSnapshot != null) {
                        SnapshotPoint? up = projection.MapFromSourceSnapshot(point.TranslateTo(baseSnapshot, PointTrackingMode.Negative), PositionAffinity.Successor);
                        if (up.HasValue) {
                            return up.Value;
                        }
                    }
                }
            }
            throw new ArgumentException("The point is in none of the buffers of the difference.", nameof(point));
        }

        /// <summary>
        /// Gets the text of some lines, line breaks included: an empty span where they would be when there are none.
        /// </summary>
        internal static SnapshotSpan LineSpan(ITextSnapshot snapshot, Span lines) {
            if (lines.IsEmpty) {
                int position = lines.Start < snapshot.LineCount ? snapshot.GetLineFromLineNumber(lines.Start).Start.Position : snapshot.Length;
                return new SnapshotSpan(snapshot, position, 0);
            }
            int start = snapshot.GetLineFromLineNumber(lines.Start).Start.Position;
            int end = snapshot.GetLineFromLineNumber(Math.Min(lines.End, snapshot.LineCount) - 1).EndIncludingLineBreak.Position;
            return new SnapshotSpan(snapshot, Span.FromBounds(start, end));
        }

        ITextSnapshot Resolve(ITextSnapshot target) {
            ITextBuffer buffer = target.TextBuffer;
            if (ReferenceEquals(buffer, LeftBufferSnapshot.TextBuffer)) {
                return LeftBufferSnapshot;
            }
            if (ReferenceEquals(buffer, RightBufferSnapshot.TextBuffer)) {
                return RightBufferSnapshot;
            }
            if (ReferenceEquals(buffer, InlineBufferSnapshot.TextBuffer)) {
                return InlineBufferSnapshot;
            }
            throw new ArgumentException("The snapshot belongs to none of the buffers of the difference.", nameof(target));
        }

        /// <summary>
        /// Maps a point of any of the snapshots to the left or right snapshot.
        /// </summary>
        SnapshotPoint ToSource(SnapshotPoint point) {
            SnapshotPoint p = TranslateToSnapshot(point);
            if (!ReferenceEquals(p.Snapshot, InlineBufferSnapshot)) {
                return p;
            }
            if (InlineBufferSnapshot.SpanCount == 0) {
                return new SnapshotPoint(RightBufferSnapshot, 0);
            }
            foreach (PositionAffinity affinity in new[] { PositionAffinity.Successor, PositionAffinity.Predecessor }) {
                SnapshotPoint source = InlineBufferSnapshot.MapToSourceSnapshot(p.Position, affinity);
                if (ReferenceEquals(source.Snapshot, LeftBufferSnapshot) || ReferenceEquals(source.Snapshot, RightBufferSnapshot)) {
                    return source;
                }
            }
            // Only a line break the inline buffer added itself; it belongs to the end of the right side.
            return new SnapshotPoint(RightBufferSnapshot, RightBufferSnapshot.Length);
        }

        SnapshotPoint? FromSource(SnapshotPoint point, PositionAffinity affinity) {
            return InlineBufferSnapshot.GetMatchingSnapshot(point.Snapshot.TextBuffer) == null ? null : InlineBufferSnapshot.MapFromSourceSnapshot(point, affinity);
        }

        IEnumerable<Span> FromSource(SnapshotSpan span) {
            return InlineBufferSnapshot.GetMatchingSnapshot(span.Snapshot.TextBuffer) == null ? Enumerable.Empty<Span>() : InlineBufferSnapshot.MapFromSourceSnapshot(span);
        }

        /// <summary>
        /// Maps a point between the left and right snapshots, by lines.
        /// </summary>
        SnapshotPoint CrossMap(SnapshotPoint point, ITextSnapshot destination, DifferenceMappingMode mode) {
            bool fromLeft = ReferenceEquals(point.Snapshot, LeftBufferSnapshot);
            ITextSnapshotLine line = point.GetContainingLine();
            int column = point.Position - line.Start.Position;
            int fromEnd = 0;
            int toEnd = 0;
            foreach (Difference d in LineDifferences.Differences) {
                Span from = fromLeft ? d.Left : d.Right;
                Span to = fromLeft ? d.Right : d.Left;
                if (line.LineNumber < from.Start) {
                    return LineColumn(destination, Math.Min(toEnd + (line.LineNumber - fromEnd), Math.Max(toEnd, to.Start - 1)), column);
                }
                if (line.LineNumber < from.End) {
                    SnapshotSpan extent = LineSpan(destination, to);
                    switch (mode) {
                        case DifferenceMappingMode.Start:
                            return extent.Start;
                        case DifferenceMappingMode.End:
                            return extent.End;
                        default:
                            int offset = line.LineNumber - from.Start;
                            return offset < to.Length ? LineColumn(destination, to.Start + offset, column) : extent.End;
                    }
                }
                fromEnd = from.End;
                toEnd = to.End;
            }
            return LineColumn(destination, toEnd + (line.LineNumber - fromEnd), column);
        }

        static SnapshotPoint LineColumn(ITextSnapshot snapshot, int lineNumber, int column) {
            ITextSnapshotLine line = snapshot.GetLineFromLineNumber(Math.Max(0, Math.Min(lineNumber, snapshot.LineCount - 1)));
            return line.Start + Math.Min(column, line.Length);
        }

        Match? FindMatch(int line, bool isLeft) {
            IHierarchicalDifferenceCollection all = LineDifferences is FilteredDifferenceCollection filtered ? filtered.Unfiltered : LineDifferences;
            if (all.Differences.Count == 0) {
                int count = isLeft ? all.LeftSequence.Count : all.RightSequence.Count;
                return line < count ? new Match(new Span(0, all.LeftSequence.Count), new Span(0, all.RightSequence.Count)) : null;
            }
            foreach (Difference d in all.Differences) {
                foreach (Match? m in new[] { d.Before, d.After }) {
                    if (m != null && (isLeft ? m.Left : m.Right).Contains(line)) {
                        return m;
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// The added and removed lines and words of a comparison, as tracking spans of the left and right buffers.
        /// </summary>
        sealed class DifferenceTrackingSpanCollection : IDifferenceTrackingSpanCollection {
            public DifferenceTrackingSpanCollection(SnapshotDifference difference) {
                List<ITrackingSpan> removedLines = new();
                List<ITrackingSpan> addedLines = new();
                List<ITrackingSpan> removedWords = new();
                List<ITrackingSpan> addedWords = new();
                ITextSnapshot left = difference.LeftBufferSnapshot;
                ITextSnapshot right = difference.RightBufferSnapshot;
                IHierarchicalDifferenceCollection lines = difference.LineDifferences;
                for (int i = 0; i < lines.Differences.Count; i++) {
                    Difference d = lines.Differences[i];
                    Add(removedLines, LineSpan(left, d.Left));
                    Add(addedLines, LineSpan(right, d.Right));
                    IHierarchicalDifferenceCollection? words = lines.GetContainedDifferences(i);
                    if (words == null) {
                        continue;
                    }
                    foreach (Difference w in words.Differences) {
                        Add(removedWords, new SnapshotSpan(left, words.LeftDecomposition.GetSpanInOriginal(w.Left)));
                        Add(addedWords, new SnapshotSpan(right, words.RightDecomposition.GetSpanInOriginal(w.Right)));
                    }
                }
                RemovedLineSpans = removedLines;
                AddedLineSpans = addedLines;
                RemovedWordSpans = removedWords;
                AddedWordSpans = addedWords;
            }

            public IEnumerable<ITrackingSpan> RemovedLineSpans { get; }

            public IEnumerable<ITrackingSpan> RemovedWordSpans { get; }

            public IEnumerable<ITrackingSpan> AddedLineSpans { get; }

            public IEnumerable<ITrackingSpan> AddedWordSpans { get; }

            static void Add(List<ITrackingSpan> list, SnapshotSpan span) {
                if (!span.IsEmpty) {
                    list.Add(span.Snapshot.CreateTrackingSpan(span.Span, SpanTrackingMode.EdgeExclusive));
                }
            }
        }
    }
}
