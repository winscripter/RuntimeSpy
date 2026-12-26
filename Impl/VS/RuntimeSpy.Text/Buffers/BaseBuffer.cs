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
using Microsoft.VisualStudio.Utilities;
using RuntimeSpy.Text.Images;
using RuntimeSpy.Text.Storage;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Zio;

namespace RuntimeSpy.Text.Buffers {
    /// <summary>
    /// What every buffer shares: snapshots and versions, edit transactions, read-only regions,
    /// thread ownership, and the ordered raising of events.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Changes are made through an <see cref="ITextEdit"/>, one at a time. Applying an edit raises
    /// <see cref="Changing"/> (which may cancel it), then <see cref="ChangedHighPriority"/>,
    /// <see cref="Changed"/> and <see cref="ChangedLowPriority"/>. Handlers of those may edit the buffer
    /// again; the events of such nested edits are raised after the current ones, in order, and
    /// <see cref="PostChanged"/> is raised once when they are all done.
    /// </para>
    /// <para>
    /// An exception thrown by a handler does not stop the other handlers: it is passed to the
    /// <see cref="IExtensionErrorHandler"/> the factory was given.
    /// </para>
    /// </remarks>
    public abstract class BaseBuffer : ITextBuffer2 {
        readonly List<ReadOnlyRegion> readOnlyRegions = new();
        readonly Queue<Action> pendingNotifications = new();
        TextSnapshot currentSnapshot = null!;
        TextBufferEdit? activeEdit;
        Thread? owner;
        bool notifying;
        Task backgroundTail = Task.CompletedTask;

        private protected BaseBuffer(IExtensionErrorHandler errorHandler, IFileSystem? fileSystem) {
            ErrorHandler = errorHandler;
            FileSystem = fileSystem;
        }

        /// <summary>
        /// Raised before a non-empty edit is applied. A handler can cancel the edit.
        /// </summary>
        public event EventHandler<TextContentChangingEventArgs>? Changing;

        /// <summary>
        /// Raised after an edit, before <see cref="Changed"/>.
        /// </summary>
        public event EventHandler<TextContentChangedEventArgs>? ChangedHighPriority;

        /// <summary>
        /// Raised after an edit.
        /// </summary>
        public event EventHandler<TextContentChangedEventArgs>? Changed;

        /// <summary>
        /// Raised after an edit, after <see cref="Changed"/>.
        /// </summary>
        public event EventHandler<TextContentChangedEventArgs>? ChangedLowPriority;

        /// <summary>
        /// Raised after an edit on a thread pool thread, in the order of the edits.
        /// </summary>
        /// <remarks>
        /// In the browser there is a single thread, so the handlers run on it later, between other work.
        /// </remarks>
        public event EventHandler<TextContentChangedEventArgs>? ChangedOnBackground;

        /// <summary>
        /// Raised once the Changed events of an edit, and of every edit made by their handlers, were raised.
        /// </summary>
        public event EventHandler? PostChanged;

        /// <summary>
        /// Raised after <see cref="ChangeContentType"/> changed the content type.
        /// </summary>
        public event EventHandler<ContentTypeChangedEventArgs>? ContentTypeChanged;

        /// <summary>
        /// Raised after read-only regions were added or removed.
        /// </summary>
        public event EventHandler<SnapshotSpanEventArgs>? ReadOnlyRegionsChanged;

        /// <summary>
        /// Raised as soon as the current snapshot changes, before any public event, so that projection
        /// buffers built on this buffer are up to date when its handlers run. The arguments are a
        /// <see cref="TextContentChangedEventArgs"/> for text changes, and a
        /// <see cref="ContentTypeChangedEventArgs"/> for content type changes.
        /// </summary>
        internal event EventHandler<TextSnapshotChangedEventArgs>? SnapshotAdvanced;

        /// <summary>
        /// Gets the properties that extensions attach to the buffer.
        /// </summary>
        public PropertyCollection Properties { get; } = new();

