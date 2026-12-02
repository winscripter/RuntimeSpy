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
using Zio;

namespace RuntimeSpy.Text.Projection {
    /// <summary>
    /// A buffer whose text is a list of source spans: tracking spans of other buffers, and literal strings.
    /// Create one with <see cref="ProjectionBufferFactoryService"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each literal string gets a buffer of its own, with the <c>inert</c> content type, which is one of the
    /// <see cref="SourceBuffers"/>. Literals can only be edited when the buffer was created with
    /// <see cref="ProjectionBufferOptions.WritableLiteralSpans"/>.
    /// </para>
    /// <para>
    /// Two source spans may not cover the same text, and a buffer may not be its own source, directly or
    /// through other projection buffers. Unless the buffer was created with
    /// <see cref="ProjectionBufferOptions.PermissiveEdgeInclusiveSourceSpans"/>, an
    /// <see cref="SpanTrackingMode.EdgeInclusive"/> source span must cover its whole buffer, an
    /// <see cref="SpanTrackingMode.EdgePositive"/> one must end at the end of its buffer, and an
    /// <see cref="SpanTrackingMode.EdgeNegative"/> one must start at its start: otherwise an insertion at the
    /// edge of two source spans could show twice.
    /// </para>
    /// </remarks>
    public sealed class ProjectionBuffer : ProjectionBufferBase, IProjectionBuffer {
        readonly List<ITrackingSpan> sourceSpans = new();
        readonly HashSet<ITextBuffer> literalBuffers = new();
        readonly Func<string, ITextBuffer> createLiteral;
        readonly ProjectionBufferOptions bufferOptions;
        ReadOnlyCollection<ITextBuffer> sourceBuffers = Array.AsReadOnly(Array.Empty<ITextBuffer>());

        internal ProjectionBuffer(
            IProjectionEditResolver? resolver,
            IList<object> initialSpans,
            ProjectionBufferOptions options,
            IContentType contentType,
            Func<string, ITextBuffer> createLiteral,
            IExtensionErrorHandler errorHandler,
            IFileSystem? fileSystem)
            : base(resolver, errorHandler, fileSystem) {
            Requires.NotNull(initialSpans, nameof(initialSpans));
            bufferOptions = options;
            this.createLiteral = createLiteral;
            List<ITrackingSpan> spans = Convert(initialSpans, nameof(initialSpans));
            Validate(spans, nameof(initialSpans));
            sourceSpans.AddRange(spans);
            SnapshotSpan[] current = new SnapshotSpan[spans.Count];
            for (int i = 0; i < current.Length; i++) {
                current[i] = spans[i].GetSpan(spans[i].TextBuffer.CurrentSnapshot);
            }
            TextRope text = BuildText(current);
            Initialize(v => new ProjectionSnapshot(this, v, contentType, text, current), text.Length);
            RefreshSourceBuffers(out _, out _);
        }

        /// <summary>
        /// Raised when source spans are added or removed, after <see cref="SourceBuffersChanged"/> and before the Changed events.
        /// </summary>
        public event EventHandler<ProjectionSourceSpansChangedEventArgs>? SourceSpansChanged;

        /// <summary>
        /// Raised when changing the source spans also changed the source buffers, before <see cref="SourceSpansChanged"/>.
        /// </summary>
        public event EventHandler<ProjectionSourceBuffersChangedEventArgs>? SourceBuffersChanged;

        /// <summary>
        /// Gets the buffers of the source spans, literal buffers included, in the order they first appear.
        /// </summary>
        public override IList<ITextBuffer> SourceBuffers => sourceBuffers;

        /// <summary>
        /// Gets the options the buffer was created with.
        /// </summary>
        public ProjectionBufferOptions Options => bufferOptions;

        /// <summary>
        /// Inserts a source span.
        /// </summary>
        /// <param name="position">The index to insert at.</param>
        /// <param name="spanToInsert">The tracking span.</param>
        /// <returns>The new snapshot.</returns>
        public IProjectionSnapshot InsertSpan(int position, ITrackingSpan spanToInsert) {
            Requires.NotNull(spanToInsert, nameof(spanToInsert));
            return ReplaceSpans(position, 0, new object[] { spanToInsert }, EditOptions.None, null);
        }

        /// <summary>
        /// Inserts a literal string as a source span.
        /// </summary>
        /// <param name="position">The index to insert at.</param>
        /// <param name="literalSpanToInsert">The text.</param>
        /// <returns>The new snapshot.</returns>
        public IProjectionSnapshot InsertSpan(int position, string literalSpanToInsert) {
            Requires.NotNull(literalSpanToInsert, nameof(literalSpanToInsert));
            return ReplaceSpans(position, 0, new object[] { literalSpanToInsert }, EditOptions.None, null);
        }

