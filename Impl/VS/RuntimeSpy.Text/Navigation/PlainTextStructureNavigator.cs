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
using Microsoft.VisualStudio.Text.Operations;
using Microsoft.VisualStudio.Utilities;
using System.Globalization;

namespace RuntimeSpy.Text.Navigation {
    /// <summary>
    /// Navigates text without a language: words, inside lines, inside the document.
    /// </summary>
    /// <remarks>
    /// A word is a run of letters, digits, combining marks and underscores; each other non-blank character
    /// is a word of its own. A run of white space, line breaks included, is an insignificant extent.
    /// </remarks>
    public sealed class PlainTextStructureNavigator : ITextStructureNavigator {
        /// <summary>
        /// Creates the navigator.
        /// </summary>
        /// <param name="contentType">The content type it navigates.</param>
        public PlainTextStructureNavigator(IContentType contentType) {
            ContentType = contentType;
        }

        /// <summary>
        /// Gets the content type the navigator navigates.
        /// </summary>
        public IContentType ContentType { get; }

        /// <summary>
        /// Gets the word at a position: the character at it, or before it at the end of the text.
        /// </summary>
        /// <param name="currentPosition">The position.</param>
        /// <returns>The word, or the run of white space; an empty, insignificant extent in an empty text.</returns>
        public TextExtent GetExtentOfWord(SnapshotPoint currentPosition) {
            ITextSnapshot snapshot = currentPosition.Snapshot;
            if (snapshot.Length == 0) {
                return new TextExtent(new SnapshotSpan(snapshot, 0, 0), false);
            }
            int position = currentPosition.Position == snapshot.Length ? snapshot.Length - 1 : currentPosition.Position;
            Kind kind = Classify(snapshot[position]);
            if (kind == Kind.Other) {
                return new TextExtent(new SnapshotSpan(snapshot, position, 1), true);
            }
            int start = position;
            while (start > 0 && Classify(snapshot[start - 1]) == kind) {
                start--;
            }
            int end = position + 1;
            while (end < snapshot.Length && Classify(snapshot[end]) == kind) {
                end++;
            }
            return new TextExtent(new SnapshotSpan(snapshot, start, end - start), kind == Kind.Word);
        }

        /// <summary>
        /// Gets the element enclosing a span: its word, then its line, then the document.
        /// </summary>
        /// <param name="activeSpan">The span.</param>
        /// <returns>The enclosing element.</returns>
        public SnapshotSpan GetSpanOfEnclosing(SnapshotSpan activeSpan) {
            ITextSnapshot snapshot = activeSpan.Snapshot;
            SnapshotSpan document = new(snapshot, 0, snapshot.Length);
            ITextSnapshotLine startLine = activeSpan.Start.GetContainingLine();
            if (startLine.LineNumber != activeSpan.End.GetContainingLine().LineNumber) {
                return document;
            }
            SnapshotSpan line = startLine.Extent;
            if (activeSpan == line || !line.Contains(activeSpan)) {
                return document;
            }
            SnapshotSpan word = GetExtentOfWord(activeSpan.Start).Span;
            Span? inLine = word.Span.Intersection(line.Span);
            if (inLine.HasValue && inLine.Value.Contains(activeSpan.Span) && inLine.Value != activeSpan.Span) {
                return new SnapshotSpan(snapshot, inLine.Value);
            }
            return line;
        }

        /// <summary>
        /// Gets the first child of a span: the first line of the document, or the first word of a line.
        /// </summary>
        /// <param name="activeSpan">The span.</param>
        /// <returns>The first child, or the enclosing element when the span has none.</returns>
        public SnapshotSpan GetSpanOfFirstChild(SnapshotSpan activeSpan) {
            ITextSnapshot snapshot = activeSpan.Snapshot;
            if (activeSpan.IsEmpty) {
                return GetSpanOfEnclosing(activeSpan);
            }
            if (activeSpan.Start.Position == 0 && activeSpan.End.Position == snapshot.Length && snapshot.LineCount > 1) {
                return snapshot.GetLineFromLineNumber(0).Extent;
            }
            ITextSnapshotLine line = activeSpan.Start.GetContainingLine();
            if (activeSpan == line.Extent) {
                SnapshotSpan? word = NextWord(snapshot, line.Start.Position, line.End.Position);
                if (word.HasValue && word.Value != activeSpan) {
                    return word.Value;
                }
            }
            return GetSpanOfEnclosing(activeSpan);
        }

