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

using Microsoft;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// <para>
    ///   An item of Solution Explorer that is not a file or folder, with an icon and behaviour of its own:
    ///   an assembly, a namespace, a "Dependencies" group... Derive from it, and add the nodes in
    ///   <see cref="Project.OnHierarchyBuilt"/>:
    ///   <code>
    ///   Hierarchy.AddItem(HierarchyNode, new AssemblyNode(path));
    ///   </code>
    /// </para>
    /// <para>
    ///   Solution Explorer follows the node by itself: adding children, or changing <see cref="VSHierarchyNode.Caption"/>
    ///   or <see cref="Icon"/>, draws it again. Custom items come before folders and files; among themselves they
    ///   are ordered by <see cref="VSHierarchyNode.SortPriority"/>, then by caption.
    /// </para>
    /// </summary>
    public class CustomHierarchyNode : VSHierarchyNode {
        // Any ID that no __VSHPROPID enumeration uses.
        const int ICON_PROPERTY = 0x52530001;

        /// <summary>
        /// Creates a detached node.
        /// </summary>
        /// <param name="name">The name of the item.</param>
        /// <param name="icon">The icon, as a URI an img element can show (see ImageFiles.GetWebDataUri), or null for that of a plain file.</param>
        public CustomHierarchyNode(string name, string? icon = null) : base(name) {
            if (icon is not null) {
                Icon = icon;
            }
        }

        public string? Icon {
            get => GetPropertyOrDefault<string?>(ICON_PROPERTY, null);
            set => SetProperty(ICON_PROPERTY, value);
        }

        /// <summary>
        /// Whether a double-click calls <see cref="OpenAsync"/>. Otherwise it expands or collapses the item. False by default.
        /// </summary>
        public virtual bool CanOpen => false;

        /// <summary>
        /// Whether a single click does what a double-click does otherwise. False by default.
        /// </summary>
        public virtual bool OpensOnClick => false;

        /// <summary>
        /// Whether the user can rename the item. False by default. Override
        /// <see cref="VSHierarchyNode.TrySetProperty(int, object?)"/> to act on the new name.
        /// </summary>
        public override bool CanRename => false;

        /// <summary>
        /// Opens the item, when <see cref="CanOpen"/> is true. An exception is shown to the user.
        /// </summary>
        /// <returns>A task that completes when the item is open.</returns>
        public virtual Task OpenAsync() => Task.CompletedTask;

        /// <summary>
        /// The commands of the item's context menu, asked for each time the menu opens. None by default.
        /// Rename and Properties are added by Solution Explorer, and so is Open, unless a click opens the item.
        /// </summary>
        /// <returns>The commands, in order.</returns>
        public virtual IEnumerable<HierarchyNodeCommand> GetCommands() => Array.Empty<HierarchyNodeCommand>();

        /// <summary>
        /// Whether files can be dropped on the item, or on one of its direct children. False by default.
        /// </summary>
        public virtual bool AcceptsFiles => false;

        /// <summary>
        /// Called when files or folders of the virtual disk are dropped on the item. An exception is shown to the user.
        /// </summary>
        /// <param name="paths">Their paths.</param>
        public virtual Task DropAsync(IReadOnlyList<UPath> paths) => Task.CompletedTask;

        /// <summary>
        /// Called when files from the user's computer are dropped on the item. The disk has room for them.
        /// An exception is shown to the user.
        /// </summary>
        /// <param name="files">The files.</param>
        public virtual Task DropAsync(IReadOnlyList<DroppedFile> files) => Task.CompletedTask;
    }

    /// <summary>
    /// A command in the context menu of a <see cref="CustomHierarchyNode"/>.
    /// </summary>
    public sealed class HierarchyNodeCommand {
        /// <summary>
        /// Creates a command.
        /// </summary>
        /// <param name="text">The text of the menu item.</param>
        /// <param name="execute">What it does. An exception is shown to the user.</param>
        public HierarchyNodeCommand(string text, Func<Task> execute) {
            Text = Requires.NotNull(text, nameof(text));
            Execute = Requires.NotNull(execute, nameof(execute));
        }

        public string Text { get; }
        public Func<Task> Execute { get; }
        public bool IsEnabled { get; init; } = true;
    }
}
