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
using System.Diagnostics.CodeAnalysis;
using System.ComponentModel.Composition;
using System.Text.RegularExpressions;

namespace RuntimeSpy.Text.Search {
    /// <summary>
    /// Creates finder factories: a search pattern and options, checked once and used on many snapshots.
    /// </summary>
    [Export(typeof(IFindService))]
    public sealed class FindService : IFindService {
        /// <summary>
        /// Creates a finder factory for searching.
        /// </summary>
        /// <param name="findWhat">The pattern.</param>
        /// <param name="findOptions">The options.</param>
        /// <returns>The factory.</returns>
        /// <exception cref="ArgumentException">The pattern is not a valid regular expression.</exception>
        public IFinderFactory CreateFinderFactory(string findWhat, FindOptions findOptions) => CreateFinderFactory(findWhat, null, findOptions);

        /// <summary>
        /// Creates a finder factory for searching and replacing.
        /// </summary>
        /// <param name="findWhat">The pattern.</param>
        /// <param name="replaceWith">The replacement, or <see langword="null"/> when only searching.</param>
        /// <param name="findOptions">The options.</param>
        /// <returns>The factory.</returns>
        /// <exception cref="ArgumentException">The pattern is not a valid regular expression.</exception>
        public IFinderFactory CreateFinderFactory(string findWhat, string? replaceWith, FindOptions findOptions) {
            Requires.NotNull(findWhat, nameof(findWhat));
            SearchEngine.GetRegex(findWhat, findOptions);
            return new FinderFactory(findWhat, replaceWith, findOptions);
        }

        sealed class FinderFactory : IFinderFactory {
            public FinderFactory(string findWhat, string? replaceWith, FindOptions options) {
                FindWhat = findWhat;
                ReplaceWith = replaceWith;
                Options = options;
            }

            public string FindWhat { get; }

            public string? ReplaceWith { get; }

            public FindOptions Options { get; }

            public IFinder Create(ITextSnapshot snapshot) {
                Requires.NotNull(snapshot, nameof(snapshot));
                return new Finder(snapshot, FindWhat, ReplaceWith, Options);
            }
        }

        /// <summary>
        /// Searches one snapshot. Positions and spans are positions of that snapshot.
        /// </summary>
        sealed class Finder : IFinder {
            public Finder(ITextSnapshot snapshot, string findWhat, string? replaceWith, FindOptions options) {
                Snapshot = snapshot;
                FindWhat = findWhat;
                ReplaceWith = replaceWith;
                Options = options;
            }

            public ITextSnapshot Snapshot { get; }

            public string FindWhat { get; }

            public string? ReplaceWith { get; }

            public FindOptions Options { get; }

            bool Reverse => (Options & FindOptions.SearchReverse) != 0;

            Span Whole => new(0, Snapshot.Length);

            public bool TryFind(out Span result) => TryFind(Reverse ? Snapshot.Length : 0, Whole, out result);

            public bool TryFind(int startingPosition, out Span result) => TryFind(startingPosition, Whole, out result);

            public bool TryFind(Span searchRange, out Span result) => TryFind(Reverse ? searchRange.End : searchRange.Start, searchRange, out result);

            public bool TryFind(int startingPosition, Span searchRange, out Span result) {
                Match? match = Find(startingPosition, searchRange);
                result = match == null ? default : SearchEngine.ToSpan(match, searchRange);
                return match != null;
            }

            public bool TryFindForReplace(out Span result, [NotNullWhen(true)] out string? expandedReplace) {
                return TryFindForReplace(Reverse ? Snapshot.Length : 0, Whole, out result, out expandedReplace);
            }

            public bool TryFindForReplace(int startingPosition, out Span result, [NotNullWhen(true)] out string? expandedReplace) {
                return TryFindForReplace(startingPosition, Whole, out result, out expandedReplace);
            }

            public bool TryFindForReplace(Span searchRange, out Span result, [NotNullWhen(true)] out string? expandedReplace) {
                return TryFindForReplace(Reverse ? searchRange.End : searchRange.Start, searchRange, out result, out expandedReplace);
            }

            public bool TryFindForReplace(int startingPosition, Span searchRange, out Span result, [NotNullWhen(true)] out string? expandedReplace) {
                Match? match = Find(startingPosition, searchRange);
                if (match == null) {
                    result = default;
                    expandedReplace = null;
                    return false;
                }
                result = SearchEngine.ToSpan(match, searchRange);
                expandedReplace = SearchEngine.Expand(match, ReplaceWith ?? string.Empty, Options);
                return true;
            }

            public IEnumerable<Span> FindAll() => FindAll(Whole);

            public IEnumerable<Span> FindAll(Span searchRange) {
                foreach (Match m in SearchEngine.FindAll(Snapshot, searchRange, Reverse ? searchRange.End : searchRange.Start, FindWhat, Options & ~FindOptions.Wrap, null)) {
                    yield return SearchEngine.ToSpan(m, searchRange);
                }
            }

            public IEnumerable<FinderReplacement> FindForReplaceAll() => FindForReplaceAll(Whole);

            public IEnumerable<FinderReplacement> FindForReplaceAll(Span searchRange) {
                string replace = ReplaceWith ?? string.Empty;
                foreach (Match m in SearchEngine.FindAll(Snapshot, searchRange, Reverse ? searchRange.End : searchRange.Start, FindWhat, Options & ~FindOptions.Wrap, null)) {
                    yield return new FinderReplacement(SearchEngine.ToSpan(m, searchRange), SearchEngine.Expand(m, replace, Options));
                }
            }

            Match? Find(int startingPosition, Span searchRange) {
                if (searchRange.End > Snapshot.Length) {
                    throw new ArgumentOutOfRangeException(nameof(searchRange));
                }
                if (startingPosition < searchRange.Start || startingPosition > searchRange.End) {
                    throw new ArgumentOutOfRangeException(nameof(startingPosition));
                }
                return SearchEngine.Find(Snapshot, searchRange, startingPosition, FindWhat, Options, null);
            }
        }
    }
}
