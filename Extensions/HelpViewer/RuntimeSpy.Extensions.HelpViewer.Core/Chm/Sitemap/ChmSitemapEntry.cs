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
using System.Collections.Generic;

namespace RuntimeSpy.Extensions.HelpViewer.Core.Chm.Sitemap {
    /// <summary>
    /// One <c>text/sitemap</c> object of a sitemap: a book or page of the table of contents,
    /// or a keyword of the index.
    /// </summary>
    public sealed class ChmSitemapEntry {
        public ChmSitemapEntry() {
        }

        public ChmSitemapEntry(string name, string? local) {
            Parameters.Add(new KeyValuePair<string, string>("Name", name));
            if (local != null) {
                Parameters.Add(new KeyValuePair<string, string>("Local", local));
            }
        }

        /// <summary>
        /// Gets the parameters in document order. Index entries can repeat <c>Name</c> and <c>Local</c>
        /// once for each topic that a keyword refers to.
        /// </summary>
        public List<KeyValuePair<string, string>> Parameters { get; } = new();

        /// <summary>
        /// Gets the nested entries.
        /// </summary>
        public List<ChmSitemapEntry> Children { get; } = new();

        /// <summary>
        /// Gets the first <c>Name</c>: the title, or the keyword of an index entry.
        /// </summary>
        public string Name => GetParameter("Name") ?? string.Empty;

        /// <summary>
        /// Gets the first <c>Local</c>: the page that the entry opens.
        /// </summary>
        public string? Local => GetParameter("Local");

        /// <summary>
        /// Gets the pages that an entry points to, with their titles. For a table of contents this is the page
        /// itself; an index keyword may list several topics as <c>Name</c>/<c>Local</c> pairs after the keyword.
        /// </summary>
        public IReadOnlyList<KeyValuePair<string, string>> Targets {
            get {
                List<KeyValuePair<string, string>> targets = new();
                string? pendingName = null;
                bool first = true;
                foreach (KeyValuePair<string, string> parameter in Parameters) {
                    if (parameter.Key.Equals("Name", StringComparison.OrdinalIgnoreCase)) {
                        if (!first) {
                            pendingName = parameter.Value;
                        }
                        first = false;
                    } else if (parameter.Key.Equals("Local", StringComparison.OrdinalIgnoreCase)) {
                        targets.Add(new KeyValuePair<string, string>(pendingName ?? Name, parameter.Value));
                        pendingName = null;
                    }
                }
                return targets;
            }
        }

        /// <summary>
        /// Gets a parameter by name, case-insensitively.
        /// </summary>
        /// <param name="name">The parameter name.</param>
        /// <returns>The first value, or <see langword="null"/>.</returns>
        public string? GetParameter(string name) {
            foreach (KeyValuePair<string, string> parameter in Parameters) {
                if (parameter.Key.Equals(name, StringComparison.OrdinalIgnoreCase)) {
                    return parameter.Value;
                }
            }
            return null;
        }

        /// <summary>
        /// Enumerates this entry and its descendants, depth first.
        /// </summary>
        /// <returns>The entries.</returns>
        public IEnumerable<ChmSitemapEntry> Flatten() {
            yield return this;
            foreach (ChmSitemapEntry child in Children) {
                foreach (ChmSitemapEntry descendant in child.Flatten()) {
                    yield return descendant;
                }
            }
        }

        public override string ToString() => Local == null ? Name : $"{Name} ({Local})";
    }
}
