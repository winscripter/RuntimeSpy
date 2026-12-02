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

using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Projection;
using RuntimeSpy.Text.Buffers;
using RuntimeSpy.Text.Storage;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Zio;

namespace RuntimeSpy.Text.Projection {
    /// <summary>
    /// What projection and elision buffers share: following their source buffers, and sending edits to them.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A projection buffer's text only changes as a consequence of its source buffers changing (or of
    /// its source spans changing). It updates itself as soon as a source snapshot changes, before the
    /// source buffer raises any event, so it is never seen out of date.
    /// </para>
    /// <para>
    /// An edit of a projection buffer is split into edits of its source buffers. The source changes
    /// they cause are collected and published as one new version, so that an edit touching several
    /// source buffers is still one change of the projection buffer. At a seam, where an insertion could
    /// go into more than one source span, the <see cref="IProjectionEditResolver"/> decides; without one,
    /// the text goes to the first source span that would show it and can be edited.
    /// </para>
    /// </remarks>
    public abstract class ProjectionBufferBase : BaseBuffer, IProjectionBufferBase {
        readonly HashSet<ITextBuffer> attached = new();
        readonly Dictionary<ITextBuffer, ITextSnapshot> pendingSources = new();
        EditOptions pendingOptions;
        object? pendingTag;
        int deferral;

        private protected ProjectionBufferBase(IProjectionEditResolver? resolver, IExtensionErrorHandler errorHandler, IFileSystem? fileSystem)
            : base(errorHandler, fileSystem) {
            Resolver = resolver;
        }

        /// <summary>
        /// Gets the buffers that directly contribute to this buffer.
        /// </summary>
        public abstract IList<ITextBuffer> SourceBuffers { get; }

        IProjectionSnapshot IProjectionBufferBase.CurrentSnapshot => CurrentProjectionSnapshot;

        /// <summary>
        /// Gets the resolver of ambiguous edits, if any.
        /// </summary>
        internal IProjectionEditResolver? Resolver { get; }

        internal ProjectionSnapshotBase CurrentProjectionSnapshot => (ProjectionSnapshotBase)CurrentTextSnapshot;

        /// <summary>
        /// Gets whether an edit of this buffer is being sent to its source buffers. Until it is done, the
        /// buffer's snapshot does not show the source changes yet, and its source spans must not change.
        /// </summary>
        internal bool IsApplyingEdit => deferral > 0;

        /// <summary>
        /// Raised when an edit that was being sent to the source buffers is done, and the buffer shows its effects.
        /// </summary>
        internal event EventHandler? EditSettled;

        IProjectionSnapshot IProjectionBufferBase.Insert(int position, string text) => (IProjectionSnapshot)Insert(position, text);

        IProjectionSnapshot IProjectionBufferBase.Delete(Span deleteSpan) => (IProjectionSnapshot)Delete(deleteSpan);

        IProjectionSnapshot IProjectionBufferBase.Replace(Span replaceSpan, string replaceWith) => (IProjectionSnapshot)Replace(replaceSpan, replaceWith);

        /// <summary>
        /// Picks the source position an insertion at a projection position goes to.
        /// </summary>
        internal ProjectionSnapshotBase.Candidate ChooseInsertionPoint(ProjectionSnapshotBase snapshot, int position, List<ProjectionSnapshotBase.Candidate> candidates) {
            if (candidates.Count == 1) {
                return candidates[0];
            }
            if (Resolver != null) {
                int index = Resolver.GetTypicalInsertionPosition(new SnapshotPoint(snapshot, position), Points(candidates));
                if (index >= 0 && index < candidates.Count) {
                    return candidates[index];
                }
            }
            foreach (ProjectionSnapshotBase.Candidate c in candidates) {
                if (Absorbs(c) && IsWritable(c)) {
                    return c;
                }
            }
            foreach (ProjectionSnapshotBase.Candidate c in candidates) {
                if (IsWritable(c)) {
                    return c;
                }
            }
            return candidates[0];
        }

