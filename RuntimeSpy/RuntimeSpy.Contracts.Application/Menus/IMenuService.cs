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
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;

namespace RuntimeSpy.Contracts.Application.Menus {
    /// <summary>
    /// The menus of the IDE's menu bar (File, Edit, View, ...), which extensions can extend.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The built-in menus are registered under the ids in <see cref="KnownMenuIds"/>.
    /// A typical extension finds or creates its menu, then adds items to a group:
    /// <code>
    /// IMenuService ms = extensionServices.MenuService;
    /// IMenu menu = ms.TryGet("decompile", out IMenu? m) ? m : ms.Register("decompile", "Decompile", 5);
    /// IMenuGroup group = menu.GetOrAddGroup(0);
    /// IMenuItem item = group.CreateNewClickableMenu(0, "Decompile Assembly...");
    /// item.Shortcut = MenuShortcut.Parse("Ctrl+Shift+D");
    /// item.Clicked += _ =&gt; DecompileAsync();
    /// </code>
    /// </para>
    /// <para>
    /// Changes show up on screen by themselves, shortly after they are made. Call
    /// <see cref="UpdateAsync"/> to show them right away.
    /// </para>
    /// </remarks>
    public interface IMenuService {
        /// <summary>
        /// Gets the top-level menus, in menu bar order.
        /// </summary>
        IReadOnlyList<IMenu> Menus { get; }

        /// <summary>
        /// Raised after any menu, group or item changed.
        /// </summary>
        event EventHandler? Changed;

        /// <summary>
        /// Gets a top-level menu by id.
        /// </summary>
        /// <param name="id">The menu id, such as <see cref="KnownMenuIds.File"/>.</param>
        /// <param name="menu">The menu, if registered.</param>
        /// <returns>Whether a menu with this id is registered.</returns>
        bool TryGet(string id, [NotNullWhen(true)] out IMenu? menu);

        /// <summary>
        /// Adds a top-level menu to the menu bar.
        /// </summary>
        /// <param name="id">A unique id, used by <see cref="TryGet"/>. Ids are case-sensitive.</param>
        /// <param name="text">The text on the menu bar.</param>
        /// <param name="index">
        /// The position on the menu bar, 0 being the first menu. If a menu is already at this
        /// position, the new menu takes it and the existing one, and every one after it, moves
        /// one position forward. A position past the end adds the menu at the end.
        /// </param>
        /// <returns>The new menu.</returns>
        /// <exception cref="ArgumentException">A menu with this id is already registered.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is negative.</exception>
        IMenu Register(string id, string text, int index);

        /// <summary>
        /// Removes a top-level menu from the menu bar.
        /// </summary>
        /// <param name="id">The menu id.</param>
        /// <returns>Whether a menu with this id was registered.</returns>
        bool Unregister(string id);

        /// <summary>
        /// Shows the current menus on screen now, instead of shortly after the last change.
        /// </summary>
        Task UpdateAsync();
    }
}
