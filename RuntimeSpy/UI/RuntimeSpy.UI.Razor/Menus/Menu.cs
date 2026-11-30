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
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace RuntimeSpy.UI.Razor.Menus {
    internal sealed class Menu : IMenu {
        private readonly MenuService service;
        private readonly SortedDictionary<int, MenuGroup> groups = new();
        private string text;

        public Menu(MenuService service, string? id, string text, MenuItem? owner) {
            this.service = service;
            Id = id;
            this.text = text;
            Owner = owner;
        }

        public string? Id { get; }

        public string Text {
            get => Owner?.Text ?? text;
            set {
                if (Owner != null) {
                    Owner.Text = value;
                } else if (text != value) {
                    text = value;
                    service.NotifyChanged();
                }
            }
        }

        public IMenuItem? Owner { get; }

        public IReadOnlyList<IMenuGroup> Groups => groups.Values.ToList();

        public IMenuGroup GetOrAddGroup(int index) {
            if (!groups.TryGetValue(index, out MenuGroup? group)) {
                group = new MenuGroup(service, this, index);
                groups[index] = group;
                // An empty group draws nothing, so there is nothing to update yet.
            }
            return group;
        }

        public bool TryGetGroup(int index, [NotNullWhen(true)] out IMenuGroup? group) {
            bool found = groups.TryGetValue(index, out MenuGroup? g);
            group = g;
            return found;
        }

        public bool RemoveGroup(int index) {
            if (!groups.Remove(index)) {
                return false;
            }
            service.NotifyChanged();
            return true;
        }
    }
}
