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
using System.Collections.ObjectModel;
using System.ComponentModel.Composition;
using System.Text.RegularExpressions;

namespace RuntimeSpy.Text.Search {
    /// <summary>
    /// Searches snapshots for text or regular expressions, and expands replacements.
    /// </summary>
    /// <remarks>See <see cref="SearchEngine"/> for how the options are interpreted. Safe to use from any thread.</remarks>
    [Export(typeof(ITextSearchService))]
    [Export(typeof(ITextSearchService2))]
    public sealed class TextSearchService : ITextSearchService2 {
        /// <summary>
        /// Finds the next match from a position in a whole snapshot.
        /// </summary>
        /// <param name="startIndex">Where to start.</param>
        /// <param name="wraparound">Whether to continue from the other end of the snapshot.</param>
        /// <param name="findData">The pattern, options, snapshot and (for whole words) navigator.</param>
        /// <returns>The match, or <see langword="null"/>.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="startIndex"/> is outside the snapshot.</exception>
        public SnapshotSpan? FindNext(int startIndex, bool wraparound, FindData findData) {
            ITextSnapshot snapshot = findData.TextSnapshotToSearch;
            if (startIndex < 0 || startIndex > snapshot.Length) {
                throw new ArgumentOutOfRangeException(nameof(startIndex));
            }
            FindOptions options = wraparound ? findData.FindOptions | FindOptions.Wrap : findData.FindOptions & ~FindOptions.Wrap;
            Match? match = SearchEngine.Find(snapshot, new Span(0, snapshot.Length), startIndex, findData.SearchString, options, findData.TextStructureNavigator);
            return match == null ? null : new SnapshotSpan(snapshot, SearchEngine.ToSpan(match, new Span(0, snapshot.Length)));
        }

        /// <summary>
        /// Finds every match in a whole snapshot.
        /// </summary>
        /// <param name="findData">The pattern, options, snapshot and (for whole words) navigator.</param>
        /// <returns>The matches, in the direction of the search.</returns>
        public Collection<SnapshotSpan> FindAll(FindData findData) {
            ITextSnapshot snapshot = findData.TextSnapshotToSearch;
            Span range = new(0, snapshot.Length);
            bool reverse = (findData.FindOptions & FindOptions.SearchReverse) != 0;
            Collection<SnapshotSpan> result = new();
            foreach (Match m in SearchEngine.FindAll(snapshot, range, reverse ? range.End : 0, findData.SearchString, findData.FindOptions & ~FindOptions.Wrap, findData.TextStructureNavigator)) {
                result.Add(new SnapshotSpan(snapshot, SearchEngine.ToSpan(m, range)));
            }
            return result;
        }

        /// <summary>
        /// Finds the next match from a position in its whole snapshot.
        /// </summary>
        /// <param name="startingPosition">Where to start; the snapshot searched is this position's.</param>
        /// <param name="searchPattern">The pattern.</param>
        /// <param name="options">The options.</param>
        /// <returns>The match, or <see langword="null"/>.</returns>
        public SnapshotSpan? Find(SnapshotPoint startingPosition, string searchPattern, FindOptions options) {
            return Find(new SnapshotSpan(startingPosition.Snapshot, 0, startingPosition.Snapshot.Length), startingPosition, searchPattern, options);
        }

        /// <summary>
        /// Finds the next match from a position in a range.
        /// </summary>
        /// <param name="searchRange">The range.</param>
        /// <param name="startingPosition">Where to start, in the range.</param>
        /// <param name="searchPattern">The pattern.</param>
        /// <param name="options">The options.</param>
        /// <returns>The match, or <see langword="null"/>.</returns>
        public SnapshotSpan? Find(SnapshotSpan searchRange, SnapshotPoint startingPosition, string searchPattern, FindOptions options) {
            Check(searchRange, startingPosition);
            Match? match = SearchEngine.Find(searchRange.Snapshot, searchRange.Span, startingPosition.Position, searchPattern, options, null);
            return match == null ? null : new SnapshotSpan(searchRange.Snapshot, SearchEngine.ToSpan(match, searchRange.Span));
        }

        /// <summary>
        /// Finds every match in a range.
        /// </summary>
        /// <param name="searchRange">The range.</param>
        /// <param name="searchPattern">The pattern.</param>
        /// <param name="options">The options.</param>
        /// <returns>The matches, in the direction of the search.</returns>
        public IEnumerable<SnapshotSpan> FindAll(SnapshotSpan searchRange, string searchPattern, FindOptions options) {
            bool reverse = (options & FindOptions.SearchReverse) != 0;
            return FindAll(searchRange, reverse ? searchRange.End : searchRange.Start, searchPattern, options & ~FindOptions.Wrap);
        }

