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
using Microsoft.VisualStudio.Utilities;
using RuntimeSpy.Text.Images;
using RuntimeSpy.Text.Storage;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Zio;

namespace RuntimeSpy.Text.Buffers {
    /// <summary>
    /// An immutable state of a <see cref="TextBuffer"/>: its text, version and content type.
    /// </summary>
    public class TextSnapshot : ITextSnapshot2 {
        readonly BaseBuffer buffer;
        readonly TextVersion version;
        readonly TextImage image;

        internal TextSnapshot(BaseBuffer buffer, TextVersion version, IContentType contentType, TextRope rope) {
            this.buffer = buffer;
            this.version = version;
            ContentType = contentType;
            image = new TextImage(rope, version.Image);
        }

        /// <summary>
        /// Gets the buffer this snapshot was taken from.
        /// </summary>
        public ITextBuffer TextBuffer => buffer;

        /// <summary>
        /// Gets the content type of the buffer at the time of this snapshot.
        /// </summary>
        public IContentType ContentType { get; }

        /// <summary>
        /// Gets the version of this snapshot.
        /// </summary>
        public ITextVersion Version => version;

        /// <summary>
        /// Gets the text, as an image that has this snapshot's version.
        /// </summary>
        public ITextImage TextImage => image;

        /// <summary>
        /// Gets the number of characters.
        /// </summary>
        public int Length => image.Length;

        /// <summary>
        /// Gets the number of lines. The empty text has one line.
        /// </summary>
        public int LineCount => image.LineCount;

        /// <summary>
        /// Gets the lines, in order.
        /// </summary>
        public IEnumerable<ITextSnapshotLine> Lines {
            get {
                int count = LineCount;
                for (int i = 0; i < count; i++) {
                    yield return GetLineFromLineNumber(i);
                }
            }
        }

        internal TextRope Rope => image.Rope;

        internal TextVersion TextVersion => version;

        /// <summary>
        /// Gets a character.
        /// </summary>
        /// <param name="position">The position of the character.</param>
        /// <returns>The character.</returns>
        public char this[int position] => image[position];

        /// <summary>
        /// Gets part of the text.
        /// </summary>
        /// <param name="span">The part of the text.</param>
        /// <returns>The text.</returns>
        public string GetText(Span span) => image.GetText(span);

        /// <summary>
        /// Gets part of the text.
        /// </summary>
        /// <param name="startIndex">The position of the first character.</param>
        /// <param name="length">The number of characters.</param>
        /// <returns>The text.</returns>
        public string GetText(int startIndex, int length) => Rope.GetText(startIndex, length);

        /// <summary>
        /// Gets the whole text.
        /// </summary>
        /// <returns>The text.</returns>
        public string GetText() => Rope.GetText();

        /// <summary>
        /// Copies part of the text into a new array.
        /// </summary>
        /// <param name="startIndex">The position of the first character.</param>
        /// <param name="length">The number of characters.</param>
        /// <returns>The characters.</returns>
        public char[] ToCharArray(int startIndex, int length) => image.ToCharArray(startIndex, length);

        /// <summary>
        /// Copies part of the text into an array.
        /// </summary>
        /// <param name="sourceIndex">The position of the first character.</param>
        /// <param name="destination">The array to copy to.</param>
        /// <param name="destinationIndex">Where to start in <paramref name="destination"/>.</param>
        /// <param name="count">The number of characters.</param>
        public void CopyTo(int sourceIndex, char[] destination, int destinationIndex, int count) {
            image.CopyTo(sourceIndex, destination, destinationIndex, count);
        }

        /// <summary>
        /// Creates a tracking point that tracks with <see cref="TrackingFidelityMode.Forward"/> fidelity.
        /// </summary>
        /// <param name="position">The position in this snapshot.</param>
        /// <param name="trackingMode">Which way the point moves when text is inserted at it.</param>
        /// <returns>The tracking point.</returns>
        public ITrackingPoint CreateTrackingPoint(int position, PointTrackingMode trackingMode) {
            return version.CreateTrackingPoint(position, trackingMode);
        }

        /// <summary>
        /// Creates a tracking point.
        /// </summary>
        /// <param name="position">The position in this snapshot.</param>
        /// <param name="trackingMode">Which way the point moves when text is inserted at it.</param>
        /// <param name="trackingFidelity">What the point returns for versions it was already tracked through.</param>
        /// <returns>The tracking point.</returns>
        public ITrackingPoint CreateTrackingPoint(int position, PointTrackingMode trackingMode, TrackingFidelityMode trackingFidelity) {
            return version.CreateTrackingPoint(position, trackingMode, trackingFidelity);
        }

