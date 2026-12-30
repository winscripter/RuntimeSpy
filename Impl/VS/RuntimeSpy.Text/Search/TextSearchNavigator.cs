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
using System.ComponentModel.Composition;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text.RegularExpressions;

namespace RuntimeSpy.Text.Search {
    /// <summary>
    /// Creates search navigators, which step through the matches of a search in a buffer as it changes.
    /// </summary>
    [Export(typeof(ITextSearchNavigatorFactoryService))]
    public sealed class TextSearchNavigatorFactoryService : ITextSearchNavigatorFactoryService {
        /// <summary>
        /// Creates a navigator.
        /// </summary>
        /// <param name="buffer">The buffer to search.</param>
        /// <returns>The navigator.</returns>
        public ITextSearchNavigator3 CreateSearchNavigator(ITextBuffer buffer) {
            Requires.NotNull(buffer, nameof(buffer));
            return new TextSearchNavigator(buffer);
        }
    }

    /// <summary>
    /// Steps through the matches of a search in a buffer, the way Find Next and Replace do.
    /// </summary>
    /// <remarks>
    /// The current result is a tracking span, so it follows edits of the buffer. The next search starts after
    /// it (before it in reverse), or at <see cref="StartPoint"/> when there is none, or at the start (end) of the
    /// searched range. Only matches inside <see cref="SearchSpans"/>, or else <see cref="SearchSpan"/>, are found.
    /// </remarks>
    sealed class TextSearchNavigator : ITextSearchNavigator3 {
        readonly ITextBuffer buffer;
        ITrackingSpan? currentResult;
        ITrackingPoint? startPoint;

        /// <summary>
        /// Whether <see cref="currentResult"/> is a match, rather than where a replacement ended.
        /// </summary>
        bool currentIsMatch;
        string searchTerm = string.Empty;
        string replaceTerm = string.Empty;

        public TextSearchNavigator(ITextBuffer buffer) {
            this.buffer = buffer;
        }

        [AllowNull]
        public string SearchTerm {
            get => searchTerm;
            set => searchTerm = value ?? string.Empty;
        }

        [AllowNull]
        public string ReplaceTerm {
            get => replaceTerm;
            set => replaceTerm = value ?? string.Empty;
        }

        public FindOptions SearchOptions { get; set; }

        public ITrackingSpan? SearchSpan { get; set; }

        public NormalizedSnapshotSpanCollection? SearchSpans { get; set; }

        public SnapshotSpan? CurrentResult => currentResult?.GetSpan(buffer.CurrentSnapshot);

        public SnapshotPoint? StartPoint {
            get => startPoint?.GetPoint(buffer.CurrentSnapshot);
            set {
                if (value.HasValue && !ReferenceEquals(value.Value.Snapshot.TextBuffer, buffer)) {
                    throw new ArgumentException("The start point is not in the buffer of the navigator.", nameof(value));
                }
                startPoint = value.HasValue ? value.Value.Snapshot.CreateTrackingPoint(value.Value.Position, PointTrackingMode.Negative) : null;
            }
        }

        public bool Find() {
            if (string.IsNullOrEmpty(SearchTerm)) {
                return false;
            }
            ITextSnapshot snapshot = buffer.CurrentSnapshot;
            bool reverse = (SearchOptions & FindOptions.SearchReverse) != 0;
            List<Span> ranges = Ranges(snapshot);
            if (ranges.Count == 0) {
                currentResult = null;
                return false;
            }
            int start = StartOfNextSearch(snapshot, ranges, reverse);
            SnapshotSpan? found = Search(snapshot, ranges, start, reverse);
            currentResult = found.HasValue ? snapshot.CreateTrackingSpan(found.Value.Span, SpanTrackingMode.EdgeExclusive) : null;
            currentIsMatch = found.HasValue;
            return found.HasValue;
        }

