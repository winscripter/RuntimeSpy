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
using Microsoft.VisualStudio.Text.Differencing;
using RuntimeSpy.Text.Differencing;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace RuntimeSpy.Text.Tests {
    public class DifferencingTests {
        readonly TestServices services = new();

        [Fact]
        public void FindsAKnownDifference() {
            IDifferenceCollection<char> result = new DifferenceService().DifferenceSequences("abcabba".ToList(), "cbabac".ToList());
            // The longest common subsequence of these classic inputs has length 4.
            Assert.Equal(4, result.MatchSequence.Count());
            CheckCovers(result, 7, 6);
        }

        [Fact]
        public void IdenticalAndEmptySequences() {
            DifferenceService service = new();
            Assert.Empty(service.DifferenceSequences(new[] { 1, 2, 3 }, new[] { 1, 2, 3 }).Differences);
            Difference added = Assert.Single(service.DifferenceSequences(new int[0], new[] { 1, 2 }).Differences);
            Assert.Equal(DifferenceType.Add, added.DifferenceType);
            Difference removed = Assert.Single(service.DifferenceSequences(new[] { 1, 2 }, new int[0]).Differences);
            Assert.Equal(DifferenceType.Remove, removed.DifferenceType);
        }

        [Fact]
        public void MatchesAreOptimalOnRandomInputs() {
            Random random = new(99);
            DifferenceService service = new();
            for (int i = 0; i < 500; i++) {
                char[] left = RandomSequence(random, random.Next(30));
                char[] right = RandomSequence(random, random.Next(30));
                IDifferenceCollection<char> result = service.DifferenceSequences(left, right);
                List<Tuple<int, int>> matches = result.MatchSequence.ToList();
                Assert.Equal(LcsLength(left, right), matches.Count);
                for (int m = 0; m < matches.Count; m++) {
                    Assert.Equal(left[matches[m].Item1], right[matches[m].Item2]);
                    if (m > 0) {
                        Assert.True(matches[m].Item1 > matches[m - 1].Item1 && matches[m].Item2 > matches[m - 1].Item2);
                    }
                }
                CheckCovers(result, left.Length, right.Length);
            }
        }

        [Fact]
        public void StoppingEarlyStillCoversEverything() {
            char[] left = RandomSequence(new Random(1), 200);
            char[] right = RandomSequence(new Random(2), 200);
            IDifferenceCollection<char> result = new DifferenceService().DifferenceSequences(left, right, (index, sequence, longest) => false);
            CheckCovers(result, left.Length, right.Length);
        }

        [Fact]
        public void LinesThenWords() {
            StringDifferenceOptions options = new(StringDifferenceTypes.Line | StringDifferenceTypes.Word, 0, false);
            IHierarchicalDifferenceCollection lines = new TextDifferencingService().DiffStrings("a b\nc\n", "a x\nc\n", options);
            Difference line = Assert.Single(lines.Differences);
            Assert.Equal(new Span(0, 1), line.Left);
            Assert.True(lines.HasContainedDifferences(0));
            IHierarchicalDifferenceCollection words = lines.GetContainedDifferences(0)!;
            Difference word = Assert.Single(words.Differences);
            Assert.Equal(new Span(2, 1), words.LeftDecomposition.GetSpanInOriginal(word.Left));
            Assert.Equal("x", words.RightDecomposition.Original.Substring(words.RightDecomposition.GetSpanInOriginal(word.Right).Start, 1));
        }

        [Fact]
        public void IgnoreTrimWhiteSpaceMatchesIndentedLines() {
            StringDifferenceOptions options = new(StringDifferenceTypes.Line, 0, true);
            IHierarchicalDifferenceCollection lines = new TextDifferencingService().DiffStrings("a\n  b\n", "a\nb  \n", options);
            Assert.Empty(lines.Differences);
        }

        [Theory]
        [InlineData(WordSplitBehavior.WhiteSpace, "foo.bar(1) x", new[] { "foo.bar(1)", " ", "x" })]
        [InlineData(WordSplitBehavior.WhiteSpaceAndPunctuation, "foo.bar(1)", new[] { "foo", ".", "bar", "(", "1", ")" })]
        [InlineData(WordSplitBehavior.CharacterClass, "ab12+=cd", new[] { "ab", "12", "+=", "cd" })]
        public void SplitsWords(WordSplitBehavior behavior, string text, string[] expected) {
            Assert.Equal(expected, TokenizedStringList.Words(text, new Span(0, text.Length), behavior));
        }

        [Fact]
        public void SnapshotSpansUseTheLineCallback() {
            ITextSnapshot left = services.CreateBuffer("one\ntwo\n").CurrentSnapshot;
            ITextSnapshot right = services.CreateBuffer("ONE\ntwo\n").CurrentSnapshot;
            StringDifferenceOptions options = new(StringDifferenceTypes.Line, 0, false);
            TextDifferencingService service = new();
            Assert.Single(service.DiffSnapshotSpans(new SnapshotSpan(left, 0, left.Length), new SnapshotSpan(right, 0, right.Length), options).Differences);
            IHierarchicalDifferenceCollection ignoringCase = service.DiffSnapshotSpans(
                new SnapshotSpan(left, 0, left.Length), new SnapshotSpan(right, 0, right.Length), options, line => line.GetText().ToUpperInvariant());
            Assert.Empty(ignoringCase.Differences);
        }

        [Fact]
        public void MinimalChangeKeepsUnchangedText() {
            ITextBuffer buffer = services.CreateBuffer("line one\nline two\nline three\n");
            int three = buffer.CurrentSnapshot.GetText().IndexOf("three", StringComparison.Ordinal);
            ITrackingPoint point = buffer.CurrentSnapshot.CreateTrackingPoint(three, PointTrackingMode.Negative);
            ITextSnapshot before = buffer.CurrentSnapshot;
            string replacement = "line one\nline 2\nline three\n";
            EditOptions minimal = new(true, new StringDifferenceOptions(StringDifferenceTypes.Line | StringDifferenceTypes.Word, 0, false));
            using (ITextEdit edit = buffer.CreateEdit(minimal, null, null)) {
                edit.Replace(new Span(0, before.Length), replacement);
                edit.Apply();
            }
            ITextSnapshot after = buffer.CurrentSnapshot;
            Assert.Equal(replacement, after.GetText());
            Assert.Equal(replacement.IndexOf("three", StringComparison.Ordinal), point.GetPosition(after));
            ITextChange change = Assert.Single(before.Version.Changes!);
            Assert.Equal("two", change.OldText);
            Assert.Equal("2", change.NewText);
        }

        static void CheckCovers<T>(IDifferenceCollection<T> result, int leftCount, int rightCount) {
            // Matches and differences alternate and cover both sequences without gaps.
            int left = 0;
            int right = 0;
            foreach (Difference d in result.Differences) {
                int matchedBefore = d.Left.Start - left;
                Assert.Equal(matchedBefore, d.Right.Start - right);
                Assert.True(matchedBefore >= 0);
                left = d.Left.End;
                right = d.Right.End;
            }
            Assert.Equal(leftCount - left, rightCount - right);
        }

        static char[] RandomSequence(Random random, int length) {
            char[] result = new char[length];
            for (int i = 0; i < length; i++) {
                result[i] = (char)('a' + random.Next(3));
            }
            return result;
        }

        static int LcsLength(char[] a, char[] b) {
            int[,] table = new int[a.Length + 1, b.Length + 1];
            for (int i = 1; i <= a.Length; i++) {
                for (int j = 1; j <= b.Length; j++) {
                    table[i, j] = a[i - 1] == b[j - 1] ? table[i - 1, j - 1] + 1 : Math.Max(table[i - 1, j], table[i, j - 1]);
                }
            }
            return table[a.Length, b.Length];
        }
    }
}
