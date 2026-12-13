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

using RuntimeSpy.COM;
using System;

namespace RuntimeSpy.OLE.Enumeration {
    /// <summary>
    /// Class for building enumerators in the COM IEnum-like design. Uses an array enumerator
    /// which is faster.
    /// </summary>
    sealed class EnumArrayBase<T> {
        readonly T[] items;
        uint position;

        public EnumArrayBase(T[] items) {
            this.items = items ?? throw new ArgumentNullException(nameof(items));
        }

        EnumArrayBase(T[] items, uint position) {
            this.items = items;
            this.position = position;
        }

        public int Next(uint celt, T[] rgelt, out uint pceltFetched) {
            if (rgelt == null)
                throw new ArgumentNullException(nameof(rgelt));

            pceltFetched = 0;
            uint count = Math.Min(celt, (uint)rgelt.Length);

            while (pceltFetched < count && position < items.Length)
                rgelt[pceltFetched++] = items[position++];

            return pceltFetched == celt ? HRESULT.S_OK : HRESULT.S_FALSE;
        }

        public int Skip(uint celt) {
            uint remaining = (uint)items.Length - position;
            uint skipped = Math.Min(celt, remaining);

            position += skipped;

            return skipped == celt ? HRESULT.S_OK : HRESULT.S_FALSE;
        }

        public int Reset() {
            position = 0;
            return 0;
        }

        public void Clone(out EnumArrayBase<T> ppEnum) {
            ppEnum = new EnumArrayBase<T>(items, position);
        }
    }
}