        /// <summary>
        /// Inserts tracking spans and literal strings as source spans, in order.
        /// </summary>
        /// <param name="position">The index to insert at.</param>
        /// <param name="spansToInsert">The tracking spans and strings.</param>
        /// <returns>The new snapshot.</returns>
        public IProjectionSnapshot InsertSpans(int position, IList<object> spansToInsert) {
            return ReplaceSpans(position, 0, spansToInsert, EditOptions.None, null);
        }

        /// <summary>
        /// Removes source spans.
        /// </summary>
        /// <param name="position">The index of the first one.</param>
        /// <param name="spansToDelete">How many.</param>
        /// <returns>The new snapshot.</returns>
        public IProjectionSnapshot DeleteSpans(int position, int spansToDelete) {
            return ReplaceSpans(position, spansToDelete, Array.Empty<object>(), EditOptions.None, null);
        }

        /// <summary>
        /// Replaces source spans with tracking spans and literal strings.
        /// </summary>
        /// <param name="position">The index of the first replaced span.</param>
        /// <param name="spansToReplace">How many spans to replace.</param>
        /// <param name="spansToInsert">The tracking spans and strings to put in their place.</param>
        /// <param name="options">The options of the resulting change.</param>
        /// <param name="editTag">The tag passed to the event handlers.</param>
        /// <returns>The new snapshot.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The replaced range is outside the source spans.</exception>
        /// <exception cref="ArgumentException">A span is invalid, would duplicate text, or would create a cycle.</exception>
        /// <exception cref="InvalidOperationException">An edit is in progress.</exception>
        public IProjectionSnapshot ReplaceSpans(int position, int spansToReplace, IList<object> spansToInsert, EditOptions options, object? editTag) {
            Requires.NotNull(spansToInsert, nameof(spansToInsert));
            CheckCanStartEdit();
            if (position < 0 || position > sourceSpans.Count) {
                throw new ArgumentOutOfRangeException(nameof(position));
            }
            if (spansToReplace < 0 || (position + spansToReplace) > sourceSpans.Count) {
                throw new ArgumentOutOfRangeException(nameof(spansToReplace));
            }
            List<ITrackingSpan> inserted = Convert(spansToInsert, nameof(spansToInsert));
            List<ITrackingSpan> next = new(sourceSpans);
            List<ITrackingSpan> deleted = next.GetRange(position, spansToReplace);
            next.RemoveRange(position, spansToReplace);
            next.InsertRange(position, inserted);
            Validate(next, nameof(spansToInsert));

            ProjectionSnapshot before = (ProjectionSnapshot)CurrentProjectionSnapshot;
            SnapshotSpan[] spans = new SnapshotSpan[next.Count];
            TextRope insertedText = TextRope.Empty;
            for (int i = 0; i < spans.Length; i++) {
                if (i < position) {
                    spans[i] = before.Spans[i];
                } else if (i >= (position + inserted.Count)) {
                    spans[i] = before.Spans[i - inserted.Count + spansToReplace];
                } else {
                    ITextBuffer source = next[i].TextBuffer;
                    spans[i] = next[i].GetSpan(before.GetMatchingSnapshot(source) ?? source.CurrentSnapshot);
                    insertedText = TextRope.Concat(insertedText, SourceChange.GetRope(spans[i].Snapshot, spans[i].Span));
                }
            }
            int oldStart = before.GetSpanStart(position);
            int oldEnd = before.GetSpanStart(position + spansToReplace);
            NormalizedTextChangeCollection changes = NormalizedTextChangeCollection.Create(
                before.Rope, new[] { new PendingChange(oldStart, oldEnd - oldStart, insertedText, 0) });

            sourceSpans.Clear();
            sourceSpans.AddRange(next);
            RefreshSourceBuffers(out List<ITextBuffer> added, out List<ITextBuffer> removed);
            literalBuffers.RemoveWhere(b => removed.Contains(b));
            TextRope text = BuildText(spans);
            IContentType contentType = ContentType;
            ReadOnlyCollection<ITrackingSpan> insertedView = inserted.AsReadOnly();
            ReadOnlyCollection<ITrackingSpan> deletedView = deleted.AsReadOnly();
            TextSnapshot after = Publish(changes, text.Length, v => new ProjectionSnapshot(this, v, contentType, text, spans), options, null, editTag, (b, a) => {
                IProjectionSnapshot beforeSnapshot = (IProjectionSnapshot)b;
                IProjectionSnapshot afterSnapshot = (IProjectionSnapshot)a;
                if (added.Count > 0 || removed.Count > 0) {
                    Raise(SourceBuffersChanged, new ProjectionSourceBuffersChangedEventArgs(
                        beforeSnapshot, afterSnapshot, insertedView, deletedView, position, added.AsReadOnly(), removed.AsReadOnly(), options, editTag));
                }
                Raise(SourceSpansChanged, new ProjectionSourceSpansChangedEventArgs(beforeSnapshot, afterSnapshot, insertedView, deletedView, position, options, editTag));
            });
            return (IProjectionSnapshot)after;
        }

