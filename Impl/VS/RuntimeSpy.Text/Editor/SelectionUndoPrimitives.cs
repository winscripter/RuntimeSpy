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
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Operations;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RuntimeSpy.Text.Editor {
    /// <summary>
    /// The selections of a view at one moment, by position, so that they can be put back after an undo or redo
    /// brings the text of that moment back.
    /// </summary>
    sealed class SelectionState : IEquatable<SelectionState> {
        readonly (int Anchor, int AnchorSpaces, int Active, int ActiveSpaces, int Insertion, int InsertionSpaces, PositionAffinity Affinity)[] selections;
        readonly int primary;
        readonly bool box;

        SelectionState((int, int, int, int, int, int, PositionAffinity)[] selections, int primary, bool box) {
            this.selections = selections;
            this.primary = primary;
            this.box = box;
        }

        public static SelectionState Capture(ITextView view) {
            IMultiSelectionBroker broker = view.GetMultiSelectionBroker();
            if (broker.IsBoxSelection) {
                Selection boxSelection = broker.BoxSelection;
                return new SelectionState(new[] { Of(boxSelection) }, 0, true);
            }
            IReadOnlyList<Selection> all = broker.AllSelections;
            Selection primarySelection = broker.PrimarySelection;
            int index = 0;
            for (int i = 0; i < all.Count; i++) {
                if (all[i] == primarySelection) {
                    index = i;
                }
            }
            return new SelectionState(all.Select(Of).ToArray(), index, false);
        }

        public void Restore(ITextView view) {
            if (view.IsClosed) {
                return;
            }
            IMultiSelectionBroker broker = view.GetMultiSelectionBroker();
            ITextSnapshot snapshot = view.TextSnapshot;
            List<Selection> restored = selections.Select(s => new Selection(
                Point(snapshot, s.Insertion, s.InsertionSpaces),
                Point(snapshot, s.Anchor, s.AnchorSpaces),
                Point(snapshot, s.Active, s.ActiveSpaces),
                s.Affinity)).ToList();
            if (box) {
                broker.SetBoxSelection(restored[0]);
            } else {
                Selection main = restored[primary];
                restored.RemoveAt(primary);
                broker.SetSelectionRange(restored, main);
            }
            view.Caret.EnsureVisible();
        }

        public bool Equals(SelectionState? other) {
            return other != null && other.primary == primary && other.box == box && other.selections.SequenceEqual(selections);
        }

        public override bool Equals(object? obj) => Equals(obj as SelectionState);

        public override int GetHashCode() => HashCode.Combine(selections.Length, primary, box);

        static (int, int, int, int, int, int, PositionAffinity) Of(Selection s) {
            return (s.AnchorPoint.Position.Position, s.AnchorPoint.VirtualSpaces, s.ActivePoint.Position.Position, s.ActivePoint.VirtualSpaces,
                s.InsertionPoint.Position.Position, s.InsertionPoint.VirtualSpaces, s.InsertionPointAffinity);
        }

        static VirtualSnapshotPoint Point(ITextSnapshot snapshot, int position, int spaces) {
            return new VirtualSnapshotPoint(new SnapshotPoint(snapshot, Math.Max(0, Math.Min(position, snapshot.Length))), spaces);
        }
    }

    /// <summary>
    /// Puts back the selections a view had before an edit, when the edit is undone.
    /// </summary>
    sealed class BeforeTextBufferChangeUndoPrimitive : ITextUndoPrimitive {
        readonly ITextView view;

        public BeforeTextBufferChangeUndoPrimitive(ITextView view) {
            this.view = view;
            State = SelectionState.Capture(view);
        }

        public SelectionState State { get; }

        public ITextUndoTransaction? Parent { get; set; }

        public bool CanRedo => true;

        public bool CanUndo => true;

        public void Do() {
        }

        public void Undo() => State.Restore(view);

        public bool CanMerge(ITextUndoPrimitive older) => false;

        public ITextUndoPrimitive Merge(ITextUndoPrimitive older) => throw new NotSupportedException();
    }

    /// <summary>
    /// Puts back the selections a view had after an edit, when the edit is redone.
    /// </summary>
    sealed class AfterTextBufferChangeUndoPrimitive : ITextUndoPrimitive {
        readonly ITextView view;

        public AfterTextBufferChangeUndoPrimitive(ITextView view) {
            this.view = view;
            State = SelectionState.Capture(view);
        }

        public SelectionState State { get; }

        public ITextUndoTransaction? Parent { get; set; }

        public bool CanRedo => true;

        public bool CanUndo => true;

        public void Do() => State.Restore(view);

        public void Undo() {
        }

        public bool CanMerge(ITextUndoPrimitive older) => false;

        public ITextUndoPrimitive Merge(ITextUndoPrimitive older) => throw new NotSupportedException();
    }

    /// <summary>
    /// Merges typing into one undo unit, as long as the caret stays where the last typing left it.
    /// </summary>
    sealed class TypingMergePolicy : IMergeTextUndoTransactionPolicy {
        public static readonly TypingMergePolicy Instance = new();

        public bool TestCompatiblePolicy(IMergeTextUndoTransactionPolicy other) => other is TypingMergePolicy;

        public bool CanMerge(ITextUndoTransaction newerTransaction, ITextUndoTransaction olderTransaction) {
            AfterTextBufferChangeUndoPrimitive? after = olderTransaction.UndoPrimitives.LastOrDefault() as AfterTextBufferChangeUndoPrimitive;
            BeforeTextBufferChangeUndoPrimitive? before = newerTransaction.UndoPrimitives.FirstOrDefault() as BeforeTextBufferChangeUndoPrimitive;
            return after != null && before != null && after.State.Equals(before.State);
        }

        public void PerformTransactionMerge(ITextUndoTransaction existingTransaction, ITextUndoTransaction newTransaction) {
            IList<ITextUndoPrimitive> target = existingTransaction.UndoPrimitives;
            if (target.Count > 0 && target[target.Count - 1] is AfterTextBufferChangeUndoPrimitive) {
                target.RemoveAt(target.Count - 1);
            }
            foreach (ITextUndoPrimitive primitive in newTransaction.UndoPrimitives) {
                if (primitive is BeforeTextBufferChangeUndoPrimitive) {
                    continue;
                }
                primitive.Parent = existingTransaction;
                target.Add(primitive);
            }
        }
    }
}
