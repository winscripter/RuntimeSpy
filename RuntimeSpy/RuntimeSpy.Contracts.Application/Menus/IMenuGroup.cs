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

namespace RuntimeSpy.Contracts.Application.Menus {
    /// <summary>
    /// A run of items in a menu, set apart from the other groups by separator lines.
    /// </summary>
    /// <remarks>
    /// Every <c>CreateNew...</c> method takes the position of the new item within the group.
    /// As with <see cref="IMenuService.Register"/>, the new item takes that position, the item
    /// already there and every one after it move one position forward, and a position past
    /// the end adds the item at the end.
    /// </remarks>
    public interface IMenuGroup {
        /// <summary>
        /// Gets the index this group was created with, see <see cref="IMenu.GetOrAddGroup"/>.
        /// </summary>
        int Index { get; }

        /// <summary>
        /// Gets the menu this group belongs to.
        /// </summary>
        IMenu Menu { get; }

        /// <summary>
        /// Gets the items, in display order.
        /// </summary>
        IReadOnlyList<IMenuItem> Items { get; }

        /// <summary>
        /// Adds an item that runs <see cref="IMenuItem.Clicked"/> when clicked.
        /// </summary>
        /// <param name="index">The position of the item in the group.</param>
        /// <param name="text">The text of the item.</param>
        /// <returns>The new item.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is negative.</exception>
        IMenuItem CreateNewClickableMenu(int index, string text);

        /// <summary>
        /// Adds an item with a check mark that toggles when clicked, before <see cref="IMenuItem.Clicked"/> runs.
        /// </summary>
        /// <param name="index">The position of the item in the group.</param>
        /// <param name="text">The text of the item.</param>
        /// <param name="isChecked">Whether the item starts checked.</param>
        /// <returns>The new item.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is negative.</exception>
        IMenuItem CreateNewCheckableMenu(int index, string text, bool isChecked);

        /// <summary>
        /// Adds an item that opens a submenu, <see cref="IMenuItem.Children"/>.
        /// </summary>
        /// <param name="index">The position of the item in the group.</param>
        /// <param name="text">The text of the item.</param>
        /// <returns>The new item.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is negative.</exception>
        IMenuItem CreateNewMenuWithChildren(int index, string text);

        /// <summary>
        /// Removes an item from this group.
        /// </summary>
        /// <param name="item">The item to remove.</param>
        /// <returns>Whether the item was in this group.</returns>
        bool Remove(IMenuItem item);
    }
}
