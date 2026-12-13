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

namespace RuntimeSpy.Extensions.HelpViewer.Core.Hlp {
    /// <summary>
    /// A topic of a WinHelp file.
    /// </summary>
    public sealed class HlpTopic {
        public HlpTopic() {
        }

        public HlpTopic(string title, params string[] contextNames) {
            Title = title;
            ContextNames.AddRange(contextNames);
        }

        /// <summary>
        /// Gets or sets the position of the topic in the file.
        /// </summary>
        public int Index { get; set; }

        public string Title { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the topic offset, the address that links, keywords and titles refer to.
        /// </summary>
        public int TopicOffset { get; set; }

        /// <summary>
        /// Gets the context strings of the topic. Used by the writer; files only store their hashes,
        /// which the reader lists in <see cref="ContextHashes"/>.
        /// </summary>
        public List<string> ContextNames { get; } = new();

        /// <summary>
        /// Gets the hashes of the context strings that lead to this topic.
        /// </summary>
        public List<int> ContextHashes { get; } = new();

        /// <summary>
        /// Gets the keywords of the topic. Used by the writer; the reader lists them in <see cref="HlpFile.Keywords"/>.
        /// </summary>
        public List<string> Keywords { get; } = new();

        /// <summary>
        /// Gets the macros that run when the topic opens.
        /// </summary>
        public List<string> Macros { get; } = new();

        public List<HlpParagraph> Paragraphs { get; } = new();

        /// <summary>
        /// Gets the plain text of the topic, one line per paragraph.
        /// </summary>
        public string Text => string.Join("\n", Paragraphs.Select(p => p.Text));

        public override string ToString() => Title;
    }
}
