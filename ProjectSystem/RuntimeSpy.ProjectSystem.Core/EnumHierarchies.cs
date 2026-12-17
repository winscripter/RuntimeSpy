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

using Microsoft.VisualStudio.Shell.Interop;
using RuntimeSpy.ProjectSystem.Core.Utils;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// Implements <see cref="IEnumHierarchies"/>.
    /// </summary>
    public sealed class EnumHierarchies : IEnumHierarchies {
        readonly IVsHierarchy[] children;
        int n;

        EnumHierarchies(IVsHierarchy[] children, int n) {
            this.children = children;
            this.n = n;
        }

        public EnumHierarchies(IVsHierarchy[] children)
            : this(children, 0) {
        }

        public int Next(uint celt, IVsHierarchy[] rgelt, out uint pceltFetched) {
            pceltFetched = 0;

            if (rgelt is null)
                return HResult.E_POINTER;

            if (celt > rgelt.Length)
                return HResult.E_INVALIDARG;

            while (pceltFetched < celt && n < children.Length) {
                rgelt[pceltFetched++] = children[n++];
            }

            return pceltFetched == celt ? HResult.S_OK : HResult.S_FALSE;
        }

        public int Skip(uint celt) {
            uint remaining = (uint)(children.Length - n);

            if (celt > remaining) {
                n = children.Length;
                return HResult.S_FALSE;
            }

            n += (int)celt;
            return HResult.S_OK;
        }

        public int Reset() {
            n = 0;
            return HResult.S_OK;
        }

        public int Clone(out IEnumHierarchies ppenum) {
            ppenum = new EnumHierarchies(children, n);
            return HResult.S_OK;
        }
    }
}
