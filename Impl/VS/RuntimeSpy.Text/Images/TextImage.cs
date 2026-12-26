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
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace RuntimeSpy.Text.Images {
    /// <summary>
    /// An immutable text with a line index, the storage behind every snapshot.
    /// </summary>
    /// <remarks>
    /// Images created by <see cref="TextImageFactoryService"/> or <see cref="GetSubText"/> have
    /// no <see cref="Version"/>. Images of buffer snapshots carry the version of that snapshot.
    /// </remarks>
    // ITextImage2 is marked "not finalized" by Visual Studio, but it is the shape their own images have.
#pragma warning disable CS0618
    public sealed class TextImage : ITextImage2 {
#pragma warning restore CS0618
        internal TextImage(TextRope rope, TextImageVersion? version) {
            Rope = rope;
            Version = version;
        }

        /// <summary>
        /// Gets the version this image belongs to, or <see langword="null"/> when it is not part of a buffer's history.
        /// </summary>
        public ITextImageVersion? Version { get; }

        /// <summary>
        /// Gets the number of characters.
        /// </summary>
        public int Length => Rope.Length;

        /// <summary>
        /// Gets the number of lines. The empty text has one line.
        /// </summary>
        public int LineCount => Rope.LineCount;

        internal TextRope Rope { get; }

        /// <summary>
        /// Gets a character.
        /// </summary>
        /// <param name="position">The position of the character.</param>
        /// <returns>The character.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="position"/> is negative, or not less than <see cref="Length"/>.</exception>
        public char this[int position] {
            get {
                if (position < 0 || position >= Rope.Length) {
                    throw new ArgumentOutOfRangeException(nameof(position));
                }
                return Rope[position];
            }
        }

        /// <summary>
        /// Gets an image for part of this text. The new image has no version.
        /// </summary>
        /// <param name="span">The part of the text.</param>
        /// <returns>The new image.</returns>
        public ITextImage GetSubText(Span span) => new TextImage(Rope.Substring(span.Start, span.Length), null);

        /// <summary>
        /// Gets part of the text.
        /// </summary>
        /// <param name="span">The part of the text.</param>
        /// <returns>The text.</returns>
        public string GetText(Span span) => Rope.GetText(span.Start, span.Length);

        /// <summary>
        /// Copies part of the text into a new array.
        /// </summary>
        /// <param name="startIndex">The position of the first character.</param>
        /// <param name="length">The number of characters.</param>
        /// <returns>The characters.</returns>
        public char[] ToCharArray(int startIndex, int length) {
            char[] result = new char[length];
            Rope.CopyTo(startIndex, result);
            return result;
        }

        /// <summary>
        /// Copies part of the text into an array.
        /// </summary>
        /// <param name="sourceIndex">The position of the first character.</param>
        /// <param name="destination">The array to copy to.</param>
        /// <param name="destinationIndex">Where to start in <paramref name="destination"/>.</param>
        /// <param name="count">The number of characters.</param>
        public void CopyTo(int sourceIndex, char[] destination, int destinationIndex, int count) {
            Rope.CopyTo(sourceIndex, destination.AsSpan(destinationIndex, count));
        }

        /// <summary>
        /// Copies part of the text into a span.
        /// </summary>
        /// <param name="sourceIndex">The position of the first character.</param>
        /// <param name="destination">The span to copy to.</param>
        /// <param name="count">The number of characters.</param>
        public void CopyTo(int sourceIndex, Span<char> destination, int count) {
            Rope.CopyTo(sourceIndex, destination.Slice(0, count));
        }

        /// <summary>
        /// Gets a line.
        /// </summary>
        /// <param name="lineNumber">The line number, starting at 0.</param>
        /// <returns>The line.</returns>
        public TextImageLine GetLineFromLineNumber(int lineNumber) {
            Rope.GetLineExtent(lineNumber, out int start, out int length, out int lineBreakLength);
            return new TextImageLine(this, lineNumber, new Span(start, length), lineBreakLength);
        }

        /// <summary>
        /// Gets the line containing a position.
        /// </summary>
        /// <param name="position">The position, from 0 to <see cref="Length"/> (inclusive).</param>
        /// <returns>The line.</returns>
        public TextImageLine GetLineFromPosition(int position) => GetLineFromLineNumber(Rope.GetLineNumberFromPosition(position));

        /// <summary>
        /// Gets the number of the line containing a position.
        /// </summary>
        /// <param name="position">The position, from 0 to <see cref="Length"/> (inclusive).</param>
        /// <returns>The line number, starting at 0.</returns>
        public int GetLineNumberFromPosition(int position) => Rope.GetLineNumberFromPosition(position);

        /// <summary>
        /// Writes part of the text.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="span">The part of the text.</param>
        public void Write(TextWriter writer, Span span) => Rope.Write(writer, span.Start, span.Length);

        /// <summary>
        /// Writes part of the text asynchronously.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="span">The part of the text.</param>
        /// <param name="cancellationToken">Cancels the write.</param>
        /// <returns>A task that completes when the text is written.</returns>
        public Task WriteAsync(TextWriter writer, Span span, CancellationToken cancellationToken) {
            return Rope.WriteAsync(writer, span.Start, span.Length, cancellationToken);
        }

        /// <summary>
        /// Gets the whole text.
        /// </summary>
        /// <returns>The text.</returns>
        public override string ToString() => Rope.GetText();
    }
}
