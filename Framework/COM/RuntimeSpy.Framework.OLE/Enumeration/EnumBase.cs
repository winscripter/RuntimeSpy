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
using System.Collections.Generic;

namespace RuntimeSpy.OLE.Enumeration {
    /// <summary>
    /// Class for building enumerators in the COM IEnum-like design.
    /// </summary>
    sealed class EnumBase<T> : IDisposable {
        IEnumerator<T> items;
        int position; // for Clone
        readonly Func<IEnumerator<T>?> resetter;
        bool disposedValue;

        public EnumBase(IEnumerator<T> items, Func<IEnumerator<T>?> resetter) {
            this.items = items;
            this.resetter = resetter;
        }

        public EnumBase(IEnumerable<T> items, Func<IEnumerable<T>?> resetter) {
            this.items = items.GetEnumerator();
            this.resetter = () => {
                IEnumerable<T>? enumerable = resetter();
                return enumerable?.GetEnumerator();
            };
        }

        public int Next(uint celt, T[] rgelt, out uint pceltFetched) {
            if (rgelt == null)
                throw new ArgumentNullException(nameof(rgelt));

            pceltFetched = 0;
            uint numIterations = Math.Min(celt, (uint)rgelt.Length);
            int i;
            for (i = 0; i < numIterations; i++) {
                if (!items.MoveNext()) {
                    break;
                }
                T current = items.Current;
                rgelt[i] = current;
                position++;
            }

            pceltFetched = (uint)i;
            return (pceltFetched == celt).ToHRESULT();
        }

        public int Skip(uint celt) {
            uint i;
            for (i = 0; i < celt; i++) {
                if (!items.MoveNext()) {
                    break;
                }
                position++;
            }
            return (i == celt).ToHRESULT();
        }

        public int Reset() {
            IEnumerator<T>? newEnumerator = resetter();
            if (newEnumerator is null) {
                return HRESULT.S_FALSE;
            }
            items.Dispose();
            items = newEnumerator;
            position = 0;
            return HRESULT.S_OK;
        }

        public void Clone(out EnumBase<T>? ppEnum) {
            IEnumerator<T>? newEnumerator = resetter();
            if (newEnumerator is null) {
                ppEnum = null;
                return;
            }

            ppEnum = new(newEnumerator, resetter);

            if (ppEnum.Skip((uint)position) != HRESULT.S_OK) {
                ppEnum.Dispose();
                ppEnum = null;
            }
        }

        void Dispose(bool disposing) {
            if (!disposedValue) {
                if (disposing) {
                    items.Dispose();
                }

                disposedValue = true;
            }
        }

        public void Dispose() {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }
}
