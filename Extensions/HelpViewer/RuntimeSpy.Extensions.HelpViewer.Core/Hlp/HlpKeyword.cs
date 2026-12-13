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

namespace RuntimeSpy.Extensions.HelpViewer.Core.Hlp {
    /// <summary>
    /// A keyword of the WinHelp index and the topics it leads to.
    /// </summary>
    public sealed class HlpKeyword {
        public HlpKeyword(string text) => Text = text;

        public string Text { get; }

        /// <summary>
        /// Gets the indexes of the topics.
        /// </summary>
        public List<int> TopicIndexes { get; } = new();

        public override string ToString() => Text;
    }
}
