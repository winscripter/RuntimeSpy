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
using System.Collections.Generic;

namespace RuntimeSpy.Text.ContentTypes {
    /// <summary>
    /// Contains read-only content types.
    /// </summary>
    public sealed class ContentTypeMetadata : IContentTypeMetadata {
        /// <summary>
        /// Ctor.
        /// </summary>
        /// <param name="definitions">The definitions.</param>
        public ContentTypeMetadata(IEnumerable<string> definitions) => ContentTypes = definitions;

        /// <summary>
        /// All content types. These are set via constructor.
        /// </summary>
        public IEnumerable<string> ContentTypes { get; }
    }
}
