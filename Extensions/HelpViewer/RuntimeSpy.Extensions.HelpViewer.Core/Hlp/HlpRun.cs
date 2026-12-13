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

namespace RuntimeSpy.Extensions.HelpViewer.Core.Hlp {
    /// <summary>
    /// A stretch of text in one font, possibly a hotspot or a picture.
    /// </summary>
    public sealed class HlpRun {
        public HlpRun() {
        }

        public HlpRun(string text, int fontIndex = 0, HlpLink? link = null) {
            Text = text;
            FontIndex = fontIndex;
            Link = link;
        }

        /// <summary>
        /// Gets or sets the text. Line breaks are <c>\n</c> and tabs are <c>\t</c>.
        /// </summary>
        public string Text { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the index of the font in the file's font table.
        /// </summary>
        public int FontIndex { get; set; }

        /// <summary>
        /// Gets or sets the hotspot the run belongs to.
        /// </summary>
        public HlpLink? Link { get; set; }

        /// <summary>
        /// Gets or sets the number of the <c>|bm</c> picture shown by this run.
        /// </summary>
        public int? PictureNumber { get; set; }

        public override string ToString() => Text;
    }
}