        /// <summary>
        /// Finds every match in a range, starting from a position and wrapping around if asked.
        /// </summary>
        /// <param name="searchRange">The range.</param>
        /// <param name="startingPosition">Where to start, in the range.</param>
        /// <param name="searchPattern">The pattern.</param>
        /// <param name="options">The options.</param>
        /// <returns>The matches, in the order they are found.</returns>
        public IEnumerable<SnapshotSpan> FindAll(SnapshotSpan searchRange, SnapshotPoint startingPosition, string searchPattern, FindOptions options) {
            Check(searchRange, startingPosition);
            foreach (Match m in SearchEngine.FindAll(searchRange.Snapshot, searchRange.Span, startingPosition.Position, searchPattern, options, null)) {
                yield return new SnapshotSpan(searchRange.Snapshot, SearchEngine.ToSpan(m, searchRange.Span));
            }
        }

        /// <summary>
        /// Finds the next match from a position in its whole snapshot, and expands its replacement.
        /// </summary>
        /// <param name="startingPosition">Where to start.</param>
        /// <param name="searchPattern">The pattern.</param>
        /// <param name="replacePattern">The replacement, with <c>$1</c>-style references for regular expressions.</param>
        /// <param name="options">The options.</param>
        /// <param name="expandedReplacePattern">Set to the replacement for the match.</param>
        /// <returns>The match, or <see langword="null"/>.</returns>
        public SnapshotSpan? FindForReplace(SnapshotPoint startingPosition, string searchPattern, string replacePattern, FindOptions options, out string expandedReplacePattern) {
            SnapshotSpan range = new(startingPosition.Snapshot, 0, startingPosition.Snapshot.Length);
            return FindForReplace(range, startingPosition.Position, searchPattern, replacePattern, options, out expandedReplacePattern);
        }

        /// <summary>
        /// Finds the first match in a range (from its end when searching in reverse), and expands its replacement.
        /// </summary>
        /// <param name="searchRange">The range.</param>
        /// <param name="searchPattern">The pattern.</param>
        /// <param name="replacePattern">The replacement, with <c>$1</c>-style references for regular expressions.</param>
        /// <param name="options">The options.</param>
        /// <param name="expandedReplacePattern">Set to the replacement for the match.</param>
        /// <returns>The match, or <see langword="null"/>.</returns>
        public SnapshotSpan? FindForReplace(SnapshotSpan searchRange, string searchPattern, string replacePattern, FindOptions options, out string expandedReplacePattern) {
            int start = (options & FindOptions.SearchReverse) != 0 ? searchRange.End : searchRange.Start;
            return FindForReplace(searchRange, start, searchPattern, replacePattern, options, out expandedReplacePattern);
        }

        /// <summary>
        /// Finds every match in a range, with its replacement.
        /// </summary>
        /// <param name="searchRange">The range.</param>
        /// <param name="searchPattern">The pattern.</param>
        /// <param name="replacePattern">The replacement, with <c>$1</c>-style references for regular expressions.</param>
        /// <param name="options">The options.</param>
        /// <returns>The matches and their replacements, in the direction of the search.</returns>
        public IEnumerable<Tuple<SnapshotSpan, string>> FindAllForReplace(SnapshotSpan searchRange, string searchPattern, string replacePattern, FindOptions options) {
            Requires.NotNull(replacePattern, nameof(replacePattern));
            int start = (options & FindOptions.SearchReverse) != 0 ? searchRange.End : searchRange.Start;
            foreach (Match m in SearchEngine.FindAll(searchRange.Snapshot, searchRange.Span, start, searchPattern, options & ~FindOptions.Wrap, null)) {
                yield return Tuple.Create(new SnapshotSpan(searchRange.Snapshot, SearchEngine.ToSpan(m, searchRange.Span)), SearchEngine.Expand(m, replacePattern, options));
            }
        }

        static SnapshotSpan? FindForReplace(SnapshotSpan range, int start, string searchPattern, string replacePattern, FindOptions options, out string expandedReplacePattern) {
            Requires.NotNull(replacePattern, nameof(replacePattern));
            Match? match = SearchEngine.Find(range.Snapshot, range.Span, start, searchPattern, options, null);
            if (match == null) {
                expandedReplacePattern = string.Empty;
                return null;
            }
            expandedReplacePattern = SearchEngine.Expand(match, replacePattern, options);
            return new SnapshotSpan(range.Snapshot, SearchEngine.ToSpan(match, range.Span));
        }

        static void Check(SnapshotSpan range, SnapshotPoint start) {
            if (!ReferenceEquals(range.Snapshot, start.Snapshot)) {
                throw new ArgumentException("The starting position is not in the snapshot of the range.", nameof(start));
            }
            if (start.Position < range.Start.Position || start.Position > range.End.Position) {
                throw new ArgumentOutOfRangeException(nameof(start));
            }
        }
    }
}