        /// <summary>
        /// Gets the content type of the current snapshot.
        /// </summary>
        public IContentType ContentType => currentSnapshot.ContentType;

        /// <summary>
        /// Gets the most recent snapshot.
        /// </summary>
        public ITextSnapshot CurrentSnapshot => currentSnapshot;

        /// <summary>
        /// Gets whether an edit was created and is neither applied nor canceled yet.
        /// </summary>
        public bool EditInProgress => activeEdit != null;

        /// <summary>
        /// Gets the file system that snapshots are saved to by <see cref="ITextSnapshot2.SaveToFile"/>, if any.
        /// </summary>
        internal IFileSystem? FileSystem { get; }

        internal IExtensionErrorHandler ErrorHandler { get; }

        internal TextSnapshot CurrentTextSnapshot => currentSnapshot;

        /// <summary>
        /// Creates an edit without options, tag or reiterated version.
        /// </summary>
        /// <returns>The edit.</returns>
        public ITextEdit CreateEdit() => CreateEdit(EditOptions.None, null, null);

        /// <summary>
        /// Creates an edit.
        /// </summary>
        /// <param name="options">The options of the edit, such as computing the minimal change.</param>
        /// <param name="reiteratedVersionNumber">If the edit is an undo or redo, the version whose text it restores.</param>
        /// <param name="editTag">An object passed to the event handlers, to tell what made the edit.</param>
        /// <returns>The edit.</returns>
        /// <exception cref="InvalidOperationException">Another edit is in progress, or another thread owns the buffer.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="reiteratedVersionNumber"/> is newer than the current version.</exception>
        public ITextEdit CreateEdit(EditOptions options, int? reiteratedVersionNumber, object? editTag) {
            CheckCanStartEdit();
            if (reiteratedVersionNumber > currentSnapshot.Version.VersionNumber) {
                throw new ArgumentOutOfRangeException(nameof(reiteratedVersionNumber));
            }
            TextEdit edit = new(this, currentSnapshot, options, reiteratedVersionNumber, editTag);
            activeEdit = edit;
            return edit;
        }

        /// <summary>
        /// Creates an edit that adds or removes read-only regions.
        /// </summary>
        /// <returns>The edit.</returns>
        /// <exception cref="InvalidOperationException">Another edit is in progress, or another thread owns the buffer.</exception>
        public IReadOnlyRegionEdit CreateReadOnlyRegionEdit() {
            CheckCanStartEdit();
            ReadOnlyRegionEdit edit = new(this, currentSnapshot);
            activeEdit = edit;
            return edit;
        }

        /// <summary>
        /// Makes the calling thread the only one allowed to edit the buffer.
        /// </summary>
        /// <exception cref="InvalidOperationException">Another thread already owns the buffer.</exception>
        public void TakeThreadOwnership() {
            Thread current = Thread.CurrentThread;
            if (owner != null && owner != current) {
                throw new InvalidOperationException("Another thread already owns this text buffer.");
            }
            owner = current;
        }

        /// <summary>
        /// Determines whether the calling thread may edit the buffer.
        /// </summary>
        /// <returns>Whether no thread or the calling thread owns the buffer.</returns>
        public bool CheckEditAccess() => owner == null || owner == Thread.CurrentThread;

        /// <summary>
        /// Changes the content type, which creates a new version without text changes.
        /// </summary>
        /// <param name="newContentType">The new content type.</param>
        /// <param name="editTag">An object passed to the event handlers, to tell what made the change.</param>
        /// <exception cref="InvalidOperationException">An edit is in progress, or another thread owns the buffer.</exception>
        public void ChangeContentType(IContentType newContentType, object? editTag) {
            Requires.NotNull(newContentType, nameof(newContentType));
            CheckCanStartEdit();
            TextSnapshot before = currentSnapshot;
            if (ReferenceEquals(before.ContentType, newContentType)) {
                return;
            }
            TextVersion version = before.TextVersion.CreateNext(NormalizedTextChangeCollection.Empty, before.Length, null);
            TextSnapshot after = CreateSnapshot(version, newContentType, before.Rope);
            currentSnapshot = after;
            ContentTypeChangedEventArgs args = new(before, after, before.ContentType, newContentType, editTag);
            pendingNotifications.Enqueue(() => Raise(ContentTypeChanged, args));
            RaiseSnapshotAdvanced(args);
            DrainNotifications();
        }

