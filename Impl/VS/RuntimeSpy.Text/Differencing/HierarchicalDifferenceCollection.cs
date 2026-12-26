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
using System.Collections.Generic;

namespace RuntimeSpy.Text.Differencing {
    /// <summary>
    /// The differences between two strings at one level (lines, words or characters), each of
    /// which can be compared again at the next finer level.
    /// </summary>
    /// <remarks>
    /// The finer differences are computed when first asked for, and kept.
    /// </remarks>
    sealed class HierarchicalDifferenceCollection : DifferenceCollection<string>, IHierarchicalDifferenceCollection {
        readonly Func<TokenizedStringList, Span, TokenizedStringList, Span, HierarchicalDifferenceCollection?>? containedFactory;
        readonly Dictionary<int, HierarchicalDifferenceCollection?> contained = new();

        public HierarchicalDifferenceCollection(
            TokenizedStringList left,
            TokenizedStringList right,
            IReadOnlyList<Match> matches,
            Func<TokenizedStringList, Span, TokenizedStringList, Span, HierarchicalDifferenceCollection?>? containedFactory)
            : base(left, right, matches) {
            Left = left;
            Right = right;
            this.containedFactory = containedFactory;
        }

        public ITokenizedStringList LeftDecomposition => Left;

        public ITokenizedStringList RightDecomposition => Right;

        TokenizedStringList Left { get; }

        TokenizedStringList Right { get; }

        public IHierarchicalDifferenceCollection? GetContainedDifferences(int index) {
            if (index < 0 || index >= Differences.Count) {
                throw new ArgumentOutOfRangeException(nameof(index));
            }
            if (!contained.TryGetValue(index, out HierarchicalDifferenceCollection? result)) {
                Difference difference = Differences[index];
                // Only a change, with text on both sides, has differences inside it.
                if (containedFactory != null && difference.Left.Length > 0 && difference.Right.Length > 0) {
                    result = containedFactory(Left, Left.GetSpanInOriginal(difference.Left), Right, Right.GetSpanInOriginal(difference.Right));
                    if (result != null && result.Differences.Count == 0) {
                        result = null;
                    }
                }
                contained[index] = result;
            }
            return result;
        }

        public bool HasContainedDifferences(int index) => GetContainedDifferences(index) != null;
    }
}
