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
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Formatting;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace RuntimeSpy.Text.Editor {
    /// <summary>
    /// The lines a text view laid out: those in its viewport.
    /// </summary>
    sealed class TextViewLineCollection : ITextViewLineCollection {
        readonly TextViewBase view;
        readonly List<TextViewLine> lines;
        readonly int generation;

        public TextViewLineCollection(TextViewBase view, List<TextViewLine> lines, int generation) {
            this.view = view;
            this.lines = lines;
            this.generation = generation;
        }

        public int Count => lines.Count;

        public bool IsReadOnly => true;

        public ITextViewLine this[int index] {
            get => lines[index];
            set => throw new NotSupportedException();
        }

        public ITextViewLine FirstVisibleLine => lines.FirstOrDefault(l => l.VisibilityState != VisibilityState.Hidden) ?? lines[0];

        public ITextViewLine LastVisibleLine => lines.LastOrDefault(l => l.VisibilityState != VisibilityState.Hidden) ?? lines[lines.Count - 1];

        public SnapshotSpan FormattedSpan => new(lines[0].Start, lines[lines.Count - 1].EndIncludingLineBreak);

        public bool IsValid => !view.IsClosed && generation == view.LayoutGeneration;

        internal IReadOnlyList<TextViewLine> Lines => lines;

        public bool ContainsBufferPosition(SnapshotPoint bufferPosition) => Find(bufferPosition) != null;

        public bool IntersectsBufferSpan(SnapshotSpan bufferSpan) => lines.Any(l => l.IntersectsBufferSpan(bufferSpan));

        public ITextViewLine? GetTextViewLineContainingBufferPosition(SnapshotPoint bufferPosition) => Find(bufferPosition);

        public ITextViewLine? GetTextViewLineContainingYCoordinate(double y) => lines.FirstOrDefault(l => y >= l.Top && y < l.Bottom);

        public Collection<ITextViewLine> GetTextViewLinesIntersectingSpan(SnapshotSpan bufferSpan) {
            return new Collection<ITextViewLine>(lines.Where(l => l.IntersectsBufferSpan(bufferSpan)).Cast<ITextViewLine>().ToList());
        }

        public TextBounds GetCharacterBounds(SnapshotPoint bufferPosition) {
            TextViewLine line = Find(bufferPosition) ?? throw new ArgumentOutOfRangeException(nameof(bufferPosition), "The position is not on a formatted line.");
            return line.GetCharacterBounds(bufferPosition);
        }

        public Collection<TextBounds> GetNormalizedTextBounds(SnapshotSpan bufferSpan) {
            Collection<TextBounds> result = new();
            foreach (TextViewLine line in lines) {
                foreach (TextBounds bounds in line.GetNormalizedTextBounds(bufferSpan)) {
                    result.Add(bounds);
                }
            }
            return result;
        }

        public SnapshotSpan GetTextElementSpan(SnapshotPoint bufferPosition) => view.GetTextElementSpan(bufferPosition);

        public int GetIndexOfTextLine(ITextViewLine textLine) => textLine is TextViewLine line ? lines.IndexOf(line) : -1;

        public int IndexOf(ITextViewLine item) => GetIndexOfTextLine(item);

        public bool Contains(ITextViewLine item) => IndexOf(item) >= 0;

        public void CopyTo(ITextViewLine[] array, int arrayIndex) {
            for (int i = 0; i < lines.Count; i++) {
                array[arrayIndex + i] = lines[i];
            }
        }

        public IEnumerator<ITextViewLine> GetEnumerator() => lines.Cast<ITextViewLine>().GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        void IList<ITextViewLine>.Insert(int index, ITextViewLine item) => throw new NotSupportedException();

        void IList<ITextViewLine>.RemoveAt(int index) => throw new NotSupportedException();

        void ICollection<ITextViewLine>.Add(ITextViewLine item) => throw new NotSupportedException();

        void ICollection<ITextViewLine>.Clear() => throw new NotSupportedException();

        bool ICollection<ITextViewLine>.Remove(ITextViewLine item) => throw new NotSupportedException();

        TextViewLine? Find(SnapshotPoint position) {
            if (!ReferenceEquals(position.Snapshot, view.TextSnapshot)) {
                return null;
            }
            foreach (TextViewLine line in lines) {
                if (line.ContainsBufferPosition(position)) {
                    return line;
                }
            }
            return null;
        }
    }
}
