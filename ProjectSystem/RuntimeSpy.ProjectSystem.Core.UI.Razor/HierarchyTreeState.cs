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

using Microsoft.AspNetCore.Components.Web;
using RuntimeSpy.ProjectSystem.Core;

namespace RuntimeSpy.ProjectSystem.Core.UI.Razor {
    /// <summary>
    /// What the nodes of one hierarchy tree share: the selection, the item being renamed, and what
    /// happens when the user acts on a node. The owner of the tree cascades it to the nodes.
    /// </summary>
    public sealed class HierarchyTreeState {
        public HierarchyItem? Selected { get; set; }

        /// <summary>
        /// The item whose name is being edited, or null.
        /// </summary>
        public HierarchyItem? Renaming { get; set; }

        /// <summary>
        /// Shows every item expanded, for search results.
        /// </summary>
        public bool ExpandAll { get; set; }

        public required Action<HierarchyItem> Select { get; init; }
        public required Action<HierarchyItem> Toggle { get; init; }
        public required Func<HierarchyItem, Task> Open { get; init; }
        public required Func<HierarchyItem, MouseEventArgs, Task> ShowContextMenu { get; init; }
        public required Func<HierarchyItem, string, Task> CommitRename { get; init; }
        public required Action CancelRename { get; init; }

        /// <summary>
        /// Called when something is dropped on an item that accepts files.
        /// </summary>
        public required Func<CustomHierarchyNode, DragEventArgs, Task> Drop { get; init; }

        // While searching, an item whose children do not exist yet stays collapsed.
        public bool IsExpanded(HierarchyItem item) => (ExpandAll && item.Children.Count > 0) || item.IsAlwaysExpanded || item.IsExpanded;
    }
}
