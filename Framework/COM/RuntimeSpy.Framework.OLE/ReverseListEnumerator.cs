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

using System.Collections;
using System.Collections.Generic;

namespace RuntimeSpy.OLE {
    sealed class ReverseListEnumerator<T> : IEnumerator<T>
        where T : notnull {
        readonly List<T> list;
        int count;

        public ReverseListEnumerator(List<T> list) {
            this.list = list;
            count = list.Count;
        }

        public T Current => list[count];
        object IEnumerator.Current => Current;

        public void Dispose() {
        }

        public bool MoveNext() {
            if (count > 0) {
                count--;
                return true;
            }
            return false;
        }

        public void Reset() {
            count = list.Count;
        }
    }
}
