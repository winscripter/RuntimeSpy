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
using Zio;

namespace RuntimeSpy.Text.Projection {
    /// <summary>
    /// A buffer that shows one source buffer with some of its text hidden, as outlining does.
    /// Create one with <see cref="ProjectionBufferFactoryService"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The buffer keeps the hidden spans, as tracking spans of the source buffer, and exposes the text
    /// between them. A hidden span does not grow when text is inserted at its edges, so that text is
    /// exposed; this is what Visual Studio means by the source spans of an elision buffer being
    /// <see cref="SpanTrackingMode.EdgeInclusive"/>. A hidden span that starts at the very start of the
    /// source (or ends at its very end) keeps that edge, so text inserted there stays hidden.
    /// </para>
    /// <para>
    /// When all the text between two hidden spans is deleted, an empty source span stays between them,
    /// and text later inserted there is exposed again.
    /// </para>
    /// </remarks>
    public sealed class ElisionBuffer : ProjectionBufferBase, IElisionBuffer {
        readonly ITextBuffer source;
        List<ITrackingSpan> hidden = new();

        internal ElisionBuffer(
            IProjectionEditResolver? resolver,
            NormalizedSnapshotSpanCollection exposedSpans,
            ElisionBufferOptions options,
            IContentType contentType,
            IExtensionErrorHandler errorHandler,
            IFileSystem? fileSystem)
            : base(resolver, errorHandler, fileSystem) {
            Requires.NotNull(exposedSpans, nameof(exposedSpans));
            Requires.Argument(exposedSpans.Count > 0, nameof(exposedSpans), "The exposed spans must contain at least one span, to tell the source buffer.");
            Options = options;
            source = exposedSpans[0].Snapshot.TextBuffer;
            ITextSnapshot current = source.CurrentSnapshot;
            NormalizedSnapshotSpanCollection exposed = ReferenceEquals(exposedSpans[0].Snapshot, current)
                ? exposedSpans
                : exposedSpans.CloneAndTrackTo(current, SpanTrackingMode.EdgeInclusive);
            List<Span> exposedList = new();
            foreach (SnapshotSpan span in exposed) {
                exposedList.Add(span.Span);
            }
            hidden = CreateHidden(NormalizedSpanCollection.Difference(new NormalizedSpanCollection(new Span(0, current.Length)), new NormalizedSpanCollection(exposedList)), current);
            SnapshotSpan[] gaps = GetGaps(current);
            TextRope text = BuildText(gaps);
            Initialize(v => new ElisionSnapshot(this, v, contentType, text, gaps, current), text.Length);
            UpdateSourceSubscriptions(new[] { source });
        }

        /// <summary>
        /// Raised after spans were hidden or exposed by <see cref="ModifySpans"/>, before the Changed events.
        /// </summary>
        public event EventHandler<ElisionSourceSpansChangedEventArgs>? SourceSpansChanged;

        /// <summary>
        /// Gets the buffer this buffer shows.
        /// </summary>
        public ITextBuffer SourceBuffer => source;

        /// <summary>
        /// Gets the source buffer, as the only element of a list.
        /// </summary>
        public override IList<ITextBuffer> SourceBuffers => new[] { source };

        /// <summary>
        /// Gets the options the buffer was created with.
        /// </summary>
        public ElisionBufferOptions Options { get; }

        IElisionSnapshot IElisionBuffer.CurrentSnapshot => (ElisionSnapshot)CurrentProjectionSnapshot;

        /// <summary>
        /// Hides text.
        /// </summary>
        /// <param name="spansToElide">Spans of the source's current snapshot. Text already hidden may be included.</param>
        /// <returns>The new snapshot.</returns>
        public IProjectionSnapshot ElideSpans(NormalizedSpanCollection spansToElide) {
            Requires.NotNull(spansToElide, nameof(spansToElide));
            return ModifySpans(spansToElide, null);
        }

        /// <summary>
        /// Exposes text.
        /// </summary>
        /// <param name="spansToExpand">Spans of the source's current snapshot. Text already exposed may be included.</param>
        /// <returns>The new snapshot.</returns>
        public IProjectionSnapshot ExpandSpans(NormalizedSpanCollection spansToExpand) {
            Requires.NotNull(spansToExpand, nameof(spansToExpand));
            return ModifySpans(null, spansToExpand);
        }

