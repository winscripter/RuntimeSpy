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

namespace RuntimeSpy.Contracts.Application.ToolBars {
    public sealed class ToolBarItem {
        public ToolBarItem(string icon, string name, bool expandName) {
            Icon = icon;
            Name = name;
            ExpandName = expandName;
        }

        public string Icon { get; }
        public string Name { get; }
        public bool ExpandName { get; }
        public event EventHandler? OnClick;

        /// <summary>
        /// Raises <see cref="OnClick"/>, as if the user clicked the item.
        /// </summary>
        public void PerformClick() {
            OnClick?.Invoke(this, EventArgs.Empty);
        }
    }
}
