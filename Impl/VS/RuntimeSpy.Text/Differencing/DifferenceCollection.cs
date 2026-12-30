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
using System;
using System.Collections;
using System.Collections.Generic;

namespace RuntimeSpy.Text.Differencing {
    /// <summary>
    /// The result of comparing two sequences: the runs of equal elements, and the differences between them.
    /// </summary>
    /// <typeparam name="T">The type of the elements.</typeparam>
    class DifferenceCollection<T> : IDifferenceCollection<T> {
        readonly IReadOnlyList<Match> matches;

        public DifferenceCollection(IList<T> left, IList<T> right, IReadOnlyList<Match> matches) {
            LeftSequence = left;
            RightSequence = right;
            this.matches = matches;
            List<Difference> differences = new();
            Match? before = null;
            int leftStart = 0;
            int rightStart = 0;
            foreach (Match match in matches) {
                if (match.Left.Start > leftStart || match.Right.Start > rightStart) {
                    differences.Add(new Difference(Span.FromBounds(leftStart, match.Left.Start), Span.FromBounds(rightStart, match.Right.Start), before, match));
                }
                before = match;
                leftStart = match.Left.End;
                rightStart = match.Right.End;
            }
            if (leftStart < left.Count || rightStart < right.Count) {
                differences.Add(new Difference(Span.FromBounds(leftStart, left.Count), Span.FromBounds(rightStart, right.Count), before, null));
            }
            Differences = differences.AsReadOnly();
        }

        /// <summary>
        /// Gets the differences, in order. Their spans are element indices in <see cref="LeftSequence"/> and <see cref="RightSequence"/>.
        /// </summary>
        public IList<Difference> Differences { get; }

        public IList<T> LeftSequence { get; }

        public IList<T> RightSequence { get; }

        /// <summary>
        /// Gets the pairs of equal elements, as (left index, right index), in order.
        /// </summary>
        public IEnumerable<Tuple<int, int>> MatchSequence {
            get {
                foreach (Match match in matches) {
                    for (int i = 0; i < match.Length; i++) {
                        yield return Tuple.Create(match.Left.Start + i, match.Right.Start + i);
                    }
                }
            }
        }

        public IEnumerator<Difference> GetEnumerator() => Differences.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
