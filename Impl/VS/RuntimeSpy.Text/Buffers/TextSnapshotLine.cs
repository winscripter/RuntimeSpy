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

namespace RuntimeSpy.Text.Buffers {
    /// <summary>
    /// A line of a <see cref="TextSnapshot"/>.
    /// </summary>
    sealed class TextSnapshotLine : ITextSnapshotLine {
        readonly TextSnapshot snapshot;
        readonly int start;

        public TextSnapshotLine(TextSnapshot snapshot, int lineNumber, int start, int length, int lineBreakLength) {
            this.snapshot = snapshot;
            this.start = start;
            LineNumber = lineNumber;
            Length = length;
            LineBreakLength = lineBreakLength;
        }

        public ITextSnapshot Snapshot => snapshot;

        public SnapshotSpan Extent => new(snapshot, start, Length);

        public SnapshotSpan ExtentIncludingLineBreak => new(snapshot, start, LengthIncludingLineBreak);

        public int LineNumber { get; }

        public SnapshotPoint Start => new(snapshot, start);

        public int Length { get; }

        public int LengthIncludingLineBreak => Length + LineBreakLength;

        public SnapshotPoint End => new(snapshot, start + Length);

        public SnapshotPoint EndIncludingLineBreak => new(snapshot, start + LengthIncludingLineBreak);

        public int LineBreakLength { get; }

        public string GetText() => snapshot.GetText(start, Length);

        public string GetTextIncludingLineBreak() => snapshot.GetText(start, LengthIncludingLineBreak);

        public string GetLineBreakText() => snapshot.GetText(start + Length, LineBreakLength);

        public override string ToString() => GetText();
    }
}
