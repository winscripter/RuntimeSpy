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

using Microsoft.JSInterop;
using RuntimeSpy.Contracts.Application.Menus;
using RuntimeSpy.UI.Razor.Iron;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading.Tasks;

namespace RuntimeSpy.UI.Razor.Menus {
    /// <summary>
    /// The <see cref="IMenuService"/> of the IDE, shown on iron's menu bar.
    /// </summary>
    /// <remarks>
    /// Nothing is drawn until the first <see cref="UpdateAsync"/>, so the built-in menus and the
    /// extensions can all register first. After that, changes are drawn by themselves: all the
    /// changes made in one go (until the code awaits) are drawn together, once.
    /// </remarks>
    public sealed class MenuService : IMenuService {
        private readonly IronRuntime iron;
        private readonly List<Menu> menus = new();
        private bool live;
        private bool updateScheduled;

        public MenuService(IronRuntime iron) {
            this.iron = iron;
        }

        /// <inheritdoc />
        public IReadOnlyList<IMenu> Menus => menus;

        /// <inheritdoc />
        public event EventHandler? Changed;

        /// <inheritdoc />
        public bool TryGet(string id, [NotNullWhen(true)] out IMenu? menu) {
            menu = menus.FirstOrDefault(m => m.Id == id);
            return menu != null;
        }

        /// <inheritdoc />
        public IMenu Register(string id, string text, int index) {
            if (string.IsNullOrEmpty(id)) {
                throw new ArgumentException("A menu needs an id.", nameof(id));
            }
            if (menus.Any(m => m.Id == id)) {
                throw new ArgumentException($"A menu with the id '{id}' is already registered. Use TryGet to find it.", nameof(id));
            }
            Menu menu = new(this, id, text, owner: null);
            Insert(menus, index, menu);
            NotifyChanged();
            return menu;
        }

        /// <inheritdoc />
        public bool Unregister(string id) {
            int removed = menus.RemoveAll(m => m.Id == id);
            if (removed > 0) {
                NotifyChanged();
            }
            return removed > 0;
        }

        /// <inheritdoc />
        public async Task UpdateAsync() {
            updateScheduled = false;
            live = true;
            await iron.Shell.SetMenuBarAsync(menus.Select(BuildTopLevel).ToList());
        }

        /// <summary>
        /// Inserts at a position the way the menu API promises: the new element takes the
        /// position, the ones from there on move forward, and past the end means at the end.
        /// </summary>
        internal static void Insert<T>(List<T> list, int index, T element) {
            if (index < 0) {
                throw new ArgumentOutOfRangeException(nameof(index), index, "The position cannot be negative.");
            }
            list.Insert(Math.Min(index, list.Count), element);
        }

        internal void NotifyChanged() {
            Changed?.Invoke(this, EventArgs.Empty);
            if (live && !updateScheduled) {
                updateScheduled = true;
                _ = UpdateSoonAsync();
            }
        }

        private async Task UpdateSoonAsync() {
            // Let the code that is changing the menus finish, so that a batch of changes is drawn once.
            await Task.Yield();
            if (!updateScheduled) {
                // An explicit UpdateAsync ran in the meantime.
                return;
            }
            try {
                await UpdateAsync();
            } catch (JSException e) {
                Console.WriteLine("[Menus] Could not update the menu bar: " + e.Message);
            }
        }

        private static IronMenuItem BuildTopLevel(Menu menu) {
            IronMenuItem top = new(menu.Text);
            top.Items.AddRange(BuildItems(menu));
            return top;
        }

        /// <summary>
        /// Flattens the groups of a menu, with separators between the groups that have visible items.
        /// </summary>
        private static List<IronMenuItem> BuildItems(Menu menu) {
            List<IronMenuItem> result = new();
            foreach (IMenuGroup group in menu.Groups) {
                List<IronMenuItem> items = group.Items.Where(i => i.IsVisible).Select(i => BuildItem((MenuItem)i)).ToList();
                if (items.Count == 0) {
                    continue;
                }
                if (result.Count > 0) {
                    result.Add(IronMenuItem.Separator);
                }
                result.AddRange(items);
            }
            return result;
        }

        private static IronMenuItem BuildItem(MenuItem item) {
            if (item.Kind == MenuItemKind.WithChildren) {
                IronMenuItem parent = new(item.Text) { Icon = item.Icon };
                parent.Items.AddRange(BuildItems((Menu)item.Children));
                // iron.js can't disable a submenu; an empty or disabled one is shown as a grayed-out item.
                if (parent.Items.Count == 0 || !item.IsEnabled) {
                    parent.Items.Clear();
                    parent.IsDisabled = true;
                }
                return parent;
            }
            return new IronMenuItem(item.Text, () => item.PerformClickAsync()) {
                Icon = item.Icon,
                Shortcut = item.Shortcut?.ToString(),
                IsChecked = item.IsChecked,
                IsDisabled = !item.IsEnabled
            };
        }
    }
}
