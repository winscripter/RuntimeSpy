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
using System;
using System.Collections.ObjectModel;

namespace RuntimeSpy.Text.Editor {
    /// <summary>
    /// One line as a text view lays it out: a line of the visual snapshot (collapsed regions hidden), with
    /// its extent in the edit buffer, placed in a monospace grid.
    /// </summary>
    /// <remarks>
    /// The line's top is its visual line number times the line height. Its x coordinates count columns, a
    /// tab reaching to the next tab stop. A line is valid until the next layout of its view.
    /// </remarks>
    sealed class TextViewLine : ITextViewLine {
        readonly TextViewBase view;
        readonly TextViewMetrics metrics;
        readonly int generation;
        readonly ITextSnapshotLine visualLine;
        readonly string visualText;
        readonly int tabSize;

        public TextViewLine(TextViewBase view, ITextSnapshotLine visualLine, TextViewMetrics metrics, int generation, int tabSize) {
            this.view = view;
            this.visualLine = visualLine;
            this.metrics = metrics;
            this.generation = generation;
            this.tabSize = Math.Max(1, tabSize);
            visualText = visualLine.GetText();
            Snapshot = view.TextSnapshot;
            SnapshotPoint start = view.MapVisualToEdit(visualLine.Start, PositionAffinity.Successor);
            SnapshotPoint end = view.MapVisualToEdit(visualLine.End, PositionAffinity.Predecessor);
            SnapshotPoint endWithBreak = visualLine.LineBreakLength == 0 ? end : view.MapVisualToEdit(visualLine.EndIncludingLineBreak, PositionAffinity.Predecessor);
            if (end < start) {
                end = start;
            }
            Start = start;
            End = end;
            EndIncludingLineBreak = endWithBreak < end ? end : endWithBreak;
            Top = visualLine.LineNumber * metrics.LineHeight;
            TextWidth = ColumnsOf(visualText.Length) * metrics.CharWidth;
            IdentityTag = new object();
        }

        public ITextSnapshot Snapshot { get; }

        public SnapshotPoint Start { get; }

        public SnapshotPoint End { get; }

        public SnapshotPoint EndIncludingLineBreak { get; }

        public SnapshotSpan Extent => new(Start, End);

        public SnapshotSpan ExtentIncludingLineBreak => new(Start, EndIncludingLineBreak);

        public IMappingSpan ExtentAsMappingSpan => view.BufferGraph.CreateMappingSpan(Extent, SpanTrackingMode.EdgeExclusive);

        public IMappingSpan ExtentIncludingLineBreakAsMappingSpan => view.BufferGraph.CreateMappingSpan(ExtentIncludingLineBreak, SpanTrackingMode.EdgeExclusive);

        public int Length => End - Start;

        public int LengthIncludingLineBreak => EndIncludingLineBreak - Start;

        public int LineBreakLength => EndIncludingLineBreak - End;

        public bool IsFirstTextViewLineForSnapshotLine => true;

        public bool IsLastTextViewLineForSnapshotLine => true;

        public double Baseline => metrics.LineHeight * 0.8;

        public double Top { get; }

        public double Bottom => Top + Height;

        public double Height => metrics.LineHeight;

        public double TextTop => Top;

        public double TextBottom => Bottom;

        public double TextHeight => metrics.LineHeight;

        public double Left => 0;

        public double Right => Left + Width;

        public double Width => TextWidth + EndOfLineWidth;

        public double TextLeft => 0;

        public double TextRight => TextLeft + TextWidth;

        public double TextWidth { get; }

        public double VirtualSpaceWidth => metrics.CharWidth;

        public double EndOfLineWidth => metrics.CharWidth;

        public double DeltaY => 0;

        public TextViewLineChange Change { get; internal set; } = TextViewLineChange.NewOrReformatted;

        public LineTransform LineTransform => new(1.0);

        public LineTransform DefaultLineTransform => new(1.0);

        public VisibilityState VisibilityState {
            get {
                double top = metrics.ViewportTop;
                double bottom = top + metrics.ViewportHeight;
                if (Top >= top && Bottom <= bottom) {
                    return VisibilityState.FullyVisible;
                }
                return Bottom > top && Top < bottom ? VisibilityState.PartiallyVisible : VisibilityState.Hidden;
            }
        }

        public object IdentityTag { get; }

        public bool IsValid => !view.IsClosed && generation == view.LayoutGeneration;

        /// <summary>
        /// Gets the line number of the line in the visual snapshot.
        /// </summary>
        internal int VisualLineNumber => visualLine.LineNumber;

        public bool ContainsBufferPosition(SnapshotPoint bufferPosition) {
            Check(bufferPosition);
            bool lastLine = LineBreakLength == 0;
            return bufferPosition >= Start && (bufferPosition < EndIncludingLineBreak || (lastLine && bufferPosition == End));
        }

        public bool IntersectsBufferSpan(SnapshotSpan bufferSpan) {
            Check(bufferSpan.Start);
            return ExtentIncludingLineBreak.IntersectsWith(bufferSpan) && (bufferSpan.End > Start || bufferSpan.IsEmpty);
        }

        public SnapshotPoint? GetBufferPositionFromXCoordinate(double xCoordinate) => GetBufferPositionFromXCoordinate(xCoordinate, false);

        public SnapshotPoint? GetBufferPositionFromXCoordinate(double xCoordinate, bool textOnly) {
            if (xCoordinate < TextLeft || xCoordinate >= TextRight) {
                if (!textOnly && xCoordinate >= TextRight && xCoordinate < Right && LineBreakLength > 0) {
                    return End;
                }
                return null;
            }
            int index = IndexAtX(xCoordinate, out _);
            return ToEdit(index, PositionAffinity.Successor);
        }

