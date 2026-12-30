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
using Microsoft.VisualStudio.Text.Formatting;
using Microsoft.VisualStudio.Text.Operations;
using System;

namespace RuntimeSpy.Text.Editor {
    /// <summary>
    /// Moves one selection of a <see cref="SelectionBroker"/>.
    /// </summary>
    /// <remarks>
    /// Moves skip text that collapsed regions hide. Moves up and down keep to the caret's preferred x
    /// coordinate, which a move along the line resets.
    /// </remarks>
    sealed class SelectionTransformer : ISelectionTransformer {
        readonly SelectionBroker broker;
        readonly SelectionBroker.Entry entry;

        public SelectionTransformer(SelectionBroker broker, SelectionBroker.Entry entry) {
            this.broker = broker;
            this.entry = entry;
        }

        public Selection Selection => entry.Selection;

        TextViewBase View => broker.View;

        public void CapturePreferredReferencePoint() {
            CapturePreferredXReferencePoint();
            CapturePreferredYReferencePoint();
        }

        public void CapturePreferredXReferencePoint() {
            entry.PreferredX = CaretX(entry.Selection.InsertionPoint);
        }

        public void CapturePreferredYReferencePoint() {
            ITextViewLine line = View.GetTextViewLineContainingBufferPosition(entry.Selection.InsertionPoint.Position);
            entry.PreferredY = line.Top - View.ViewportTop;
        }

        public void MoveTo(VirtualSnapshotPoint point, bool select, PositionAffinity insertionPointAffinity) {
            point = Current(point);
            VirtualSnapshotPoint anchor = select ? entry.Selection.AnchorPoint : point;
            entry.Selection = new Selection(point, anchor, point, insertionPointAffinity);
        }

        public void MoveTo(VirtualSnapshotPoint anchorPoint, VirtualSnapshotPoint activePoint, VirtualSnapshotPoint insertionPoint, PositionAffinity insertionPointAffinity) {
            entry.Selection = new Selection(Current(insertionPoint), Current(anchorPoint), Current(activePoint), insertionPointAffinity);
        }

