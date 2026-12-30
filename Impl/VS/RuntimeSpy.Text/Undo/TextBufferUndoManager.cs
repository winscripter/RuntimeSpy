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
using Microsoft.VisualStudio.Text.Operations;
using System;
using System.ComponentModel.Composition;

namespace RuntimeSpy.Text.Undo {
    /// <summary>
    /// Gives each text buffer an undo manager, created on first use.
    /// </summary>
    [Export(typeof(ITextBufferUndoManagerProvider))]
    public sealed class TextBufferUndoManagerProvider : ITextBufferUndoManagerProvider {
        readonly ITextUndoHistoryRegistry registry;

        /// <summary>
        /// Creates the provider.
        /// </summary>
        /// <param name="registry">The registry the undo histories of buffers are kept in.</param>
        [ImportingConstructor]
        public TextBufferUndoManagerProvider(ITextUndoHistoryRegistry registry) {
            this.registry = registry ?? throw new ArgumentNullException(nameof(registry));
        }

        /// <summary>
        /// Gets the undo manager of a buffer.
        /// </summary>
        /// <param name="textBuffer">The buffer.</param>
        /// <returns>The undo manager, kept in the buffer's properties.</returns>
        public ITextBufferUndoManager GetTextBufferUndoManager(ITextBuffer textBuffer) {
            Requires.NotNull(textBuffer, nameof(textBuffer));
            return textBuffer.Properties.GetOrCreateSingletonProperty(typeof(ITextBufferUndoManager), () => new TextBufferUndoManager(textBuffer, registry));
        }

        /// <summary>
        /// Removes the undo manager of a buffer, and its history.
        /// </summary>
        /// <param name="textBuffer">The buffer.</param>
        public void RemoveTextBufferUndoManager(ITextBuffer textBuffer) {
            Requires.NotNull(textBuffer, nameof(textBuffer));
            if (textBuffer.Properties.TryGetProperty(typeof(ITextBufferUndoManager), out ITextBufferUndoManager manager)) {
                manager.UnregisterUndoHistory();
                textBuffer.Properties.RemoveProperty(typeof(ITextBufferUndoManager));
            }
        }
    }

    /// <summary>
    /// Records every change of a buffer in its undo history.
    /// </summary>
    /// <remarks>
    /// A change made while a transaction is open goes into it; any other change gets a transaction of
    /// its own. Changes made by undo and redo themselves are tagged with <see cref="UndoEditTag"/> and not recorded.
    /// </remarks>
    sealed class TextBufferUndoManager : ITextBufferUndoManager {
        readonly ITextUndoHistoryRegistry registry;
        bool registered = true;

        public TextBufferUndoManager(ITextBuffer buffer, ITextUndoHistoryRegistry registry) {
            TextBuffer = buffer;
            this.registry = registry;
            TextBufferUndoHistory = registry.RegisterHistory(buffer);
            buffer.Changed += OnChanged;
        }

        public ITextBuffer TextBuffer { get; }

        public ITextUndoHistory TextBufferUndoHistory { get; }

        public void UnregisterUndoHistory() {
            if (!registered) {
                return;
            }
            registered = false;
            TextBuffer.Changed -= OnChanged;
            registry.RemoveHistory(TextBufferUndoHistory);
        }

        void OnChanged(object? sender, TextContentChangedEventArgs e) {
            if (e.EditTag is IUndoEditTag || e.Changes.Count == 0 || TextBufferUndoHistory.State != TextUndoHistoryState.Idle) {
                return;
            }
            TextBufferChangeUndoPrimitive primitive = new(TextBuffer, e);
            ITextUndoTransaction? open = TextBufferUndoHistory.CurrentTransaction;
            if (open != null) {
                open.AddUndo(primitive);
                return;
            }
            using ITextUndoTransaction transaction = TextBufferUndoHistory.CreateTransaction("Text Buffer Change");
            transaction.AddUndo(primitive);
            transaction.Complete();
        }
    }

    /// <summary>
    /// Undoes and redoes one change of a buffer.
    /// </summary>
    /// <remarks>
    /// Undo restores the reiterated version number of the text before the change, and redo that of the
    /// text after it, so that documents know when their saved text is back. Both check that the buffer
    /// holds the text they expect, which it does unless it was changed without the undo history knowing.
    /// </remarks>
    sealed class TextBufferChangeUndoPrimitive : ITextUndoPrimitive {
        readonly ITextBuffer buffer;
        readonly INormalizedTextChangeCollection changes;
        readonly int beforeReiterated;
        readonly int afterReiterated;
        bool undone;

        public TextBufferChangeUndoPrimitive(ITextBuffer buffer, TextContentChangedEventArgs e) {
            this.buffer = buffer;
            changes = e.Changes;
            beforeReiterated = e.BeforeVersion.ReiteratedVersionNumber;
            afterReiterated = e.AfterVersion.ReiteratedVersionNumber;
        }

        public ITextUndoTransaction? Parent { get; set; }

        public bool CanUndo => !undone;

        public bool CanRedo => undone;

        public void Undo() {
            Check(afterReiterated, "undone");
            using ITextEdit edit = buffer.CreateEdit(EditOptions.None, beforeReiterated, UndoEditTag.Instance);
            foreach (ITextChange change in changes) {
                edit.Replace(change.NewSpan, change.OldText);
            }
            Apply(edit);
            undone = true;
        }

        public void Do() {
            Check(beforeReiterated, "redone");
            using ITextEdit edit = buffer.CreateEdit(EditOptions.None, afterReiterated, UndoEditTag.Instance);
            foreach (ITextChange change in changes) {
                edit.Replace(change.OldSpan, change.NewText);
            }
            Apply(edit);
            undone = false;
        }

        public bool CanMerge(ITextUndoPrimitive older) => false;

        public ITextUndoPrimitive Merge(ITextUndoPrimitive older) => throw new NotSupportedException();

        void Check(int expected, string what) {
            if (buffer.CurrentSnapshot.Version.ReiteratedVersionNumber != expected) {
                throw new InvalidOperationException("The change cannot be " + what + ": the buffer was changed outside of its undo history.");
            }
        }

        static void Apply(ITextEdit edit) {
            if (edit.HasFailedChanges) {
                edit.Cancel();
                throw new InvalidOperationException("A read-only region prevents undoing or redoing the change.");
            }
            edit.Apply();
        }
    }

    /// <summary>
    /// The edit tag of the edits that undo and redo make.
    /// </summary>
    public sealed class UndoEditTag : IUndoEditTag {
        /// <summary>
        /// The only instance.
        /// </summary>
        public static readonly UndoEditTag Instance = new();

        UndoEditTag() {
        }
    }
}
