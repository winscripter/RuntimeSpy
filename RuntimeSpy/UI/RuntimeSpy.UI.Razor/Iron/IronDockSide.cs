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

namespace RuntimeSpy.UI.Razor.Iron {
    /// <summary>
    /// Where a tool window is docked.
    /// </summary>
    public enum IronDockSide {
        Left,
        Right,
        Top,
        Bottom,

        /// <summary>
        /// As a tab in the document well, next to the documents.
        /// </summary>
        Tab
    }

    internal static class IronDockSideExtensions {
        public static string ToJs(this IronDockSide side) {
            return side switch {
                IronDockSide.Left => "left",
                IronDockSide.Right => "right",
                IronDockSide.Top => "top",
                IronDockSide.Bottom => "bottom",
                _ => "tab"
            };
        }
    }
}