        public void PerformAction(PredefinedSelectionTransformations action) {
            Selection selection = entry.Selection;
            VirtualSnapshotPoint insertion = selection.InsertionPoint;
            switch (action) {
                case PredefinedSelectionTransformations.ClearSelection:
                    entry.Selection = new Selection(insertion, selection.InsertionPointAffinity);
                    break;
                case PredefinedSelectionTransformations.MoveToNextCaretPosition:
                    Horizontal(selection.IsEmpty ? NextCaretPosition(insertion) : selection.End, false);
                    break;
                case PredefinedSelectionTransformations.SelectToNextCaretPosition:
                    Horizontal(NextCaretPosition(insertion), true);
                    break;
                case PredefinedSelectionTransformations.MoveToPreviousCaretPosition:
                    Horizontal(selection.IsEmpty ? PreviousCaretPosition(insertion) : selection.Start, false);
                    break;
                case PredefinedSelectionTransformations.SelectToPreviousCaretPosition:
                    Horizontal(PreviousCaretPosition(insertion), true);
                    break;
                case PredefinedSelectionTransformations.MoveToNextWord:
                    Horizontal(new VirtualSnapshotPoint(NextWord(insertion.Position, false)), false);
                    break;
                case PredefinedSelectionTransformations.SelectToNextWord:
                    Horizontal(new VirtualSnapshotPoint(NextWord(insertion.Position, false)), true);
                    break;
                case PredefinedSelectionTransformations.MoveToPreviousWord:
                    Horizontal(new VirtualSnapshotPoint(PreviousWord(insertion.Position, false)), false);
                    break;
                case PredefinedSelectionTransformations.SelectToPreviousWord:
                    Horizontal(new VirtualSnapshotPoint(PreviousWord(insertion.Position, false)), true);
                    break;
                case PredefinedSelectionTransformations.MoveToNextSubWord:
                    Horizontal(new VirtualSnapshotPoint(NextWord(insertion.Position, true)), false);
                    break;
                case PredefinedSelectionTransformations.SelectToNextSubWord:
                    Horizontal(new VirtualSnapshotPoint(NextWord(insertion.Position, true)), true);
                    break;
                case PredefinedSelectionTransformations.MoveToPreviousSubWord:
                    Horizontal(new VirtualSnapshotPoint(PreviousWord(insertion.Position, true)), false);
                    break;
                case PredefinedSelectionTransformations.SelectToPreviousSubWord:
                    Horizontal(new VirtualSnapshotPoint(PreviousWord(insertion.Position, true)), true);
                    break;
                case PredefinedSelectionTransformations.MoveToBeginningOfLine:
                    Horizontal(new VirtualSnapshotPoint(LineOf(insertion).Start), false);
                    break;
                case PredefinedSelectionTransformations.SelectToBeginningOfLine:
                    Horizontal(new VirtualSnapshotPoint(LineOf(insertion).Start), true);
                    break;
                case PredefinedSelectionTransformations.MoveToHome:
                    Horizontal(new VirtualSnapshotPoint(Home(insertion)), false);
                    break;
                case PredefinedSelectionTransformations.SelectToHome:
                    Horizontal(new VirtualSnapshotPoint(Home(insertion)), true);
                    break;
                case PredefinedSelectionTransformations.MoveToEndOfLine:
                    Horizontal(new VirtualSnapshotPoint(LineOf(insertion).End), false);
                    break;
                case PredefinedSelectionTransformations.SelectToEndOfLine:
                    Horizontal(new VirtualSnapshotPoint(LineOf(insertion).End), true);
                    break;
                case PredefinedSelectionTransformations.MoveToNextLine:
                    Vertical(1, false);
                    break;
                case PredefinedSelectionTransformations.SelectToNextLine:
                    Vertical(1, true);
                    break;
                case PredefinedSelectionTransformations.MoveToPreviousLine:
                    Vertical(-1, false);
                    break;
                case PredefinedSelectionTransformations.SelectToPreviousLine:
                    Vertical(-1, true);
                    break;
                case PredefinedSelectionTransformations.MovePageUp:
                    Vertical(-LinesPerPage(), false);
                    break;
                case PredefinedSelectionTransformations.SelectPageUp:
                    Vertical(-LinesPerPage(), true);
                    break;
                case PredefinedSelectionTransformations.MovePageDown:
                    Vertical(LinesPerPage(), false);
                    break;
                case PredefinedSelectionTransformations.SelectPageDown:
                    Vertical(LinesPerPage(), true);
                    break;
                case PredefinedSelectionTransformations.MoveToStartOfDocument:
                    Horizontal(new VirtualSnapshotPoint(Snapshot, 0), false);
                    break;
                case PredefinedSelectionTransformations.SelectToStartOfDocument:
                    Horizontal(new VirtualSnapshotPoint(Snapshot, 0), true);
                    break;
                case PredefinedSelectionTransformations.MoveToEndOfDocument:
                    Horizontal(new VirtualSnapshotPoint(Snapshot, Snapshot.Length), false);
                    break;
                case PredefinedSelectionTransformations.SelectToEndOfDocument:
                    Horizontal(new VirtualSnapshotPoint(Snapshot, Snapshot.Length), true);
                    break;
                case PredefinedSelectionTransformations.SelectCurrentWord:
                    SelectCurrentWord();
                    break;
                case PredefinedSelectionTransformations.ExpandSelectionToEntireLine:
                    ExpandToEntireLine();
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(action));
            }
        }

        ITextSnapshot Snapshot => broker.Snapshot;

        VirtualSnapshotPoint Current(VirtualSnapshotPoint point) {
            return ReferenceEquals(point.Position.Snapshot, Snapshot) ? point : point.TranslateTo(Snapshot, PointTrackingMode.Positive);
        }

        void Horizontal(VirtualSnapshotPoint target, bool select) {
            MoveTo(target, select, PositionAffinity.Successor);
            entry.PreferredX = null;
        }

        void Vertical(int lines, bool select) {
            VirtualSnapshotPoint from = entry.Selection.InsertionPoint;
            entry.PreferredX ??= CaretX(from);
            ITextViewLine line = LineOf(from);
            int number = View.GetVisualLineNumber(line);
            int target = number + lines;
            double x = entry.PreferredX.Value;
            VirtualSnapshotPoint to;
            if (target < 0) {
                to = new VirtualSnapshotPoint(line.Start);
            } else if (target >= View.VisualSnapshot.LineCount) {
                to = new VirtualSnapshotPoint(View.GetTextViewLineAtVisualLine(View.VisualSnapshot.LineCount - 1).End);
            } else {
                ITextViewLine next = View.GetTextViewLineAtVisualLine(target);
                to = next.GetInsertionBufferPositionFromXCoordinate(x);
                if (!broker.UseVirtualSpace) {
                    to = new VirtualSnapshotPoint(to.Position);
                }
            }
            double? keep = entry.PreferredX;
            MoveTo(to, select, PositionAffinity.Successor);
            entry.PreferredX = target < 0 || target >= View.VisualSnapshot.LineCount ? null : keep;
        }

        int LinesPerPage() => Math.Max(1, (int)Math.Floor(View.ViewportHeight / View.LineHeight) - 1);

        double CaretX(VirtualSnapshotPoint point) => LineOf(point).GetCharacterBounds(point).Left;

        ITextViewLine LineOf(VirtualSnapshotPoint point) => View.GetTextViewLineContainingBufferPosition(point.Position);