        internal override bool IsReadOnlyInsertion(int position, bool isEdit) {
            if (IsRegionReadOnlyInsertion(position, isEdit)) {
                return true;
            }
            ProjectionSnapshotBase snapshot = CurrentProjectionSnapshot;
            List<ProjectionSnapshotBase.Candidate> candidates = snapshot.GetCandidates(position);
            if (candidates.Count == 0) {
                return true;
            }
            SnapshotPoint target = ChooseInsertionPoint(snapshot, position, candidates).Point;
            return IsSourceReadOnly(target.Snapshot.TextBuffer) || target.Snapshot.TextBuffer.IsReadOnly(target.Position, isEdit);
        }

        internal override bool IsReadOnlyModification(Span span, bool isEdit) {
            if (IsRegionReadOnlyModification(span, isEdit)) {
                return true;
            }
            foreach (SnapshotSpan piece in CurrentProjectionSnapshot.MapToSourcePieces(span)) {
                if (!piece.IsEmpty && (IsSourceReadOnly(piece.Snapshot.TextBuffer) || piece.Snapshot.TextBuffer.IsReadOnly(piece.Span, isEdit))) {
                    return true;
                }
            }
            return false;
        }

        internal override bool IsReadOnlyReplacement(Span span, bool hasText, bool isEdit) {
            if (span.IsEmpty) {
                return hasText && IsReadOnlyInsertion(span.Start, isEdit);
            }
            if (IsRegionReadOnlyReplacement(span, hasText, isEdit)) {
                return true;
            }
            // The text goes to the first source span (unless a resolver splits it), the rest is deleted.
            List<SnapshotSpan> pieces = CurrentProjectionSnapshot.MapToSourcePieces(span);
            for (int i = 0; i < pieces.Count; i++) {
                SnapshotSpan piece = pieces[i];
                ITextBuffer source = piece.Snapshot.TextBuffer;
                bool receivesText = hasText && (i == 0 || Resolver != null);
                if (IsSourceReadOnly(source) && (receivesText || !piece.IsEmpty)) {
                    return true;
                }
                bool readOnly = receivesText && source is BaseBuffer ours
                    ? ours.IsReadOnlyReplacement(piece.Span, true, isEdit)
                    : !piece.IsEmpty && source.IsReadOnly(piece.Span, isEdit);
                if (readOnly) {
                    return true;
                }
            }
            return false;
        }

        internal override ITextSnapshot ApplyEdit(TextEdit edit, NormalizedTextChangeCollection changes, EditOptions options, int? reiteratedVersionNumber, object? editTag) {
            if (changes.Count == 0) {
                EndEdit(edit);
                return CurrentSnapshot;
            }
            if (!ReferenceEquals(edit.Snapshot, CurrentSnapshot)) {
                EndEdit(edit);
                throw new InvalidOperationException("A source buffer changed while the edit of the projection buffer was open.");
            }
            if (!RaiseChanging(edit, editTag)) {
                return CurrentSnapshot;
            }
            ProjectionSnapshotBase snapshot = CurrentProjectionSnapshot;
            EndEdit(edit);
            Dictionary<ITextBuffer, ITextEdit> edits = new();
            List<ITextEdit> order = new();
            deferral++;
            try {
                foreach (ITextChange change in changes) {
                    Route(snapshot, change, edits, order, options, editTag);
                }
                foreach (ITextEdit sourceEdit in order) {
                    sourceEdit.Apply();
                }
            } finally {
                // Cancels the source edits that were not applied, if routing or an Apply threw.
                foreach (ITextEdit sourceEdit in order) {
                    sourceEdit.Dispose();
                }
                deferral--;
            }
            if (deferral == 0) {
                FlushPendingSources();
                EventHandler? settled = EditSettled;
                if (settled != null) {
                    try {
                        settled(this, EventArgs.Empty);
                    } catch (Exception e) {
                        ErrorHandler.HandleError(settled, e);
                    }
                }
            }
            return CurrentSnapshot;
        }

