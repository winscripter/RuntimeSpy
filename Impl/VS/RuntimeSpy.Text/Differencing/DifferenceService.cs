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
    /// Computes the differences between two sequences, with Myers' O(ND) algorithm in linear space.
    /// </summary>
    [System.ComponentModel.Composition.Export(typeof(IDifferenceService))]
    public sealed class DifferenceService : IDifferenceService {
        /// <summary>
        /// Computes the differences between two sequences, comparing elements with <see cref="EqualityComparer{T}.Default"/>.
        /// </summary>
        /// <typeparam name="T">The type of the elements.</typeparam>
        /// <param name="left">The left (usually old) sequence.</param>
        /// <param name="right">The right (usually new) sequence.</param>
        /// <returns>The differences and matches.</returns>
        public IDifferenceCollection<T> DifferenceSequences<T>(IList<T> left, IList<T> right) => DifferenceSequences(left, right, null);

        /// <summary>
        /// Computes the differences between two sequences, comparing elements with <see cref="EqualityComparer{T}.Default"/>.
        /// </summary>
        /// <typeparam name="T">The type of the elements.</typeparam>
        /// <param name="left">The left (usually old) sequence.</param>
        /// <param name="right">The right (usually new) sequence.</param>
        /// <param name="continueProcessingPredicate">
        /// Called at each step of the search with the furthest position reached in <paramref name="left"/>
        /// and the longest match found so far. Returning <see langword="false"/> stops the search: what
        /// is not matched yet is reported as differences.
        /// </param>
        /// <returns>The differences and matches.</returns>
        public IDifferenceCollection<T> DifferenceSequences<T>(IList<T> left, IList<T> right, ContinueProcessingPredicate<T>? continueProcessingPredicate) {
            return Compute(left, right, EqualityComparer<T>.Default, continueProcessingPredicate);
        }

        /// <summary>
        /// Computes the differences between two sequences.
        /// </summary>
        /// <typeparam name="T">The type of the elements.</typeparam>
        /// <param name="left">The left (usually old) sequence.</param>
        /// <param name="right">The right (usually new) sequence.</param>
        /// <param name="comparer">Compares the elements.</param>
        /// <param name="continueProcessingPredicate">Lets the caller stop a long search; see <see cref="DifferenceSequences{T}(IList{T}, IList{T}, ContinueProcessingPredicate{T})"/>.</param>
        /// <returns>The differences and matches.</returns>
        public static IDifferenceCollection<T> Compute<T>(IList<T> left, IList<T> right, IEqualityComparer<T> comparer, ContinueProcessingPredicate<T>? continueProcessingPredicate) {
            return new DifferenceCollection<T>(left, right, ComputeMatches(left, right, comparer, continueProcessingPredicate));
        }

        /// <summary>
        /// Computes the runs of equal elements of two sequences.
        /// </summary>
        /// <typeparam name="T">The type of the elements.</typeparam>
        /// <param name="left">The left (usually old) sequence.</param>
        /// <param name="right">The right (usually new) sequence.</param>
        /// <param name="comparer">Compares the elements.</param>
        /// <param name="continueProcessingPredicate">Lets the caller stop a long search.</param>
        /// <returns>The runs, in order, with no two runs touching on both sides.</returns>
        internal static List<Match> ComputeMatches<T>(IList<T> left, IList<T> right, IEqualityComparer<T> comparer, ContinueProcessingPredicate<T>? continueProcessingPredicate) {
            Requires.NotNull(left, nameof(left));
            Requires.NotNull(right, nameof(right));
            Requires.NotNull(comparer, nameof(comparer));
            return new MyersDiff<T>(left, right, comparer, continueProcessingPredicate).Run();
        }

        /// <summary>
        /// The linear-space variant of Myers' algorithm: find the middle snake of the edit graph,
        /// then solve both halves the same way.
        /// </summary>
        sealed class MyersDiff<T> {
            readonly IList<T> a;
            readonly IList<T> b;
            readonly IEqualityComparer<T> comparer;
            readonly ContinueProcessingPredicate<T>? predicate;
            readonly List<Match> matches = new();
            readonly int[] forward;
            readonly int[] backward;
            readonly int center;
            int longestMatch;
            bool stopped;

            public MyersDiff(IList<T> a, IList<T> b, IEqualityComparer<T> comparer, ContinueProcessingPredicate<T>? predicate) {
                this.a = a;
                this.b = b;
                this.comparer = comparer;
                this.predicate = predicate;
                int size = (2 * (a.Count + b.Count + 1)) + 2;
                forward = new int[size];
                backward = new int[size];
                center = size / 2;
            }

            public List<Match> Run() {
                Diff(0, a.Count, 0, b.Count);
                return matches;
            }

            void Diff(int aLo, int aHi, int bLo, int bHi) {
                if (stopped) {
                    return;
                }
                // Common prefix and suffix are matches; solving only the rest keeps the graph small.
                int prefix = 0;
                while ((aLo + prefix) < aHi && (bLo + prefix) < bHi && comparer.Equals(a[aLo + prefix], b[bLo + prefix])) {
                    prefix++;
                }
                AddMatch(aLo, bLo, prefix);
                aLo += prefix;
                bLo += prefix;
                int suffix = 0;
                while (aLo < (aHi - suffix) && bLo < (bHi - suffix) && comparer.Equals(a[aHi - suffix - 1], b[bHi - suffix - 1])) {
                    suffix++;
                }
                aHi -= suffix;
                bHi -= suffix;
                if (aLo < aHi && bLo < bHi && FindMiddleSnake(aLo, aHi, bLo, bHi, out int x, out int y, out int u, out int v)) {
                    Diff(aLo, x, bLo, y);
                    AddMatch(x, y, u - x);
                    Diff(u, aHi, v, bHi);
                }
                AddMatch(aHi, bHi, suffix);
            }

            /// <summary>
            /// Finds the snake in the middle of a shortest edit script, searching from both ends.
            /// </summary>
            /// <returns>Whether one was found; <see langword="false"/> when the caller asked to stop.</returns>
            bool FindMiddleSnake(int aLo, int aHi, int bLo, int bHi, out int x, out int y, out int u, out int v) {
                int n = aHi - aLo;
                int m = bHi - bLo;
                int delta = n - m;
                bool odd = (delta & 1) != 0;
                int max = (n + m + 1) / 2;
                forward[center + 1] = 0;
                backward[center + 1] = 0;
                int furthest = 0;
                for (int d = 0; d <= max; d++) {
                    if (predicate != null && !predicate(aLo + furthest, a, longestMatch)) {
                        stopped = true;
                        break;
                    }
                    for (int k = -d; k <= d; k += 2) {
                        int fx = k == -d || (k != d && forward[center + k - 1] < forward[center + k + 1])
                            ? forward[center + k + 1]
                            : forward[center + k - 1] + 1;
                        int fy = fx - k;
                        int sx = fx;
                        while (fx < n && fy < m && comparer.Equals(a[aLo + fx], b[bLo + fy])) {
                            fx++;
                            fy++;
                        }
                        forward[center + k] = fx;
                        furthest = Math.Max(furthest, fx);
                        longestMatch = Math.Max(longestMatch, fx - sx);
                        int c = delta - k;
                        if (odd && c >= -(d - 1) && c <= (d - 1) && (fx + backward[center + c]) >= n) {
                            x = aLo + sx;
                            y = bLo + (sx - k);
                            u = aLo + fx;
                            v = bLo + fy;
                            return true;
                        }
                    }
                    for (int k = -d; k <= d; k += 2) {
                        // Positions here are counted from the ends of both ranges.
                        int rx = k == -d || (k != d && backward[center + k - 1] < backward[center + k + 1])
                            ? backward[center + k + 1]
                            : backward[center + k - 1] + 1;
                        int ry = rx - k;
                        int sx = rx;
                        while (rx < n && ry < m && comparer.Equals(a[aHi - rx - 1], b[bHi - ry - 1])) {
                            rx++;
                            ry++;
                        }
                        backward[center + k] = rx;
                        longestMatch = Math.Max(longestMatch, rx - sx);
                        int c = delta - k;
                        if (!odd && c >= -d && c <= d && (rx + forward[center + c]) >= n) {
                            x = aHi - rx;
                            y = bHi - ry;
                            u = aHi - sx;
                            v = bHi - (sx - k);
                            return true;
                        }
                    }
                }
                x = y = u = v = 0;
                return false;
            }

            void AddMatch(int left, int right, int length) {
                if (length <= 0) {
                    return;
                }
                if (matches.Count > 0) {
                    Match last = matches[matches.Count - 1];
                    if (last.Left.End == left && last.Right.End == right) {
                        matches[matches.Count - 1] = new Match(new Span(last.Left.Start, last.Length + length), new Span(last.Right.Start, last.Length + length));
                        return;
                    }
                }
                matches.Add(new Match(new Span(left, length), new Span(right, length)));
            }
        }
    }
}
