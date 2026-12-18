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

using EnvDTE;
using Microsoft.VisualStudio.Text;
using RuntimeSpy.ProjectSystem.Core.VSText;
using Xunit;
using Zio;
using Zio.FileSystems;

namespace RuntimeSpy.ProjectSystem.Core.Tests {
    public class EditPointTests {
        static EditPoint At(TestTextBuffer buffer, int position, VSTextServices? services = null) {
            return new EditPointOnVSText(new SnapshotPoint(buffer.CurrentSnapshot, position), TextDocumentProxy.Create(), null, services);
        }

        #region Positions

        [Fact]
        public void Positions_AreOneBased_AndCountCrLfAsOneCharacter() {
            TestTextBuffer buffer = new("ab\r\ncd\r\nef");
            EditPoint point = At(buffer, 5);     // after "ab\r\nc"

            Assert.Equal(2, point.Line);
            Assert.Equal(2, point.LineCharOffset);
            Assert.Equal(5, point.AbsoluteCharOffset);     // a b \n c | -> 4 characters before it
            Assert.Equal(2, point.LineLength);
        }

        [Fact]
        public void MoveToAbsoluteOffset_IsTheInverseOfAbsoluteCharOffset() {
            TestTextBuffer buffer = new("ab\r\ncd\r\nef");
            EditPoint point = At(buffer, 0);

            for (int offset = 1; offset <= 9; offset++) {
                point.MoveToAbsoluteOffset(offset);
                Assert.Equal(offset, point.AbsoluteCharOffset);
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => point.MoveToAbsoluteOffset(10));
        }

        [Fact]
        public void CharRight_StepsOverACrLfAtOnce_AndStopsAtTheEnd() {
            TestTextBuffer buffer = new("a\r\nb");
            EditPoint point = At(buffer, 1);

            point.CharRight();
            Assert.Equal(2, point.Line);
            Assert.True(point.AtStartOfLine);

            point.CharRight(10);
            Assert.True(point.AtEndOfDocument);

            point.CharLeft(2);
            Assert.Equal(1, point.Line);
            Assert.True(point.AtEndOfLine);
        }

        [Fact]
        public void Comparisons_FollowTheDocumentOrder() {
            TestTextBuffer buffer = new("hello");
            EditPoint early = At(buffer, 1);
            EditPoint late = At(buffer, 4);

            Assert.True(early.LessThan(late));
            Assert.True(late.GreaterThan(early));
            Assert.False(early.GreaterThan(late));
            Assert.True(early.EqualTo(At(buffer, 1)));
        }

        [Fact]
        public void DisplayColumn_ExpandsTabs() {
            TestTextBuffer buffer = new("\tx");
            Assert.Equal(5, At(buffer, 1).DisplayColumn);
            Assert.Equal(2, At(buffer, 1).LineCharOffset);
        }

        [Fact]
        public void LineDown_KeepsTheOffsetWhenItFits() {
            TestTextBuffer buffer = new("abcdef\nxy\nlonger line");
            EditPoint point = At(buffer, 4);

            point.LineDown();
            Assert.Equal(2, point.Line);
            Assert.Equal(3, point.LineCharOffset);     // clamped to the end of "xy"

            point.LineDown(5);
            Assert.Equal(3, point.Line);
            point.LineUp(9);
            Assert.Equal(1, point.Line);
        }

        [Fact]
        public void WordRightAndLeft_MoveBetweenWordStarts() {
            TestTextBuffer buffer = new("int foo = bar;");
            EditPoint point = At(buffer, 0);

            point.WordRight();
            Assert.Equal(5, point.LineCharOffset);    // foo
            point.WordRight(2);
            Assert.Equal(11, point.LineCharOffset);   // bar
            point.WordLeft();
            Assert.Equal(9, point.LineCharOffset);    // =
        }