        /// <summary>
        /// Inserts text in one edit.
        /// </summary>
        /// <param name="position">Where to insert.</param>
        /// <param name="text">The text.</param>
        /// <returns>The snapshot after the edit; the current one if a read-only region prevented it.</returns>
        public ITextSnapshot Insert(int position, string text) {
            using ITextEdit edit = CreateEdit();
            edit.Insert(position, text);
            return edit.Apply();
        }

        /// <summary>
        /// Deletes text in one edit.
        /// </summary>
        /// <param name="deleteSpan">The text to delete.</param>
        /// <returns>The snapshot after the edit; the current one if a read-only region prevented it.</returns>
        public ITextSnapshot Delete(Span deleteSpan) {
            using ITextEdit edit = CreateEdit();
            edit.Delete(deleteSpan);
            return edit.Apply();
        }

        /// <summary>
        /// Replaces text in one edit.
        /// </summary>
        /// <param name="replaceSpan">The text to replace.</param>
        /// <param name="replaceWith">The new text.</param>
        /// <returns>The snapshot after the edit; the current one if a read-only region prevented it.</returns>
        public ITextSnapshot Replace(Span replaceSpan, string replaceWith) {
            using ITextEdit edit = CreateEdit();
            edit.Replace(replaceSpan, replaceWith);
            return edit.Apply();
        }

        /// <summary>
        /// Determines whether a read-only region prevents inserting at a position.
        /// </summary>
        /// <param name="position">The position.</param>
        /// <returns>Whether an insertion would be prevented.</returns>
        public bool IsReadOnly(int position) => IsReadOnly(position, false);

        /// <summary>
        /// Determines whether a read-only region prevents inserting at a position.
        /// </summary>
        /// <param name="position">The position.</param>
        /// <param name="isEdit">Whether an edit is being attempted, rather than a query. Passed to dynamic regions.</param>
        /// <returns>Whether an insertion would be prevented.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="position"/> is outside the current snapshot.</exception>
        public bool IsReadOnly(int position, bool isEdit) {
            CheckThread();
            if (position < 0 || position > currentSnapshot.Length) {
                throw new ArgumentOutOfRangeException(nameof(position));
            }
            return IsReadOnlyInsertion(position, isEdit);
        }

        /// <summary>
        /// Determines whether a read-only region prevents changing a span.
        /// </summary>
        /// <param name="span">The span. For an empty span, whether inserting at it is prevented.</param>
        /// <returns>Whether a change would be prevented.</returns>
        public bool IsReadOnly(Span span) => IsReadOnly(span, false);

        /// <summary>
        /// Determines whether a read-only region prevents changing a span.
        /// </summary>
        /// <param name="span">The span. For an empty span, whether inserting at it is prevented.</param>
        /// <param name="isEdit">Whether an edit is being attempted, rather than a query. Passed to dynamic regions.</param>
        /// <returns>Whether a change would be prevented.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="span"/> ends after the current snapshot.</exception>
        public bool IsReadOnly(Span span, bool isEdit) {
            CheckThread();
            if (span.End > currentSnapshot.Length) {
                throw new ArgumentOutOfRangeException(nameof(span));
            }
            return span.IsEmpty ? IsReadOnlyInsertion(span.Start, isEdit) : IsReadOnlyModification(span, isEdit);
        }

