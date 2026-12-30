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
using RuntimeSpy.Text.Storage;
using System;
using System.Globalization;

namespace RuntimeSpy.Text.Buffers {
    /// <summary>
    /// One replacement of text by other text, as part of a version change.
    /// </summary>
    /// <remarks>
    /// The old and new texts are kept as ropes that share the chunks of the snapshots, so a change
    /// that deletes a large part of a file costs no copy until <see cref="OldText"/> is read.
    /// </remarks>
    public sealed class TextChange : ITextChange3 {
        readonly TextRope oldRope;
        readonly TextRope newRope;
        string? oldText;
        string? newText;

        internal TextChange(int oldPosition, TextRope oldRope, int newPosition, TextRope newRope) {
            OldPosition = oldPosition;
            NewPosition = newPosition;
            this.oldRope = oldRope;
            this.newRope = newRope;
            LineCountDelta = newRope.LineBreakCount - oldRope.LineBreakCount;
        }

        /// <summary>
        /// Gets the replaced span, in the old snapshot.
        /// </summary>
        public Span OldSpan => new(OldPosition, oldRope.Length);

        /// <summary>
        /// Gets the span of the new text, in the new snapshot.
        /// </summary>
        public Span NewSpan => new(NewPosition, newRope.Length);

        /// <summary>
        /// Gets where the change starts in the old snapshot.
        /// </summary>
        public int OldPosition { get; }

        /// <summary>
        /// Gets where the change starts in the new snapshot.
        /// </summary>
        public int NewPosition { get; }

        /// <summary>
        /// Gets how much the change makes the text grow (negative when it shrinks).
        /// </summary>
        public int Delta => newRope.Length - oldRope.Length;

        /// <summary>
        /// Gets where the change ends in the old snapshot.
        /// </summary>
        public int OldEnd => OldPosition + oldRope.Length;

        /// <summary>
        /// Gets where the change ends in the new snapshot.
        /// </summary>
        public int NewEnd => NewPosition + newRope.Length;

        /// <summary>
        /// Gets the replaced text.
        /// </summary>
        public string OldText => oldText ??= oldRope.GetText();

        /// <summary>
        /// Gets the new text.
        /// </summary>
        public string NewText => newText ??= newRope.GetText();

        /// <summary>
        /// Gets the length of the replaced text.
        /// </summary>
        public int OldLength => oldRope.Length;

        /// <summary>
        /// Gets the length of the new text.
        /// </summary>
        public int NewLength => newRope.Length;

        /// <summary>
        /// Gets how many lines the change adds (negative when it removes lines).
        /// </summary>
        public int LineCountDelta { get; }

        /// <summary>
        /// Gets whether the change must be treated as a whole rather than as separate characters.
        /// Only projection buffers make opaque changes, so this is always <see langword="false"/>.
        /// </summary>
        public bool IsOpaque => false;

        internal TextRope OldRope => oldRope;

        internal TextRope NewRope => newRope;

        /// <summary>
        /// Gets part of the replaced text.
        /// </summary>
        /// <param name="span">The part, relative to the start of the replaced text.</param>
        /// <returns>The text.</returns>
        public string GetOldText(Span span) => oldRope.GetText(span.Start, span.Length);

        /// <summary>
        /// Gets part of the new text.
        /// </summary>
        /// <param name="span">The part, relative to the start of the new text.</param>
        /// <returns>The text.</returns>
        public string GetNewText(Span span) => newRope.GetText(span.Start, span.Length);

        /// <summary>
        /// Gets a character of the replaced text.
        /// </summary>
        /// <param name="position">The position, relative to the start of the replaced text.</param>
        /// <returns>The character.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="position"/> is outside the replaced text.</exception>
        public char GetOldTextAt(int position) {
            if (position < 0 || position >= oldRope.Length) {
                throw new ArgumentOutOfRangeException(nameof(position));
            }
            return oldRope[position];
        }

        /// <summary>
        /// Gets a character of the new text.
        /// </summary>
        /// <param name="position">The position, relative to the start of the new text.</param>
        /// <returns>The character.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="position"/> is outside the new text.</exception>
        public char GetNewTextAt(int position) {
            if (position < 0 || position >= newRope.Length) {
                throw new ArgumentOutOfRangeException(nameof(position));
            }
            return newRope[position];
        }

        /// <summary>
        /// Gets a description for the debugger.
        /// </summary>
        /// <returns>The old and new span and text, shortened.</returns>
        public override string ToString() {
            return string.Format(CultureInfo.InvariantCulture, "old={0}:'{1}' new={2}:'{3}'", OldSpan, Shorten(oldRope), NewSpan, Shorten(newRope));
        }

        static string Shorten(TextRope rope) => rope.Length <= 40 ? rope.GetText() : rope.GetText(0, 40) + "...";
    }
}
