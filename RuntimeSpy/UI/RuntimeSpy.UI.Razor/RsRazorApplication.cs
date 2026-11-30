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
using RuntimeSpy.Contracts.Application.ToolBars;
using RuntimeSpy.UI.Razor.Components;
using RuntimeSpy.UI.Razor.Iron;
using RuntimeSpy.UI.Razor.Menus;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace RuntimeSpy.UI.Razor {
    public class RsRazorApplication {
        public static RsRazorApplication? Instance { get; private set; }

        private readonly IJSRuntime javascriptRuntime;
        private bool didApplicationInitialize;
        private IronWindow? rubberDuckWindow;

        public RsRazorApplication(IJSRuntime js, IToolBarService tbs, IronRuntime iron) {
            javascriptRuntime = js;
            Shell = new(javascriptRuntime);
            ToolBarService = tbs;
            Iron = iron;
            MenuService = new MenuService(iron);
        }

        public IJSRuntime JSRuntime => javascriptRuntime;

        public RsRazorShell Shell { get; }

        public IToolBarService ToolBarService { get; }

        public IronRuntime Iron { get; }

        /// <summary>
        /// Gets the menus of the menu bar. The built-in ones are registered by <see cref="InitAsync"/>.
        /// </summary>
        public IMenuService MenuService { get; }

        public async Task InitAsync() {
            if (!didApplicationInitialize) {
                didApplicationInitialize = true;
                await Iron.StartAsync();
                BuiltInMenus.Register(MenuService, Iron);
                await MenuService.UpdateAsync();
            } else {
                throw new Exception("Attempted double-initialization of the application");
            }
        }

        public bool TrySetAsGlobalInstance() {
            if (Instance == null) {
                Instance = this;
                return true;
            }
            return false;
        }

        public async Task StartupAsync() {
            ToolBarService.GetOrAddGroup(0).Add(new ToolBarItem("📄", "New file", false));
            ToolBarService.GetOrAddGroup(0).Add(new ToolBarItem("📁", "New folder", false));

            ToolBarService.GetOrAddGroup(1).Add(new ToolBarItem("▶️", "Start", true));
        }
    }
}