        /// <summary>
        /// Gets the read-only regions that intersect a span.
        /// </summary>
        /// <param name="span">The span.</param>
        /// <returns>The spans of those regions in the current snapshot.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="span"/> ends after the current snapshot.</exception>
        public NormalizedSpanCollection GetReadOnlyExtents(Span span) {
            CheckThread();
            if (span.End > currentSnapshot.Length) {
                throw new ArgumentOutOfRangeException(nameof(span));
            }
            List<Span> extents = new();
            foreach (ReadOnlyRegion region in readOnlyRegions) {
                Span extent = region.Span.GetSpan(currentSnapshot);
                if (extent.IntersectsWith(span) && region.IsInEffect(false)) {
                    extents.Add(extent);
                }
            }
            return new NormalizedSpanCollection(extents);
        }

        /// <summary>
        /// Gets the content type and length, for the debugger.
        /// </summary>
        /// <returns>The description.</returns>
        public override string ToString() => ContentType.TypeName + " buffer, " + currentSnapshot.Version.ToString() + ", " + currentSnapshot.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + " chars";

        /// <summary>
        /// Determines whether an insertion at a position is prevented.
        /// </summary>
        internal virtual bool IsReadOnlyInsertion(int position, bool isEdit) => IsRegionReadOnlyInsertion(position, isEdit);

        /// <summary>
        /// Determines whether deleting or replacing a non-empty span is prevented.
        /// </summary>
        internal virtual bool IsReadOnlyModification(Span span, bool isEdit) => IsRegionReadOnlyModification(span, isEdit);

        /// <summary>
        /// Determines whether replacing a span (possibly empty) with text is prevented.
        /// </summary>
        /// <param name="span">The replaced span.</param>
        /// <param name="hasText">Whether the replacement inserts text.</param>
        /// <param name="isEdit">Whether an edit is being attempted, rather than a query.</param>
        /// <returns>Whether the replacement would be prevented.</returns>
        internal virtual bool IsReadOnlyReplacement(Span span, bool hasText, bool isEdit) {
            return IsReadOnlyModification(span, isEdit) || (hasText && (IsReadOnlyInsertion(span.Start, isEdit) || IsReadOnlyInsertion(span.End, isEdit)));
        }

        /// <summary>
        /// Determines whether one of this buffer's own read-only regions prevents a replacement.
        /// </summary>
        private protected bool IsRegionReadOnlyReplacement(Span span, bool hasText, bool isEdit) {
            return IsRegionReadOnlyModification(span, isEdit) || (hasText && (IsRegionReadOnlyInsertion(span.Start, isEdit) || IsRegionReadOnlyInsertion(span.End, isEdit)));
        }

