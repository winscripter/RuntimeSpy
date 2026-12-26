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
using Microsoft.VisualStudio.Text.Operations;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace RuntimeSpy.Text.Search {
    /// <summary>
    /// The search behind the search services, finders and search navigators.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every search is a .NET regular expression: a plain pattern is escaped first. Without
    /// <see cref="FindOptions.MatchCase"/> the search ignores case; <see cref="FindOptions.OrdinalComparison"/>
    /// makes it culture-invariant. A regular expression search uses <see cref="RegexOptions.Multiline"/>, so that
    /// <c>^</c> and <c>$</c> match at line breaks, and <see cref="FindOptions.SingleLine"/> adds
    /// <see cref="RegexOptions.Singleline"/>.
    /// </para>
    /// <para>
    /// <see cref="FindOptions.WholeWord"/> keeps matches whose both ends are word boundaries: by the given text
    /// structure navigator when there is one, and otherwise where a letter, digit or underscore meets
    /// something else.
    /// </para>
    /// </remarks>
    static class SearchEngine {
        static readonly Dictionary<(string, FindOptions), Regex> Cache = new();

        /// <summary>
        /// Gets the regular expression of a search.
        /// </summary>
        /// <exception cref="ArgumentException">The pattern is not a valid regular expression.</exception>
        public static Regex GetRegex(string pattern, FindOptions options) {
            Requires.NotNull(pattern, nameof(pattern));
            FindOptions key = options & (FindOptions.MatchCase | FindOptions.UseRegularExpressions | FindOptions.OrdinalComparison | FindOptions.SingleLine | FindOptions.SearchReverse);
            lock (Cache) {
                if (Cache.TryGetValue((pattern, key), out Regex? cached)) {
                    return cached;
                }
            }
            bool regex = (options & FindOptions.UseRegularExpressions) != 0;
            RegexOptions regexOptions = RegexOptions.None;
            if ((options & FindOptions.MatchCase) == 0) {
                regexOptions |= RegexOptions.IgnoreCase;
            }
            if ((options & FindOptions.OrdinalComparison) != 0) {
                regexOptions |= RegexOptions.CultureInvariant;
            }
            if (regex) {
                regexOptions |= RegexOptions.Multiline;
                if ((options & FindOptions.SingleLine) != 0) {
                    regexOptions |= RegexOptions.Singleline;
                }
            }
            if ((options & FindOptions.SearchReverse) != 0) {
                regexOptions |= RegexOptions.RightToLeft;
            }
            Regex created;
            try {
                created = new Regex(regex ? pattern : Regex.Escape(pattern), regexOptions);
            } catch (ArgumentException e) {
                throw new ArgumentException("The search pattern is not a valid regular expression: " + e.Message, nameof(pattern), e);
            }
            lock (Cache) {
                if (Cache.Count > 64) {
                    Cache.Clear();
                }
                Cache[(pattern, key)] = created;
            }
            return created;
        }

        /// <summary>
        /// Finds the first match from a position, in the direction of the search, wrapping around the range if asked.
        /// </summary>
        /// <param name="snapshot">The snapshot to search.</param>
        /// <param name="range">The range to search in.</param>
        /// <param name="start">Where to start: matches start at or after it (or end at or before it when searching in reverse).</param>
        /// <param name="pattern">The pattern.</param>
        /// <param name="options">The options.</param>
        /// <param name="navigator">Tells word boundaries for <see cref="FindOptions.WholeWord"/>, or <see langword="null"/>.</param>
        /// <returns>The match, or <see langword="null"/>.</returns>
        public static Match? Find(ITextSnapshot snapshot, Span range, int start, string pattern, FindOptions options, ITextStructureNavigator? navigator) {
            Searcher searcher = new(snapshot, range, pattern, options, navigator);
            bool reverse = (options & FindOptions.SearchReverse) != 0;
            Match? found = searcher.First(start);
            if (found == null && (options & FindOptions.Wrap) != 0) {
                found = searcher.First(reverse ? range.End : range.Start);
                // Wrapping only finds what the first pass could not reach.
                if (found != null && CoveredByFirstPass(found, range, start, reverse)) {
                    found = null;
                }
            }
            return found;
        }

        /// <summary>
        /// Finds every match in a range, in the direction of the search, starting from a position and wrapping around if asked.
        /// </summary>
        public static IEnumerable<Match> FindAll(ITextSnapshot snapshot, Span range, int start, string pattern, FindOptions options, ITextStructureNavigator? navigator) {
            Searcher searcher = new(snapshot, range, pattern, options, navigator);
            bool reverse = (options & FindOptions.SearchReverse) != 0;
            foreach (Match m in searcher.All(start)) {
                yield return m;
            }
            if ((options & FindOptions.Wrap) == 0) {
                yield break;
            }
            foreach (Match m in searcher.All(reverse ? range.End : range.Start)) {
                if (CoveredByFirstPass(m, range, start, reverse)) {
                    yield break;
                }
                yield return m;
            }
        }

        /// <summary>
        /// Determines whether a match found after wrapping around was already reachable before wrapping.
        /// </summary>
        static bool CoveredByFirstPass(Match match, Span range, int start, bool reverse) {
            int position = range.Start + match.Index;
            return reverse ? (position + match.Length) <= start : position >= start;
        }

        /// <summary>
        /// Gets the replacement text for a match: the replace pattern expanded (for regular expressions), with the case preserved if asked.
        /// </summary>
        public static string Expand(Match match, string replacePattern, FindOptions options) {
            string replacement = (options & FindOptions.UseRegularExpressions) != 0 ? match.Result(replacePattern) : replacePattern;
            return (options & FindOptions.PreserveCase) != 0 ? PreserveCase(match.Value, replacement) : replacement;
        }

        /// <summary>
        /// Gets where a match is in the snapshot.
        /// </summary>
        public static Span ToSpan(Match match, Span range) => new(range.Start + match.Index, match.Length);

        static string PreserveCase(string found, string replacement) {
            bool hasLetters = false;
            bool allUpper = true;
            bool allLower = true;
            foreach (char c in found) {
                if (char.IsLetter(c)) {
                    hasLetters = true;
                    allUpper &= char.IsUpper(c);
                    allLower &= char.IsLower(c);
                }
            }
            if (!hasLetters || replacement.Length == 0) {
                return replacement;
            }
            if (allUpper) {
                return replacement.ToUpper(CultureInfo.CurrentCulture);
            }
            if (allLower) {
                return replacement.ToLower(CultureInfo.CurrentCulture);
            }
            if (char.IsUpper(found[0])) {
                return char.ToUpper(replacement[0], CultureInfo.CurrentCulture) + replacement.Substring(1);
            }
            return replacement;
        }

        /// <summary>
        /// Runs a regular expression over the text of a range, keeping only whole words when asked.
        /// </summary>
        sealed class Searcher {
            readonly ITextSnapshot snapshot;
            readonly Span range;
            readonly string text;
            readonly Regex regex;
            readonly bool wholeWord;
            readonly ITextStructureNavigator? navigator;

            public Searcher(ITextSnapshot snapshot, Span range, string pattern, FindOptions options, ITextStructureNavigator? navigator) {
                Requires.NotNull(snapshot, nameof(snapshot));
                if (range.End > snapshot.Length) {
                    throw new ArgumentOutOfRangeException(nameof(range));
                }
                this.snapshot = snapshot;
                this.range = range;
                this.navigator = navigator;
                regex = GetRegex(pattern, options);
                text = snapshot.GetText(range);
                wholeWord = (options & FindOptions.WholeWord) != 0;
            }

            public Match? First(int start) {
                foreach (Match m in All(start)) {
                    return m;
                }
                return null;
            }

            public IEnumerable<Match> All(int start) {
                int offset = Math.Max(0, Math.Min(text.Length, start - range.Start));
                for (Match m = regex.Match(text, offset); m.Success; m = m.NextMatch()) {
                    if (!wholeWord || IsWholeWord(range.Start + m.Index, m.Length)) {
                        yield return m;
                    }
                }
            }

            bool IsWholeWord(int start, int length) {
                int end = start + length;
                if (navigator != null && length > 0) {
                    return navigator.GetExtentOfWord(new SnapshotPoint(snapshot, start)).Span.Start.Position == start
                        && navigator.GetExtentOfWord(new SnapshotPoint(snapshot, end - 1)).Span.End.Position == end;
                }
                bool startOk = start == 0 || !IsWordChar(snapshot[start - 1]) || (length > 0 && !IsWordChar(snapshot[start]));
                bool endOk = end == snapshot.Length || !IsWordChar(snapshot[end]) || (length > 0 && !IsWordChar(snapshot[end - 1]));
                return startOk && endOk;
            }

            static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';
        }
    }
}
