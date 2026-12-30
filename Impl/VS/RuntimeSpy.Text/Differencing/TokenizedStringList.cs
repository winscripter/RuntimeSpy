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
using RuntimeSpy.Text.Storage;
using System;
using System.Collections;
using System.Collections.Generic;

namespace RuntimeSpy.Text.Differencing {
    /// <summary>
    /// A string split into the elements that a difference is computed on: lines, words or characters.
    /// </summary>
    /// <remarks>
    /// Element spans are positions in <see cref="Original"/>. A list made for part of a string
    /// (for the differences inside a line or a word) keeps the whole string as its original,
    /// so its spans can be used on that string directly.
    /// </remarks>
    public sealed class TokenizedStringList : ITokenizedStringList, IReadOnlyList<string> {
        readonly string[] elements;
        readonly Span[] spans;
        readonly int end;

        TokenizedStringList(string original, string[] elements, Span[] spans, int end) {
            Original = original;
            this.elements = elements;
            this.spans = spans;
            this.end = end;
        }

        /// <summary>
        /// Gets the string that was split.
        /// </summary>
        public string Original { get; }

        /// <summary>
        /// Gets the number of elements.
        /// </summary>
        public int Count => elements.Length;

        /// <summary>
        /// Gets whether the list is read-only, which it always is.
        /// </summary>
        public bool IsReadOnly => true;

        /// <summary>
        /// Gets an element.
        /// </summary>
        /// <param name="index">The index of the element.</param>
        /// <returns>The element.</returns>
        /// <exception cref="NotSupportedException">The setter is used.</exception>
        public string this[int index] {
            get => elements[index];
            set => throw new NotSupportedException();
        }

        /// <summary>
        /// Splits part of a string into lines. Each element includes its line break.
        /// </summary>
        /// <param name="original">The string.</param>
        /// <param name="range">The part to split.</param>
        /// <returns>The lines.</returns>
        public static TokenizedStringList Lines(string original, Span range) {
            List<Span> spans = new();
            int start = range.Start;
            for (int i = range.Start; i < range.End; i++) {
                char c = original[i];
                if (c == LineBreaks.CarriageReturn && (i + 1) < range.End && original[i + 1] == LineBreaks.LineFeed) {
                    i++;
                } else if (!LineBreaks.IsLineBreak(c)) {
                    continue;
                }
                spans.Add(Span.FromBounds(start, i + 1));
                start = i + 1;
            }
            if (start < range.End) {
                spans.Add(Span.FromBounds(start, range.End));
            }
            return FromSpans(original, spans, range.End);
        }

        /// <summary>
        /// Splits part of a string into words, the way <paramref name="behavior"/> says.
        /// </summary>
        /// <param name="original">The string.</param>
        /// <param name="range">The part to split.</param>
        /// <param name="behavior">What makes a word.</param>
        /// <returns>The words, and the runs of white space (and punctuation) between them.</returns>
        /// <remarks>
        /// <list type="bullet">
        /// <item><see cref="WordSplitBehavior.WhiteSpace"/>: runs of white space, and runs of anything else.</item>
        /// <item><see cref="WordSplitBehavior.WhiteSpaceAndPunctuation"/> and <see cref="WordSplitBehavior.LanguageAppropriate"/>:
        /// runs of white space, each punctuation or symbol character alone, and runs of anything else.</item>
        /// <item><see cref="WordSplitBehavior.CharacterClass"/>: runs of the same class, the classes being white space
        /// and control characters, digits, punctuation and symbols, and letters (with everything else).</item>
        /// </list>
        /// </remarks>
        public static TokenizedStringList Words(string original, Span range, WordSplitBehavior behavior) {
            List<Span> spans = new();
            bool punctuationAlone = behavior == WordSplitBehavior.WhiteSpaceAndPunctuation || behavior == WordSplitBehavior.LanguageAppropriate;
            int i = range.Start;
            while (i < range.End) {
                int kind = Classify(original[i], behavior);
                int j = i + 1;
                if (!(punctuationAlone && kind == PunctuationClass)) {
                    while (j < range.End && Classify(original[j], behavior) == kind) {
                        j++;
                    }
                }
                spans.Add(Span.FromBounds(i, j));
                i = j;
            }
            return FromSpans(original, spans, range.End);
        }

