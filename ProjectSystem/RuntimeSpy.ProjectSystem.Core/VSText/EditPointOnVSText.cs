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
using System;
using System.Collections.Generic;
using System.Text;

namespace RuntimeSpy.ProjectSystem.Core.VSText {
    public class EditPointOnVSText : TextPointOnVSText, EditPoint {
        public EditPointOnVSText(SnapshotPoint sp, TextDocument parent, ITextView textView) : base(sp, parent, textView) {
        }

        public override EditPoint CreateEditPoint() => this;

        public void CharLeft(int Count = 1) {
            try {
                SnapshotPoint left = snapshotPoint.Subtract(Count);
                textView.Caret.MoveTo(left);
                snapshotPoint = left;
            } catch {
            }
        }

        public void CharRight(int Count = 1) {
            try {
                SnapshotPoint left = snapshotPoint.Add(Count);
                textView.Caret.MoveTo(left);
                snapshotPoint = left;
            } catch {
            }
        }

        public void EndOfLine() {
            ITextSnapshotLine line = snapshotPoint.GetContainingLine();
            textView.Caret.MoveTo(line.End);
        }

        public void StartOfLine() {
            ITextSnapshotLine line = snapshotPoint.GetContainingLine();
            textView.Caret.MoveTo(line.Start);
        }

        public void EndOfDocument() {
            textView.Caret.MoveTo(new SnapshotPoint(snapshotPoint.Snapshot, snapshotPoint.Snapshot.Length));
        }

        public void StartOfDocument() {
            textView.Caret.MoveTo(new SnapshotPoint(snapshotPoint.Snapshot, 0));
        }

        public void WordLeft(int Count = 1) => throw new NotImplementedException();
        public void WordRight(int Count = 1) => throw new NotImplementedException();
        public void LineUp(int Count = 1) => throw new NotImplementedException();
        public void LineDown(int Count = 1) => throw new NotImplementedException();

        public void MoveToPoint(TextPoint Point) {
            SnapshotPoint sp = new(snapshotPoint.Snapshot, Point.AbsoluteCharOffset);
            textView.Caret.MoveTo(sp);
        }

        public void MoveToLineAndOffset(int Line, int Offset) => throw new NotImplementedException();
        public void MoveToAbsoluteOffset(int Offset) => throw new NotImplementedException();
        public void SetBookmark() => throw new NotImplementedException();
        public void ClearBookmark() => throw new NotImplementedException();
        public bool NextBookmark() => throw new NotImplementedException();
        public bool PreviousBookmark() => throw new NotImplementedException();
        public void PadToColumn(int Column) => throw new NotImplementedException();

        public void Insert(string Text) {
            snapshotPoint.Snapshot.TextBuffer.Insert(snapshotPoint.Position, Text);
        }

        public void InsertFromFile(string File) => throw new NotImplementedException();
        public string GetText(object PointOrCount) => throw new NotImplementedException();
        public string GetLines(int Start, int ExclusiveEnd) => throw new NotImplementedException();
        public void Copy(object PointOrCount, bool Append = false) => throw new NotImplementedException();
        public void Cut(object PointOrCount, bool Append = false) => throw new NotImplementedException();
        public void Delete(object PointOrCount) => throw new NotImplementedException();
        public void Paste() => throw new NotImplementedException();
        public bool ReadOnly(object PointOrCount) => throw new NotImplementedException();
        public bool FindPattern(string Pattern, int vsFindOptionsValue, EditPoint EndPoint, ref TextRanges Tags) => throw new NotImplementedException();
        public bool ReplacePattern(TextPoint Point, string Pattern, string Replace, int vsFindOptionsValue, ref TextRanges Tags) => throw new NotImplementedException();
        public void Indent(TextPoint Point = null, int Count = 1) => throw new NotImplementedException();
        public void Unindent(TextPoint Point = null, int Count = 1) => throw new NotImplementedException();
        public void SmartFormat(TextPoint Point) => throw new NotImplementedException();
        public void OutlineSection(object PointOrCount) => throw new NotImplementedException();
        public void ReplaceText(object PointOrCount, string Text, int Flags) => throw new NotImplementedException();
        public void ChangeCase(object PointOrCount, vsCaseOptions How) => throw new NotImplementedException();
        public void DeleteWhitespace(vsWhitespaceOptions Direction = vsWhitespaceOptions.vsWhitespaceOptionsHorizontal) => throw new NotImplementedException();
        public CodeElement get_CodeElement(vsCMElement Scope) => throw new NotImplementedException();
        public bool FindPattern(string Pattern, int vsFindOptionsValue, ref EditPoint EndPoint, ref TextRanges Tags) => throw new NotImplementedException();
    }
}
