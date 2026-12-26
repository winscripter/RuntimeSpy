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
using System;
using System.Collections.Generic;
using System.Linq;
using UnknownCType = RuntimeSpy.Text.ContentTypes.UnknownContentType;

namespace RuntimeSpy.Text.ContentTypes {
    /// <summary>
    /// Implements a service that represents a collection of content types.
    /// </summary>
    [System.ComponentModel.Composition.Export(typeof(IContentTypeRegistryService))]
    public class ContentTypeRegistryService : IContentTypeRegistryService {
        readonly List<IContentType> allContentTypes = new();

        /// <summary>
        /// Special content type for an unknown content type.
        /// </summary>
        public IContentType UnknownContentType => UnknownCType.Instance;

        public IEnumerable<IContentType> ContentTypes => allContentTypes;

        public IContentType AddContentType(string typeName, IEnumerable<string> baseTypeNames) {
            IContentType? existing = allContentTypes.FirstOrDefault(x => x.TypeName == typeName);
            if (existing is not null) {
                return existing;
            }

            // Creating a hash set can be a performance benefit for constant lookups
            HashSet<string> hashSet = new(baseTypeNames);
            IEnumerable<IContentType> baseTypes = allContentTypes.Where(x => hashSet.Contains(x.TypeName, StringComparer.InvariantCultureIgnoreCase));
            CustomContentType custom = new(typeName, baseTypes);

            allContentTypes.Add(custom);
            return custom;
        }

        public IContentType GetContentType(string typeName) {
            return allContentTypes.FirstOrDefault(x => x.TypeName == typeName) ?? throw new InvalidOperationException("Can't find content type named " + typeName);
        }

        public void RemoveContentType(string typeName) {
            IContentType? target = allContentTypes.FirstOrDefault(x => x.TypeName == typeName);
            if (target is not null) {
                allContentTypes.Remove(target);
            }
        }
    }
}
