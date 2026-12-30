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
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Editor.OptionsExtensionMethods;
using Microsoft.VisualStudio.Text.Formatting;
using System;

namespace RuntimeSpy.Text.Editor {
    /// <summary>
    /// The caret of the primary selection.
    /// </summary>
    /// <remarks>
    /// Moving the caret collapses the selection to it, unless it moves to the selection's active point,
    /// which is how a caller that selected text puts the caret at its end.
    /// </remarks>
    sealed class TextCaret : ITextCaret {
        readonly TextViewBase view;
        readonly SelectionBroker broker;

        public TextCaret(TextViewBase view, SelectionBroker broker) {
            this.view = view;
            this.broker = broker;
            broker.Caret = this;
        }

        public event EventHandler<CaretPositionChangedEventArgs>? PositionChanged;

        public ITextViewLine ContainingTextViewLine => view.GetTextViewLineContainingBufferPosition(broker.PrimarySelection.InsertionPoint.Position);

        public double Left => Bounds.Left;

        public double Width => Bounds.Width;

        public double Right => Bounds.Right;

        public double Top => Bounds.Top;

        public double Height => Bounds.Height;

        public double Bottom => Bounds.Bottom;

        public CaretPosition Position => ToPosition(broker.PrimarySelection);

        public bool OverwriteMode => view.Options.IsOverwriteModeEnabled();

        public bool InVirtualSpace => broker.PrimarySelection.InsertionPoint.IsInVirtualSpace;

        public bool IsHidden { get; set; }

        TextBounds Bounds {
            get {
                broker.TryGetSelectionPresentationProperties(broker.PrimarySelection, out AbstractSelectionPresentationProperties properties);
                return properties.CaretBounds;
            }
        }

        public void EnsureVisible() {
            broker.TryEnsureVisible(broker.PrimarySelection, EnsureSpanVisibleOptions.None);
        }

        public CaretPosition MoveTo(ITextViewLine textLine) => MoveTo(textLine, broker.PrimaryEntry.PreferredX ?? 0, false);

        public CaretPosition MoveTo(ITextViewLine textLine, double xCoordinate) => MoveTo(textLine, xCoordinate, true);

        public CaretPosition MoveTo(ITextViewLine textLine, double xCoordinate, bool captureHorizontalPosition) {
            Requires.NotNull(textLine, nameof(textLine));
            VirtualSnapshotPoint point = textLine.GetInsertionBufferPositionFromXCoordinate(xCoordinate);
            if (!broker.UseVirtualSpace) {
                point = new VirtualSnapshotPoint(point.Position);
            }
            double? keep = broker.PrimaryEntry.PreferredX;
            Move(point, PositionAffinity.Successor);
            broker.PrimaryEntry.PreferredX = captureHorizontalPosition ? xCoordinate : keep;
            return Position;
        }

        public CaretPosition MoveTo(SnapshotPoint bufferPosition) => MoveTo(new VirtualSnapshotPoint(bufferPosition), PositionAffinity.Successor, true);

        public CaretPosition MoveTo(SnapshotPoint bufferPosition, PositionAffinity caretAffinity) => MoveTo(new VirtualSnapshotPoint(bufferPosition), caretAffinity, true);

        public CaretPosition MoveTo(SnapshotPoint bufferPosition, PositionAffinity caretAffinity, bool captureHorizontalPosition) {
            return MoveTo(new VirtualSnapshotPoint(bufferPosition), caretAffinity, captureHorizontalPosition);
        }

        public CaretPosition MoveTo(VirtualSnapshotPoint bufferPosition) => MoveTo(bufferPosition, PositionAffinity.Successor, true);

        public CaretPosition MoveTo(VirtualSnapshotPoint bufferPosition, PositionAffinity caretAffinity) => MoveTo(bufferPosition, caretAffinity, true);

        public CaretPosition MoveTo(VirtualSnapshotPoint bufferPosition, PositionAffinity caretAffinity, bool captureHorizontalPosition) {
            Requires.Argument(bufferPosition.Position.Snapshot != null && ReferenceEquals(bufferPosition.Position.Snapshot.TextBuffer, view.TextBuffer), nameof(bufferPosition), "The position is not in the edit buffer of the view.");
            if (!broker.UseVirtualSpace) {
                bufferPosition = new VirtualSnapshotPoint(bufferPosition.Position);
            }
            Move(bufferPosition, caretAffinity);
            if (captureHorizontalPosition) {
                broker.PrimaryEntry.PreferredX = null;
                broker.PrimaryEntry.PreferredX = Left;
            }
            return Position;
        }

        public CaretPosition MoveToPreferredCoordinates() {
            SelectionBroker.Entry entry = broker.PrimaryEntry;
            double y = view.ViewportTop + (entry.PreferredY ?? (Top - view.ViewportTop));
            ITextViewLine? line = view.TextViewLines.GetTextViewLineContainingYCoordinate(y) ?? ContainingTextViewLine;
            return MoveTo(line, entry.PreferredX ?? Left, false);
        }

        public CaretPosition MoveToNextCaretPosition() {
            broker.PerformActionOnAllSelections(PredefinedSelectionTransformations.MoveToNextCaretPosition);
            return Position;
        }

        public CaretPosition MoveToPreviousCaretPosition() {
            broker.PerformActionOnAllSelections(PredefinedSelectionTransformations.MoveToPreviousCaretPosition);
            return Position;
        }

        internal void RaisePositionChanged(Selection before, Selection after) {
            EventHandler<CaretPositionChangedEventArgs>? handlers = PositionChanged;
            if (handlers == null) {
                return;
            }
            CaretPosition old = before.IsValid ? ToPosition(before) : ToPosition(after);
            view.Raise(handlers, new CaretPositionChangedEventArgs(view, old, ToPosition(after)));
        }

        void Move(VirtualSnapshotPoint point, PositionAffinity affinity) {
            Selection primary = broker.PrimarySelection;
            broker.TryPerformActionOnSelection(primary, t => {
                bool keepSelection = !primary.IsEmpty && point.TranslateTo(broker.Snapshot) == primary.ActivePoint;
                t.MoveTo(point, keepSelection, affinity);
            }, out _);
        }

        CaretPosition ToPosition(Selection selection) {
            VirtualSnapshotPoint point = selection.InsertionPoint;
            IMappingPoint mapping = view.BufferGraph.CreateMappingPoint(point.Position, PointTrackingMode.Positive);
            return new CaretPosition(point, mapping, selection.InsertionPointAffinity);
        }
    }
}
