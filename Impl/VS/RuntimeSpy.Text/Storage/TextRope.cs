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
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace RuntimeSpy.Text.Storage {
    /// <summary>
    /// Immutable text, stored as a height-balanced binary tree of string chunks
    /// that also indexes line breaks.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every edit builds a new rope that shares the unchanged chunks with the old one, so
    /// keeping every snapshot of a buffer alive costs memory proportional to the edits, not
    /// to the size of the text. Character access, line lookups, substrings and concatenation
    /// are all logarithmic in the number of chunks.
    /// </para>
    /// <para>
    /// Each node counts its line starts (positions right after a line break). A chunk that ends
    /// with <c>\r</c> counts it as a line break; when the next chunk starts with <c>\n</c>, the
    /// parent node subtracts one so that <c>\r\n</c> counts once, even split across chunks.
    /// </para>
    /// </remarks>
    abstract class TextRope {
        /// <summary>
        /// Chunks never grow past this many characters, except when given a single larger string to wrap.
        /// </summary>
        public const int MaxLeafLength = 1024;

        /// <summary>
        /// The empty text.
        /// </summary>
        public static readonly TextRope Empty = new Leaf(string.Empty);

        /// <summary>
        /// Gets the number of characters.
        /// </summary>
        public abstract int Length { get; }

        /// <summary>
        /// Gets the number of line starts after position 0, so the number of lines minus one.
        /// </summary>
        public abstract int LineBreakCount { get; }

        /// <summary>
        /// Gets the height of the tree; a chunk has height 0.
        /// </summary>
        public abstract int Height { get; }

        /// <summary>
        /// Gets the first character, or <c>\0</c> for the empty text.
        /// </summary>
        public abstract char FirstChar { get; }

        /// <summary>
        /// Gets the last character, or <c>\0</c> for the empty text.
        /// </summary>
        public abstract char LastChar { get; }

        /// <summary>
        /// Gets the number of lines.
        /// </summary>
        public int LineCount => LineBreakCount + 1;

        /// <summary>
        /// Gets a character.
        /// </summary>
        /// <param name="index">The position, from 0 to <see cref="Length"/> (exclusive).</param>
        /// <returns>The character.</returns>
        public abstract char this[int index] { get; }

        /// <summary>
        /// Creates a rope for a string.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The rope.</returns>
        public static TextRope Create(string text) {
            if (text.Length <= MaxLeafLength) {
                return text.Length == 0 ? Empty : new Leaf(text);
            }
            List<TextRope> leaves = new((text.Length / MaxLeafLength) + 1);
            for (int i = 0; i < text.Length; i += MaxLeafLength) {
                leaves.Add(new Leaf(text.Substring(i, Math.Min(MaxLeafLength, text.Length - i))));
            }
            return Build(leaves, 0, leaves.Count);
        }

        /// <summary>
        /// Creates a rope from the remaining characters of a reader.
        /// </summary>
        /// <param name="reader">The reader. It is read to its end but not disposed.</param>
        /// <param name="containsNullCharacter">Set to whether the text contains <c>\0</c>, which suggests binary content.</param>
        /// <returns>The rope.</returns>
        public static TextRope Create(TextReader reader, out bool containsNullCharacter) {
            List<TextRope> leaves = new();
            char[] buffer = new char[MaxLeafLength];
            containsNullCharacter = false;
            while (true) {
                int read = ReadBlock(reader, buffer);
                if (read == 0) {
                    break;
                }
                if (!containsNullCharacter && Array.IndexOf(buffer, '\0', 0, read) >= 0) {
                    containsNullCharacter = true;
                }
                leaves.Add(new Leaf(new string(buffer, 0, read)));
            }
            return leaves.Count == 0 ? Empty : Build(leaves, 0, leaves.Count);
        }

        /// <summary>
        /// Joins two ropes.
        /// </summary>
        /// <param name="left">The text that comes first.</param>
        /// <param name="right">The text that comes second.</param>
        /// <returns>The joined rope, kept balanced.</returns>
        public static TextRope Concat(TextRope left, TextRope right) {
            if (left.Length == 0) {
                return right;
            }
            if (right.Length == 0) {
                return left;
            }
            if ((left.Length + right.Length) <= MaxLeafLength) {
                return new Leaf(left.GetText() + right.GetText());
            }
            int hl = left.Height;
            int hr = right.Height;
            if (hl > (hr + 1)) {
                Node n = (Node)left;
                return Balance(n.Left, Concat(n.Right, right));
            }
            if (hr > (hl + 1)) {
                Node n = (Node)right;
                return Balance(Concat(left, n.Left), n.Right);
            }
            return new Node(left, right);
        }

        /// <summary>
        /// Gets part of the text as a rope that shares the chunks of this one.
        /// </summary>
        /// <param name="start">The start position.</param>
        /// <param name="length">The number of characters.</param>
        /// <returns>The rope for that part.</returns>
        public TextRope Substring(int start, int length) {
            CheckRange(start, length);
            return length == 0 ? Empty : SubstringCore(start, start + length);
        }

        /// <summary>
        /// Replaces part of the text.
        /// </summary>
        /// <param name="start">The start of the replaced part.</param>
        /// <param name="length">The length of the replaced part.</param>
        /// <param name="replacement">The new text.</param>
        /// <returns>The new rope.</returns>
        public TextRope Replace(int start, int length, TextRope replacement) {
            CheckRange(start, length);
            TextRope before = Substring(0, start);
            TextRope after = Substring(start + length, Length - start - length);
            return Concat(Concat(before, replacement), after);
        }

        /// <summary>
        /// Gets the whole text as a string.
        /// </summary>
        /// <returns>The text.</returns>
        public string GetText() => GetText(0, Length);

        /// <summary>
        /// Gets part of the text as a string.
        /// </summary>
        /// <param name="start">The start position.</param>
        /// <param name="length">The number of characters.</param>
        /// <returns>The text.</returns>
        public string GetText(int start, int length) {
            CheckRange(start, length);
            if (length == 0) {
                return string.Empty;
            }
            if (this is Leaf leaf) {
                return start == 0 && length == leaf.Text.Length ? leaf.Text : leaf.Text.Substring(start, length);
            }
            return string.Create(length, (this, start), static (span, state) => state.Item1.CopyToCore(state.start, span));
        }

        /// <summary>
        /// Copies part of the text.
        /// </summary>
        /// <param name="start">The start position.</param>
        /// <param name="destination">Where to copy to. Its length is the number of characters copied.</param>
        public void CopyTo(int start, Span<char> destination) {
            CheckRange(start, destination.Length);
            if (destination.Length > 0) {
                CopyToCore(start, destination);
            }
        }

        /// <summary>
        /// Writes part of the text, chunk by chunk.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="start">The start position.</param>
        /// <param name="length">The number of characters.</param>
        public void Write(TextWriter writer, int start, int length) {
            CheckRange(start, length);
            if (length > 0) {
                foreach (ReadOnlyMemory<char> chunk in EnumerateChunks(start, length)) {
                    writer.Write(chunk.Span);
                }
            }
        }

        /// <summary>
        /// Writes part of the text, chunk by chunk.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="start">The start position.</param>
        /// <param name="length">The number of characters.</param>
        /// <param name="cancellationToken">Cancels the write between chunks.</param>
        /// <returns>A task that completes when the text is written.</returns>
        public async Task WriteAsync(TextWriter writer, int start, int length, CancellationToken cancellationToken) {
            CheckRange(start, length);
            if (length == 0) {
                return;
            }
            foreach (ReadOnlyMemory<char> chunk in EnumerateChunks(start, length)) {
                cancellationToken.ThrowIfCancellationRequested();
                await writer.WriteAsync(chunk, cancellationToken).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Enumerates the chunks covering part of the text, trimmed to that part.
        /// </summary>
        /// <param name="start">The start position.</param>
        /// <param name="length">The number of characters.</param>
        /// <returns>The chunks, in order.</returns>
        public IEnumerable<ReadOnlyMemory<char>> EnumerateChunks(int start, int length) {
            CheckRange(start, length);
            int end = start + length;
            Stack<(TextRope Rope, int Offset)> stack = new();
            stack.Push((this, 0));
            while (stack.Count > 0) {
                (TextRope rope, int offset) = stack.Pop();
                int ropeEnd = offset + rope.Length;
                if (ropeEnd <= start || offset >= end) {
                    continue;
                }
                if (rope is Node node) {
                    stack.Push((node.Right, offset + node.Left.Length));
                    stack.Push((node.Left, offset));
                    continue;
                }
                Leaf leaf = (Leaf)rope;
                int from = Math.Max(start, offset) - offset;
                int to = Math.Min(end, ropeEnd) - offset;
                yield return leaf.Text.AsMemory(from, to - from);
            }
        }

        /// <summary>
        /// Gets the line that contains a position.
        /// </summary>
        /// <param name="position">The position, from 0 to <see cref="Length"/> (inclusive).</param>
        /// <returns>The line number, starting at 0.</returns>
        public int GetLineNumberFromPosition(int position) {
            if (position < 0 || position > Length) {
                throw new ArgumentOutOfRangeException(nameof(position));
            }
            return CountLineStartsUpTo(position);
        }

        /// <summary>
        /// Gets where a line starts.
        /// </summary>
        /// <param name="lineNumber">The line number, from 0 to <see cref="LineBreakCount"/> (inclusive).</param>
        /// <returns>The position of the first character of the line.</returns>
        public int GetLineStart(int lineNumber) {
            if (lineNumber < 0 || lineNumber > LineBreakCount) {
                throw new ArgumentOutOfRangeException(nameof(lineNumber));
            }
            return lineNumber == 0 ? 0 : GetLineStartCore(lineNumber);
        }

        /// <summary>
        /// Gets the extent of a line.
        /// </summary>
        /// <param name="lineNumber">The line number.</param>
        /// <param name="start">Set to where the line starts.</param>
        /// <param name="length">Set to the length of the line, without its line break.</param>
        /// <param name="lineBreakLength">Set to the length of the line break: 0, 1 or 2.</param>
        public void GetLineExtent(int lineNumber, out int start, out int length, out int lineBreakLength) {
            start = GetLineStart(lineNumber);
            if (lineNumber == LineBreakCount) {
                length = Length - start;
                lineBreakLength = 0;
                return;
            }
            int next = GetLineStartCore(lineNumber + 1);
            lineBreakLength = (next - start) >= 2 && this[next - 1] == '\n' && this[next - 2] == '\r' ? 2 : 1;
            length = next - start - lineBreakLength;
        }

        private protected abstract int CountLineStartsUpTo(int position);

        private protected abstract int GetLineStartCore(int lineNumber);

        private protected abstract TextRope SubstringCore(int start, int end);

        private protected abstract void CopyToCore(int start, Span<char> destination);

        private void CheckRange(int start, int length) {
            if (start < 0 || start > Length) {
                throw new ArgumentOutOfRangeException(nameof(start));
            }
            if (length < 0 || length > (Length - start)) {
                throw new ArgumentOutOfRangeException(nameof(length));
            }
        }

        private static int ReadBlock(TextReader reader, char[] buffer) {
            int total = 0;
            while (total < buffer.Length) {
                int read = reader.Read(buffer, total, buffer.Length - total);
                if (read == 0) {
                    break;
                }
                total += read;
            }
            return total;
        }

        private static TextRope Build(List<TextRope> leaves, int from, int to) {
            int count = to - from;
            if (count == 1) {
                return leaves[from];
            }
            int middle = from + (count / 2);
            return new Node(Build(leaves, from, middle), Build(leaves, middle, to));
        }

        /// <summary>
        /// Makes a node of two ropes whose heights differ by at most 2, rotating it back into balance.
        /// </summary>
        private static TextRope Balance(TextRope left, TextRope right) {
            int hl = left.Height;
            int hr = right.Height;
            if (hl > (hr + 1)) {
                Node l = (Node)left;
                if (l.Left.Height >= l.Right.Height) {
                    return new Node(l.Left, new Node(l.Right, right));
                }
                Node lr = (Node)l.Right;
                return new Node(new Node(l.Left, lr.Left), new Node(lr.Right, right));
            }
            if (hr > (hl + 1)) {
                Node r = (Node)right;
                if (r.Right.Height >= r.Left.Height) {
                    return new Node(new Node(left, r.Left), r.Right);
                }
                Node rl = (Node)r.Left;
                return new Node(new Node(left, rl.Left), new Node(rl.Right, r.Right));
            }
            return new Node(left, right);
        }

        /// <summary>
        /// A chunk of text.
        /// </summary>
        private sealed class Leaf : TextRope {
            private readonly int[]? lineStarts;

            public Leaf(string text) {
                Text = text;
                lineStarts = LineBreaks.FindLineStarts(text);
            }

            public string Text { get; }

            public override int Length => Text.Length;

            public override int LineBreakCount => lineStarts?.Length ?? 0;

            public override int Height => 0;

            public override char FirstChar => Text.Length == 0 ? '\0' : Text[0];

            public override char LastChar => Text.Length == 0 ? '\0' : Text[Text.Length - 1];

            public override char this[int index] => Text[index];

            private protected override int CountLineStartsUpTo(int position) {
                if (lineStarts == null) {
                    return 0;
                }
                // The number of line starts that are <= position.
                int index = Array.BinarySearch(lineStarts, position);
                return index >= 0 ? index + 1 : ~index;
            }

            private protected override int GetLineStartCore(int lineNumber) => lineStarts![lineNumber - 1];

            private protected override TextRope SubstringCore(int start, int end) {
                return start == 0 && end == Text.Length ? this : new Leaf(Text.Substring(start, end - start));
            }

            private protected override void CopyToCore(int start, Span<char> destination) {
                Text.AsSpan(start, destination.Length).CopyTo(destination);
            }
        }

        /// <summary>
        /// Two ropes, one after the other.
        /// </summary>
        private sealed class Node : TextRope {
            public Node(TextRope left, TextRope right) {
                Left = left;
                Right = right;
                Length = left.Length + right.Length;
                Height = Math.Max(left.Height, right.Height) + 1;
                Joined = left.LastChar == '\r' && right.FirstChar == '\n';
                LineBreakCount = left.LineBreakCount + right.LineBreakCount - (Joined ? 1 : 0);
                FirstChar = left.FirstChar;
                LastChar = right.LastChar;
            }

            public TextRope Left { get; }

            public TextRope Right { get; }

            /// <summary>
            /// Gets whether a <c>\r\n</c> is split between <see cref="Left"/> and <see cref="Right"/>,
            /// so that the line break at the end of <see cref="Left"/> really ends in <see cref="Right"/>.
            /// </summary>
            public bool Joined { get; }

            public override int Length { get; }

            public override int LineBreakCount { get; }

            public override int Height { get; }

            public override char FirstChar { get; }

            public override char LastChar { get; }

            public override char this[int index] {
                get {
                    TextRope rope = this;
                    while (rope is Node node) {
                        if (index < node.Left.Length) {
                            rope = node.Left;
                        } else {
                            index -= node.Left.Length;
                            rope = node.Right;
                        }
                    }
                    return rope[index];
                }
            }

            private protected override int CountLineStartsUpTo(int position) {
                if (position < Left.Length) {
                    return Left.CountLineStartsUpTo(position);
                }
                // When Joined, the '\r' that ends Left and the '\n' that starts Right are one line
                // break, counted by both sides; its line starts after the '\n', inside Right.
                return Left.LineBreakCount + Right.CountLineStartsUpTo(position - Left.Length) - (Joined ? 1 : 0);
            }

            private protected override int GetLineStartCore(int lineNumber) {
                int leftCount = Left.LineBreakCount;
                if (lineNumber < leftCount || (lineNumber == leftCount && !Joined)) {
                    return Left.GetLineStartCore(lineNumber);
                }
                return Left.Length + Right.GetLineStartCore(lineNumber - leftCount + (Joined ? 1 : 0));
            }

            private protected override TextRope SubstringCore(int start, int end) {
                if (start == 0 && end == Length) {
                    return this;
                }
                int split = Left.Length;
                if (end <= split) {
                    return Left.SubstringCore(start, end);
                }
                if (start >= split) {
                    return Right.SubstringCore(start - split, end - split);
                }
                return Concat(Left.SubstringCore(start, split), Right.SubstringCore(0, end - split));
            }

            private protected override void CopyToCore(int start, Span<char> destination) {
                int split = Left.Length;
                int end = start + destination.Length;
                if (end <= split) {
                    Left.CopyToCore(start, destination);
                } else if (start >= split) {
                    Right.CopyToCore(start - split, destination);
                } else {
                    int leftPart = split - start;
                    Left.CopyToCore(start, destination.Slice(0, leftPart));
                    Right.CopyToCore(0, destination.Slice(leftPart));
                }
            }
        }
    }
}