        private protected override TextSnapshot CreateSnapshot(TextVersion version, IContentType contentType, TextRope text) {
            return new ProjectionSnapshot(this, version, contentType, text, CurrentProjectionSnapshot.Spans);
        }

        private protected override bool IsSourceReadOnly(ITextBuffer source) {
            return (bufferOptions & ProjectionBufferOptions.WritableLiteralSpans) == 0 && literalBuffers.Contains(source);
        }

        private protected override bool Absorbs(ProjectionSnapshotBase.Candidate candidate) {
            SpanTrackingMode mode = sourceSpans[candidate.SpanIndex].TrackingMode;
            bool startStays = mode == SpanTrackingMode.EdgeInclusive || mode == SpanTrackingMode.EdgeNegative;
            bool endGrows = mode == SpanTrackingMode.EdgeInclusive || mode == SpanTrackingMode.EdgePositive;
            if (candidate.AtStart && candidate.AtEnd) {
                return startStays && endGrows;
            }
            if (candidate.AtStart) {
                return startStays;
            }
            return !candidate.AtEnd || endGrows;
        }

        private protected override void ProcessSourceChanges(IReadOnlyDictionary<ITextBuffer, ITextSnapshot> advanced, EditOptions options, object? editTag) {
            ProjectionSnapshot before = (ProjectionSnapshot)CurrentProjectionSnapshot;
            SnapshotSpan[] spans = new SnapshotSpan[before.Spans.Length];
            Dictionary<ITextBuffer, List<SourceChange>> changesByBuffer = new();
            List<PendingChange> pending = new();
            List<PendingChange> spanPending = new();
            for (int i = 0; i < spans.Length; i++) {
                SnapshotSpan old = before.Spans[i];
                ITextBuffer source = old.Snapshot.TextBuffer;
                if (!advanced.TryGetValue(source, out ITextSnapshot? after) || ReferenceEquals(after, old.Snapshot)) {
                    spans[i] = old;
                    continue;
                }
                SnapshotSpan updated = sourceSpans[i].GetSpan(after);
                spans[i] = updated;
                if (!changesByBuffer.TryGetValue(source, out List<SourceChange>? changes)) {
                    changes = SourceChange.Between(old.Snapshot, after);
                    changesByBuffer[source] = changes;
                }
                AddSpanChanges(before.GetSpanStart(i), old.Span, updated, changes, spanPending, pending.Count);
                pending.AddRange(spanPending);
                spanPending.Clear();
            }
            NormalizedTextChangeCollection normalized = NormalizedTextChangeCollection.Create(before.Rope, pending);
            TextRope text = BuildText(spans);
            IContentType contentType = ContentType;
            Publish(normalized, text.Length, v => new ProjectionSnapshot(this, v, contentType, text, spans), options, null, editTag);
        }

        /// <summary>
        /// Translates the source changes inside one source span into changes of this buffer.
        /// </summary>
        /// <remarks>
        /// The part of a source change's old text inside the old span is replaced by the part of its new
        /// text inside the new span. If the result would not have the new span's length (when the tracking
        /// span tracks in a way these changes do not explain), the whole span is replaced instead.
        /// </remarks>
        static void AddSpanChanges(int projectionStart, Span old, SnapshotSpan updated, List<SourceChange> changes, List<PendingChange> result, int sequence) {
            int length = old.Length;
            foreach (SourceChange c in changes) {
                int from = Clamp(c.OldStart, old);
                int to = Clamp(c.OldEnd, old);
                int newFrom = Math.Max(c.NewStart, updated.Start.Position);
                int newTo = Math.Min(c.NewEnd, updated.End.Position);
                int newLength = Math.Max(0, newTo - newFrom);
                if (to == from && newLength == 0) {
                    continue;
                }
                TextRope text = newLength == 0 ? TextRope.Empty : SourceChange.GetRope(updated.Snapshot, new Span(newFrom, newLength));
                result.Add(new PendingChange(projectionStart + (from - old.Start), to - from, text, sequence + result.Count));
                length += newLength - (to - from);
            }
            if (length != updated.Length) {
                result.Clear();
                result.Add(new PendingChange(projectionStart, old.Length, SourceChange.GetRope(updated.Snapshot, updated.Span), sequence));
            }
        }