        VirtualSnapshotPoint NextCaretPosition(VirtualSnapshotPoint point) {
            ITextViewLine line = LineOf(point);
            if (point.Position >= line.End) {
                if (broker.UseVirtualSpace && line.LineBreakLength > 0) {
                    return new VirtualSnapshotPoint(line.End, point.VirtualSpaces + 1);
                }
                if (line.LineBreakLength == 0) {
                    return new VirtualSnapshotPoint(line.End);
                }
                return new VirtualSnapshotPoint(Shown(line.EndIncludingLineBreak, true));
            }
            SnapshotSpan element = View.GetTextElementSpan(point.Position);
            return new VirtualSnapshotPoint(Shown(element.End, true));
        }

        VirtualSnapshotPoint PreviousCaretPosition(VirtualSnapshotPoint point) {
            if (point.IsInVirtualSpace) {
                return new VirtualSnapshotPoint(point.Position, point.VirtualSpaces - 1);
            }
            ITextViewLine line = LineOf(point);
            SnapshotPoint position = point.Position;
            if (position <= line.Start) {
                if (position.Position == 0) {
                    return point;
                }
                int number = View.GetVisualLineNumber(line);
                return new VirtualSnapshotPoint(number == 0 ? line.Start : View.GetTextViewLineAtVisualLine(number - 1).End);
            }
            SnapshotSpan element = View.GetTextElementSpan(Shown(position - 1, false));
            return new VirtualSnapshotPoint(Shown(element.Start, false));
        }

        /// <summary>
        /// Gives the nearest point that collapsed regions do not hide, ahead or back.
        /// </summary>
        SnapshotPoint Shown(SnapshotPoint point, bool ahead) {
            PositionAffinity affinity = ahead ? PositionAffinity.Successor : PositionAffinity.Predecessor;
            if (View.TextViewModel.IsPointInVisualBuffer(point, affinity)) {
                return point;
            }
            SnapshotPoint visual = View.TextViewModel.GetNearestPointInVisualSnapshot(point, View.VisualSnapshot, PointTrackingMode.Positive);
            return View.MapVisualToEdit(visual, affinity);
        }

        SnapshotPoint Home(VirtualSnapshotPoint point) {
            ITextViewLine line = LineOf(point);
            SnapshotPoint first = line.Start;
            while (first < line.End && char.IsWhiteSpace(first.GetChar())) {
                first += 1;
            }
            return point.Position == first && !point.IsInVirtualSpace ? line.Start : first;
        }

        SnapshotPoint NextWord(SnapshotPoint point, bool subWord) {
            ITextSnapshotLine line = point.GetContainingLine();
            if (point >= line.End) {
                return line.LineBreakLength == 0 ? point : Shown(line.EndIncludingLineBreak, true);
            }
            SnapshotPoint end;
            if (subWord && IsWordChar(point.GetChar())) {
                end = SubWordEnd(point, line.End);
            } else {
                TextExtent extent = View.TextStructureNavigator.GetExtentOfWord(point);
                end = extent.Span.End > line.End ? line.End : extent.Span.End;
                if (end <= point) {
                    end = point + 1;
                }
            }
            while (end < line.End && char.IsWhiteSpace(end.GetChar())) {
                end += 1;
            }
            return Shown(end, true);
        }

        SnapshotPoint PreviousWord(SnapshotPoint point, bool subWord) {
            ITextSnapshotLine line = point.GetContainingLine();
            if (point <= line.Start) {
                return line.LineNumber == 0 ? point : Shown(Snapshot.GetLineFromLineNumber(line.LineNumber - 1).End, false);
            }
            SnapshotPoint p = point;
            while (p > line.Start && char.IsWhiteSpace((p - 1).GetChar())) {
                p -= 1;
            }
            if (p == line.Start) {
                return Shown(p, false);
            }
            if (subWord && IsWordChar((p - 1).GetChar())) {
                return Shown(SubWordStart(p, line.Start), false);
            }
            TextExtent extent = View.TextStructureNavigator.GetExtentOfWord(p - 1);
            SnapshotPoint start = extent.Span.Start < line.Start ? line.Start : extent.Span.Start;
            return Shown(start, false);
        }

        static bool IsWordChar(char c) => char.IsLetterOrDigit(c);

