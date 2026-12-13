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

using System.Collections.Generic;
using System.Text;

namespace RuntimeSpy.Extensions.HelpViewer.Core.Chm {
    /// <summary>
    /// The order of names in a CHM directory: Unicode code points compared after lower-casing, then
    /// shorter names first. Readers binary-search the directory, so entries must be stored in this order.
    /// </summary>
    sealed class ChmNameComparer : IComparer<string> {
        public static readonly ChmNameComparer Instance = new();

        public int Compare(string? x, string? y) {
            x ??= string.Empty;
            y ??= string.Empty;
            StringRuneEnumerator a = x.EnumerateRunes();
            StringRuneEnumerator b = y.EnumerateRunes();
            while (true) {
                bool hasA = a.MoveNext();
                bool hasB = b.MoveNext();
                if (!hasA || !hasB) {
                    return Encoding.UTF8.GetByteCount(x) - Encoding.UTF8.GetByteCount(y);
                }
                if (a.Current == b.Current) {
                    continue;
                }
                int ca = Rune.ToLowerInvariant(a.Current).Value;
                int cb = Rune.ToLowerInvariant(b.Current).Value;
                if (ca != cb) {
                    return ca - cb;
                }
            }
        }
    }
}
