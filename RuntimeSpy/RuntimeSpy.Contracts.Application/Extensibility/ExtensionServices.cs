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
using RuntimeSpy.Contracts.Application.ToolBars;

namespace RuntimeSpy.Contracts.Application.Extensibility {
    /// <summary>
    /// The IDE services an <see cref="Extension"/> can use.
    /// </summary>
    public class ExtensionServices {
        public ExtensionServices(IToolBarService toolBarService, IMenuService menuService) {
            ToolBarService = toolBarService;
            MenuService = menuService;
        }

        /// <summary>
        /// Other services
        /// </summary>
        public MiscellaneousServices MiscellaneousServices { get; set; } = new();

        /// <summary>
        /// Gets the toolbar.
        /// </summary>
        public IToolBarService ToolBarService { get; }

        /// <summary>
        /// Gets the menus of the menu bar.
        /// </summary>
        public IMenuService MenuService { get; }
    }
}