        /// <summary>
        /// Finds the end of the subword at a point: a run of lowercase after an optional capital, a run of capitals, or a run of digits.
        /// </summary>
        static SnapshotPoint SubWordEnd(SnapshotPoint point, SnapshotPoint lineEnd) {
            SnapshotPoint p = point;
            char first = p.GetChar();
            p += 1;
            if (char.IsDigit(first)) {
                while (p < lineEnd && char.IsDigit(p.GetChar())) {
                    p += 1;
                }
                return p;
            }
            if (char.IsUpper(first) && p < lineEnd && char.IsUpper(p.GetChar())) {
                while (p < lineEnd && char.IsUpper(p.GetChar())) {
                    p += 1;
                }
                // "XMLReader": the capitals run ends before the capital that starts "Reader".
                if (p < lineEnd && char.IsLower(p.GetChar())) {
                    p -= 1;
                }
                return p;
            }
            while (p < lineEnd && char.IsLower(p.GetChar())) {
                p += 1;
            }
            return p;
        }

        static SnapshotPoint SubWordStart(SnapshotPoint point, SnapshotPoint lineStart) {
            SnapshotPoint p = point - 1;
            char last = p.GetChar();
            if (char.IsDigit(last)) {
                while (p > lineStart && char.IsDigit((p - 1).GetChar())) {
                    p -= 1;
                }
                return p;
            }
            if (char.IsUpper(last)) {
                while (p > lineStart && char.IsUpper((p - 1).GetChar())) {
                    p -= 1;
                }
                return p;
            }
            while (p > lineStart && char.IsLower((p - 1).GetChar())) {
                p -= 1;
            }
            if (p > lineStart && char.IsUpper((p - 1).GetChar())) {
                p -= 1;
            }
            return p;
        }

        void SelectCurrentWord() {
            SnapshotPoint point = entry.Selection.InsertionPoint.Position;
            ITextSnapshotLine line = point.GetContainingLine();
            TextExtent extent;
            if (point == line.End && point > line.Start) {
                extent = View.TextStructureNavigator.GetExtentOfWord(point - 1);
            } else {
                extent = View.TextStructureNavigator.GetExtentOfWord(point);
                if (!extent.IsSignificant && point > line.Start) {
                    TextExtent before = View.TextStructureNavigator.GetExtentOfWord(point - 1);
                    if (before.IsSignificant) {
                        extent = before;
                    }
                }
            }
            SnapshotSpan span = extent.Span;
            if (span.End > line.End) {
                span = new SnapshotSpan(span.Start, line.End);
            }
            entry.Selection = span.IsEmpty ? new Selection(span.Start) : new Selection(span, false);
            entry.PreferredX = null;
        }

        void ExpandToEntireLine() {
            Selection selection = entry.Selection;
            ITextSnapshotLine startLine = selection.Start.Position.GetContainingLine();
            ITextSnapshotLine endLine = selection.End.Position.GetContainingLine();
            if (!selection.IsEmpty && endLine.LineNumber > startLine.LineNumber && selection.End.Position == endLine.Start) {
                endLine = Snapshot.GetLineFromLineNumber(endLine.LineNumber - 1);
            }
            SnapshotSpan span = new(startLine.Start, endLine.EndIncludingLineBreak);
            entry.Selection = new Selection(span, selection.IsReversed);
            entry.PreferredX = null;
        }
    }

    /// <summary>
    /// Where the caret of a selection is shown.
    /// </summary>
    sealed class SelectionPresentation : AbstractSelectionPresentationProperties {
        readonly SelectionBroker broker;
        readonly SelectionBroker.Entry entry;

        public SelectionPresentation(SelectionBroker broker, SelectionBroker.Entry entry) {
            this.broker = broker;
            this.entry = entry;
        }

        public override double PreferredXCoordinate => entry.PreferredX ?? CaretBounds.Left;

        public override double PreferredYCoordinate => entry.PreferredY ?? (CaretBounds.Top - broker.View.ViewportTop);

        public override TextBounds CaretBounds {
            get {
                ITextViewLine line = ContainingTextViewLine;
                TextBounds bounds = line.GetCharacterBounds(entry.Selection.InsertionPoint);
                double width = IsOverwriteMode ? bounds.Width : 2;
                return new TextBounds(bounds.Left, line.Top, width, line.Height, line.TextTop, line.TextHeight);
            }
        }

        public override bool IsWithinViewport {
            get {
                TextBounds bounds = CaretBounds;
                TextViewBase view = broker.View;
                return bounds.Top >= view.ViewportTop && bounds.Bottom <= view.ViewportBottom && bounds.Left >= view.ViewportLeft && bounds.Right <= view.ViewportRight;
            }
        }

        public override bool IsOverwriteMode => broker.Caret?.OverwriteMode == true && entry.Selection.IsEmpty;

        public override ITextViewLine ContainingTextViewLine => broker.View.GetTextViewLineContainingBufferPosition(entry.Selection.InsertionPoint.Position);

        public override bool TryGetContainingTextViewLine(out ITextViewLine line) {
            if (broker.View.IsClosed || broker.View.InLayout) {
                line = null!;
                return false;
            }
            line = ContainingTextViewLine;
            return true;
        }
    }
}
