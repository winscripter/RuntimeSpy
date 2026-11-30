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

namespace RuntimeSpy.Contracts.Application.Menus {
    /// <summary>
    /// Ids of the menu bar's menus, for <see cref="IMenuService.TryGet"/>. File, Edit, View, Debug,
    /// Window and Help are built in; the others are free for extensions to register.
    /// </summary>
    public static class KnownMenuIds {
        public const string File = nameof(File);
        public const string Edit = nameof(Edit);
        public const string View = nameof(View);
        public const string Project = nameof(Project);
        public const string Build = nameof(Build);
        public const string Debug = nameof(Debug);
        public const string Tools = nameof(Tools);
        public const string Window = nameof(Window);
        public const string Help = nameof(Help);
    }
}
