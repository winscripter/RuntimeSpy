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
using RuntimeSpy.Text.Buffers;
using RuntimeSpy.Text.Storage;
using System.Collections.Generic;

namespace RuntimeSpy.Text.Differencing {
    /// <summary>
    /// Implements <see cref="EditOptions.ComputeMinimalChange"/>: replaces each change of an edit by
    /// the smaller changes that turn its old text into its new text.
    /// </summary>
    /// <remarks>
    /// Text that the old and new versions share then keeps its tracking points, markers and
    /// undo history, as when a whole file is reloaded from disk.
    /// </remarks>
    static class MinimalChange {
        static readonly TextDifferencingService Service = new();

        /// <summary>
        /// Minimizes the changes of an edit.
        /// </summary>
        /// <param name="oldText">The text the changes apply to.</param>
        /// <param name="changes">The normalized changes.</param>
        /// <param name="options">How finely to compare. <see cref="StringDifferenceOptions.IgnoreTrimWhiteSpace"/> is ignored, since the result must reproduce the new text exactly.</param>
        /// <returns>The minimized, normalized changes.</returns>
        public static NormalizedTextChangeCollection Minimize(TextRope oldText, NormalizedTextChangeCollection changes, StringDifferenceOptions options) {
            StringDifferenceOptions exact = new(options) {
                IgnoreTrimWhiteSpace = false,
            };
            if (exact.DifferenceType == 0) {
                exact.DifferenceType = StringDifferenceTypes.Line | StringDifferenceTypes.Word;
            }
            List<PendingChange> pending = new();
            foreach (ITextChange change in changes) {
                if (change.OldLength == 0 || change.NewLength == 0) {
                    // A pure insertion or deletion is already minimal.
                    pending.Add(new PendingChange(change.OldPosition, change.OldLength, ((TextChange)change).NewRope, pending.Count));
                    continue;
                }
                string newText = change.NewText;
                IHierarchicalDifferenceCollection differences = Service.DiffStrings(change.OldText, newText, exact);
                AddLeaves(differences, change.OldPosition, newText, pending);
            }
            return NormalizedTextChangeCollection.Create(oldText, pending);
        }

        static void AddLeaves(IHierarchicalDifferenceCollection differences, int offset, string newText, List<PendingChange> pending) {
            for (int i = 0; i < differences.Differences.Count; i++) {
                IHierarchicalDifferenceCollection? contained = differences.GetContainedDifferences(i);
                if (contained != null) {
                    AddLeaves(contained, offset, newText, pending);
                    continue;
                }
                Difference difference = differences.Differences[i];
                Span left = differences.LeftDecomposition.GetSpanInOriginal(difference.Left);
                Span right = differences.RightDecomposition.GetSpanInOriginal(difference.Right);
                TextRope text = TextRope.Create(newText.Substring(right.Start, right.Length));
                pending.Add(new PendingChange(offset + left.Start, left.Length, text, pending.Count));
            }
        }
    }
}
