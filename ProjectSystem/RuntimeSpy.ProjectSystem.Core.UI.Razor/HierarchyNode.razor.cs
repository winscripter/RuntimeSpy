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

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using RuntimeSpy.ProjectSystem.Core;

namespace RuntimeSpy.ProjectSystem.Core.UI.Razor {
    /// <summary>
    /// A row of a hierarchy tree, followed by the rows of its children when it is expanded.
    /// </summary>
    public partial class HierarchyNode {
        ElementReference renameInput;
        string newName = string.Empty;
        bool wasRenaming;

        [Parameter, EditorRequired]
        public required HierarchyItem Node { get; set; }

        [Parameter]
        public int Depth { get; set; }

        [CascadingParameter]
        public required HierarchyTreeState State { get; set; }

        bool IsSelected => Node.Equals(State.Selected);
        bool IsRenaming => Node.Equals(State.Renaming);
        bool IsExpanded => State.IsExpanded(Node);

        // Dropping something between the children of an item means that item, too.
        CustomHierarchyNode? DropTarget => Node is not SolutionHierarchyItem { Node: VSHierarchyNode node } ? null
            : node is CustomHierarchyNode { AcceptsFiles: true } self ? self
            : node.Parent is CustomHierarchyNode { AcceptsFiles: true } parent ? parent
            : null;

        Task OnDropAsync(DragEventArgs e) => DropTarget is CustomHierarchyNode target ? State.Drop(target, e) : Task.CompletedTask;

        protected override void OnParametersSet() {
            if (IsRenaming && !wasRenaming) {
                newName = Node.Name;
            }
        }

        protected override async Task OnAfterRenderAsync(bool firstRender) {
            bool started = IsRenaming && !wasRenaming;
            wasRenaming = IsRenaming;
            if (started) {
                await renameInput.FocusAsync();
            }
        }

        bool OpensOnClick => Node is SolutionHierarchyItem { OpensOnClick: true };

        Task OnClickAsync(MouseEventArgs e) {
            // Detail counts the clicks: the second one of a double-click would collapse what the first one expanded.
            return OpensOnClick && e.Detail <= 1 ? ActivateAsync() : Task.CompletedTask;
        }

        Task OnDoubleClickAsync() => OpensOnClick ? Task.CompletedTask : ActivateAsync();

        async Task ActivateAsync() {
            if (Node.IsExpandable && Node is not SolutionHierarchyItem { CanOpen: true }) {
                State.Toggle(Node);
            } else {
                await State.Open(Node);
            }
        }

        async Task OnRenameKeyDownAsync(KeyboardEventArgs e) {
            if (e.Key == "Enter") {
                await CommitRenameAsync();
            } else if (e.Key == "Escape") {
                State.CancelRename();
            }
        }

        async Task CommitRenameAsync() {
            // Enter removes the text box, which may raise blur as well.
            if (IsRenaming) {
                await State.CommitRename(Node, newName);
            }
        }
    }
}
