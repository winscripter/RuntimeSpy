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
using System;
using System.Threading.Tasks;

namespace RuntimeSpy.UI.Razor.Menus {
    internal sealed class MenuItem : IMenuItem {
        private readonly MenuService service;
        private readonly Menu? children;
        private string text;
        private string? icon;
        private MenuShortcut? shortcut;
        private bool isEnabled = true;
        private bool isVisible = true;
        private bool isChecked;

        public MenuItem(MenuService service, MenuGroup group, MenuItemKind kind, string text, bool isChecked) {
            this.service = service;
            Group = group;
            Kind = kind;
            this.text = text;
            this.isChecked = kind == MenuItemKind.Checkable && isChecked;
            if (kind == MenuItemKind.WithChildren) {
                children = new Menu(service, id: null, text, owner: this);
            }
        }

        public MenuItemKind Kind { get; }

        public IMenuGroup Group { get; }

        public string Text {
            get => text;
            set => Set(ref text, value);
        }

        public string? Icon {
            get => icon;
            set => Set(ref icon, value);
        }

        public MenuShortcut? Shortcut {
            get => shortcut;
            set {
                if (value != null && Kind == MenuItemKind.WithChildren) {
                    throw new InvalidOperationException("An item that opens a submenu cannot have a shortcut.");
                }
                Set(ref shortcut, value);
            }
        }

        public bool IsEnabled {
            get => isEnabled;
            set => Set(ref isEnabled, value);
        }

        public bool IsVisible {
            get => isVisible;
            set => Set(ref isVisible, value);
        }

        public bool IsChecked {
            get => isChecked;
            set {
                if (value && Kind != MenuItemKind.Checkable) {
                    throw new InvalidOperationException($"Only checkable items can be checked. '{text}' is {Kind}.");
                }
                Set(ref isChecked, value);
            }
        }

        public IMenu Children => children
            ?? throw new InvalidOperationException($"'{text}' has no children. Create it with CreateNewMenuWithChildren.");

        public event MenuItemClickHandler? Clicked;

        public async Task PerformClickAsync() {
            if (!isEnabled || Kind == MenuItemKind.WithChildren) {
                return;
            }
            if (Kind == MenuItemKind.Checkable) {
                IsChecked = !isChecked;
            }
            MenuItemClickHandler? handlers = Clicked;
            if (handlers == null) {
                return;
            }
            foreach (MenuItemClickHandler handler in handlers.GetInvocationList()) {
                await handler(this);
            }
        }

        private void Set<T>(ref T field, T value) {
            if (!Equals(field, value)) {
                field = value;
                service.NotifyChanged();
            }
        }
    }
}
