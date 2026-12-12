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
    /// A paragraph of a WinHelp topic, or one cell of a table row.
    /// </summary>
    public sealed class HlpParagraph {
        public HlpParagraph() {
        }

        public HlpParagraph(params HlpRun[] runs) => Runs.AddRange(runs);

        public List<HlpRun> Runs { get; } = new();

        public HlpAlignment Alignment { get; set; }

        /// <summary>
        /// Gets or sets the table column of the cell, or <see langword="null"/> outside tables.
        /// </summary>
        public int? TableColumn { get; set; }

        /// <summary>
        /// Gets or sets whether the paragraph is in the non-scrolling region at the top of the topic.
        /// </summary>
        public bool IsNonScrolling { get; set; }

        /// <summary>
        /// Gets the plain text of the paragraph.
        /// </summary>
        public string Text => string.Concat(Runs.Select(r => r.Text));

        public override string ToString() => Text;
    }
}
