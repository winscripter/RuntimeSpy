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

namespace RuntimeSpy.ProjectSystem.Core.Utils {
    /// <summary>
    /// Basically <see cref="HashSet{T}"/> if you could quickly get an nth element from it. It
    /// combines the access performance of <see cref="List{T}"/> with deduplication performance
    /// of <see cref="HashSet{T}"/>.
    /// </summary>
    /// <typeparam name="T">Type of the list</typeparam>
    sealed class UniqueList<T> : IEnumerable<T> {
        readonly List<T> list = new();
        readonly HashSet<T> set = new();

        public int Count => list.Count;

        public T this[int index] => list[index];

        public bool Add(T item) {
            if (!set.Add(item))
                return false;

            list.Add(item);
            return true;
        }

        public bool Remove(T item) {
            if (!set.Remove(item))
                return false;

            list.Remove(item);
            return true;
        }

        public bool RemoveAt(int index) {
            if (index >= list.Count || index < 0)
                return false;

            T item = list[index];
            list.RemoveAt(index);
            set.Remove(item);
            return true;
        }

        public bool Contains(T item) => set.Contains(item);

        public void Clear() {
            list.Clear();
            set.Clear();
        }

        public List<T>.Enumerator GetEnumerator() => list.GetEnumerator();

        IEnumerator<T> IEnumerable<T>.GetEnumerator() => GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