        /// <summary>
        /// Creates a tracking span that tracks with <see cref="TrackingFidelityMode.Forward"/> fidelity.
        /// </summary>
        /// <param name="span">The span in this snapshot.</param>
        /// <param name="trackingMode">How the edges of the span move when text is inserted at them.</param>
        /// <returns>The tracking span.</returns>
        public ITrackingSpan CreateTrackingSpan(Span span, SpanTrackingMode trackingMode) => version.CreateTrackingSpan(span, trackingMode);

        /// <summary>
        /// Creates a tracking span.
        /// </summary>
        /// <param name="span">The span in this snapshot.</param>
        /// <param name="trackingMode">How the edges of the span move when text is inserted at them.</param>
        /// <param name="trackingFidelity">What the span returns for versions it was already tracked through.</param>
        /// <returns>The tracking span.</returns>
        public ITrackingSpan CreateTrackingSpan(Span span, SpanTrackingMode trackingMode, TrackingFidelityMode trackingFidelity) {
            return version.CreateTrackingSpan(span, trackingMode, trackingFidelity);
        }

        /// <summary>
        /// Creates a tracking span that tracks with <see cref="TrackingFidelityMode.Forward"/> fidelity.
        /// </summary>
        /// <param name="start">The start of the span in this snapshot.</param>
        /// <param name="length">The length of the span.</param>
        /// <param name="trackingMode">How the edges of the span move when text is inserted at them.</param>
        /// <returns>The tracking span.</returns>
        public ITrackingSpan CreateTrackingSpan(int start, int length, SpanTrackingMode trackingMode) {
            return version.CreateTrackingSpan(start, length, trackingMode);
        }

        /// <summary>
        /// Creates a tracking span.
        /// </summary>
        /// <param name="start">The start of the span in this snapshot.</param>
        /// <param name="length">The length of the span.</param>
        /// <param name="trackingMode">How the edges of the span move when text is inserted at them.</param>
        /// <param name="trackingFidelity">What the span returns for versions it was already tracked through.</param>
        /// <returns>The tracking span.</returns>
        public ITrackingSpan CreateTrackingSpan(int start, int length, SpanTrackingMode trackingMode, TrackingFidelityMode trackingFidelity) {
            return version.CreateTrackingSpan(start, length, trackingMode, trackingFidelity);
        }

        /// <summary>
        /// Gets a line.
        /// </summary>
        /// <param name="lineNumber">The line number, starting at 0.</param>
        /// <returns>The line.</returns>
        public ITextSnapshotLine GetLineFromLineNumber(int lineNumber) {
            Rope.GetLineExtent(lineNumber, out int start, out int length, out int lineBreakLength);
            return new TextSnapshotLine(this, lineNumber, start, length, lineBreakLength);
        }

        /// <summary>
        /// Gets the line containing a position.
        /// </summary>
        /// <param name="position">The position, from 0 to <see cref="Length"/> (inclusive).</param>
        /// <returns>The line.</returns>
        public ITextSnapshotLine GetLineFromPosition(int position) => GetLineFromLineNumber(Rope.GetLineNumberFromPosition(position));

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
        public void Write(TextWriter writer, Span span) {
            Requires.NotNull(writer, nameof(writer));
            image.Write(writer, span);
        }

        /// <summary>
        /// Writes the whole text.
        /// </summary>
        /// <param name="writer">The writer.</param>
        public void Write(TextWriter writer) => Write(writer, new Span(0, Length));

        /// <summary>
        /// Saves the text to a file of the buffer factory's file system.
        /// </summary>
        /// <param name="filePath">The path of the file.</param>
        /// <param name="replaceFile">Whether to replace the file if it exists.</param>
        /// <param name="encoding">The encoding. Its preamble (byte order mark), if any, is written first.</param>
        /// <exception cref="NotSupportedException">The buffer factory was created without a file system.</exception>
        /// <exception cref="IOException">The file exists and <paramref name="replaceFile"/> is <see langword="false"/>.</exception>
        public void SaveToFile(string filePath, bool replaceFile, Encoding encoding) {
            Requires.NotNullOrEmpty(filePath, nameof(filePath));
            Requires.NotNull(encoding, nameof(encoding));
            IFileSystem fileSystem = buffer.FileSystem
                ?? throw new NotSupportedException("This text buffer was created without a file system, so its snapshots cannot be saved to files.");
            UPath path = UPath.Combine(UPath.Root, filePath);
            if (!replaceFile && fileSystem.FileExists(path)) {
                throw new IOException("The file '" + filePath + "' already exists.");
            }
            using Stream stream = fileSystem.OpenFile(path, FileMode.Create, FileAccess.Write, FileShare.Read);
            using StreamWriter writer = new(stream, encoding);
            Write(writer);
        }

        /// <summary>
        /// Gets the whole text, for the debugger.
        /// </summary>
        /// <returns>The text.</returns>
        public override string ToString() => GetText();
    }
}
