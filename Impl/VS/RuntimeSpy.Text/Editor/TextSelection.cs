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
using Microsoft.VisualStudio.Text.Formatting;
using System;
using System.Collections.ObjectModel;
using System.Linq;

namespace RuntimeSpy.Text.Editor {
    /// <summary>
    /// The selection of a text view as one selection: the primary one, or the box.
    /// </summary>
    sealed class TextSelection : ITextSelection {
        readonly TextViewBase view;
        readonly SelectionBroker broker;

        public TextSelection(TextViewBase view, SelectionBroker broker) {
            this.view = view;
            this.broker = broker;
            broker.Selection1 = this;
        }

        public event EventHandler? SelectionChanged;

        public ITextView TextView => view;

        public NormalizedSnapshotSpanCollection SelectedSpans => broker.SelectedSpans;

        public ReadOnlyCollection<VirtualSnapshotSpan> VirtualSelectedSpans => new(broker.VirtualSelectedSpans.ToList());

        public VirtualSnapshotSpan StreamSelectionSpan => Current.Extent;

        public TextSelectionMode Mode {
            get => broker.IsBoxSelection ? TextSelectionMode.Box : TextSelectionMode.Stream;
            set {
                if (value == Mode) {
                    return;
                }
                if (value == TextSelectionMode.Box) {
                    broker.SetBoxSelection(broker.PrimarySelection);
                } else {
                    Selection box = broker.BoxSelection;
                    broker.SetSelection(box);
                }
            }
        }

        public bool IsReversed => Current.IsReversed;

        public bool IsEmpty => broker.AllSelections.All(s => s.IsEmpty);

        public bool IsActive {
            get => broker.AreSelectionsActive;
            set => broker.AreSelectionsActive = value;
        }

        public bool ActivationTracksFocus {
            get => broker.ActivationTracksFocus;
            set => broker.ActivationTracksFocus = value;
        }

        public VirtualSnapshotPoint ActivePoint => Current.ActivePoint;

        public VirtualSnapshotPoint AnchorPoint => Current.AnchorPoint;

        public VirtualSnapshotPoint Start => Current.Start;

        public VirtualSnapshotPoint End => Current.End;

        Selection Current => broker.IsBoxSelection ? broker.BoxSelection : broker.PrimarySelection;

        public void Select(SnapshotSpan selectionSpan, bool isReversed) {
            VirtualSnapshotPoint start = new(selectionSpan.Start);
            VirtualSnapshotPoint end = new(selectionSpan.End);
            Select(isReversed ? end : start, isReversed ? start : end);
        }

        public void Select(VirtualSnapshotPoint anchorPoint, VirtualSnapshotPoint activePoint) {
            Requires.Argument(anchorPoint.Position.Snapshot != null && ReferenceEquals(anchorPoint.Position.Snapshot, activePoint.Position.Snapshot), nameof(activePoint), "The points are not in the same snapshot.");
            Selection selection = new(activePoint, anchorPoint, activePoint, PositionAffinity.Successor);
            if (broker.IsBoxSelection) {
                broker.SetBoxSelection(selection);
            } else {
                broker.SetSelection(selection);
            }
        }

        public void Clear() {
            using (broker.BeginBatchOperation()) {
                broker.BreakBoxSelection();
                broker.ClearSecondarySelections();
                broker.PerformActionOnAllSelections(PredefinedSelectionTransformations.ClearSelection);
            }
        }

        public VirtualSnapshotSpan? GetSelectionOnTextViewLine(ITextViewLine line) {
            Requires.NotNull(line, nameof(line));
            foreach (Selection selection in broker.AllSelections) {
                VirtualSnapshotSpan extent = selection.Extent;
                SnapshotSpan span = extent.SnapshotSpan;
                bool inLine = line.ContainsBufferPosition(span.Start) || line.ContainsBufferPosition(span.End) || (span.Start < line.Start && span.End > line.End);
                if (!inLine || (selection.IsEmpty && broker.IsBoxSelection == false)) {
                    continue;
                }
                VirtualSnapshotPoint start = extent.Start.Position < line.Start ? new VirtualSnapshotPoint(line.Start) : extent.Start;
                VirtualSnapshotPoint end = extent.End.Position > line.EndIncludingLineBreak ? new VirtualSnapshotPoint(line.EndIncludingLineBreak) : extent.End;
                if (start <= end) {
                    return new VirtualSnapshotSpan(start, end);
                }
            }
            return null;
        }

        internal void RaiseSelectionChanged() {
            view.Raise(SelectionChanged, EventArgs.Empty);
        }
    }
}
