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
    /// An entry of a menu bar menu or context menu.
    /// </summary>
    /// <remarks>
    /// Submenus are built with a collection initializer:
    /// <code>
    /// new IronMenuItem("File") {
    ///     Items = {
    ///         new IronMenuItem("New File", NewFileAsync) { Shortcut = "Ctrl+N" },
    ///         IronMenuItem.Separator,
    ///         new IronMenuItem("Exit", () =&gt; iron.Shell.CloseAsync())
    ///     }
    /// }
    /// </code>
    /// </remarks>
    public sealed class IronMenuItem {
        /// <summary>
        /// Creates a menu item without an action, typically a submenu.
        /// </summary>
        /// <param name="label">The text of the item.</param>
        public IronMenuItem(string label) {
            Label = label;
        }

        /// <summary>
        /// Creates a menu item that runs an asynchronous action when clicked.
        /// </summary>
        /// <param name="label">The text of the item.</param>
        /// <param name="action">What to run when the item is clicked.</param>
        public IronMenuItem(string label, Func<Task> action) {
            Label = label;
            Action = action;
        }

        /// <summary>
        /// Creates a menu item that runs an action when clicked.
        /// </summary>
        /// <param name="label">The text of the item.</param>
        /// <param name="action">What to run when the item is clicked.</param>
        public IronMenuItem(string label, System.Action action) {
            Label = label;
            Action = () => {
                action();
                return Task.CompletedTask;
            };
        }

        private IronMenuItem() {
            Label = "";
            IsSeparator = true;
        }

        /// <summary>
        /// Gets a new separator line.
        /// </summary>
        public static IronMenuItem Separator => new();

        /// <summary>
        /// Gets whether this item is a separator line.
        /// </summary>
        public bool IsSeparator { get; }

        /// <summary>
        /// Gets or sets the text of the item.
        /// </summary>
        public string Label { get; set; }

        /// <summary>
        /// Gets or sets the shortcut text shown on the right, such as <c>Ctrl+Shift+S</c>.
        /// </summary>
        /// <remarks>
        /// On the menu bar the shortcut is also bound as a key: iron.js matches it as
        /// modifiers in the order Ctrl+, Alt+, Shift+, followed by the uppercased key or
        /// a key name like <c>F5</c> or <c>Enter</c>.
        /// </remarks>
        public string? Shortcut { get; set; }

        /// <summary>
        /// Gets or sets the icon shown left of the text, usually an emoji, or <see langword="null"/> for none.
        /// The check mark takes its place while <see cref="IsChecked"/> is set.
        /// </summary>
        public string? Icon { get; set; }

        /// <summary>
        /// Gets or sets whether a check mark is shown.
        /// </summary>
        public bool IsChecked { get; set; }

        /// <summary>
        /// Gets or sets whether the item is grayed out and cannot be clicked.
        /// </summary>
        public bool IsDisabled { get; set; }

        /// <summary>
        /// Gets or sets what to run when the item is clicked.
        /// </summary>
        public Func<Task>? Action { get; set; }

        /// <summary>
        /// Gets the submenu items. An item with items opens a submenu instead of running <see cref="Action"/>.
        /// </summary>
        public List<IronMenuItem> Items { get; } = new();

        internal static JsonArray ToJson(IEnumerable<IronMenuItem> items, IronCallbackDispatcher callbacks, string scope) {
            JsonArray array = new();
            foreach (IronMenuItem item in items) {
                array.Add(item.ToJson(callbacks, scope));
            }
            return array;
        }

        private JsonObject ToJson(IronCallbackDispatcher callbacks, string scope) {
            if (IsSeparator) {
                return new JsonObject { ["separator"] = true };
            }
            JsonObject o = new() {
                ["label"] = Label,
                ["checked"] = IsChecked,
                ["disabled"] = IsDisabled
            };
            if (Shortcut != null) {
                o["shortcut"] = Shortcut;
            }
            if (Icon != null) {
                o["icon"] = Icon;
            }
            if (Items.Count > 0) {
                o["items"] = ToJson(Items, callbacks, scope);
            } else if (Action != null) {
                o["actionId"] = callbacks.Register(scope, Action);
            }
            return o;
        }
    }
}