        public VirtualSnapshotPoint GetVirtualBufferPositionFromXCoordinate(double xCoordinate) {
            if (xCoordinate >= TextRight) {
                int spaces = (int)Math.Floor((xCoordinate - TextRight) / metrics.CharWidth);
                return VirtualAtEnd(spaces);
            }
            if (xCoordinate <= TextLeft) {
                return new VirtualSnapshotPoint(Start);
            }
            return new VirtualSnapshotPoint(ToEdit(IndexAtX(xCoordinate, out _), PositionAffinity.Successor));
        }

        public VirtualSnapshotPoint GetInsertionBufferPositionFromXCoordinate(double xCoordinate) {
            if (xCoordinate <= TextLeft) {
                return new VirtualSnapshotPoint(Start);
            }
            if (xCoordinate >= TextRight) {
                int spaces = (int)Math.Round((xCoordinate - TextRight) / metrics.CharWidth);
                return VirtualAtEnd(spaces);
            }
            int index = IndexAtX(xCoordinate, out bool rightHalf);
            return new VirtualSnapshotPoint(ToEdit(rightHalf ? index + 1 : index, rightHalf ? PositionAffinity.Predecessor : PositionAffinity.Successor));
        }

        VirtualSnapshotPoint VirtualAtEnd(int spaces) => new(End, Math.Max(0, spaces));

        public TextBounds GetCharacterBounds(SnapshotPoint bufferPosition) {
            Check(bufferPosition);
            int index = ToVisualIndex(bufferPosition);
            double left = XOfIndex(index);
            double width = index < visualText.Length ? WidthOf(index, left) : EndOfLineWidth;
            return new TextBounds(left, Top, width, Height, TextTop, TextHeight);
        }

        public TextBounds GetCharacterBounds(VirtualSnapshotPoint bufferPosition) {
            if (!bufferPosition.IsInVirtualSpace) {
                return GetCharacterBounds(bufferPosition.Position);
            }
            double left = TextRight + (bufferPosition.VirtualSpaces * metrics.CharWidth);
            return new TextBounds(left, Top, metrics.CharWidth, Height, TextTop, TextHeight);
        }

        public TextBounds GetExtendedCharacterBounds(SnapshotPoint bufferPosition) => GetCharacterBounds(bufferPosition);

        public TextBounds GetExtendedCharacterBounds(VirtualSnapshotPoint bufferPosition) => GetCharacterBounds(bufferPosition);

        public Collection<TextBounds> GetNormalizedTextBounds(SnapshotSpan bufferSpan) {
            Check(bufferSpan.Start);
            Collection<TextBounds> result = new();
            Span? part = bufferSpan.Span.Intersection(ExtentIncludingLineBreak.Span);
            if (part.HasValue) {
                double left = XOfIndex(ToVisualIndex(new SnapshotPoint(Snapshot, part.Value.Start)));
                double right = part.Value.End > End.Position ? TextRight + EndOfLineWidth : XOfIndex(ToVisualIndex(new SnapshotPoint(Snapshot, part.Value.End)));
                result.Add(new TextBounds(left, Top, Math.Max(0, right - left), Height, TextTop, TextHeight));
            }
            return result;
        }

        public SnapshotSpan GetTextElementSpan(SnapshotPoint bufferPosition) {
            Check(bufferPosition);
            return view.GetTextElementSpan(bufferPosition);
        }

        public ReadOnlyCollection<object> GetAdornmentTags(object providerTag) => Array.AsReadOnly(Array.Empty<object>());

        public TextBounds? GetAdornmentBounds(object identityTag) => null;

        public override string ToString() => "Line " + visualLine.LineNumber.ToString(System.Globalization.CultureInfo.InvariantCulture) + ": " + visualText;

        /// <summary>
        /// Gets the x coordinate of the left of the character at an index of the visual line.
        /// </summary>
        double XOfIndex(int index) => ColumnsOf(Math.Min(index, visualText.Length)) * metrics.CharWidth;

        double WidthOf(int index, double left) {
            if (visualText[index] != '\t') {
                return metrics.CharWidth;
            }
            int column = (int)Math.Round(left / metrics.CharWidth);
            return (tabSize - (column % tabSize)) * metrics.CharWidth;
        }

        /// <summary>
        /// Counts the columns of the first characters of the visual line, expanding tabs.
        /// </summary>
        int ColumnsOf(int count) {
            int column = 0;
            for (int i = 0; i < count; i++) {
                column += visualText[i] == '\t' ? tabSize - (column % tabSize) : 1;
            }
            return column;
        }

        int IndexAtX(double x, out bool rightHalf) {
            double left = 0;
            for (int i = 0; i < visualText.Length; i++) {
                double width = WidthOf(i, left);
                if (x < left + width) {
                    rightHalf = x >= left + (width / 2);
                    return i;
                }
                left += width;
            }
            rightHalf = false;
            return visualText.Length;
        }

        int ToVisualIndex(SnapshotPoint editPosition) {
            SnapshotPoint visual = view.TextViewModel.GetNearestPointInVisualSnapshot(editPosition, visualLine.Snapshot, PointTrackingMode.Positive);
            return Math.Max(0, Math.Min(visualText.Length, visual.Position - visualLine.Start.Position));
        }

        SnapshotPoint ToEdit(int index, PositionAffinity affinity) {
            SnapshotPoint visual = visualLine.Start + Math.Min(index, visualText.Length);
            SnapshotPoint edit = view.MapVisualToEdit(visual, affinity);
            return edit < Start ? Start : edit > End ? End : edit;
        }

        void Check(SnapshotPoint point) {
            if (!ReferenceEquals(point.Snapshot, Snapshot)) {
                throw new ArgumentException("The position is not in the snapshot of the line.", nameof(point));
            }
        }
    }
}
