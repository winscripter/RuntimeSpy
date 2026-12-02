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

using RuntimeSpy.Text.Storage;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Xunit;

namespace RuntimeSpy.Text.Tests {
    public class TextRopeTests {
        const char NextLine = (char)0x0085;
        const char LineSeparator = (char)0x2028;
        const char ParagraphSeparator = (char)0x2029;

        static readonly char[] Alphabet = { 'a', 'b', ' ', '\r', '\n', '\r', '\n', NextLine, LineSeparator, ParagraphSeparator };

        [Fact]
        public void EmptyTextHasOneLine() {
            TextRope rope = TextRope.Empty;
            Assert.Equal(0, rope.Length);
            Assert.Equal(1, rope.LineCount);
            Assert.Equal(0, rope.GetLineStart(0));
            Assert.Equal(0, rope.GetLineNumberFromPosition(0));
        }

        [Theory]
        [InlineData("a\r\nb", 2)]
        [InlineData("a\n\rb", 3)]
        [InlineData("\r\r\n\n", 4)]
        [InlineData("x\r", 2)]
        public void CountsLineBreaksTheVisualStudioWay(string text, int lines) {
            Assert.Equal(lines, TextRope.Create(text).LineCount);
        }

        [Fact]
        public void CrLfSplitAcrossChunksCountsOnce() {
            // Chunks are 1024 characters, so the '\r' ends the first chunk and the '\n' starts the second.
            string text = new string('x', TextRope.MaxLeafLength - 1) + "\r\n" + "tail";
            TextRope rope = TextRope.Create(text);
            CheckAgainstModel(rope, text);
            Assert.Equal(2, rope.LineCount);
            Assert.Equal(TextRope.MaxLeafLength + 1, rope.GetLineStart(1));
            rope.GetLineExtent(0, out int start, out int length, out int breakLength);
            Assert.Equal(0, start);
            Assert.Equal(TextRope.MaxLeafLength - 1, length);
            Assert.Equal(2, breakLength);
        }

        [Fact]
        public void ConcatJoinsCrAndLf() {
            TextRope left = TextRope.Create(new string('a', 2000) + "\r");
            TextRope right = TextRope.Create("\n" + new string('b', 2000));
            TextRope joined = TextRope.Concat(left, right);
            CheckAgainstModel(joined, joined.GetText());
            Assert.Equal(2, joined.LineCount);
        }

        [Fact]
        public void RandomEditsMatchAStringModel() {
            Random random = new(12345);
            StringBuilder model = new(RandomText(random, 5000));
            TextRope rope = TextRope.Create(model.ToString());
            for (int i = 0; i < 300; i++) {
                int start = random.Next(model.Length + 1);
                int length = random.Next(Math.Min(200, model.Length - start) + 1);
                string inserted = RandomText(random, random.Next(i % 10 == 0 ? 3000 : 50));
                model.Remove(start, length).Insert(start, inserted);
                rope = rope.Replace(start, length, TextRope.Create(inserted));
                if (i % 25 == 0 || i == 299) {
                    CheckAgainstModel(rope, model.ToString());
                } else {
                    Assert.Equal(model.Length, rope.Length);
                }
            }
        }

        [Fact]
        public void SubstringSharesTextAndKeepsLines() {
            Random random = new(7);
            string text = RandomText(random, 8000);
            TextRope rope = TextRope.Create(text);
            for (int i = 0; i < 40; i++) {
                int start = random.Next(text.Length);
                int length = random.Next(text.Length - start + 1);
                CheckAgainstModel(rope.Substring(start, length), text.Substring(start, length));
            }
        }

        [Fact]
        public void TreeStaysBalanced() {
            TextRope rope = TextRope.Empty;
            for (int i = 0; i < 5000; i++) {
                rope = TextRope.Concat(rope, TextRope.Create(new string((char)('a' + (i % 26)), 300)));
            }
            // 1.5 million characters in chunks of up to 1024: an AVL tree of ~1500+ leaves is at most ~16 deep.
            Assert.True(rope.Height <= 20, "Height was " + rope.Height);
        }

        [Fact]
        public void ReaderAndWriterRoundTrip() {
            string text = RandomText(new Random(3), 10000);
            TextRope rope = TextRope.Create(new StringReader(text), out bool hasNull);
            Assert.False(hasNull);
            StringWriter writer = new();
            rope.Write(writer, 100, 5000);
            Assert.Equal(text.Substring(100, 5000), writer.ToString());
            Assert.True(TextRope.Create(new StringReader("a\0b"), out _).Length == 3);
            TextRope.Create(new StringReader("a\0b"), out bool foundNull);
            Assert.True(foundNull);
        }

        static string RandomText(Random random, int length) {
            char[] chars = new char[length];
            for (int i = 0; i < length; i++) {
                chars[i] = Alphabet[random.Next(Alphabet.Length)];
            }
            return new string(chars);
        }

        static bool IsBreak(char c) => c == '\r' || c == '\n' || c == NextLine || c == LineSeparator || c == ParagraphSeparator;

        static List<int> ModelLineStarts(string text) {
            List<int> starts = new() { 0 };
            for (int i = 0; i < text.Length; i++) {
                char c = text[i];
                if (c == '\r' && (i + 1) < text.Length && text[i + 1] == '\n') {
                    i++;
                    starts.Add(i + 1);
                } else if (IsBreak(c)) {
                    starts.Add(i + 1);
                }
            }
            return starts;
        }

        static void CheckAgainstModel(TextRope rope, string text) {
            Assert.Equal(text.Length, rope.Length);
            Assert.Equal(text, rope.GetText());
            List<int> starts = ModelLineStarts(text);
            Assert.Equal(starts.Count, rope.LineCount);
            for (int k = 0; k < starts.Count; k++) {
                Assert.Equal(starts[k], rope.GetLineStart(k));
                rope.GetLineExtent(k, out int start, out int length, out int breakLength);
                int end = (k + 1) < starts.Count ? starts[k + 1] : text.Length;
                int expectedBreak = (k + 1) == starts.Count ? 0 : (end - starts[k]) >= 2 && text[end - 1] == '\n' && text[end - 2] == '\r' ? 2 : 1;
                Assert.Equal(starts[k], start);
                Assert.Equal(expectedBreak, breakLength);
                Assert.Equal(end - starts[k] - expectedBreak, length);
            }
            int line = 0;
            for (int p = 0; p <= text.Length; p++) {
                while ((line + 1) < starts.Count && starts[line + 1] <= p) {
                    line++;
                }
                Assert.Equal(line, rope.GetLineNumberFromPosition(p));
                if (p < text.Length) {
                    Assert.Equal(text[p], rope[p]);
                }
            }
        }
    }
}