        /// <summary>
        /// Hides some text and then exposes some, in one change.
        /// </summary>
        /// <param name="spansToElide">Spans of the source's current snapshot to hide, or <see langword="null"/>.</param>
        /// <param name="spansToExpand">Spans of the source's current snapshot to expose, or <see langword="null"/>.</param>
        /// <returns>The new snapshot.</returns>
        /// <exception cref="ArgumentOutOfRangeException">A span ends after the source's current snapshot.</exception>
        /// <exception cref="InvalidOperationException">An edit is in progress.</exception>
        public IProjectionSnapshot ModifySpans(NormalizedSpanCollection? spansToElide, NormalizedSpanCollection? spansToExpand) {
            CheckCanStartEdit();
            ITextSnapshot current = source.CurrentSnapshot;
            CheckEnd(spansToElide, current, nameof(spansToElide));
            CheckEnd(spansToExpand, current, nameof(spansToExpand));
            ElisionSnapshot before = (ElisionSnapshot)CurrentProjectionSnapshot;
            NormalizedSpanCollection oldExposed = NonEmpty(before.Spans);

            List<Span> hiddenNow = new();
            foreach (ITrackingSpan h in hidden) {
                hiddenNow.Add(h.GetSpan(current));
            }
            NormalizedSpanCollection newHidden = new(hiddenNow);
            if (spansToElide != null) {
                newHidden = NormalizedSpanCollection.Union(newHidden, spansToElide);
            }
            if (spansToExpand != null) {
                newHidden = NormalizedSpanCollection.Difference(newHidden, spansToExpand);
            }
            hidden = CreateHidden(newHidden, current);
            SnapshotSpan[] gaps = GetGaps(current);
            NormalizedSpanCollection newExposed = NonEmpty(gaps);
            NormalizedSpanCollection elided = NormalizedSpanCollection.Difference(oldExposed, newExposed);
            NormalizedSpanCollection expanded = NormalizedSpanCollection.Difference(newExposed, oldExposed);

            ExposureMap map = new(oldExposed);
            List<PendingChange> pending = new();
            foreach (Span span in elided) {
                pending.Add(new PendingChange(map.CountBefore(span.Start), span.Length, TextRope.Empty, pending.Count));
            }
            foreach (Span span in expanded) {
                pending.Add(new PendingChange(map.CountBefore(span.Start), 0, SourceChange.GetRope(current, span), pending.Count));
            }
            NormalizedTextChangeCollection changes = NormalizedTextChangeCollection.Create(before.Rope, pending);
            TextRope text = BuildText(gaps);
            IContentType contentType = ContentType;
            TextSnapshot after = Publish(changes, text.Length, v => new ElisionSnapshot(this, v, contentType, text, gaps, current), EditOptions.None, null, null, (b, a) => {
                Raise(SourceSpansChanged, new ElisionSourceSpansChangedEventArgs((IProjectionSnapshot)b, (IProjectionSnapshot)a, elided, expanded, null));
            });
            return (IProjectionSnapshot)after;
        }

        private protected override TextSnapshot CreateSnapshot(TextVersion version, IContentType contentType, TextRope text) {
            ElisionSnapshot current = (ElisionSnapshot)CurrentProjectionSnapshot;
            return new ElisionSnapshot(this, version, contentType, text, current.Spans, current.SourceSnapshot);
        }

        private protected override bool Absorbs(ProjectionSnapshotBase.Candidate candidate) => true;

        private protected override void ProcessSourceChanges(IReadOnlyDictionary<ITextBuffer, ITextSnapshot> advanced, EditOptions options, object? editTag) {
            ElisionSnapshot before = (ElisionSnapshot)CurrentProjectionSnapshot;
            if (!advanced.TryGetValue(source, out ITextSnapshot? after) || ReferenceEquals(after, before.SourceSnapshot)) {
                return;
            }
            SnapshotSpan[] gaps = GetGaps(after);
            ExposureMap oldMap = new(NonEmpty(before.Spans));
            ExposureMap newMap = new(NonEmpty(gaps));
            List<PendingChange> pending = new();
            int length = before.Length;
            foreach (SourceChange c in SourceChange.Between(before.SourceSnapshot, after)) {
                int oldPosition = oldMap.CountBefore(c.OldStart);
                int oldLength = oldMap.CountBefore(c.OldEnd) - oldPosition;
                TextRope newText = newMap.GetExposedText(after, new Span(c.NewStart, c.NewEnd - c.NewStart));
                if (oldLength == 0 && newText.Length == 0) {
                    continue;
                }
                pending.Add(new PendingChange(oldPosition, oldLength, newText, pending.Count));
                length += newText.Length - oldLength;
            }
            TextRope text = BuildText(gaps);
            if (length != text.Length) {
                pending.Clear();
                pending.Add(new PendingChange(0, before.Length, text, 0));
            }
            NormalizedTextChangeCollection changes = NormalizedTextChangeCollection.Create(before.Rope, pending);
            IContentType contentType = ContentType;
            Publish(changes, text.Length, v => new ElisionSnapshot(this, v, contentType, text, gaps, after), options, null, editTag);
        }

