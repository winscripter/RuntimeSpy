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

using RuntimeSpy.Contracts.Application.Menus;
using System.Collections.Generic;

namespace RuntimeSpy.UI.Razor.Menus {
    internal sealed class MenuGroup : IMenuGroup {
        private readonly MenuService service;
        private readonly List<IMenuItem> items = new();

        public MenuGroup(MenuService service, Menu menu, int index) {
            this.service = service;
            Menu = menu;
            Index = index;
        }

        public int Index { get; }

        public IMenu Menu { get; }

        public IReadOnlyList<IMenuItem> Items => items;

        public IMenuItem CreateNewClickableMenu(int index, string text) {
            return Add(index, new MenuItem(service, this, MenuItemKind.Clickable, text, isChecked: false));
        }

        public IMenuItem CreateNewCheckableMenu(int index, string text, bool isChecked) {
            return Add(index, new MenuItem(service, this, MenuItemKind.Checkable, text, isChecked));
        }

        public IMenuItem CreateNewMenuWithChildren(int index, string text) {
            return Add(index, new MenuItem(service, this, MenuItemKind.WithChildren, text, isChecked: false));
        }

        public bool Remove(IMenuItem item) {
            if (!items.Remove(item)) {
                return false;
            }
            service.NotifyChanged();
            return true;
        }

        private IMenuItem Add(int index, MenuItem item) {
            MenuService.Insert(items, index, item);
            service.NotifyChanged();
            return item;
        }
    }
}
