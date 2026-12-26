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

using Microsoft.VisualStudio.Text.Operations;
using Microsoft.VisualStudio.Utilities;
using System;
using System.Collections.Generic;

namespace RuntimeSpy.Text.Undo {
    /// <summary>
    /// An undo history: the undo and redo stacks of completed transactions, and the open ones.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Transactions nest: <see cref="CreateTransaction"/> opens one inside the current one, and only the innermost
    /// can complete. A top-level transaction that completes is merged into the last one when both have
    /// compatible merge policies that agree, and is pushed on the undo stack otherwise; either way the redo
    /// stack is cleared. A top-level transaction without primitives is dropped.
    /// </para>
    /// </remarks>
    sealed class TextUndoHistory : ITextUndoHistory {
        readonly List<TextUndoTransaction> undoStack = new();
        readonly List<TextUndoTransaction> redoStack = new();
        TextUndoTransaction? current;

        public event EventHandler<TextUndoRedoEventArgs>? UndoRedoHappened;

        public event EventHandler<TextUndoTransactionCompletedEventArgs>? UndoTransactionCompleted;

        public PropertyCollection Properties { get; } = new();

        public IEnumerable<ITextUndoTransaction> UndoStack => TopFirst(undoStack);

        public IEnumerable<ITextUndoTransaction> RedoStack => TopFirst(redoStack);

        public ITextUndoTransaction? CurrentTransaction => current;

        public ITextUndoTransaction? LastUndoTransaction => Top(undoStack);

        public ITextUndoTransaction? LastRedoTransaction => Top(redoStack);

        public bool CanUndo => current == null && undoStack.Count > 0 && undoStack[undoStack.Count - 1].CanUndo;

        public bool CanRedo => current == null && redoStack.Count > 0 && redoStack[redoStack.Count - 1].CanRedo;

        /// <summary>
        /// Gets the description of the transaction undo would undo, or an empty string.
        /// </summary>
        public string UndoDescription => Top(undoStack)?.Description ?? string.Empty;

        /// <summary>
        /// Gets the description of the transaction redo would redo, or an empty string.
        /// </summary>
        public string RedoDescription => Top(redoStack)?.Description ?? string.Empty;

        public TextUndoHistoryState State { get; private set; } = TextUndoHistoryState.Idle;

        public ITextUndoTransaction CreateTransaction(string description) {
            if (State != TextUndoHistoryState.Idle) {
                throw new InvalidOperationException("A transaction cannot be created while undoing or redoing.");
            }
            current = new TextUndoTransaction(this, current, description ?? string.Empty);
            return current;
        }

        public void Undo(int count) {
            CheckCount(count, undoStack);
            for (int i = 0; i < count; i++) {
                TextUndoTransaction transaction = Pop(undoStack);
                State = TextUndoHistoryState.Undoing;
                try {
                    transaction.Undo();
                } finally {
                    State = TextUndoHistoryState.Idle;
                }
                redoStack.Add(transaction);
                UndoRedoHappened?.Invoke(this, new TextUndoRedoEventArgs(TextUndoHistoryState.Undoing, transaction));
            }
        }

        public void Redo(int count) {
            CheckCount(count, redoStack);
            for (int i = 0; i < count; i++) {
                TextUndoTransaction transaction = Pop(redoStack);
                State = TextUndoHistoryState.Redoing;
                try {
                    transaction.Do();
                } finally {
                    State = TextUndoHistoryState.Idle;
                }
                undoStack.Add(transaction);
                UndoRedoHappened?.Invoke(this, new TextUndoRedoEventArgs(TextUndoHistoryState.Redoing, transaction));
            }
        }

        /// <summary>
        /// Takes a transaction that completed or was canceled off the open ones.
        /// </summary>
        internal void EndTransaction(TextUndoTransaction transaction, bool canceled) {
            if (!ReferenceEquals(transaction, current)) {
                throw new InvalidOperationException("Only the innermost open transaction can end.");
            }
            current = (TextUndoTransaction?)transaction.Parent;
            if (canceled) {
                transaction.State = UndoTransactionState.Canceled;
                return;
            }
            transaction.State = UndoTransactionState.Completed;
            if (current != null) {
                foreach (ITextUndoPrimitive primitive in transaction.UndoPrimitives) {
                    current.AddUndo(primitive);
                }
                return;
            }
            if (transaction.UndoPrimitives.Count == 0) {
                return;
            }
            TextUndoTransaction? last = Top(undoStack);
            ITextUndoTransaction completed = transaction;
            TextUndoTransactionCompletionResult result = TextUndoTransactionCompletionResult.TransactionAdded;
            if (last != null
                && transaction.MergePolicy != null
                && last.MergePolicy != null
                && last.MergePolicy.TestCompatiblePolicy(transaction.MergePolicy)
                && transaction.MergePolicy.CanMerge(transaction, last)) {
                transaction.MergePolicy.PerformTransactionMerge(last, transaction);
                completed = last;
                result = TextUndoTransactionCompletionResult.TransactionMerged;
            } else {
                undoStack.Add(transaction);
            }
            foreach (TextUndoTransaction redo in redoStack) {
                redo.State = UndoTransactionState.Invalid;
            }
            redoStack.Clear();
            UndoTransactionCompleted?.Invoke(this, new TextUndoTransactionCompletedEventArgs(completed, result));
        }

        void CheckCount(int count, List<TextUndoTransaction> stack) {
            if (current != null) {
                throw new InvalidOperationException("Undo and redo are not possible while a transaction is open.");
            }
            if (State != TextUndoHistoryState.Idle) {
                throw new InvalidOperationException("Undo and redo cannot nest.");
            }
            if (count <= 0 || count > stack.Count) {
                throw new ArgumentOutOfRangeException(nameof(count));
            }
        }

        static TextUndoTransaction Pop(List<TextUndoTransaction> stack) {
            TextUndoTransaction top = stack[stack.Count - 1];
            stack.RemoveAt(stack.Count - 1);
            return top;
        }

        static TextUndoTransaction? Top(List<TextUndoTransaction> stack) => stack.Count == 0 ? null : stack[stack.Count - 1];

        static IEnumerable<ITextUndoTransaction> TopFirst(List<TextUndoTransaction> stack) {
            for (int i = stack.Count - 1; i >= 0; i--) {
                yield return stack[i];
            }
        }
    }
}
