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

using ClassicUI.Core;
using RuntimeSpy.Contracts.Application.Extensibility;
using RuntimeSpy.Contracts.Application.Menus;
using RuntimeSpy.UI.Razor.Iron;
using System.Threading.Tasks;

namespace SoundServer {
    public class SoundServerExtension : Extension {
        protected override void InitializeCore(ExtensionServices extensionServices) {
            RegisterMenus();

            void RegisterMenus() {
                extensionServices.MenuService.TryGet(KnownMenuIds.Tools, out IMenu? menu);
                if (menu is not null) {
                    IMenuGroup g = menu.GetOrAddGroup(5);
                    IMenuItem soundServer = g.CreateNewMenuWithChildren(0, "Sound Server");
                    IMenuGroup firstGroup = soundServer.Children.GetOrAddGroup(0);

                    IMenuItem attach = firstGroup.CreateNewClickableMenu(0, "Attach...");
                    IMenuItem test = firstGroup.CreateNewClickableMenu(1, "Test");

                    attach.Clicked += x => {
                        AttachComponent.Display(extensionServices.MiscellaneousServices.GetService<IScopedClassicUIComponents>()!);
                        return Task.CompletedTask;
                    };

                    test.Clicked += x => {
                        IronMessageBox.ShowAsync("This is an example error message, which should trigger the sound.", "RuntimeSpy", IronMessageBoxButtons.OK, IronMessageBoxIcon.Error);
                        return Task.CompletedTask;
                    };
                }
            }
        }
    }
}