        /// <summary>
        /// Determines whether one of this buffer's own read-only regions prevents an insertion.
        /// </summary>
        private protected bool IsRegionReadOnlyInsertion(int position, bool isEdit) {
            foreach (ReadOnlyRegion region in readOnlyRegions) {
                Span extent = region.Span.GetSpan(currentSnapshot);
                bool inside = extent.Start < position && position < extent.End;
                bool atDeniedEdge = region.EdgeInsertionMode == EdgeInsertionMode.Deny && (position == extent.Start || position == extent.End);
                if ((inside || atDeniedEdge) && region.IsInEffect(isEdit)) {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Determines whether one of this buffer's own read-only regions prevents deleting a non-empty span.
        /// </summary>
        private protected bool IsRegionReadOnlyModification(Span span, bool isEdit) {
            foreach (ReadOnlyRegion region in readOnlyRegions) {
                Span extent = region.Span.GetSpan(currentSnapshot);
                // An empty region is changed when the text around it is removed.
                bool affected = span.OverlapsWith(extent) || (extent.IsEmpty && span.Start < extent.Start && extent.Start < span.End);
                if (affected && region.IsInEffect(isEdit)) {
                    return true;
                }
            }
            return false;
        }

        internal void EndEdit(TextBufferEdit edit) {
            if (ReferenceEquals(activeEdit, edit)) {
                activeEdit = null;
            }
        }

        /// <summary>
        /// Applies the normalized changes of a text edit.
        /// </summary>
        /// <returns>The current snapshot after the edit.</returns>
        internal virtual ITextSnapshot ApplyEdit(TextEdit edit, NormalizedTextChangeCollection changes, EditOptions options, int? reiteratedVersionNumber, object? editTag) {
            if (changes.Count == 0) {
                EndEdit(edit);
                return currentSnapshot;
            }
            if (!RaiseChanging(edit, editTag)) {
                return currentSnapshot;
            }
            TextRope text = changes.Apply(currentSnapshot.Rope);
            EndEdit(edit);
            IContentType contentType = currentSnapshot.ContentType;
            return Publish(changes, text.Length, v => CreateSnapshot(v, contentType, text), options, reiteratedVersionNumber, editTag);
        }

        internal ITextSnapshot ApplyReadOnlyRegionEdit(ReadOnlyRegionEdit edit, List<ReadOnlyRegion> added, List<ReadOnlyRegion> removed) {
            EndEdit(edit);
            if (added.Count == 0 && removed.Count == 0) {
                return currentSnapshot;
            }
            int start = int.MaxValue;
            int end = int.MinValue;
            foreach (ReadOnlyRegion region in removed) {
                if (readOnlyRegions.Remove(region)) {
                    Include(region, ref start, ref end);
                }
            }
            foreach (ReadOnlyRegion region in added) {
                readOnlyRegions.Add(region);
                Include(region, ref start, ref end);
            }
            if (start <= end) {
                Raise(ReadOnlyRegionsChanged, new SnapshotSpanEventArgs(new SnapshotSpan(currentSnapshot, Span.FromBounds(start, end))));
            }
            return currentSnapshot;
        }

        /// <summary>
        /// Creates the first version of a new buffer and makes it current.
        /// </summary>
        /// <param name="createSnapshot">Creates the first snapshot from its version.</param>
        /// <param name="length">The length of the text.</param>
        private protected void Initialize(Func<TextVersion, TextSnapshot> createSnapshot, int length) {
            TextImageVersion first = new(new object(), 0, 0, length);
            currentSnapshot = createSnapshot(new TextVersion(this, first));
        }

        /// <summary>
        /// Creates a snapshot of this buffer's kind.
        /// </summary>
        /// <param name="version">The version of the snapshot.</param>
        /// <param name="contentType">Its content type.</param>
        /// <param name="text">Its text.</param>
        /// <returns>The snapshot.</returns>
        private protected abstract TextSnapshot CreateSnapshot(TextVersion version, IContentType contentType, TextRope text);

        /// <summary>
        /// Raises <see cref="Changing"/>.
        /// </summary>
        /// <returns>Whether the edit may go on; <see langword="false"/> when a handler canceled it.</returns>
        private protected bool RaiseChanging(TextBufferEdit edit, object? editTag) {
            if (Changing == null) {
                return true;
            }
            TextContentChangingEventArgs changing = new(currentSnapshot, editTag, _ => edit.MarkCanceled());
            foreach (EventHandler<TextContentChangingEventArgs> handler in Changing.GetInvocationList()) {
                Guard(handler, () => handler(this, changing));
                if (changing.Canceled) {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Makes a new version current and raises the Changed events for it.
        /// </summary>
        /// <param name="changes">The changes from the current version. With no changes, no Changed event is raised.</param>
        /// <param name="newLength">The length of the new text.</param>
        /// <param name="createSnapshot">Creates the new snapshot from its version.</param>
        /// <param name="options">The options of the edit.</param>
        /// <param name="reiteratedVersionNumber">The reiterated version number given by an undo system, if any.</param>
        /// <param name="editTag">The tag of the edit.</param>
        /// <param name="raiseFirst">
        /// Raises events that must come before the Changed events, in the same order with nested
        /// edits, such as the source span events of projection buffers. Given the snapshots before and after.
        /// </param>
        /// <returns>The new snapshot.</returns>
        private protected TextSnapshot Publish(
            NormalizedTextChangeCollection changes,
            int newLength,
            Func<TextVersion, TextSnapshot> createSnapshot,
            EditOptions options,
            int? reiteratedVersionNumber,
            object? editTag,
            Action<TextSnapshot, TextSnapshot>? raiseFirst = null) {
            TextSnapshot before = currentSnapshot;
            TextVersion version = before.TextVersion.CreateNext(changes, newLength, reiteratedVersionNumber);
            TextSnapshot after = createSnapshot(version);
            currentSnapshot = after;
            TextContentChangedEventArgs args = new(before, after, options, editTag);
            // The events are queued before projection buffers hear of the change, so that edits made
            // by their handlers are reported after this one.
            if (changes.Count == 0) {
                if (raiseFirst != null) {
                    pendingNotifications.Enqueue(() => raiseFirst(before, after));
                }
            } else {
                EventHandler<TextContentChangedEventArgs>? background = ChangedOnBackground;
                if (background != null) {
                    backgroundTail = backgroundTail.ContinueWith(
                        _ => Raise(background, args), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
                }
                pendingNotifications.Enqueue(() => {
                    raiseFirst?.Invoke(before, after);
                    Raise(ChangedHighPriority, args);
                    Raise(Changed, args);
                    Raise(ChangedLowPriority, args);
                });
            }
            RaiseSnapshotAdvanced(args);
            DrainNotifications();
            return after;
        }

        /// <summary>
        /// Throws unless an edit can start now.
        /// </summary>
        /// <exception cref="InvalidOperationException">Another edit is in progress, or another thread owns the buffer.</exception>
        private protected void CheckCanStartEdit() {
            CheckThread();
            if (activeEdit != null) {
                throw new InvalidOperationException("Another edit is in progress on this text buffer.");
            }
        }

        /// <summary>
        /// Raises events now, or after the events being raised, so that nested edits are reported in order.
        /// </summary>
        private protected void Notify(Action raise) {
            pendingNotifications.Enqueue(raise);
            DrainNotifications();
        }

        /// <summary>
        /// Raises the queued events, unless they are already being raised further up the stack.
        /// </summary>
        void DrainNotifications() {
            if (notifying || pendingNotifications.Count == 0) {
                return;
            }
            notifying = true;
            try {
                do {
                    while (pendingNotifications.Count > 0) {
                        pendingNotifications.Dequeue()();
                    }
                    Raise(PostChanged, EventArgs.Empty);
                } while (pendingNotifications.Count > 0);
            } finally {
                notifying = false;
                pendingNotifications.Clear();
            }
        }

        /// <summary>
        /// Calls every handler, passing exceptions to the error handler.
        /// </summary>
        private protected void Raise<TArgs>(EventHandler<TArgs>? handlers, TArgs args) {
            if (handlers == null) {
                return;
            }
            foreach (EventHandler<TArgs> handler in handlers.GetInvocationList()) {
                Guard(handler, () => handler(this, args));
            }
        }

        void Raise(EventHandler? handlers, EventArgs args) {
            if (handlers == null) {
                return;
            }
            foreach (EventHandler handler in handlers.GetInvocationList()) {
                Guard(handler, () => handler(this, args));
            }
        }

        void RaiseSnapshotAdvanced(TextSnapshotChangedEventArgs args) => Raise(SnapshotAdvanced, args);

        void Include(ReadOnlyRegion region, ref int start, ref int end) {
            Span extent = region.Span.GetSpan(currentSnapshot);
            start = Math.Min(start, extent.Start);
            end = Math.Max(end, extent.End);
        }

        void CheckThread() {
            if (!CheckEditAccess()) {
                throw new InvalidOperationException("Another thread owns this text buffer.");
            }
        }

        void Guard(Delegate handler, Action call) {
            try {
                call();
            } catch (Exception e) {
                ErrorHandler.HandleError(handler, e);
            }
        }
    }
}
