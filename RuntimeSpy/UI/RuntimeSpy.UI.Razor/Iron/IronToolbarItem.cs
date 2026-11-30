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
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace RuntimeSpy.UI.Razor.Iron {
    /// <summary>
    /// A button of the shell toolbar (<c>FeCreateToolbar</c>).
    /// </summary>
    public sealed class IronToolbarItem {
        /// <summary>
        /// Creates a toolbar button.
        /// </summary>
        /// <param name="icon">The icon text, usually an emoji.</param>
        /// <param name="title">The tooltip.</param>
        /// <param name="action">What to run when the button is clicked.</param>
        public IronToolbarItem(string icon, string title, Func<Task> action) {
            Icon = icon;
            Title = title;
            Action = action;
        }

        /// <summary>
        /// Creates a toolbar button.
        /// </summary>
        /// <param name="icon">The icon text, usually an emoji.</param>
        /// <param name="title">The tooltip.</param>
        /// <param name="action">What to run when the button is clicked.</param>
        public IronToolbarItem(string icon, string title, System.Action action)
            : this(icon, title, () => {
                action();
                return Task.CompletedTask;
            }) {
        }

        private IronToolbarItem() {
            Icon = "";
            Title = "";
            IsSeparator = true;
        }

        /// <summary>
        /// Gets a new separator.
        /// </summary>
        public static IronToolbarItem Separator => new();

        /// <summary>
        /// Gets whether this item is a separator.
        /// </summary>
        public bool IsSeparator { get; }

        /// <summary>
        /// Gets or sets the icon text, usually an emoji.
        /// </summary>
        public string Icon { get; set; }

        /// <summary>
        /// Gets or sets text shown after the icon, such as "Start". Icon only when <see langword="null"/>.
        /// </summary>
        public string? Label { get; set; }

        /// <summary>
        /// Gets or sets the tooltip.
        /// </summary>
        public string Title { get; set; }

        /// <summary>
        /// Gets or sets what to run when the button is clicked.
        /// </summary>
        public Func<Task>? Action { get; set; }

        internal static JsonArray ToJson(IEnumerable<IronToolbarItem> items, IronCallbackDispatcher callbacks, string scope) {
            JsonArray array = new();
            foreach (IronToolbarItem item in items) {
                if (item.IsSeparator) {
                    array.Add(new JsonObject { ["separator"] = true });
                    continue;
                }
                JsonObject o = new() {
                    ["icon"] = item.Icon,
                    ["title"] = item.Title
                };
                if (item.Label != null) {
                    o["label"] = item.Label;
                }
                if (item.Action != null) {
                    o["actionId"] = callbacks.Register(scope, item.Action);
                }
                array.Add(o);
            }
            return array;
        }
    }
}
