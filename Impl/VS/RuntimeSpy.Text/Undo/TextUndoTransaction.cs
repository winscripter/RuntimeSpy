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
using Microsoft.VisualStudio.Text.Operations;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RuntimeSpy.Text.Undo {
    /// <summary>
    /// A unit of undo: the primitives added while it was open, undone and redone together.
    /// </summary>
    /// <remarks>
    /// A primitive that can merge with the last one added (see <see cref="ITextUndoPrimitive.CanMerge"/>)
    /// replaces it with their merge. When a nested transaction completes, its primitives move to its parent.
    /// </remarks>
    sealed class TextUndoTransaction : ITextUndoTransaction {
        readonly TextUndoHistory history;
        readonly List<ITextUndoPrimitive> primitives = new();

        public TextUndoTransaction(TextUndoHistory history, TextUndoTransaction? parent, string description) {
            this.history = history;
            Parent = parent;
            Description = description;
        }

        public string Description { get; set; }

        public UndoTransactionState State { get; internal set; } = UndoTransactionState.Open;

        public ITextUndoHistory History => history;

        public IList<ITextUndoPrimitive> UndoPrimitives => primitives;

        public ITextUndoTransaction? Parent { get; }

        public IMergeTextUndoTransactionPolicy? MergePolicy { get; set; }

        public bool CanUndo => State == UndoTransactionState.Completed && primitives.All(p => p.CanUndo);

        public bool CanRedo => State == UndoTransactionState.Undone && primitives.All(p => p.CanRedo);

        public void AddUndo(ITextUndoPrimitive undo) {
            Requires.NotNull(undo, nameof(undo));
            if (State != UndoTransactionState.Open) {
                throw new InvalidOperationException("Primitives can only be added to an open transaction.");
            }
            undo.Parent = this;
            if (primitives.Count > 0) {
                ITextUndoPrimitive last = primitives[primitives.Count - 1];
                if (undo.CanMerge(last)) {
                    ITextUndoPrimitive merged = undo.Merge(last);
                    merged.Parent = this;
                    primitives[primitives.Count - 1] = merged;
                    return;
                }
            }
            primitives.Add(undo);
        }

        public void Complete() {
            CheckOpen();
            history.EndTransaction(this, canceled: false);
        }

        public void Cancel() {
            CheckOpen();
            for (int i = primitives.Count - 1; i >= 0; i--) {
                if (primitives[i].CanUndo) {
                    primitives[i].Undo();
                }
            }
            primitives.Clear();
            history.EndTransaction(this, canceled: true);
        }

        public void Do() {
            if (State != UndoTransactionState.Undone) {
                throw new InvalidOperationException("Only an undone transaction can be redone.");
            }
            State = UndoTransactionState.Redoing;
            try {
                foreach (ITextUndoPrimitive primitive in primitives) {
                    primitive.Do();
                }
            } finally {
                State = UndoTransactionState.Completed;
            }
        }

        public void Undo() {
            if (State != UndoTransactionState.Completed) {
                throw new InvalidOperationException("Only a completed transaction can be undone.");
            }
            State = UndoTransactionState.Undoing;
            try {
                for (int i = primitives.Count - 1; i >= 0; i--) {
                    primitives[i].Undo();
                }
            } finally {
                State = UndoTransactionState.Undone;
            }
        }

        public void Dispose() {
            if (State == UndoTransactionState.Open) {
                Cancel();
            }
        }

        public override string ToString() => Description + " (" + State.ToString() + ")";

        void CheckOpen() {
            if (State != UndoTransactionState.Open) {
                throw new InvalidOperationException("The transaction is not open.");
            }
        }
    }
}
