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
using System.Collections.Generic;

namespace RuntimeSpy.Text.Storage {
    /// <summary>
    /// The line break rules of the Visual Studio editor.
    /// </summary>
    /// <remarks>
    /// A line break is CR LF, or a lone CR, LF, NEL (U+0085), LS (U+2028) or PS (U+2029).
    /// </remarks>
    static class LineBreaks {
        /// <summary>CR, carriage return.</summary>
        public const char CarriageReturn = (char)0x000D;

        /// <summary>LF, line feed.</summary>
        public const char LineFeed = (char)0x000A;

        /// <summary>NEL, next line.</summary>
        public const char NextLine = (char)0x0085;

        /// <summary>LS, line separator.</summary>
        public const char LineSeparator = (char)0x2028;

        /// <summary>PS, paragraph separator.</summary>
        public const char ParagraphSeparator = (char)0x2029;

        /// <summary>
        /// Determines whether a character is, or starts, a line break.
        /// </summary>
        /// <param name="c">The character.</param>
        /// <returns>Whether <paramref name="c"/> is a line break character.</returns>
        public static bool IsLineBreak(char c) {
            return c == LineFeed || c == CarriageReturn || c == NextLine || c == LineSeparator || c == ParagraphSeparator;
        }

        /// <summary>
        /// Finds the positions where a new line starts, relative to the start of <paramref name="text"/>.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>
        /// The line starts, or <see langword="null"/> when there are none. A trailing CR counts
        /// as a line break here; <see cref="TextRope"/> corrects that when the next chunk starts with LF.
        /// </returns>
        public static int[]? FindLineStarts(ReadOnlySpan<char> text) {
            List<int>? starts = null;
            for (int i = 0; i < text.Length; i++) {
                char c = text[i];
                if (c == CarriageReturn) {
                    if ((i + 1) < text.Length && text[i + 1] == LineFeed) {
                        i++;
                    }
                } else if (!IsLineBreak(c)) {
                    continue;
                }
                starts ??= new List<int>();
                starts.Add(i + 1);
            }
            return starts?.ToArray();
        }

        /// <summary>
        /// Counts the line breaks in a text, counting CR LF once.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The number of line breaks.</returns>
        public static int Count(ReadOnlySpan<char> text) {
            int count = 0;
            for (int i = 0; i < text.Length; i++) {
                char c = text[i];
                if (c == CarriageReturn) {
                    if ((i + 1) < text.Length && text[i + 1] == LineFeed) {
                        i++;
                    }
                    count++;
                } else if (IsLineBreak(c)) {
                    count++;
                }
            }
            return count;
        }
    }
}
