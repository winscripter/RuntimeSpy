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

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace RuntimeSpy.Contracts.Application.Menus {
    /// <summary>
    /// A menu: a top-level menu of the menu bar, or the submenu of an item
    /// (see <see cref="IMenuItem.Children"/>).
    /// </summary>
    /// <remarks>
    /// A menu holds its items in groups. Groups are shown in the order of their index, and a
    /// separator line is drawn between two groups. Empty groups are not shown, so there are
    /// never two separators in a row, nor one at the start or end of a menu.
    /// </remarks>
    public interface IMenu {
        /// <summary>
        /// Gets the id of a top-level menu, or <see langword="null"/> for a submenu.
        /// </summary>
        string? Id { get; }

        /// <summary>
        /// Gets or sets the text of a top-level menu on the menu bar. For a submenu, this is the text of <see cref="Owner"/>.
        /// </summary>
        string Text { get; set; }

        /// <summary>
        /// Gets the item this menu is the submenu of, or <see langword="null"/> for a top-level menu.
        /// </summary>
        IMenuItem? Owner { get; }

        /// <summary>
        /// Gets the groups that exist, ordered by <see cref="IMenuGroup.Index"/>.
        /// </summary>
        IReadOnlyList<IMenuGroup> Groups { get; }

        /// <summary>
        /// Gets the group with an index, creating it if it does not exist yet.
        /// </summary>
        /// <param name="index">
        /// The group index. Indexes only order the groups and need not be consecutive:
        /// groups 0, 10 and 20 leave room for extensions to add groups in between.
        /// </param>
        /// <returns>The group.</returns>
        IMenuGroup GetOrAddGroup(int index);

        /// <summary>
        /// Gets the group with an index, if it exists.
        /// </summary>
        /// <param name="index">The group index.</param>
        /// <param name="group">The group, if it exists.</param>
        /// <returns>Whether the group exists.</returns>
        bool TryGetGroup(int index, [NotNullWhen(true)] out IMenuGroup? group);

        /// <summary>
        /// Removes a group and its items.
        /// </summary>
        /// <param name="index">The group index.</param>
        /// <returns>Whether the group existed.</returns>
        bool RemoveGroup(int index);
    }
}
