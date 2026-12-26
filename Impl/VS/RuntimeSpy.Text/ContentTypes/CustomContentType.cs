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

using Microsoft.VisualStudio.Utilities;
using RuntimeSpy.Text.Resources;
using System.Collections.Generic;
using System.Globalization;

namespace RuntimeSpy.Text.ContentTypes {
    /// <summary>
    /// A content type whose type name and base types can be provided via constructor.
    /// </summary>
    public sealed class CustomContentType : ContentType {
        /// <summary>
        /// Ctor.
        /// </summary>
        /// <param name="typeName">Custom typename</param>
        /// <param name="displayName">Custom displayname</param>
        /// <param name="baseTypes">Custom base types</param>
        public CustomContentType(string typeName, string displayName, IEnumerable<IContentType> baseTypes) {
            TypeName = typeName;
            DisplayName = displayName;
            BaseTypes = baseTypes;
        }

        /// <summary>
        /// Ctor.
        /// </summary>
        /// <param name="typeName">Custom typename</param>
        /// <param name="baseTypes">Custom base types</param>
        /// <remarks>Built-in display name is localized. If unknown, display name is equal to <paramref name="typeName"/>.</remarks>
        public CustomContentType(string typeName, IEnumerable<IContentType> baseTypes)
            : this(typeName, Strings.ResourceManager.GetString("ContentType_" + typeName, CultureInfo.InvariantCulture) ?? typeName, baseTypes) {
        }

        public override string TypeName { get; }
        public override string DisplayName { get; }
        public override IEnumerable<IContentType> BaseTypes { get; }
    }
}
