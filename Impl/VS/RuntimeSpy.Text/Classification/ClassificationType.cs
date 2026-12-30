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

using Microsoft.VisualStudio.Text.Classification;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RuntimeSpy.Text.Classification {
    /// <summary>
    /// A kind of text, such as a keyword or a comment, that can derive from other kinds.
    /// </summary>
    /// <remarks>Names are compared case-insensitively, as in Visual Studio.</remarks>
    public sealed class ClassificationType : ILayeredClassificationType {
        readonly List<IClassificationType> baseTypes;

        internal ClassificationType(string classification, IEnumerable<IClassificationType> baseTypes, ClassificationLayer layer, bool isTransient) {
            Classification = classification;
            this.baseTypes = baseTypes.ToList();
            Layer = layer;
            IsTransient = isTransient;
        }

        /// <summary>
        /// Gets the name of the classification type.
        /// </summary>
        public string Classification { get; }

        /// <summary>
        /// Gets the types this one derives from.
        /// </summary>
        public IEnumerable<IClassificationType> BaseTypes => baseTypes;

        /// <summary>
        /// Gets the layer of the classification type.
        /// </summary>
        public ClassificationLayer Layer { get; }

        /// <summary>
        /// Gets whether the type was made to combine overlapping classifications, and only lives in this session.
        /// </summary>
        public bool IsTransient { get; }

        /// <summary>
        /// Determines whether this type is, or derives from, a named type.
        /// </summary>
        /// <param name="type">The name.</param>
        /// <returns>Whether this type is of that type.</returns>
        public bool IsOfType(string type) {
            if (string.Equals(Classification, type, StringComparison.OrdinalIgnoreCase)) {
                return true;
            }
            foreach (IClassificationType baseType in baseTypes) {
                if (baseType.IsOfType(type)) {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Gets the name, for the debugger.
        /// </summary>
        /// <returns>The name.</returns>
        public override string ToString() => Classification;

        /// <summary>
        /// Adds a base type, when a definition names a base that is defined later.
        /// </summary>
        internal void AddBaseType(IClassificationType baseType) {
            if (!baseTypes.Contains(baseType)) {
                baseTypes.Add(baseType);
            }
        }
    }
}
