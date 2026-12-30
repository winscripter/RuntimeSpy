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

namespace RuntimeSpy.Text.Editor {
    /// <summary>
    /// Scrolls a text view.
    /// </summary>
    /// <remarks>
    /// A span that is not visible is scrolled to the middle of the viewport, or by as little as it takes with
    /// <see cref="EnsureSpanVisibleOptions.MinimumScroll"/>. A span taller or wider than the viewport shows its
    /// end, or its start with <see cref="EnsureSpanVisibleOptions.ShowStart"/>.
    /// </remarks>
    sealed class ViewScroller : IViewScroller {
        readonly TextViewBase view;

        public ViewScroller(TextViewBase view) {
            this.view = view;
        }

        public void EnsureSpanVisible(SnapshotSpan span) => EnsureSpanVisible(new VirtualSnapshotSpan(span), EnsureSpanVisibleOptions.None);

        public void EnsureSpanVisible(SnapshotSpan span, EnsureSpanVisibleOptions options) => EnsureSpanVisible(new VirtualSnapshotSpan(span), options);

        public void EnsureSpanVisible(VirtualSnapshotSpan span, EnsureSpanVisibleOptions options) {
            Requires.Argument(span.Snapshot != null && ReferenceEquals(span.Snapshot.TextBuffer, view.TextBuffer), nameof(span), "The span is not in the edit buffer of the view.");
            if (view.IsClosed) {
                return;
            }
            span = span.TranslateTo(view.TextSnapshot);
            bool showStart = (options & EnsureSpanVisibleOptions.ShowStart) != 0;
            bool minimum = (options & EnsureSpanVisibleOptions.MinimumScroll) != 0;
            bool center = (options & EnsureSpanVisibleOptions.AlwaysCenter) != 0;

            ITextViewLine startLine = view.GetTextViewLineContainingBufferPosition(span.Start.Position);
            ITextViewLine endLine = view.GetTextViewLineContainingBufferPosition(span.End.Position);
            double top = Fit(startLine.Top, endLine.Bottom, view.ViewportTop, view.ViewportHeight, showStart, minimum, center);

            // Horizontally: the start and end on one line, or the end alone that the caret is at.
            VirtualSnapshotPoint leftPoint = ReferenceEquals(startLine.IdentityTag, endLine.IdentityTag) || startLine.Start == endLine.Start ? span.Start : (showStart ? span.Start : span.End);
            VirtualSnapshotPoint rightPoint = ReferenceEquals(startLine.IdentityTag, endLine.IdentityTag) || startLine.Start == endLine.Start ? span.End : leftPoint;
            ITextViewLine leftLine = view.GetTextViewLineContainingBufferPosition(leftPoint.Position);
            ITextViewLine rightLine = view.GetTextViewLineContainingBufferPosition(rightPoint.Position);
            double left = leftLine.GetCharacterBounds(leftPoint).Left;
            TextBounds rightBounds = rightLine.GetCharacterBounds(rightPoint);
            double right = span.IsEmpty ? rightBounds.Left + 2 : rightBounds.Left;
            double viewportLeft = Fit(left, Math.Max(left, right), view.ViewportLeft, view.ViewportWidth, showStart, true, false);
            view.ScrollTo(viewportLeft, top);
        }

        public void ScrollViewportHorizontallyByPixels(double distanceToScroll) {
            view.ScrollTo(view.ViewportLeft + distanceToScroll, view.ViewportTop);
        }

        public void ScrollViewportVerticallyByPixels(double distanceToScroll) {
            view.ScrollTo(view.ViewportLeft, view.ViewportTop - distanceToScroll);
        }

        public void ScrollViewportVerticallyByLine(ScrollDirection direction) => ScrollViewportVerticallyByLines(direction, 1);

        public void ScrollViewportVerticallyByLines(ScrollDirection direction, int count) {
            double distance = count * view.LineHeight;
            ScrollViewportVerticallyByPixels(direction == ScrollDirection.Up ? distance : -distance);
        }

        public bool ScrollViewportVerticallyByPage(ScrollDirection direction) {
            double before = view.ViewportTop;
            int lines = Math.Max(1, (int)Math.Floor(view.ViewportHeight / view.LineHeight) - 1);
            ScrollViewportVerticallyByLines(direction, lines);
            return !before.Equals(view.ViewportTop);
        }

        /// <summary>
        /// Works out where a viewport should start to show the range from <paramref name="low"/> to <paramref name="high"/>.
        /// </summary>
        static double Fit(double low, double high, double viewportStart, double viewportSize, bool showStart, bool minimum, bool center) {
            double size = high - low;
            if (center) {
                return size >= viewportSize ? (showStart ? low : high - viewportSize) : low - ((viewportSize - size) / 2);
            }
            if (low >= viewportStart && high <= viewportStart + viewportSize) {
                return viewportStart;
            }
            if (size >= viewportSize) {
                return showStart ? low : high - viewportSize;
            }
            if (!minimum) {
                return low - ((viewportSize - size) / 2);
            }
            return low < viewportStart ? low : high - viewportSize;
        }
    }
}
