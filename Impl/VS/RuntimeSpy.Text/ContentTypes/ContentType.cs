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

using Microsoft;
using Microsoft.VisualStudio.Utilities;
using System.Collections.Generic;
using System.Linq;

namespace RuntimeSpy.Text.ContentTypes {
    /// <summary>
    /// Implements the content type.
    /// </summary>
    public abstract class ContentType : IContentType, IContentTypeDefinition {
        /// <summary>
        /// The type of the content type. For example: CSharp, VisualBasic, FSharp, JavaScript, TypeScript, Python, etc.
        /// </summary>
        public abstract string TypeName { get; }

        /// <summary>
        /// The display type of the content type. For example: "C# Source Code", "Python Script", etc.
        /// </summary>
        public abstract string DisplayName { get; }

        /// <summary>
        /// Base types. For example: "Text", "Code", "Binary", "Image", etc.
        /// </summary>
        public abstract IEnumerable<IContentType> BaseTypes { get; }

        string IContentTypeDefinition.Name => TypeName;

        IEnumerable<string> IContentTypeDefinition.BaseDefinitions => BaseTypes.Select(x => x.TypeName);

        public bool IsOfType(string type) {
            Requires.NotNullOrWhiteSpace(type, nameof(type));
            return TypeName == type || BaseTypes.Any(x => x.IsOfType(type));
        }
    }
}