        /// <summary>
        /// Gets the next sibling of a span: the next word on its line, or the next line.
        /// </summary>
        /// <param name="activeSpan">The span.</param>
        /// <returns>The next sibling, or the enclosing element when there is none.</returns>
        public SnapshotSpan GetSpanOfNextSibling(SnapshotSpan activeSpan) {
            if (activeSpan.IsEmpty) {
                return GetSpanOfEnclosing(activeSpan);
            }
            ITextSnapshot snapshot = activeSpan.Snapshot;
            ITextSnapshotLine line = activeSpan.Start.GetContainingLine();
            if (activeSpan == line.Extent) {
                return line.LineNumber + 1 < snapshot.LineCount ? snapshot.GetLineFromLineNumber(line.LineNumber + 1).Extent : GetSpanOfEnclosing(activeSpan);
            }
            if (line.Extent.Contains(activeSpan)) {
                SnapshotSpan? word = NextWord(snapshot, activeSpan.End.Position, line.End.Position);
                if (word.HasValue) {
                    return word.Value;
                }
            }
            return GetSpanOfEnclosing(activeSpan);
        }

        /// <summary>
        /// Gets the previous sibling of a span: the previous word on its line, or the previous line.
        /// </summary>
        /// <param name="activeSpan">The span.</param>
        /// <returns>The previous sibling, or the enclosing element when there is none.</returns>
        public SnapshotSpan GetSpanOfPreviousSibling(SnapshotSpan activeSpan) {
            if (activeSpan.IsEmpty) {
                return GetSpanOfEnclosing(activeSpan);
            }
            ITextSnapshot snapshot = activeSpan.Snapshot;
            ITextSnapshotLine line = activeSpan.Start.GetContainingLine();
            if (activeSpan == line.Extent) {
                return line.LineNumber > 0 ? snapshot.GetLineFromLineNumber(line.LineNumber - 1).Extent : GetSpanOfEnclosing(activeSpan);
            }
            if (line.Extent.Contains(activeSpan)) {
                SnapshotSpan? word = PreviousWord(snapshot, line.Start.Position, activeSpan.Start.Position);
                if (word.HasValue) {
                    return word.Value;
                }
            }
            return GetSpanOfEnclosing(activeSpan);
        }

        enum Kind {
            WhiteSpace,
            Word,
            Other,
        }

        static Kind Classify(char c) {
            if (char.IsWhiteSpace(c)) {
                return Kind.WhiteSpace;
            }
            if (char.IsLetterOrDigit(c) || c == '_') {
                return Kind.Word;
            }
            UnicodeCategory category = char.GetUnicodeCategory(c);
            return category == UnicodeCategory.NonSpacingMark || category == UnicodeCategory.SpacingCombiningMark || category == UnicodeCategory.ConnectorPunctuation || char.IsSurrogate(c)
                ? Kind.Word
                : Kind.Other;
        }

        SnapshotSpan? NextWord(ITextSnapshot snapshot, int from, int limit) {
            for (int i = from; i < limit; i++) {
                if (Classify(snapshot[i]) != Kind.WhiteSpace) {
                    SnapshotSpan word = GetExtentOfWord(new SnapshotPoint(snapshot, i)).Span;
                    return new SnapshotSpan(snapshot, Span.FromBounds(word.Start, System.Math.Min(word.End, limit)));
                }
            }
            return null;
        }

        SnapshotSpan? PreviousWord(ITextSnapshot snapshot, int limit, int before) {
            for (int i = before - 1; i >= limit; i--) {
                if (Classify(snapshot[i]) != Kind.WhiteSpace) {
                    SnapshotSpan word = GetExtentOfWord(new SnapshotPoint(snapshot, i)).Span;
                    return new SnapshotSpan(snapshot, Span.FromBounds(System.Math.Max(word.Start, limit), word.End));
                }
            }
            return null;
        }
    }
}
