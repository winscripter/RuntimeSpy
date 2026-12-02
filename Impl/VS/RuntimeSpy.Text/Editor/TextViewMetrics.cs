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

using System;

namespace RuntimeSpy.Text.Editor {
    /// <summary>
    /// What the user interface tells a text view about how it shows text: the size of a character and of
    /// a line, and the part of the text that is visible.
    /// </summary>
    /// <remarks>
    /// Coordinates are view coordinates, in pixels: the first line's top is at 0, and text starts at
    /// a left of 0. The viewport is the visible rectangle of that space, so scrolling down increases
    /// <see cref="ViewportTop"/>. Text is laid out in a monospace grid of <see cref="CharWidth"/> by
    /// <see cref="LineHeight"/>, with tabs expanded to the tab size.
    /// </remarks>
    public readonly struct TextViewMetrics : IEquatable<TextViewMetrics> {
        /// <summary>
        /// Creates metrics.
        /// </summary>
        /// <param name="lineHeight">The height of a line.</param>
        /// <param name="charWidth">The width of a character.</param>
        /// <param name="viewportLeft">The left of the visible area.</param>
        /// <param name="viewportTop">The top of the visible area.</param>
        /// <param name="viewportWidth">The width of the visible area.</param>
        /// <param name="viewportHeight">The height of the visible area.</param>
        public TextViewMetrics(double lineHeight, double charWidth, double viewportLeft, double viewportTop, double viewportWidth, double viewportHeight) {
            LineHeight = lineHeight > 0 ? lineHeight : 16;
            CharWidth = charWidth > 0 ? charWidth : 8;
            ViewportLeft = Math.Max(0, viewportLeft);
            ViewportTop = Math.Max(0, viewportTop);
            ViewportWidth = Math.Max(0, viewportWidth);
            ViewportHeight = Math.Max(0, viewportHeight);
        }

        /// <summary>
        /// Gets metrics that stand in until the user interface measures: 16 by 8 pixel cells, and an 800 by 600 viewport.
        /// </summary>
        public static TextViewMetrics Default => new(16, 8, 0, 0, 800, 600);

        /// <summary>
        /// Gets the height of a line.
        /// </summary>
        public double LineHeight { get; }

        /// <summary>
        /// Gets the width of a character.
        /// </summary>
        public double CharWidth { get; }

        /// <summary>
        /// Gets the left of the visible area.
        /// </summary>
        public double ViewportLeft { get; }

        /// <summary>
        /// Gets the top of the visible area.
        /// </summary>
        public double ViewportTop { get; }

        /// <summary>
        /// Gets the width of the visible area.
        /// </summary>
        public double ViewportWidth { get; }

        /// <summary>
        /// Gets the height of the visible area.
        /// </summary>
        public double ViewportHeight { get; }

        /// <summary>
        /// Gets metrics with another viewport position.
        /// </summary>
        /// <param name="left">The new left.</param>
        /// <param name="top">The new top.</param>
        /// <returns>The metrics.</returns>
        public TextViewMetrics WithViewport(double left, double top) => new(LineHeight, CharWidth, left, top, ViewportWidth, ViewportHeight);

        /// <inheritdoc/>
        public bool Equals(TextViewMetrics other) {
            return LineHeight.Equals(other.LineHeight) && CharWidth.Equals(other.CharWidth)
                && ViewportLeft.Equals(other.ViewportLeft) && ViewportTop.Equals(other.ViewportTop)
                && ViewportWidth.Equals(other.ViewportWidth) && ViewportHeight.Equals(other.ViewportHeight);
        }

        /// <inheritdoc/>
        public override bool Equals(object? obj) => obj is TextViewMetrics other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => HashCode.Combine(LineHeight, CharWidth, ViewportLeft, ViewportTop, ViewportWidth, ViewportHeight);
    }
}
