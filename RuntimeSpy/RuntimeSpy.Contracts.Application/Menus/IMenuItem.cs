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
using System.Threading.Tasks;

namespace RuntimeSpy.Contracts.Application.Menus {
    /// <summary>
    /// Handles a click on a menu item. Asynchronous, so that a handler can await
    /// a message box or other work without resorting to <c>async void</c>.
    /// </summary>
    /// <param name="item">The item that was clicked.</param>
    /// <returns>A task that completes when the handler is done.</returns>
    public delegate Task MenuItemClickHandler(IMenuItem item);

    /// <summary>
    /// What a menu item does when clicked.
    /// </summary>
    public enum MenuItemKind {
        /// <summary>
        /// Runs <see cref="IMenuItem.Clicked"/>.
        /// </summary>
        Clickable,

        /// <summary>
        /// Toggles <see cref="IMenuItem.IsChecked"/>, then runs <see cref="IMenuItem.Clicked"/>.
        /// </summary>
        Checkable,

        /// <summary>
        /// Opens the submenu <see cref="IMenuItem.Children"/>.
        /// </summary>
        WithChildren
    }

    /// <summary>
    /// An entry of a menu. Create one with the <c>CreateNew...</c> methods of <see cref="IMenuGroup"/>.
    /// </summary>
    public interface IMenuItem {
        /// <summary>
        /// Gets what the item does when clicked.
        /// </summary>
        MenuItemKind Kind { get; }

        /// <summary>
        /// Gets the group the item is in.
        /// </summary>
        IMenuGroup Group { get; }

        /// <summary>
        /// Gets or sets the text of the item.
        /// </summary>
        string Text { get; set; }

        /// <summary>
        /// Gets or sets the icon shown left of the text, usually an emoji such as "💾", or <see langword="null"/> for none.
        /// A check mark takes the icon's place while a checkable item is checked.
        /// </summary>
        string? Icon { get; set; }

        /// <summary>
        /// Gets or sets the keyboard shortcut. It is shown in the menu and, for items of the menu
        /// bar's menus, also works without opening the menu. Not available for <see cref="MenuItemKind.WithChildren"/> items.
        /// </summary>
        /// <exception cref="InvalidOperationException">Set on a <see cref="MenuItemKind.WithChildren"/> item.</exception>
        MenuShortcut? Shortcut { get; set; }

        /// <summary>
        /// Gets or sets whether the item can be clicked. Disabled items are grayed out.
        /// </summary>
        bool IsEnabled { get; set; }

        /// <summary>
        /// Gets or sets whether the item is shown at all.
        /// </summary>
        bool IsVisible { get; set; }

        /// <summary>
        /// Gets or sets whether the check mark is shown. Only <see cref="MenuItemKind.Checkable"/> items can be checked.
        /// </summary>
        /// <exception cref="InvalidOperationException">Set to <see langword="true"/> on an item that is not checkable.</exception>
        bool IsChecked { get; set; }

        /// <summary>
        /// Gets the submenu of a <see cref="MenuItemKind.WithChildren"/> item.
        /// </summary>
        /// <exception cref="InvalidOperationException">The item does not have children.</exception>
        IMenu Children { get; }

        /// <summary>
        /// Raised when the item is clicked or its shortcut pressed. Handlers run one after another.
        /// </summary>
        event MenuItemClickHandler? Clicked;

        /// <summary>
        /// Does what a click does: toggles a checkable item, then runs <see cref="Clicked"/>.
        /// Does nothing for a disabled item or one with children.
        /// </summary>
        /// <returns>A task that completes when every handler is done.</returns>
        Task PerformClickAsync();
    }
}
