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

using Microsoft;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Differencing;
using System;
using System.Collections.Generic;

namespace RuntimeSpy.Text.Differencing {
    /// <summary>
    /// Compares texts line by line, then word by word and character by character inside the lines that changed.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The levels compared are those set in <see cref="StringDifferenceOptions.DifferenceType"/>, from
    /// the coarsest: lines, words, characters. With none set, lines are compared. Each difference of a
    /// level that has text on both sides holds the differences of the next level, see
    /// <see cref="IHierarchicalDifferenceCollection.GetContainedDifferences"/>.
    /// </para>
    /// <para>
    /// Line elements include their line breaks. <see cref="StringDifferenceOptions.IgnoreTrimWhiteSpace"/>
    /// compares lines without their leading and trailing white space (line breaks included).
    /// <see cref="StringDifferenceOptions.Locality"/> and <see cref="StringDifferenceOptions.DetermineLocalityCallback"/>
    /// are ignored, as in Visual Studio's own implementation.
    /// </para>
    /// </remarks>
    // IHierarchicalStringDifferenceService is deprecated, but older extensions still import it.
#pragma warning disable CS0618
    [System.ComponentModel.Composition.Export(typeof(ITextDifferencingService))]
    [System.ComponentModel.Composition.Export(typeof(ITextDifferencingService2))]
    [System.ComponentModel.Composition.Export(typeof(IHierarchicalStringDifferenceService))]
    public sealed class TextDifferencingService : ITextDifferencingService2, IHierarchicalStringDifferenceService {
#pragma warning restore CS0618
        /// <summary>
        /// Compares two strings.
        /// </summary>
        /// <param name="leftString">The left (usually old) text.</param>
        /// <param name="rightString">The right (usually new) text.</param>
        /// <param name="differenceOptions">What to compare, and how.</param>
        /// <returns>The differences, at the coarsest level asked for.</returns>
        public IHierarchicalDifferenceCollection DiffStrings(string leftString, string rightString, StringDifferenceOptions differenceOptions) {
            return DiffStrings(leftString, rightString, differenceOptions, null);
        }

        /// <summary>
        /// Compares two strings.
        /// </summary>
        /// <param name="leftString">The left (usually old) text.</param>
        /// <param name="rightString">The right (usually new) text.</param>
        /// <param name="differenceOptions">What to compare, and how.</param>
        /// <param name="comparer">Compares the elements at every level; ordinal when <see langword="null"/>.</param>
        /// <returns>The differences, at the coarsest level asked for.</returns>
        public IHierarchicalDifferenceCollection DiffStrings(string leftString, string rightString, StringDifferenceOptions differenceOptions, IEqualityComparer<string>? comparer) {
            Requires.NotNull(leftString, nameof(leftString));
            Requires.NotNull(rightString, nameof(rightString));
            Comparison comparison = new(differenceOptions, comparer);
            Level level = comparison.Levels[0];
            return comparison.Compare(0, Split(level, leftString, differenceOptions), Split(level, rightString, differenceOptions));
        }

        /// <summary>
        /// Compares two spans of snapshots.
        /// </summary>
        /// <param name="left">The left (usually old) text.</param>
        /// <param name="right">The right (usually new) text.</param>
        /// <param name="differenceOptions">What to compare, and how.</param>
        /// <returns>The differences, at the coarsest level asked for. Positions are relative to the start of each span.</returns>
        public IHierarchicalDifferenceCollection DiffSnapshotSpans(SnapshotSpan left, SnapshotSpan right, StringDifferenceOptions differenceOptions) {
            return DiffSnapshotSpans(left, right, differenceOptions, null, null);
        }

        /// <summary>
        /// Compares two spans of snapshots.
        /// </summary>
        /// <param name="left">The left (usually old) text.</param>
        /// <param name="right">The right (usually new) text.</param>
        /// <param name="differenceOptions">What to compare, and how.</param>
        /// <param name="getLineTextCallback">Gives the text to compare for each line, when lines are compared; the line's text with its line break when <see langword="null"/>.</param>
        /// <returns>The differences, at the coarsest level asked for. Positions are relative to the start of each span.</returns>
        public IHierarchicalDifferenceCollection DiffSnapshotSpans(SnapshotSpan left, SnapshotSpan right, StringDifferenceOptions differenceOptions, Func<ITextSnapshotLine, string>? getLineTextCallback) {
            return DiffSnapshotSpans(left, right, differenceOptions, getLineTextCallback, null);
        }

        /// <summary>
        /// Compares two spans of snapshots.
        /// </summary>
        /// <param name="left">The left (usually old) text.</param>
        /// <param name="right">The right (usually new) text.</param>
        /// <param name="differenceOptions">What to compare, and how.</param>
        /// <param name="comparer">Compares the elements at every level; ordinal when <see langword="null"/>.</param>
        /// <returns>The differences, at the coarsest level asked for. Positions are relative to the start of each span.</returns>
        public IHierarchicalDifferenceCollection DiffSnapshotSpans(SnapshotSpan left, SnapshotSpan right, StringDifferenceOptions differenceOptions, IEqualityComparer<string>? comparer) {
            return DiffSnapshotSpans(left, right, differenceOptions, null, comparer);
        }

