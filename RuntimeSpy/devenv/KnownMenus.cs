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
using RuntimeSpy.UI.Razor;

namespace devenv {
    public static class KnownMenus {
        public static readonly IMenu Tools = RsRazorApplication.Instance!.MenuService.TryGet(KnownMenuIds.Tools, out IMenu? menu)
            ? menu
            : RsRazorApplication.Instance!.MenuService.Register(KnownMenuIds.Tools, "Tools", 5);

        public static readonly IMenu Help = RsRazorApplication.Instance!.MenuService.TryGet(KnownMenuIds.Help, out IMenu? menu)
            ? menu
            : RsRazorApplication.Instance!.MenuService.Register(KnownMenuIds.Help, "Help", RsRazorApplication.Instance!.MenuService.Menus.Count);
    }
}