        static int Clamp(int position, Span span) => Math.Min(Math.Max(position, span.Start), span.End);

        List<ITrackingSpan> Convert(IList<object> spans, string parameter) {
            List<ITrackingSpan> result = new(spans.Count);
            foreach (object? item in spans) {
                switch (item) {
                    case null:
                        throw new ArgumentNullException(parameter, "A source span is null.");
                    case ITrackingSpan tracking:
                        CheckEdges(tracking, parameter);
                        result.Add(tracking);
                        break;
                    case string literal:
                        ITextBuffer literalBuffer = createLiteral(literal);
                        literalBuffers.Add(literalBuffer);
                        result.Add(literalBuffer.CurrentSnapshot.CreateTrackingSpan(0, literal.Length, SpanTrackingMode.EdgeInclusive));
                        break;
                    default:
                        throw new ArgumentException("A source span is neither an ITrackingSpan nor a string.", parameter);
                }
            }
            return result;
        }

        void CheckEdges(ITrackingSpan tracking, string parameter) {
            if ((bufferOptions & ProjectionBufferOptions.PermissiveEdgeInclusiveSourceSpans) != 0) {
                return;
            }
            ITextSnapshot snapshot = tracking.TextBuffer.CurrentSnapshot;
            Span span = tracking.GetSpan(snapshot);
            bool ok = tracking.TrackingMode switch {
                SpanTrackingMode.EdgeInclusive => span.Start == 0 && span.End == snapshot.Length,
                SpanTrackingMode.EdgePositive => span.End == snapshot.Length,
                SpanTrackingMode.EdgeNegative => span.Start == 0,
                _ => true,
            };
            if (!ok) {
                throw new ArgumentException(
                    "An EdgeInclusive source span must cover its whole buffer, an EdgePositive one must end at its end, and an EdgeNegative one must start at its start.",
                    parameter);
            }
        }

        void Validate(List<ITrackingSpan> spans, string parameter) {
            Dictionary<ITextBuffer, List<Span>> byBuffer = new();
            foreach (ITrackingSpan tracking in spans) {
                ITextBuffer source = tracking.TextBuffer;
                if (ReferenceEquals(source, this) || (source is IProjectionBufferBase projection && Reaches(projection, this, new HashSet<ITextBuffer>()))) {
                    throw new ArgumentException("The source span would make the projection buffer a source of itself.", parameter);
                }
                if (!byBuffer.TryGetValue(source, out List<Span>? list)) {
                    list = new List<Span>();
                    byBuffer[source] = list;
                }
                list.Add(tracking.GetSpan(source.CurrentSnapshot));
            }
            foreach (List<Span> list in byBuffer.Values) {
                list.Sort((a, b) => a.Start.CompareTo(b.Start));
                for (int i = 1; i < list.Count; i++) {
                    if (list[i - 1].OverlapsWith(list[i])) {
                        throw new ArgumentException("Two source spans would project the same text.", parameter);
                    }
                }
            }
        }

        static bool Reaches(IProjectionBufferBase from, ITextBuffer target, HashSet<ITextBuffer> seen) {
            if (!seen.Add(from)) {
                return false;
            }
            foreach (ITextBuffer source in from.SourceBuffers) {
                if (ReferenceEquals(source, target) || (source is IProjectionBufferBase projection && Reaches(projection, target, seen))) {
                    return true;
                }
            }
            return false;
        }

        void RefreshSourceBuffers(out List<ITextBuffer> added, out List<ITextBuffer> removed) {
            List<ITextBuffer> buffers = new();
            HashSet<ITextBuffer> seen = new();
            foreach (ITrackingSpan span in sourceSpans) {
                if (seen.Add(span.TextBuffer)) {
                    buffers.Add(span.TextBuffer);
                }
            }
            HashSet<ITextBuffer> old = new(sourceBuffers);
            added = buffers.FindAll(b => !old.Contains(b));
            removed = new List<ITextBuffer>();
            foreach (ITextBuffer b in sourceBuffers) {
                if (!seen.Contains(b)) {
                    removed.Add(b);
                }
            }
            sourceBuffers = buffers.AsReadOnly();
            UpdateSourceSubscriptions(buffers);
        }
    }
}
