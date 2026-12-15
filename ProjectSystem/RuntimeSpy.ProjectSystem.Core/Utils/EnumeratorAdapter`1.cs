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

using System;
using System.Collections;
using System.Collections.Generic;

namespace RuntimeSpy.ProjectSystem.Core.Utils {
    /// <summary>
    /// Creates a generic enumerator over a non-generic enumerator.
    /// </summary>
    sealed class EnumeratorAdapter<T> : IEnumerator<T>
        where T : notnull {
        readonly IEnumerator enumerator;

        public EnumeratorAdapter(IEnumerator enumerator) {
            this.enumerator = enumerator;
        }

        public T Current => (T)enumerator.Current;

        object IEnumerator.Current => Current;

        public bool MoveNext() => enumerator.MoveNext();

        public void Reset() => enumerator.Reset();

        public void Dispose() {
            (enumerator as IDisposable)?.Dispose();
        }
    }
}
