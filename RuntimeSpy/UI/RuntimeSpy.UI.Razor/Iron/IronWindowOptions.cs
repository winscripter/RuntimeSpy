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

using System.Text.Json.Nodes;

namespace RuntimeSpy.UI.Razor.Iron {
    /// <summary>
    /// Options for <see cref="IronRuntime.CreateWindowAsync(IronWindowOptions, Microsoft.AspNetCore.Components.RenderFragment)"/>,
    /// mirroring the options object of iron.js <c>FeCreateWindow</c>.
    /// </summary>
    public sealed class IronWindowOptions {
        /// <summary>
        /// Gets or sets the window title.
        /// </summary>
        public string Title { get; set; } = "";

        /// <summary>
        /// Gets or sets the width in pixels. iron.js uses 400 when unset.
        /// </summary>
        public int? Width { get; set; }

        /// <summary>
        /// Gets or sets the height in pixels. iron.js uses 260 when unset.
        /// </summary>
        public int? Height { get; set; }

        /// <summary>
        /// Gets or sets the left position, relative to the shell. Centered horizontally when unset.
        /// </summary>
        public int? X { get; set; }

        /// <summary>
        /// Gets or sets the top position, relative to the shell. Placed a third of the way down when unset.
        /// </summary>
        public int? Y { get; set; }

        /// <summary>
        /// Gets or sets whether the window blocks the rest of the shell behind a backdrop.
        /// Modal windows cannot be minimized, maximized or resized.
        /// </summary>
        public bool IsModal { get; set; }

        /// <summary>
        /// Gets or sets whether the window uses the tool window style.
        /// </summary>
        public bool IsToolWindow { get; set; }

        /// <summary>
        /// Gets or sets whether the window has a minimize button.
        /// </summary>
        public bool CanMinimize { get; set; } = true;

        /// <summary>
        /// Gets or sets whether the window has a maximize button.
        /// </summary>
        public bool CanMaximize { get; set; } = true;

        /// <summary>
        /// Gets or sets whether the window has an X button. Without it, the window can still be
        /// closed from code with <see cref="IronWindow.CloseAsync"/>.
        /// </summary>
        public bool CanClose { get; set; } = true;

        /// <summary>
        /// Gets or sets whether the window sizes itself to its content after the first render,
        /// ignoring <see cref="Width"/> and <see cref="Height"/>, and grows and shrinks with it.
        /// </summary>
        public bool SizeToContent { get; set; }

        internal JsonObject ToJson() {
            JsonObject o = new() {
                ["title"] = Title,
                ["modal"] = IsModal,
                ["tool"] = IsToolWindow,
                ["minimizable"] = CanMinimize,
                ["maximizable"] = CanMaximize,
                ["closable"] = CanClose,
                ["sizeToContent"] = SizeToContent
            };
            if (Width.HasValue) {
                o["width"] = Width.Value;
            }
            if (Height.HasValue) {
                o["height"] = Height.Value;
            }
            if (X.HasValue) {
                o["x"] = X.Value;
            }
            if (Y.HasValue) {
                o["y"] = Y.Value;
            }
            return o;
        }
    }
}
