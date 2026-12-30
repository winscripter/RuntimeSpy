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

using Microsoft.VisualStudio.Text.Differencing;
using System;
using System.Collections;
using System.Collections.Generic;

namespace RuntimeSpy.Text.DifferenceBuffers {
    /// <summary>
    /// The line differences of a comparison, without those an <see cref="IgnoreDifferencePredicate"/> said to ignore.
    /// </summary>
    sealed class FilteredDifferenceCollection : IHierarchicalDifferenceCollection {
        readonly IHierarchicalDifferenceCollection inner;
        readonly List<int> kept;

        public FilteredDifferenceCollection(IHierarchicalDifferenceCollection inner, Func<Difference, bool> ignore) {
            this.inner = inner;
            kept = new List<int>();
            List<Difference> differences = new();
            for (int i = 0; i < inner.Differences.Count; i++) {
                if (!ignore(inner.Differences[i])) {
                    kept.Add(i);
                    differences.Add(inner.Differences[i]);
                }
            }
            Differences = differences.AsReadOnly();
        }

        public IList<Difference> Differences { get; }

        public IList<string> LeftSequence => inner.LeftSequence;

        public IList<string> RightSequence => inner.RightSequence;

        public IEnumerable<Tuple<int, int>> MatchSequence => inner.MatchSequence;

        public ITokenizedStringList LeftDecomposition => inner.LeftDecomposition;

        public ITokenizedStringList RightDecomposition => inner.RightDecomposition;

        /// <summary>
        /// Gets the comparison before ignoring differences.
        /// </summary>
        public IHierarchicalDifferenceCollection Unfiltered => inner;

        public IHierarchicalDifferenceCollection? GetContainedDifferences(int index) => inner.GetContainedDifferences(kept[index]);

        public bool HasContainedDifferences(int index) => inner.HasContainedDifferences(kept[index]);

        public IEnumerator<Difference> GetEnumerator() => Differences.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
