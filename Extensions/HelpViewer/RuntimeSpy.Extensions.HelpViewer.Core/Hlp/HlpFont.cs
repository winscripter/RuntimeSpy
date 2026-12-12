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
    /// A font descriptor of the <c>|FONT</c> file.
    /// </summary>
    public sealed class HlpFont {
        public HlpFont() {
        }

        public HlpFont(string faceName, int halfPoints, bool bold = false, bool italic = false) {
            FaceName = faceName;
            HalfPoints = halfPoints;
            Bold = bold;
            Italic = italic;
        }

        public string FaceName { get; set; } = "Arial";

        /// <summary>
        /// Gets or sets the size in half points: 20 is 10 pt.
        /// </summary>
        public int HalfPoints { get; set; } = 20;

        public bool Bold { get; set; }

        public bool Italic { get; set; }

        public bool Underline { get; set; }

        public bool StrikeOut { get; set; }

        public bool SmallCaps { get; set; }

        /// <summary>
        /// Gets or sets the font family: 1 modern (fixed pitch), 2 roman, 3 swiss, 4 script, 5 decorative.
        /// </summary>
        public int Family { get; set; } = 3;

        /// <summary>
        /// Gets or sets the text color as 0xRRGGBB.
        /// </summary>
        public int Color { get; set; }

        public override string ToString() => $"{FaceName} {HalfPoints / 2.0}pt{(Bold ? " bold" : "")}{(Italic ? " italic" : "")}";
    }
}
