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

using EnvDTE;
using System;
using System.Collections;
using System.Collections.Generic;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// <para>
    ///   A simple <see cref="EnvDTE.Properties"/> collection whose properties read and write through
    ///   delegates. Use it for automation objects that expose a handful of fixed properties, such as
    ///   the solution (Name, Path, StartupProject...) or a solution folder.
    /// </para>
    /// </summary>
    public sealed class DTEPropertyCollection : EnvDTE.Properties {
        readonly List<DTEProperty> properties = new();
        readonly DTE dte;
        readonly object parent;

        /// <summary>
        /// Creates an empty collection.
        /// </summary>
        /// <param name="dte">The DTE.</param>
        /// <param name="parent">The object the properties belong to.</param>
        public DTEPropertyCollection(DTE dte, object parent) {
            this.dte = dte;
            this.parent = parent;
        }

        /// <summary>
        /// Adds a property.
        /// </summary>
        /// <param name="name">The property name.</param>
        /// <param name="getter">Reads the value.</param>
        /// <param name="setter">Writes the value, or null for a read-only property.</param>
        /// <returns>This collection, so calls can be chained.</returns>
        public DTEPropertyCollection Add(string name, Func<object?> getter, Action<object?>? setter = null) {
            properties.Add(new DTEProperty(this, name, getter, setter));
            return this;
        }

        /// <summary>
        /// Gets a property by its 1-based index or by its name (ignoring case).
        /// </summary>
        /// <param name="index">An int or a string.</param>
        /// <returns>The property.</returns>
        /// <exception cref="ArgumentException">No property matches <paramref name="index"/>.</exception>
        public EnvDTE.Property Item(object index) {
            switch (index) {
                case int i when i >= 1 && i <= properties.Count:
                    return properties[i - 1];
                case string name:
                    foreach (DTEProperty property in properties) {
                        if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)) {
                            return property;
                        }
                    }
                    break;
            }
            throw new ArgumentException($"There is no property '{index}'", nameof(index));
        }

        public IEnumerator GetEnumerator() => properties.GetEnumerator();

        public object Application => dte;
        public object Parent => parent;
        public int Count => properties.Count;
        public DTE DTE => dte;
    }

    /// <summary>
    /// A property of a <see cref="DTEPropertyCollection"/>.
    /// </summary>
    public sealed class DTEProperty : EnvDTE.Property {
        readonly DTEPropertyCollection collection;
        readonly Func<object?> getter;
        readonly Action<object?>? setter;

        internal DTEProperty(DTEPropertyCollection collection, string name, Func<object?> getter, Action<object?>? setter) {
            this.collection = collection;
            Name = name;
            this.getter = getter;
            this.setter = setter;
        }

        public string Name { get; }

        public bool IsReadOnly => setter is null;

        /// <summary>
        /// The value of the property.
        /// </summary>
        /// <exception cref="InvalidOperationException">The property is read-only.</exception>
        public object Value {
            get => getter()!;
            set {
                if (setter is null) {
                    throw new InvalidOperationException($"The property '{Name}' is read-only");
                }
                setter(value);
            }
        }

        public void let_Value(object lppvReturn) => Value = lppvReturn;

        public object get_IndexedValue(object Index1, object Index2, object Index3, object Index4) => Value;
        public void set_IndexedValue(object Index1, object Index2, object Index3, object Index4, object Val) => Value = Val;

        public short NumIndices => 0;
        public object Application => collection.Application;
        public EnvDTE.Properties Parent => collection;
        public EnvDTE.Properties Collection => collection;

        public object Object {
            get => Value;
            set => Value = value;
        }

        public DTE DTE => collection.DTE;
    }
}