        /// <summary>
        /// Compares two spans of snapshots.
        /// </summary>
        /// <param name="left">The left (usually old) text.</param>
        /// <param name="right">The right (usually new) text.</param>
        /// <param name="differenceOptions">What to compare, and how.</param>
        /// <param name="getLineTextCallback">Gives the text to compare for each line, when lines are compared; the line's text with its line break when <see langword="null"/>.</param>
        /// <param name="comparer">Compares the elements at every level; ordinal when <see langword="null"/>.</param>
        /// <returns>The differences, at the coarsest level asked for. Positions are relative to the start of each span.</returns>
        public IHierarchicalDifferenceCollection DiffSnapshotSpans(
            SnapshotSpan left,
            SnapshotSpan right,
            StringDifferenceOptions differenceOptions,
            Func<ITextSnapshotLine, string>? getLineTextCallback,
            IEqualityComparer<string>? comparer) {
            Comparison comparison = new(differenceOptions, comparer);
            Level level = comparison.Levels[0];
            if (level != Level.Line || getLineTextCallback == null) {
                return comparison.Compare(0, Split(level, left.GetText(), differenceOptions), Split(level, right.GetText(), differenceOptions));
            }
            return comparison.Compare(0, SplitLines(left, getLineTextCallback), SplitLines(right, getLineTextCallback));
        }

        /// <summary>
        /// The levels of comparison, from the coarsest.
        /// </summary>
        internal enum Level {
            Line,
            Word,
            Character,
        }

        static TokenizedStringList Split(Level level, string text, StringDifferenceOptions options) => Split(level, text, new Span(0, text.Length), options);

        static TokenizedStringList Split(Level level, string text, Span range, StringDifferenceOptions options) {
            switch (level) {
                case Level.Line:
                    return TokenizedStringList.Lines(text, range);
                case Level.Word:
                    return TokenizedStringList.Words(text, range, options.WordSplitBehavior);
                default:
                    return TokenizedStringList.Characters(text, range);
            }
        }

        static TokenizedStringList SplitLines(SnapshotSpan span, Func<ITextSnapshotLine, string> getLineText) {
            string original = span.GetText();
            if (span.IsEmpty) {
                return TokenizedStringList.FromElements(original, Array.Empty<string>(), Array.Empty<Span>(), 0);
            }
            ITextSnapshot snapshot = span.Snapshot;
            int first = snapshot.GetLineNumberFromPosition(span.Start);
            int last = snapshot.GetLineNumberFromPosition(span.End);
            List<string> elements = new();
            List<Span> spans = new();
            for (int n = first; n <= last; n++) {
                ITextSnapshotLine line = snapshot.GetLineFromLineNumber(n);
                Span lineSpan = line.ExtentIncludingLineBreak.Span.Intersection(span.Span) ?? new Span(span.End, 0);
                if (lineSpan.IsEmpty) {
                    continue;
                }
                elements.Add(getLineText(line));
                spans.Add(new Span(lineSpan.Start - span.Start, lineSpan.Length));
            }
            return TokenizedStringList.FromElements(original, elements.ToArray(), spans.ToArray(), original.Length);
        }

        /// <summary>
        /// One comparison with its options, which creates the collections of every level.
        /// </summary>
        sealed class Comparison {
            readonly StringDifferenceOptions options;
            readonly IEqualityComparer<string> elementComparer;
            readonly IEqualityComparer<string> lineComparer;

            public Comparison(StringDifferenceOptions options, IEqualityComparer<string>? comparer) {
                this.options = options;
                elementComparer = comparer ?? StringComparer.Ordinal;
                lineComparer = options.IgnoreTrimWhiteSpace ? new TrimmingComparer(elementComparer) : elementComparer;
                List<Level> levels = new();
                StringDifferenceTypes types = options.DifferenceType;
                if ((types & StringDifferenceTypes.Line) != 0) {
                    levels.Add(Level.Line);
                }
                if ((types & StringDifferenceTypes.Word) != 0) {
                    levels.Add(Level.Word);
                }
                if ((types & StringDifferenceTypes.Character) != 0) {
                    levels.Add(Level.Character);
                }
                if (levels.Count == 0) {
                    levels.Add(Level.Line);
                }
                Levels = levels;
            }

            public IReadOnlyList<Level> Levels { get; }

            public HierarchicalDifferenceCollection Compare(int levelIndex, TokenizedStringList left, TokenizedStringList right) {
                IEqualityComparer<string> comparer = Levels[levelIndex] == Level.Line ? lineComparer : elementComparer;
                List<Match> matches = DifferenceService.ComputeMatches<string>(left, right, comparer, options.ContinueProcessingPredicate);
                Func<TokenizedStringList, Span, TokenizedStringList, Span, HierarchicalDifferenceCollection?>? next = null;
                if ((levelIndex + 1) < Levels.Count) {
                    Level finer = Levels[levelIndex + 1];
                    next = (l, lRange, r, rRange) => Compare(levelIndex + 1, Split(finer, l.Original, lRange, options), Split(finer, r.Original, rRange, options));
                }
                return new HierarchicalDifferenceCollection(left, right, matches, next);
            }
        }

        /// <summary>
        /// Compares strings without their leading and trailing white space.
        /// </summary>
        sealed class TrimmingComparer : IEqualityComparer<string> {
            readonly IEqualityComparer<string> inner;

            public TrimmingComparer(IEqualityComparer<string> inner) {
                this.inner = inner;
            }

            public bool Equals(string? x, string? y) => inner.Equals(x?.Trim(), y?.Trim());

            public int GetHashCode(string obj) => inner.GetHashCode(obj.Trim());
        }
    }
}