        /// <summary>
        /// Splits part of a string into characters, keeping surrogate pairs together.
        /// </summary>
        /// <param name="original">The string.</param>
        /// <param name="range">The part to split.</param>
        /// <returns>The characters.</returns>
        public static TokenizedStringList Characters(string original, Span range) {
            List<Span> spans = new(range.Length);
            int i = range.Start;
            while (i < range.End) {
                int length = char.IsHighSurrogate(original[i]) && (i + 1) < range.End && char.IsLowSurrogate(original[i + 1]) ? 2 : 1;
                spans.Add(new Span(i, length));
                i += length;
            }
            return FromSpans(original, spans, range.End);
        }

        /// <summary>
        /// Makes a list of elements whose texts are given apart from their spans, such as the
        /// lines of a snapshot compared by a callback's text.
        /// </summary>
        /// <param name="original">The string.</param>
        /// <param name="elements">The element texts.</param>
        /// <param name="spans">The span of each element in <paramref name="original"/>.</param>
        /// <param name="end">Where the split part of <paramref name="original"/> ends.</param>
        /// <returns>The list.</returns>
        internal static TokenizedStringList FromElements(string original, string[] elements, Span[] spans, int end) {
            return new TokenizedStringList(original, elements, spans, end);
        }

        /// <summary>
        /// Gets where an element is in <see cref="Original"/>.
        /// </summary>
        /// <param name="index">The index of the element.</param>
        /// <returns>Its span.</returns>
        public Span GetElementInOriginal(int index) => spans[index];

        /// <summary>
        /// Gets where a run of elements is in <see cref="Original"/>.
        /// </summary>
        /// <param name="span">The run, as element indices.</param>
        /// <returns>Its span. For an empty run, the empty span where its elements would start.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="span"/> ends after the last element.</exception>
        public Span GetSpanInOriginal(Span span) {
            if (span.End > elements.Length) {
                throw new ArgumentOutOfRangeException(nameof(span));
            }
            int start = span.Start < elements.Length ? spans[span.Start].Start : end;
            if (span.IsEmpty) {
                return new Span(start, 0);
            }
            return Span.FromBounds(start, spans[span.End - 1].End);
        }

        /// <summary>
        /// Finds an element.
        /// </summary>
        /// <param name="item">The element text.</param>
        /// <returns>Its index, or -1.</returns>
        public int IndexOf(string item) => Array.IndexOf(elements, item);

        /// <summary>
        /// Determines whether an element has a text.
        /// </summary>
        /// <param name="item">The element text.</param>
        /// <returns>Whether an element has that text.</returns>
        public bool Contains(string item) => IndexOf(item) >= 0;

        /// <summary>
        /// Copies the elements to an array.
        /// </summary>
        /// <param name="array">The array.</param>
        /// <param name="arrayIndex">Where to start in <paramref name="array"/>.</param>
        public void CopyTo(string[] array, int arrayIndex) => Array.Copy(elements, 0, array, arrayIndex, elements.Length);

        /// <summary>
        /// Enumerates the elements.
        /// </summary>
        /// <returns>The enumerator.</returns>
        public IEnumerator<string> GetEnumerator() => ((IEnumerable<string>)elements).GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => elements.GetEnumerator();

        void IList<string>.Insert(int index, string item) => throw new NotSupportedException();

        void IList<string>.RemoveAt(int index) => throw new NotSupportedException();

        void ICollection<string>.Add(string item) => throw new NotSupportedException();

        void ICollection<string>.Clear() => throw new NotSupportedException();

        bool ICollection<string>.Remove(string item) => throw new NotSupportedException();

        const int WhiteSpaceClass = 0;
        const int DigitClass = 1;
        const int PunctuationClass = 2;
        const int WordClass = 3;

        static TokenizedStringList FromSpans(string original, List<Span> spans, int end) {
            string[] elements = new string[spans.Count];
            for (int i = 0; i < elements.Length; i++) {
                elements[i] = original.Substring(spans[i].Start, spans[i].Length);
            }
            return new TokenizedStringList(original, elements, spans.ToArray(), end);
        }

        static int Classify(char c, WordSplitBehavior behavior) {
            if (char.IsWhiteSpace(c) || char.IsControl(c)) {
                return WhiteSpaceClass;
            }
            if (behavior == WordSplitBehavior.WhiteSpace) {
                return WordClass;
            }
            if (char.IsPunctuation(c) || char.IsSymbol(c)) {
                return PunctuationClass;
            }
            return behavior == WordSplitBehavior.CharacterClass && char.IsDigit(c) ? DigitClass : WordClass;
        }
    }
}
