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

namespace RuntimeSpy.Extensions.HelpViewer.Core {
    /// <summary>
    /// A keyword of a help file's index.
    /// </summary>
    public sealed class HelpIndexEntry {
        public HelpIndexEntry(string keyword) => Keyword = keyword;

        public string Keyword { get; }

        /// <summary>
        /// Gets the pages the keyword leads to, as title and path.
        /// </summary>
        public List<KeyValuePair<string, string>> Targets { get; } = new();

        /// <summary>
        /// Gets the sub-keywords.
        /// </summary>
        public List<HelpIndexEntry> Children { get; } = new();

        public override string ToString() => Keyword;
    }
}
