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
using RuntimeSpy.Extensions.HelpViewer.Core;
using System.Threading.Tasks;

namespace RuntimeSpy.Extensions.HelpViewer {
    /// <summary>
    /// One book or page of the table of contents, with its children when expanded.
    /// </summary>
    public partial class HelpContentsTreeNode {
        bool expanded;

        [Parameter, EditorRequired]
        public HelpContentsNode Node { get; set; } = null!;

        [Parameter]
        public int Depth { get; set; }

        /// <summary>
        /// Gets or sets the path of the page being shown, to highlight its entry.
        /// </summary>
        [Parameter]
        public string? SelectedPath { get; set; }

        [Parameter]
        public EventCallback<string> OnSelect { get; set; }

        bool IsSelected => (Node.Path != null) && (HelpDocument.SplitFragment(Node.Path, out _) == SelectedPath);

        void Toggle() => expanded = !expanded;

        async Task SelectAsync() {
            // As in HTML Help, clicking a book opens it and shows its page if it has one.
            if (Node.Children.Count > 0) {
                expanded = Node.Path == null ? !expanded : true;
            }
            if (Node.Path != null) {
                await OnSelect.InvokeAsync(Node.Path);
            }
        }
    }
}
