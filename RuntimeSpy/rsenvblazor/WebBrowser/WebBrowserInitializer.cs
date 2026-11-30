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

using RuntimeSpy.Contracts.Application.Extensibility;
using RuntimeSpy.Contracts.Application.Menus;
using RuntimeSpy.UI.Razor;
using RuntimeSpy.UI.Razor.Iron;

namespace RuntimeSpy.WebBrowser {
    /// <summary>
    /// Registers the Web Browser as a menu.
    /// </summary>
    public class WebBrowserInitializer : Extension {
        protected override void InitializeCore(ExtensionServices extensionServices) {
            IMenuService menuService = extensionServices.MenuService;
            if (!menuService.TryGet(KnownMenuIds.View, out IMenu? view))
                return;
            IMenuGroup g = view.GetOrAddGroup(2);
            IMenuItem newMenu = g.CreateNewClickableMenu(7, "Integrated Browser");
            newMenu.Icon = "🌐";
            newMenu.Clicked += async (e) => {
                RsRazorApplication app = RsRazorApplication.Instance!;
                IronRuntime iron = app.Iron;
                IronDocumentWell well = iron.Documents;
                await well.OpenAsync<WebBrowserControl>(
                    id: "web-browser",
                    title: "Web Browser");
            };
        }
    }
}