        /// <summary>
        /// Creates the tracking spans of hidden text, each edge tracking as described on the class.
        /// </summary>
        static List<ITrackingSpan> CreateHidden(NormalizedSpanCollection spans, ITextSnapshot snapshot) {
            List<ITrackingSpan> result = new();
            foreach (Span span in spans) {
                if (span.IsEmpty) {
                    continue;
                }
                bool atStart = span.Start == 0;
                bool atEnd = span.End == snapshot.Length;
                SpanTrackingMode mode = atStart
                    ? (atEnd ? SpanTrackingMode.EdgeInclusive : SpanTrackingMode.EdgeNegative)
                    : (atEnd ? SpanTrackingMode.EdgePositive : SpanTrackingMode.EdgeExclusive);
                result.Add(snapshot.CreateTrackingSpan(span, mode));
            }
            return result;
        }

        /// <summary>
        /// Gets the exposed spans of a snapshot of the source: the gaps around the hidden spans, empty ones included.
        /// </summary>
        SnapshotSpan[] GetGaps(ITextSnapshot snapshot) {
            if (hidden.Count == 0) {
                return new[] { new SnapshotSpan(snapshot, 0, snapshot.Length) };
            }
            List<SnapshotSpan> gaps = new();
            Span first = hidden[0].GetSpan(snapshot);
            SpanTrackingMode firstMode = hidden[0].TrackingMode;
            if (firstMode == SpanTrackingMode.EdgeExclusive || firstMode == SpanTrackingMode.EdgePositive) {
                gaps.Add(new SnapshotSpan(snapshot, Span.FromBounds(0, first.Start)));
            }
            Span previous = first;
            for (int i = 1; i < hidden.Count; i++) {
                Span next = hidden[i].GetSpan(snapshot);
                gaps.Add(new SnapshotSpan(snapshot, Span.FromBounds(previous.End, Math.Max(previous.End, next.Start))));
                previous = next;
            }
            SpanTrackingMode lastMode = hidden[hidden.Count - 1].TrackingMode;
            if (lastMode == SpanTrackingMode.EdgeExclusive || lastMode == SpanTrackingMode.EdgeNegative) {
                gaps.Add(new SnapshotSpan(snapshot, Span.FromBounds(previous.End, snapshot.Length)));
            }
            return gaps.ToArray();
        }

        static NormalizedSpanCollection NonEmpty(IReadOnlyList<SnapshotSpan> spans) {
            List<Span> list = new(spans.Count);
            foreach (SnapshotSpan span in spans) {
                if (!span.IsEmpty) {
                    list.Add(span.Span);
                }
            }
            return new NormalizedSpanCollection(list);
        }

        static void CheckEnd(NormalizedSpanCollection? spans, ITextSnapshot snapshot, string parameter) {
            if (spans != null && spans.Count > 0 && spans[spans.Count - 1].End > snapshot.Length) {
                throw new ArgumentOutOfRangeException(parameter);
            }
        }

        /// <summary>
        /// Counts exposed characters before source positions, with prefix sums over normalized spans.
        /// </summary>
        sealed class ExposureMap {
            readonly NormalizedSpanCollection spans;
            readonly int[] before;

            public ExposureMap(NormalizedSpanCollection spans) {
                this.spans = spans;
                before = new int[spans.Count + 1];
                for (int i = 0; i < spans.Count; i++) {
                    before[i + 1] = before[i] + spans[i].Length;
                }
            }

            /// <summary>
            /// Gets the number of exposed characters before a source position.
            /// </summary>
            public int CountBefore(int position) {
                // The last span starting before the position.
                int lo = 0;
                int hi = spans.Count;
                while (lo < hi) {
                    int mid = lo + ((hi - lo) / 2);
                    if (spans[mid].Start < position) {
                        lo = mid + 1;
                    } else {
                        hi = mid;
                    }
                }
                if (lo == 0) {
                    return 0;
                }
                Span span = spans[lo - 1];
                return before[lo - 1] + (Math.Min(position, span.End) - span.Start);
            }

            /// <summary>
            /// Gets the exposed text inside a source span, in order.
            /// </summary>
            public TextRope GetExposedText(ITextSnapshot snapshot, Span range) {
                TextRope text = TextRope.Empty;
                foreach (Span span in spans) {
                    Span? part = span.Overlap(range);
                    if (part.HasValue) {
                        text = TextRope.Concat(text, SourceChange.GetRope(snapshot, part.Value));
                    }
                }
                return text;
            }
        }
    }
}