        /// <summary>
        /// Follows the snapshots of a new set of source buffers.
        /// </summary>
        private protected void UpdateSourceSubscriptions(IEnumerable<ITextBuffer> sources) {
            HashSet<ITextBuffer> wanted = new(sources);
            foreach (ITextBuffer gone in new List<ITextBuffer>(attached)) {
                if (!wanted.Contains(gone)) {
                    Detach(gone);
                }
            }
            foreach (ITextBuffer source in wanted) {
                if (attached.Add(source)) {
                    if (source is BaseBuffer ours) {
                        ours.SnapshotAdvanced += OnSourceAdvanced;
                    } else {
                        source.ChangedHighPriority += OnForeignChanged;
                        source.ContentTypeChanged += OnForeignContentTypeChanged;
                    }
                }
            }
        }

        /// <summary>
        /// Builds the text of a snapshot from its source spans.
        /// </summary>
        private protected static TextRope BuildText(IReadOnlyList<SnapshotSpan> spans) {
            TextRope text = TextRope.Empty;
            foreach (SnapshotSpan span in spans) {
                text = TextRope.Concat(text, SourceChange.GetRope(span.Snapshot, span.Span));
            }
            return text;
        }

        /// <summary>
        /// Updates the buffer after source buffers moved to new snapshots.
        /// </summary>
        /// <param name="advanced">The new snapshot of each source buffer that changed.</param>
        /// <param name="options">The options of the source edit.</param>
        /// <param name="editTag">The tag of the source edit.</param>
        private protected abstract void ProcessSourceChanges(IReadOnlyDictionary<ITextBuffer, ITextSnapshot> advanced, EditOptions options, object? editTag);

        /// <summary>
        /// Determines whether an insertion at a candidate source position would show in this buffer.
        /// </summary>
        private protected abstract bool Absorbs(ProjectionSnapshotBase.Candidate candidate);

        /// <summary>
        /// Determines whether edits through this buffer may not reach a source buffer, such as a read-only literal.
        /// </summary>
        private protected virtual bool IsSourceReadOnly(ITextBuffer source) => false;

        void Route(ProjectionSnapshotBase snapshot, ITextChange change, Dictionary<ITextBuffer, ITextEdit> edits, List<ITextEdit> order, EditOptions options, object? editTag) {
            string text = change.NewText;
            if (change.OldLength == 0) {
                List<ProjectionSnapshotBase.Candidate> candidates = snapshot.GetCandidates(change.OldPosition);
                if (candidates.Count == 0) {
                    throw new InvalidOperationException("The projection buffer has no source span to insert into.");
                }
                if (candidates.Count > 1 && Resolver != null) {
                    ReadOnlyCollection<SnapshotPoint> points = Points(candidates);
                    List<int> sizes = Zeros(points.Count);
                    Resolver.FillInInsertionSizes(new SnapshotPoint(snapshot, change.OldPosition), points, text, sizes);
                    Distribute(text, sizes, k => Edit(points[k].Snapshot, edits, order, options, editTag).Insert(points[k].Position, PieceOf(text, sizes, k)));
                    return;
                }
                SnapshotPoint target = ChooseInsertionPoint(snapshot, change.OldPosition, candidates).Point;
                Edit(target.Snapshot, edits, order, options, editTag).Insert(target.Position, text);
                return;
            }
            List<SnapshotSpan> pieces = snapshot.MapToSourcePieces(change.OldSpan);
            if (pieces.Count > 1 && Resolver != null && text.Length > 0) {
                List<int> sizes = Zeros(pieces.Count);
                Resolver.FillInReplacementSizes(new SnapshotSpan(snapshot, change.OldSpan), pieces.AsReadOnly(), text, sizes);
                Distribute(text, sizes, k => Edit(pieces[k].Snapshot, edits, order, options, editTag).Replace(pieces[k].Span, PieceOf(text, sizes, k)));
                return;
            }
            for (int k = 0; k < pieces.Count; k++) {
                string replacement = k == 0 ? text : string.Empty;
                if (!pieces[k].IsEmpty || replacement.Length > 0) {
                    Edit(pieces[k].Snapshot, edits, order, options, editTag).Replace(pieces[k].Span, replacement);
                }
            }
        }

