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
using Microsoft.VisualStudio.Text.Editor;
using RuntimeSpy.ProjectSystem.Core.Utils;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core.VSText {
    /// <summary>
    /// <para>
    ///   An EnvDTE <see cref="EditPoint"/> over a Microsoft.VisualStudio.Text buffer: a text point that can
    ///   move and edit the buffer. Like in Visual Studio, it is independent of the caret and the selection;
    ///   moving it or editing through it never moves the caret or scrolls the view.
    /// </para>
    /// <para>
    ///   Members that take a PointOrCount accept a <see cref="TextPoint"/> (the other end of the range) or an
    ///   int (a number of characters from the point; negative goes backwards).
    /// </para>
    /// </summary>
    public class EditPointOnVSText : TextPointOnVSText, EditPoint {
        /// <summary>
        /// Creates an edit point.
        /// </summary>
        /// <param name="sp">The position.</param>
        /// <param name="parent">The document.</param>
        /// <param name="textView">The view showing the buffer, or null. Used for the editor options.</param>
        /// <param name="services">Optional services: clipboard, file system and smart indentation.</param>
        public EditPointOnVSText(SnapshotPoint sp, TextDocument parent, ITextView? textView, VSTextServices? services = null) : base(sp, parent, textView, services) {
        }

        public override EditPoint CreateEditPoint() => new EditPointOnVSText(Point, Parent, TextView, Services);

        #region Moving

        public void CharLeft(int Count = 1) => Point = Advance(Point, -Count);

        public void CharRight(int Count = 1) => Point = Advance(Point, Count);

        public void StartOfLine() => Point = Point.GetContainingLine().Start;

        public void EndOfLine() => Point = Point.GetContainingLine().End;

        public void StartOfDocument() => Point = new SnapshotPoint(Buffer.CurrentSnapshot, 0);

        public void EndOfDocument() => Point = new SnapshotPoint(Buffer.CurrentSnapshot, Buffer.CurrentSnapshot.Length);

        /// <summary>
        /// Moves up, keeping the character offset in the line when the target line is long enough.
        /// </summary>
        /// <param name="Count">The number of lines. The point stops at the first line.</param>
        public void LineUp(int Count = 1) => MoveLines(-Count);

        /// <summary>
        /// Moves down, keeping the character offset in the line when the target line is long enough.
        /// </summary>
        /// <param name="Count">The number of lines. The point stops at the last line.</param>
        public void LineDown(int Count = 1) => MoveLines(Count);

        void MoveLines(int delta) {
            SnapshotPoint point = Point;
            ITextSnapshotLine line = point.GetContainingLine();
            int column = point.Position - line.Start.Position;
            int target = Math.Clamp(line.LineNumber + delta, 0, point.Snapshot.LineCount - 1);
            ITextSnapshotLine targetLine = point.Snapshot.GetLineFromLineNumber(target);
            Point = new SnapshotPoint(point.Snapshot, targetLine.Start.Position + Math.Min(column, targetLine.Length));
        }

        /// <summary>
        /// Moves to the start of the next word, like Ctrl+Right: past the rest of the current word (or run of
        /// punctuation), then past white space.
        /// </summary>
        /// <param name="Count">The number of words.</param>
        public void WordRight(int Count = 1) {
            SnapshotPoint point = Point;
            ITextSnapshot snapshot = point.Snapshot;
            int position = point.Position;
            for (int i = 0; i < Count && position < snapshot.Length; i++) {
                CharKind kind = KindOf(snapshot[position]);
                if (kind == CharKind.LineBreak) {
                    position = Advance(new SnapshotPoint(snapshot, position), 1).Position;
                } else {
                    while (position < snapshot.Length && kind != CharKind.Space && KindOf(snapshot[position]) == kind) {
                        position++;
                    }
                }
                while (position < snapshot.Length && KindOf(snapshot[position]) == CharKind.Space) {
                    position++;
                }
            }
            Point = new SnapshotPoint(snapshot, position);
        }

        /// <summary>
        /// Moves to the start of the previous word, like Ctrl+Left.
        /// </summary>
        /// <param name="Count">The number of words.</param>
        public void WordLeft(int Count = 1) {
            SnapshotPoint point = Point;
            ITextSnapshot snapshot = point.Snapshot;
            int position = point.Position;
            for (int i = 0; i < Count && position > 0; i++) {
                while (position > 0 && KindOf(snapshot[position - 1]) == CharKind.Space) {
                    position--;
                }
                if (position > 0 && KindOf(snapshot[position - 1]) == CharKind.LineBreak) {
                    position = Advance(new SnapshotPoint(snapshot, position), -1).Position;
                    continue;
                }
                CharKind kind = position > 0 ? KindOf(snapshot[position - 1]) : CharKind.Space;
                while (position > 0 && KindOf(snapshot[position - 1]) == kind) {
                    position--;
                }
            }
            Point = new SnapshotPoint(snapshot, position);
        }

        enum CharKind { Word, Space, LineBreak, Punctuation }

        static CharKind KindOf(char c) {
            if (c == '\r' || c == '\n') {
                return CharKind.LineBreak;
            }
            if (char.IsWhiteSpace(c)) {
                return CharKind.Space;
            }
            return char.IsLetterOrDigit(c) || c == '_' ? CharKind.Word : CharKind.Punctuation;
        }

        public void MoveToPoint(TextPoint Point) => this.Point = ToSnapshotPoint(Point);

        /// <summary>
        /// Moves to a line and a character offset in it, both 1-based.
        /// </summary>
        /// <param name="Line">The line.</param>
        /// <param name="Offset">The character offset; 1 is the start of the line, the line length plus one is its end.</param>
        /// <exception cref="ArgumentOutOfRangeException">The line or offset is outside the document.</exception>
        public void MoveToLineAndOffset(int Line, int Offset) {
            ITextSnapshot snapshot = Buffer.CurrentSnapshot;
            if (Line < 1 || Line > snapshot.LineCount) {
                throw new ArgumentOutOfRangeException(nameof(Line));
            }
            ITextSnapshotLine line = snapshot.GetLineFromLineNumber(Line - 1);
            if (Offset < 1 || Offset > line.Length + 1) {
                throw new ArgumentOutOfRangeException(nameof(Offset));
            }
            Point = new SnapshotPoint(snapshot, line.Start.Position + Offset - 1);
        }

        /// <summary>
        /// Moves to a 1-based offset from the start of the document; line breaks count as one character.
        /// </summary>
        /// <param name="Offset">The offset.</param>
        public void MoveToAbsoluteOffset(int Offset) => Point = FromDteOffset(Buffer.CurrentSnapshot, Offset);

        #endregion

        #region Bookmarks

        public void SetBookmark() => EditPointBookmarks.Of(Buffer).Set(Point);

        public void ClearBookmark() => EditPointBookmarks.Of(Buffer).Clear(Point);

        /// <summary>
        /// Moves to the start of the next bookmarked line.
        /// </summary>
        /// <returns>False if there is no bookmark after the current line; the point does not move then.</returns>
        public bool NextBookmark() {
            SnapshotPoint point = Point;
            foreach (int line in EditPointBookmarks.Of(Buffer).LineNumbers(point.Snapshot)) {
                if (line > point.GetContainingLineNumber()) {
                    Point = point.Snapshot.GetLineFromLineNumber(line).Start;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Moves to the start of the previous bookmarked line.
        /// </summary>
        /// <returns>False if there is no bookmark before the current line; the point does not move then.</returns>
        public bool PreviousBookmark() {
            SnapshotPoint point = Point;
            IReadOnlyList<int> lines = EditPointBookmarks.Of(Buffer).LineNumbers(point.Snapshot);
            for (int i = lines.Count - 1; i >= 0; i--) {
                if (lines[i] < point.GetContainingLineNumber()) {
                    Point = point.Snapshot.GetLineFromLineNumber(lines[i]).Start;
                    return true;
                }
            }
            return false;
        }

        #endregion

        #region Reading

        /// <summary>
        /// The span between the point and a TextPoint, or a number of characters from the point.
        /// </summary>
        /// <exception cref="ArgumentException"><paramref name="pointOrCount"/> is neither an int nor a TextPoint.</exception>
        SnapshotSpan GetSpan(object pointOrCount) {
            SnapshotPoint start = Point;
            SnapshotPoint end = pointOrCount switch {
                int count => Advance(start, count),
                TextPoint point => ToSnapshotPoint(point),
                _ => throw new ArgumentException("PointOrCount must be a TextPoint or an int", nameof(pointOrCount)),
            };
            return start <= end ? new SnapshotSpan(start, end) : new SnapshotSpan(end, start);
        }

        public string GetText(object PointOrCount) => GetSpan(PointOrCount).GetText();

        /// <summary>
        /// The text of lines <paramref name="Start"/> to <paramref name="ExclusiveEnd"/> - 1 (1-based), with the
        /// line breaks between them but not the one after the last line.
        /// </summary>
        /// <param name="Start">The first line.</param>
        /// <param name="ExclusiveEnd">The line after the last one.</param>
        /// <returns>The text.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The lines are outside the document, or <paramref name="ExclusiveEnd"/> is not after <paramref name="Start"/>.</exception>
        public string GetLines(int Start, int ExclusiveEnd) {
            ITextSnapshot snapshot = Buffer.CurrentSnapshot;
            if (Start < 1 || ExclusiveEnd <= Start || ExclusiveEnd > snapshot.LineCount + 1) {
                throw new ArgumentOutOfRangeException(nameof(Start));
            }
            SnapshotPoint from = snapshot.GetLineFromLineNumber(Start - 1).Start;
            SnapshotPoint to = snapshot.GetLineFromLineNumber(ExclusiveEnd - 2).End;
            return new SnapshotSpan(from, to).GetText();
        }

        public bool ReadOnly(object PointOrCount) => Buffer.IsReadOnly(GetSpan(PointOrCount).Span);

        #endregion

        #region Editing

        /// <summary>
        /// Inserts text at the point. The point ends up after the inserted text.
        /// </summary>
        /// <param name="Text">The text.</param>
        public void Insert(string Text) {
            int position = Point.Position;
            ITextSnapshot after = Buffer.Insert(position, Text ?? string.Empty);
            Point = new SnapshotPoint(after, position + (Text?.Length ?? 0));
        }

        /// <summary>
        /// Inserts the contents of a file at the point.
        /// </summary>
        /// <param name="File">The full path of the file, in the IDE's file system.</param>
        /// <exception cref="NotSupportedException">The edit point was made without a file system.</exception>
        public void InsertFromFile(string File) {
            IFileSystem fileSystem = Services.FileSystem ?? throw new NotSupportedException("This edit point has no file system to read from");
            Insert(fileSystem.ReadAllText(SolutionPaths.ToUPath(File)));
        }

        /// <summary>
        /// Deletes the range; the point ends up where the range started.
        /// </summary>
        /// <param name="PointOrCount">The other end of the range.</param>
        public void Delete(object PointOrCount) {
            SnapshotSpan span = GetSpan(PointOrCount);
            ITextSnapshot after = Buffer.Delete(span.Span);
            Point = new SnapshotPoint(after, span.Start.Position);
        }

        /// <summary>
        /// Replaces the range with <paramref name="Text"/>; the point ends up where the range started.
        /// </summary>
        /// <param name="PointOrCount">The other end of the range.</param>
        /// <param name="Text">The new text.</param>
        /// <param name="Flags">
        /// vsEPReplaceTextOptions: NormalizeNewlines turns line breaks into the buffer's own, TabsSpaces turns
        /// leading white space into tabs or spaces as the editor options say, Autoformat smart-formats the
        /// result. KeepMarkers is not needed: markers follow edits anyway.
        /// </param>
        public void ReplaceText(object PointOrCount, string Text, int Flags) {
            SnapshotSpan span = GetSpan(PointOrCount);
            string text = Text ?? string.Empty;
            if ((Flags & (int)vsEPReplaceTextOptions.vsEPReplaceTextNormalizeNewlines) != 0) {
                text = Regex.Replace(text, "\r\n|\r|\n", NewLine);
            }
            if ((Flags & (int)vsEPReplaceTextOptions.vsEPReplaceTextTabsSpaces) != 0) {
                text = ConvertLeadingWhitespace(text);
            }
            ITextSnapshot after = Buffer.Replace(span.Span, text);
            Point = new SnapshotPoint(after, span.Start.Position);
            if ((Flags & (int)vsEPReplaceTextOptions.vsEPReplaceTextAutoformat) != 0) {
                FormatLines(span.Start.Position, span.Start.Position + text.Length);
            }
        }

        string NewLine {
            get {
                ITextSnapshot snapshot = Buffer.CurrentSnapshot;
                foreach (ITextSnapshotLine line in snapshot.Lines) {
                    if (line.LineBreakLength > 0) {
                        return line.GetLineBreakText();
                    }
                }
                return Environment.NewLine;
            }
        }

        string ConvertLeadingWhitespace(string text) {
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++) {
                int end = 0;
                int column = 0;
                while (end < lines[i].Length && (lines[i][end] == ' ' || lines[i][end] == '\t')) {
                    column = lines[i][end] == '\t' ? column + TabSize - column % TabSize : column + 1;
                    end++;
                }
                lines[i] = MakeIndentation(column) + lines[i].Substring(end);
            }
            return string.Join("\n", lines);
        }

        /// <summary>
        /// White space that reaches <paramref name="columns"/>, in tabs and spaces or spaces only, as the editor options say.
        /// </summary>
        string MakeIndentation(int columns, int startColumn = 0) {
            if (ConvertTabsToSpaces) {
                return new string(' ', Math.Max(0, columns - startColumn));
            }
            StringBuilder result = new();
            int column = startColumn;
            int tabSize = Math.Max(1, TabSize);
            while (column + tabSize - column % tabSize <= columns) {
                result.Append('\t');
                column += tabSize - column % tabSize;
            }
            result.Append(' ', Math.Max(0, columns - column));
            return result.ToString();
        }

        /// <summary>
        /// Inserts white space so the point reaches a display column. Nothing happens if it is already there or past it.
        /// </summary>
        /// <param name="Column">The 1-based display column.</param>
        public void PadToColumn(int Column) {
            int current = DisplayColumn - 1;
            int wanted = Column - 1;
            if (wanted > current) {
                Insert(MakeIndentation(wanted, current));
            }
        }

        /// <summary>
        /// Changes the case of the range.
        /// </summary>
        /// <param name="PointOrCount">The other end of the range.</param>
        /// <param name="How">Lowercase, uppercase, or capitalize (first letter of each word uppercase).</param>
        public void ChangeCase(object PointOrCount, vsCaseOptions How) {
            SnapshotSpan span = GetSpan(PointOrCount);
            string text = span.GetText();
            string changed = How switch {
                vsCaseOptions.vsCaseOptionsLowercase => text.ToLower(CultureInfo.CurrentCulture),
                vsCaseOptions.vsCaseOptionsUppercase => text.ToUpper(CultureInfo.CurrentCulture),
                vsCaseOptions.vsCaseOptionsCapitalize => Capitalize(text),
                _ => text,
            };
            if (changed != text) {
                SnapshotPoint point = Point;
                Buffer.Replace(span.Span, changed);
                Point = new SnapshotPoint(Buffer.CurrentSnapshot, point.Position);
            }

            static string Capitalize(string text) {
                char[] chars = text.ToCharArray();
                bool startOfWord = true;
                for (int i = 0; i < chars.Length; i++) {
                    if (char.IsLetterOrDigit(chars[i])) {
                        if (startOfWord) {
                            chars[i] = char.ToUpper(chars[i], CultureInfo.CurrentCulture);
                        }
                        startOfWord = false;
                    } else {
                        startOfWord = true;
                    }
                }
                return new string(chars);
            }
        }

        /// <summary>
        /// Deletes white space around the point.
        /// </summary>
        /// <param name="Direction">
        /// Horizontal deletes the spaces and tabs on both sides of the point on its line. Vertical deletes the
        /// blank lines around the point's line (and the line itself if it is blank).
        /// </param>
        public void DeleteWhitespace(vsWhitespaceOptions Direction = vsWhitespaceOptions.vsWhitespaceOptionsHorizontal) {
            SnapshotPoint point = Point;
            ITextSnapshot snapshot = point.Snapshot;
            if (Direction == vsWhitespaceOptions.vsWhitespaceOptionsHorizontal) {
                ITextSnapshotLine line = point.GetContainingLine();
                int start = point.Position;
                int end = point.Position;
                while (start > line.Start.Position && IsBlank(snapshot[start - 1])) {
                    start--;
                }
                while (end < line.End.Position && IsBlank(snapshot[end])) {
                    end++;
                }
                if (end > start) {
                    ITextSnapshot after = Buffer.Delete(Span.FromBounds(start, end));
                    Point = new SnapshotPoint(after, start);
                }
                return;
            }

            int current = point.GetContainingLineNumber();
            int first = current;
            int last = current;
            while (first > 0 && IsBlankLine(snapshot.GetLineFromLineNumber(first - 1))) {
                first--;
            }
            while (last < snapshot.LineCount - 1 && IsBlankLine(snapshot.GetLineFromLineNumber(last + 1))) {
                last++;
            }
            if (!IsBlankLine(snapshot.GetLineFromLineNumber(current))) {
                // Keep the current line; only the blank lines above and below it go.
                using ITextEdit edit = Buffer.CreateEdit();
                if (first < current) {
                    edit.Delete(Span.FromBounds(snapshot.GetLineFromLineNumber(first).Start.Position, snapshot.GetLineFromLineNumber(current).Start.Position));
                }
                if (last > current) {
                    edit.Delete(Span.FromBounds(snapshot.GetLineFromLineNumber(current).EndIncludingLineBreak.Position, snapshot.GetLineFromLineNumber(last).EndIncludingLineBreak.Position));
                }
                edit.Apply();
            } else {
                Buffer.Delete(Span.FromBounds(snapshot.GetLineFromLineNumber(first).Start.Position, snapshot.GetLineFromLineNumber(last).EndIncludingLineBreak.Position));
            }

            static bool IsBlank(char c) => c == ' ' || c == '\t';
            static bool IsBlankLine(ITextSnapshotLine line) => string.IsNullOrWhiteSpace(line.GetText());
        }

        #endregion

        #region Indenting and formatting

        IEnumerable<int> LinesTo(TextPoint? other) {
            int from = Point.GetContainingLineNumber();
            int to = other is null ? from : ToSnapshotPoint(other).GetContainingLineNumber();
            for (int i = Math.Min(from, to); i <= Math.Max(from, to); i++) {
                yield return i;
            }
        }

        /// <summary>
        /// Indents every non-blank line from the point's line to <paramref name="Point"/>'s line.
        /// </summary>
        /// <param name="Point">The other end, or null for the point's line only.</param>
        /// <param name="Count">The number of indent levels.</param>
        public void Indent(TextPoint? Point = null, int Count = 1) {
            ITextSnapshot snapshot = Buffer.CurrentSnapshot;
            using ITextEdit edit = Buffer.CreateEdit();
            foreach (int number in LinesTo(Point)) {
                ITextSnapshotLine line = snapshot.GetLineFromLineNumber(number);
                if (line.Length == 0 || string.IsNullOrWhiteSpace(line.GetText())) {
                    continue;
                }
                int current = LeadingColumns(line, out int whitespaceLength);
                edit.Replace(new Span(line.Start.Position, whitespaceLength), MakeIndentation(current + Count * IndentSize));
            }
            edit.Apply();
        }

        /// <summary>
        /// Removes up to <paramref name="Count"/> indent levels from every line from the point's line to
        /// <paramref name="Point"/>'s line.
        /// </summary>
        /// <param name="Point">The other end, or null for the point's line only.</param>
        /// <param name="Count">The number of indent levels.</param>
        public void Unindent(TextPoint? Point = null, int Count = 1) {
            ITextSnapshot snapshot = Buffer.CurrentSnapshot;
            using ITextEdit edit = Buffer.CreateEdit();
            foreach (int number in LinesTo(Point)) {
                ITextSnapshotLine line = snapshot.GetLineFromLineNumber(number);
                int current = LeadingColumns(line, out int whitespaceLength);
                if (whitespaceLength > 0) {
                    edit.Replace(new Span(line.Start.Position, whitespaceLength), MakeIndentation(Math.Max(0, current - Count * IndentSize)));
                }
            }
            edit.Apply();
        }

        int LeadingColumns(ITextSnapshotLine line, out int whitespaceLength) {
            whitespaceLength = 0;
            int column = 0;
            int tabSize = Math.Max(1, TabSize);
            for (int i = line.Start.Position; i < line.End.Position; i++) {
                char c = line.Snapshot[i];
                if (c == ' ') {
                    column++;
                } else if (c == '\t') {
                    column += tabSize - column % tabSize;
                } else {
                    break;
                }
                whitespaceLength++;
            }
            return column;
        }

        /// <summary>
        /// Re-indents the lines from the point's line to <paramref name="Point"/>'s line with the language's
        /// smart indentation. Without a smart indentation service (or a view), nothing changes, as in Visual
        /// Studio for languages that have no formatter.
        /// </summary>
        /// <param name="Point">The other end.</param>
        public void SmartFormat(TextPoint Point) {
            SnapshotPoint other = ToSnapshotPoint(Point);
            FormatLines(Math.Min(this.Point.Position, other.Position), Math.Max(this.Point.Position, other.Position));
        }

        void FormatLines(int start, int end) {
            if (Services.SmartIndentation is not { } smartIndentation || TextView is not { } view) {
                return;
            }
            ITextSnapshot snapshot = Buffer.CurrentSnapshot;
            int first = snapshot.GetLineNumberFromPosition(Math.Min(start, snapshot.Length));
            int last = snapshot.GetLineNumberFromPosition(Math.Min(end, snapshot.Length));
            for (int number = first; number <= last; number++) {
                ITextSnapshotLine line = Buffer.CurrentSnapshot.GetLineFromLineNumber(number);
                int? desired = smartIndentation.GetDesiredIndentation(view, line);
                if (desired is int columns) {
                    LeadingColumns(line, out int whitespaceLength);
                    Buffer.Replace(new Span(line.Start.Position, whitespaceLength), MakeIndentation(columns));
                }
            }
        }

        /// <summary>
        /// Not supported: collapsing an arbitrary range needs ad-hoc outlining regions, which the editor does
        /// not have.
        /// </summary>
        /// <param name="PointOrCount">The other end of the range.</param>
        /// <exception cref="NotSupportedException">Always.</exception>
        public void OutlineSection(object PointOrCount) => throw new NotSupportedException("The editor has no ad-hoc outlining regions to collapse a range with");

        #endregion

        #region Clipboard

        ITextClipboard Clipboard => Services.Clipboard ?? throw new NotSupportedException("This edit point has no clipboard");

        /// <summary>
        /// Copies the range to the clipboard.
        /// </summary>
        /// <param name="PointOrCount">The other end of the range.</param>
        /// <param name="Append">True to add the text to what the clipboard holds.</param>
        /// <exception cref="NotSupportedException">The edit point was made without a clipboard.</exception>
        public void Copy(object PointOrCount, bool Append = false) {
            ITextClipboard clipboard = Clipboard;
            string text = GetText(PointOrCount);
            clipboard.SetText(Append ? (clipboard.GetText() ?? string.Empty) + text : text);
        }

        /// <summary>
        /// Copies the range to the clipboard and deletes it.
        /// </summary>
        /// <param name="PointOrCount">The other end of the range.</param>
        /// <param name="Append">True to add the text to what the clipboard holds.</param>
        /// <exception cref="NotSupportedException">The edit point was made without a clipboard.</exception>
        public void Cut(object PointOrCount, bool Append = false) {
            Copy(PointOrCount, Append);
            Delete(PointOrCount);
        }

        /// <summary>
        /// Inserts the clipboard text at the point.
        /// </summary>
        /// <exception cref="NotSupportedException">The edit point was made without a clipboard.</exception>
        public void Paste() => Insert(Clipboard.GetText() ?? string.Empty);

        #endregion

        #region Find and replace

        /// <summary>
        /// Builds the regular expression for a pattern and vsFindOptions.
        /// </summary>
        static Regex MakeRegex(string pattern, int options) {
            string expression;
            if ((options & (int)vsFindOptions.vsFindOptionsRegularExpression) != 0) {
                expression = pattern;
            } else if ((options & (int)vsFindOptions.vsFindOptionsWildcards) != 0) {
                expression = Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".");
            } else {
                expression = Regex.Escape(pattern);
            }
            if ((options & (int)vsFindOptions.vsFindOptionsMatchWholeWord) != 0) {
                expression = "\\b(?:" + expression + ")\\b";
            }
            RegexOptions regexOptions = RegexOptions.Multiline;
            if ((options & (int)vsFindOptions.vsFindOptionsMatchCase) == 0) {
                regexOptions |= RegexOptions.IgnoreCase;
            }
            if ((options & (int)vsFindOptions.vsFindOptionsBackwards) != 0) {
                regexOptions |= RegexOptions.RightToLeft;
            }
            return new Regex(expression, regexOptions);
        }

        /// <summary>
        /// Finds a pattern from the point onwards (or backwards). When found, the point moves to the start of
        /// the match and <paramref name="EndPoint"/> to its end.
        /// </summary>
        /// <param name="Pattern">The text or regular expression (.NET syntax) to find.</param>
        /// <param name="vsFindOptionsValue">vsFindOptions: MatchCase, MatchWholeWord, RegularExpression, Wildcards, Backwards, FromStart.</param>
        /// <param name="EndPoint">Moved to the end of the match; created when null.</param>
        /// <param name="Tags">The tagged sub-expressions (regex groups) of the match.</param>
        /// <returns>True if found.</returns>
        public bool FindPattern(string Pattern, int vsFindOptionsValue, ref EditPoint EndPoint, ref TextRanges Tags) {
            Match? match = Find(Pattern, vsFindOptionsValue);
            if (match is null) {
                return false;
            }
            ITextSnapshot snapshot = Buffer.CurrentSnapshot;
            Point = new SnapshotPoint(snapshot, match.Index);
            SnapshotPoint end = new(snapshot, match.Index + match.Length);
            if (EndPoint is null) {
                EndPoint = new EditPointOnVSText(end, Parent, TextView, Services);
            } else {
                EndPoint.MoveToPoint(new TextPointOnVSText(end, Parent, TextView, Services));
            }
            Tags = MakeTags(snapshot, match);
            return true;
        }

        public bool FindPattern(string Pattern, int vsFindOptionsValue, EditPoint EndPoint, ref TextRanges Tags) {
            return FindPattern(Pattern, vsFindOptionsValue, ref EndPoint, ref Tags);
        }

        Match? Find(string pattern, int options) {
            Regex regex = MakeRegex(pattern, options);
            string text = Buffer.CurrentSnapshot.GetText();
            bool backwards = (options & (int)vsFindOptions.vsFindOptionsBackwards) != 0;
            int start = (options & (int)vsFindOptions.vsFindOptionsFromStart) != 0
                ? (backwards ? text.Length : 0)
                : Point.Position;
            Match match = regex.Match(text, start);
            return match.Success ? match : null;
        }

        TextRanges MakeTags(ITextSnapshot snapshot, Match match) {
            TextRangesOnVSText tags = new(Parent);
            for (int i = 1; i < match.Groups.Count; i++) {
                Group group = match.Groups[i];
                if (!group.Success) {
                    continue;
                }
                tags.Add(new TextRangeOnVSText(tags,
                    new EditPointOnVSText(new SnapshotPoint(snapshot, group.Index), Parent, TextView, Services),
                    new EditPointOnVSText(new SnapshotPoint(snapshot, group.Index + group.Length), Parent, TextView, Services)));
            }
            return tags;
        }

        /// <summary>
        /// Replaces every match of a pattern between the point and <paramref name="Point"/>.
        /// </summary>
        /// <param name="Point">The other end of the range.</param>
        /// <param name="Pattern">The text or regular expression (.NET syntax) to find.</param>
        /// <param name="Replace">The replacement; with a regular expression, $1 and friends refer to groups.</param>
        /// <param name="vsFindOptionsValue">vsFindOptions, as for FindPattern.</param>
        /// <param name="Tags">One range: the text that replaced the last match.</param>
        /// <returns>True if anything was replaced.</returns>
        public bool ReplacePattern(TextPoint Point, string Pattern, string Replace, int vsFindOptionsValue, ref TextRanges Tags) {
            SnapshotPoint start = this.Point;
            SnapshotPoint other = ToSnapshotPoint(Point);
            SnapshotSpan span = start <= other ? new SnapshotSpan(start, other) : new SnapshotSpan(other, start);
            Regex regex = MakeRegex(Pattern, vsFindOptionsValue & ~(int)vsFindOptions.vsFindOptionsBackwards);
            bool isRegex = (vsFindOptionsValue & (int)vsFindOptions.vsFindOptionsRegularExpression) != 0;

            string text = span.GetText();
            MatchCollection matches = regex.Matches(text);
            if (matches.Count == 0) {
                return false;
            }

            // Where the last replacement lands: its start moves by the length changes of the ones before it.
            int shift = 0;
            string lastReplacement = string.Empty;
            using (ITextEdit edit = Buffer.CreateEdit()) {
                for (int i = 0; i < matches.Count; i++) {
                    Match match = matches[i];
                    string replacement = isRegex ? match.Result(Replace ?? string.Empty) : Replace ?? string.Empty;
                    edit.Replace(new Span(span.Start.Position + match.Index, match.Length), replacement);
                    if (i < matches.Count - 1) {
                        shift += replacement.Length - match.Length;
                    } else {
                        lastReplacement = replacement;
                    }
                }
                edit.Apply();
            }

            // The tags cover the last replacement as a whole: the text of the groups no longer exists.
            Match last = matches[matches.Count - 1];
            ITextSnapshot snapshot = Buffer.CurrentSnapshot;
            int lastStart = span.Start.Position + last.Index + shift;
            TextRangesOnVSText tags = new(Parent);
            tags.Add(new TextRangeOnVSText(tags,
                new EditPointOnVSText(new SnapshotPoint(snapshot, lastStart), Parent, TextView, Services),
                new EditPointOnVSText(new SnapshotPoint(snapshot, lastStart + lastReplacement.Length), Parent, TextView, Services)));
            Tags = tags;
            return true;
        }

        #endregion
    }
}
