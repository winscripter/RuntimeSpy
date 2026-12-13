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
    /// A book or page of a help file's table of contents.
    /// </summary>
    public sealed class HelpContentsNode {
        public HelpContentsNode(string title, string? path) {
            Title = title;
            Path = path;
        }

        public string Title { get; }

        /// <summary>
        /// Gets the page to show, or <see langword="null"/> for a book without a page.
        /// </summary>
        public string? Path { get; }

        public List<HelpContentsNode> Children { get; } = new();

        public override string ToString() => Title;
    }
}
