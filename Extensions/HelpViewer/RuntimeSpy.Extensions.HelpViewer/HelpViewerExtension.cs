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
using RuntimeSpy.UI.Razor.Iron;

namespace RuntimeSpy.Extensions.HelpViewer {
    /// <summary>
    /// Adds Help &gt; Help Viewer, which opens <c>.chm</c> and <c>.hlp</c> files in a document tab.
    /// </summary>
    public class HelpViewerExtension : Extension {
        public const string DocumentId = "help-viewer";

        protected override void InitializeCore(ExtensionServices extensionServices) {
            IMenuService menuService = extensionServices.MenuService;
            IMenu help = menuService.TryGet(KnownMenuIds.Help, out IMenu? menu)
                ? menu
                : menuService.Register(KnownMenuIds.Help, "Help", menuService.Menus.Count); // last

            IMenuItem viewer = help.GetOrAddGroup(0).CreateNewClickableMenu(0, "Help Viewer...");
            viewer.Icon = "📘";
            viewer.Clicked += async _ => {
                if (IronRuntime.Current is IronRuntime iron) {
                    await iron.Documents.OpenAsync<HelpViewerComponent>(DocumentId, "Help Viewer");
                }
            };
        }
    }
}