        static ITextEdit Edit(ITextSnapshot source, Dictionary<ITextBuffer, ITextEdit> edits, List<ITextEdit> order, EditOptions options, object? editTag) {
            ITextBuffer buffer = source.TextBuffer;
            if (!edits.TryGetValue(buffer, out ITextEdit? edit)) {
                if (!ReferenceEquals(buffer.CurrentSnapshot, source)) {
                    throw new InvalidOperationException("A source buffer changed while the projection buffer was being edited.");
                }
                edit = buffer.CreateEdit(options, null, editTag);
                edits[buffer] = edit;
                order.Add(edit);
            }
            return edit;
        }

        static void Distribute(string text, List<int> sizes, Action<int> apply) {
            int total = 0;
            foreach (int size in sizes) {
                if (size < 0) {
                    throw new InvalidOperationException("The projection edit resolver gave a negative size.");
                }
                total += size;
            }
            if (total != text.Length) {
                throw new InvalidOperationException("The sizes given by the projection edit resolver do not add up to the length of the text.");
            }
            for (int k = 0; k < sizes.Count; k++) {
                apply(k);
            }
        }

        static string PieceOf(string text, List<int> sizes, int index) {
            int offset = 0;
            for (int k = 0; k < index; k++) {
                offset += sizes[k];
            }
            return text.Substring(offset, sizes[index]);
        }

        static List<int> Zeros(int count) {
            List<int> list = new(count);
            for (int i = 0; i < count; i++) {
                list.Add(0);
            }
            return list;
        }

        static ReadOnlyCollection<SnapshotPoint> Points(List<ProjectionSnapshotBase.Candidate> candidates) {
            SnapshotPoint[] points = new SnapshotPoint[candidates.Count];
            for (int i = 0; i < points.Length; i++) {
                points[i] = candidates[i].Point;
            }
            return Array.AsReadOnly(points);
        }

        bool IsWritable(ProjectionSnapshotBase.Candidate candidate) {
            ITextBuffer source = candidate.Point.Snapshot.TextBuffer;
            return !IsSourceReadOnly(source) && !source.IsReadOnly(candidate.Point.Position);
        }

        void Detach(ITextBuffer source) {
            attached.Remove(source);
            if (source is BaseBuffer ours) {
                ours.SnapshotAdvanced -= OnSourceAdvanced;
            } else {
                source.ChangedHighPriority -= OnForeignChanged;
                source.ContentTypeChanged -= OnForeignContentTypeChanged;
            }
        }

        void OnSourceAdvanced(object? sender, TextSnapshotChangedEventArgs e) {
            EditOptions options = e is TextContentChangedEventArgs content ? content.Options : EditOptions.None;
            OnSourceSnapshot(e.After, options, e.EditTag);
        }

        void OnForeignChanged(object? sender, TextContentChangedEventArgs e) => OnSourceSnapshot(e.After, e.Options, e.EditTag);

        void OnForeignContentTypeChanged(object? sender, ContentTypeChangedEventArgs e) => OnSourceSnapshot(e.After, EditOptions.None, e.EditTag);

        void OnSourceSnapshot(ITextSnapshot after, EditOptions options, object? editTag) {
            if (deferral > 0) {
                if (pendingSources.Count == 0) {
                    pendingOptions = options;
                    pendingTag = editTag;
                }
                pendingSources[after.TextBuffer] = after;
                return;
            }
            ProcessSourceChanges(new Dictionary<ITextBuffer, ITextSnapshot> { [after.TextBuffer] = after }, options, editTag);
        }

        void FlushPendingSources() {
            if (pendingSources.Count == 0) {
                return;
            }
            Dictionary<ITextBuffer, ITextSnapshot> advanced = new(pendingSources);
            pendingSources.Clear();
            ProcessSourceChanges(advanced, pendingOptions, pendingTag);
        }
    }
}