        [Fact]
        public void MoveToLineAndOffset_ValidatesItsArguments() {
            TestTextBuffer buffer = new("one\ntwo");
            EditPoint point = At(buffer, 0);

            point.MoveToLineAndOffset(2, 4);
            Assert.True(point.AtEndOfDocument);
            Assert.Throws<ArgumentOutOfRangeException>(() => point.MoveToLineAndOffset(3, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => point.MoveToLineAndOffset(1, 5));
        }

        #endregion

        #region Editing

        [Fact]
        public void Insert_PutsThePointAfterTheText_AndOtherPointsFollow() {
            TestTextBuffer buffer = new("hello world");
            EditPoint writer = At(buffer, 5);
            EditPoint after = At(buffer, 6);
            EditPoint before = At(buffer, 2);

            writer.Insert(",");

            Assert.Equal("hello, world", buffer.Text);
            Assert.Equal(7, writer.AbsoluteCharOffset);
            Assert.Equal(8, after.AbsoluteCharOffset);
            Assert.Equal(3, before.AbsoluteCharOffset);
        }

        [Fact]
        public void GetTextAndDelete_WorkWithCountsAndPoints() {
            TestTextBuffer buffer = new("one\r\ntwo");
            EditPoint point = At(buffer, 0);

            Assert.Equal("one\r\nt", point.GetText(5));
            Assert.Equal("one", point.GetText(At(buffer, 3)));
            Assert.Equal("one\r\ntwo", point.GetLines(1, 3));

            point.CharRight(3);
            point.Delete(1);
            Assert.Equal("onetwo", buffer.Text);
        }

        [Fact]
        public void ReplaceText_NormalizesNewlinesToTheBuffers() {
            TestTextBuffer buffer = new("a\r\nb");
            EditPoint point = At(buffer, 3);

            point.ReplaceText(1, "x\ny", (int)vsEPReplaceTextOptions.vsEPReplaceTextNormalizeNewlines);

            Assert.Equal("a\r\nx\r\ny", buffer.Text);
        }

        [Fact]
        public void ChangeCase_CapitalizesEachWord() {
            TestTextBuffer buffer = new("hello big world");
            At(buffer, 0).ChangeCase(15, vsCaseOptions.vsCaseOptionsCapitalize);
            Assert.Equal("Hello Big World", buffer.Text);
        }

        [Fact]
        public void IndentAndUnindent_SkipBlankLines() {
            TestTextBuffer buffer = new("a\n\nb");
            EditPoint start = At(buffer, 0);
            EditPoint end = At(buffer, 3);

            start.Indent(end, 1);
            Assert.Equal("    a\n\n    b", buffer.Text);

            start.Unindent(end, 1);
            Assert.Equal("a\n\nb", buffer.Text);
        }

        [Fact]
        public void PadToColumn_InsertsSpacesUpToTheColumn() {
            TestTextBuffer buffer = new("ab");
            EditPoint point = At(buffer, 2);

            point.PadToColumn(6);

            Assert.Equal("ab   ", buffer.Text);
            Assert.Equal(6, point.DisplayColumn);
        }

        [Fact]
        public void DeleteWhitespace_HorizontalAndVertical() {
            TestTextBuffer buffer = new("a   b\n\n\nc");
            At(buffer, 2).DeleteWhitespace(vsWhitespaceOptions.vsWhitespaceOptionsHorizontal);
            Assert.Equal("ab\n\n\nc", buffer.Text);

            At(buffer, 0).DeleteWhitespace(vsWhitespaceOptions.vsWhitespaceOptionsVertical);
            Assert.Equal("ab\nc", buffer.Text);
        }

        [Fact]
        public void InsertFromFile_ReadsTheIdeFileSystem() {
            MemoryFileSystem fs = new();
            fs.WriteAllText("/snippet.txt", "xyz");
            TestTextBuffer buffer = new("ab");

            At(buffer, 1, new VSTextServices { FileSystem = fs }).InsertFromFile("/snippet.txt");

            Assert.Equal("axyzb", buffer.Text);
            Assert.Throws<NotSupportedException>(() => At(buffer, 0).InsertFromFile("/snippet.txt"));
        }

        #endregion

        #region Clipboard, find, bookmarks

        [Fact]
        public void CutAndPaste_GoThroughTheClipboard() {
            TestClipboard clipboard = new();
            VSTextServices services = new() { Clipboard = clipboard };
            TestTextBuffer buffer = new("cut me|");
            EditPoint point = At(buffer, 0, services);

            point.Cut(6);
            point.EndOfDocument();
            point.Paste();

            Assert.Equal("|cut me", buffer.Text);
            Assert.Throws<NotSupportedException>(() => At(buffer, 0).Copy(1));
        }

        [Fact]
        public void FindPattern_MovesToTheMatchAndReturnsGroups() {
            TestTextBuffer buffer = new("int x = 42;\nint y = 7;");
            EditPoint point = At(buffer, 0);
            EditPoint endPoint = null!;
            TextRanges tags = null!;

            bool found = point.FindPattern(@"y = (\d+)", (int)vsFindOptions.vsFindOptionsRegularExpression, ref endPoint, ref tags);

            Assert.True(found);
            Assert.Equal(2, point.Line);
            Assert.Equal("y = 7", point.GetText(endPoint));
            Assert.Equal(1, tags.Count);
            Assert.Equal("7", tags.Item(1).StartPoint.GetText(tags.Item(1).EndPoint));
        }

        [Fact]
        public void FindPattern_RespectsCaseAndWholeWord() {
            TestTextBuffer buffer = new("Foo food foo");
            EditPoint point = At(buffer, 0);
            EditPoint endPoint = null!;
            TextRanges tags = null!;
            int options = (int)(vsFindOptions.vsFindOptionsMatchCase | vsFindOptions.vsFindOptionsMatchWholeWord);

            Assert.True(point.FindPattern("foo", options, ref endPoint, ref tags));
            Assert.Equal(10, point.LineCharOffset);
            Assert.False(At(buffer, 0).FindPattern("FOOD", (int)vsFindOptions.vsFindOptionsMatchCase, ref endPoint, ref tags));
        }

        [Fact]
        public void ReplacePattern_ReplacesEveryMatchInTheRange() {
            TestTextBuffer buffer = new("a1 b2 c3");
            EditPoint start = At(buffer, 0);
            TextRanges tags = null!;

            bool replaced = start.ReplacePattern(At(buffer, 5), @"(\w)(\d)", "$2$1", (int)vsFindOptions.vsFindOptionsRegularExpression, ref tags);

            Assert.True(replaced);
            Assert.Equal("1a 2b c3", buffer.Text);
            Assert.Equal("2b", tags.Item(1).StartPoint.GetText(tags.Item(1).EndPoint));
        }

        [Fact]
        public void Bookmarks_AreSharedByTheBuffersEditPoints() {
            TestTextBuffer buffer = new("1\n2\n3\n4");
            At(buffer, 2).SetBookmark();     // line 2
            At(buffer, 6).SetBookmark();     // line 4
            EditPoint point = At(buffer, 0);

            Assert.True(point.NextBookmark());
            Assert.Equal(2, point.Line);
            Assert.True(point.NextBookmark());
            Assert.Equal(4, point.Line);
            Assert.False(point.NextBookmark());
            Assert.True(point.PreviousBookmark());
            Assert.Equal(2, point.Line);

            point.ClearBookmark();
            point.StartOfDocument();
            Assert.True(point.NextBookmark());
            Assert.Equal(4, point.Line);
        }

        [Fact]
        public void ReadOnly_ReportsReadOnlyRegions() {
            TestTextBuffer buffer = new("abc");
            buffer.ReadOnlyPositions.Add(1);

            Assert.True(At(buffer, 0).ReadOnly(2));
            Assert.False(At(buffer, 2).ReadOnly(1));
        }

        #endregion
    }
}
