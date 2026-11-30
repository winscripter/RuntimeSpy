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

namespace RuntimeSpy.Extensions.Decompilers.Disassembly {
    public class DisassemblerExtension : Extension {
        protected override void InitializeCore(ExtensionServices extensionServices) {
            IMenuService menuService = extensionServices.MenuService;
            IMenu decompile =
                menuService.TryGet("Decompile", out IMenu? menu)
                ? menu
                : menuService.Register("Decompile", "Decompile", 4);

            IMenuGroup group = decompile.GetOrAddGroup(0);
            IMenuItem disassemble = group.CreateNewClickableMenu(0, "Disassemble");
            disassemble.Clicked += (s) => {
                IronRuntime.Current!.CreateWindowAsync<DisassemblyComponent>(new IronWindowOptions() {
                    Width = 665,
                    Height = 500,
                    Title = "Disassembler",
                    X = 20,
                    Y = 20
                });
                return Task.CompletedTask;
            };
        }
    }
}