        public bool Replace() {
            if (CurrentResult == null && !Find()) {
                return false;
            }
            SnapshotSpan result = CurrentResult!.Value;
            ITextSnapshot snapshot = result.Snapshot;
            // The current result may have been edited since it was found; it is only replaced if it still matches.
            Regex regex = SearchEngine.GetRegex(SearchTerm, SearchOptions & ~FindOptions.SearchReverse);
            Match match = regex.Match(result.GetText());
            if (!match.Success || match.Index != 0 || match.Length != result.Length) {
                return Find();
            }
            string replacement = SearchEngine.Expand(match, ReplaceTerm, SearchOptions);
            ITextSnapshot after = buffer.Replace(result.Span, replacement);
            if (ReferenceEquals(after, snapshot)) {
                return false;
            }
            // The next search starts after the replacement (before it in reverse).
            int next = (SearchOptions & FindOptions.SearchReverse) != 0 ? result.Start.Position : result.Start.Position + replacement.Length;
            currentResult = after.CreateTrackingSpan(new Span(next, 0), SpanTrackingMode.EdgeExclusive);
            currentIsMatch = false;
            Find();
            return true;
        }

        public void ClearCurrentResult() {
            currentResult = null;
            currentIsMatch = false;
        }

        public void Dispose() {
            currentResult = null;
            startPoint = null;
        }

        List<Span> Ranges(ITextSnapshot snapshot) {
            if (SearchSpans != null) {
                return SearchSpans.Count == 0
                    ? new List<Span>()
                    : SearchSpans.CloneAndTrackTo(snapshot, SpanTrackingMode.EdgeInclusive).Select(s => s.Span).ToList();
            }
            return SearchSpan != null ? new List<Span> { SearchSpan.GetSpan(snapshot).Span } : new List<Span> { new(0, snapshot.Length) };
        }

        int StartOfNextSearch(ITextSnapshot snapshot, List<Span> ranges, bool reverse) {
            SnapshotSpan? current = CurrentResult;
            if (current.HasValue) {
                SnapshotSpan c = current.Value;
                // After an empty match, step over a character so the search moves on.
                bool step = c.IsEmpty && currentIsMatch;
                if (reverse) {
                    return step ? Math.Max(0, c.Start.Position - 1) : c.Start.Position;
                }
                return step ? Math.Min(snapshot.Length, c.End.Position + 1) : c.End.Position;
            }
            SnapshotPoint? point = StartPoint;
            if (point.HasValue) {
                return point.Value.Position;
            }
            return reverse ? ranges[ranges.Count - 1].End : ranges[0].Start;
        }

        SnapshotSpan? Search(ITextSnapshot snapshot, List<Span> ranges, int start, bool reverse) {
            FindOptions once = SearchOptions & ~FindOptions.Wrap;
            IEnumerable<Span> ordered = reverse ? Enumerable.Reverse(ranges) : ranges;
            // First the ranges from the start onward, then (when wrapping) the ones before it.
            foreach (Span range in ordered) {
                bool reachable = reverse ? range.Start <= start : range.End >= start;
                if (!reachable) {
                    continue;
                }
                int from = Math.Max(range.Start, Math.Min(range.End, start));
                Match? m = SearchEngine.Find(snapshot, range, from, SearchTerm, once, null);
                if (m != null) {
                    return new SnapshotSpan(snapshot, SearchEngine.ToSpan(m, range));
                }
            }
            if ((SearchOptions & FindOptions.Wrap) == 0) {
                return null;
            }
            foreach (Span range in ordered) {
                Match? m = SearchEngine.Find(snapshot, range, reverse ? range.End : range.Start, SearchTerm, once, null);
                if (m != null) {
                    Span found = SearchEngine.ToSpan(m, range);
                    bool alreadySeen = reverse ? found.End <= start : found.Start >= start;
                    return alreadySeen ? null : new SnapshotSpan(snapshot, found);
                }
            }
            return null;
        }
    }
}
