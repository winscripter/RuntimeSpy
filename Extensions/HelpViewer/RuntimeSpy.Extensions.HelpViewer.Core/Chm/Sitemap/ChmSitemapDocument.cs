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
using System.Linq;

namespace RuntimeSpy.Extensions.HelpViewer.Core.Chm.Sitemap {
    /// <summary>
    /// An HTML Help sitemap: a table of contents (<c>.hhc</c>) or a keyword index (<c>.hhk</c>).
    /// </summary>
    public sealed class ChmSitemapDocument {
        /// <summary>
        /// Gets the <c>text/site properties</c> parameters, such as <c>ImageType</c>.
        /// </summary>
        public List<KeyValuePair<string, string>> Properties { get; } = new();

        /// <summary>
        /// Gets the top-level entries.
        /// </summary>
        public List<ChmSitemapEntry> Entries { get; } = new();

        /// <summary>
        /// Enumerates every entry, depth first.
        /// </summary>
        /// <returns>The entries.</returns>
        public IEnumerable<ChmSitemapEntry> Flatten() => Entries.SelectMany(e => e.Flatten());
    }
}
