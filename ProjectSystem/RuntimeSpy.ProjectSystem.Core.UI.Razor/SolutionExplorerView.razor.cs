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
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.Shell.Interop;
using RuntimeSpy.ProjectSystem.Core;
using RuntimeSpy.UI.Razor.Iron;
using System.ComponentModel;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core.UI.Razor {
    /// <summary>
    /// The Solution Explorer tool window.
    /// </summary>
    public partial class SolutionExplorerView : IDisposable {
        HierarchyTreeState state = null!;
        string? searchText;
        CustomHierarchyNode? dropTarget;    // of the files that are on their way
        int droppedCount;

        [Parameter, EditorRequired]
        public required ProjectSystemHost Host { get; set; }

        SolutionWorkspace Workspace => Host.Workspace;
        HierarchySolutionView View => Host.SolutionView;

        /// <summary>
        /// The selected node of the solution or of one of its projects, or null.
        /// </summary>
        internal VSHierarchyNode? SelectedNode => (state.Selected as SolutionHierarchyItem)?.Node;

        protected override void OnInitialized() {
            state = new HierarchyTreeState {
                Select = item => {
                    state.Selected = item;
                    StateHasChanged();
                },
                Toggle = item => {
                    item.Complement();
                    StateHasChanged();
                },
                Open = OpenAsync,
                ShowContextMenu = ShowContextMenuAsync,
                CommitRename = CommitRenameAsync,
                CancelRename = () => {
                    state.Renaming = null;
                    StateHasChanged();
                },
                Drop = DropAsync
            };
            Host.Explorer = this;
            View.PropertyChanged += OnChanged;
            Workspace.Solution.PropertyChanged += OnChanged;    // IsDirty, for the Save button
        }

        public void Dispose() {
            View.PropertyChanged -= OnChanged;
            Workspace.Solution.PropertyChanged -= OnChanged;
            if (Host.Explorer == this) {
                Host.Explorer = null;
            }
        }

        void OnChanged(object? sender, PropertyChangedEventArgs e) => _ = InvokeAsync(() => {
            if (!View.IsSearching) {
                searchText = null;      // opening or closing a solution ends the search
            }
            state.ExpandAll = View.IsSearching;
            if (SelectedNode is { IsAttached: false }) {
                state.Selected = null;
            }
            StateHasChanged();
        });

        void OnSearch(ChangeEventArgs e) {
            searchText = e.Value as string;
            View.Search(searchText);
        }

        /// <summary>
        /// Selects a node and, if asked, starts renaming it.
        /// </summary>
        /// <param name="node">The node.</param>
        /// <param name="rename">Whether to edit its name.</param>
        internal void Reveal(VSHierarchyNode node, bool rename) => _ = InvokeAsync(() => {
            HierarchyItem? item = View.VisibleItems.Select(x => Find(x, node)).FirstOrDefault(x => x is not null);
            state.Selected = item;
            state.Renaming = rename ? item : null;
            StateHasChanged();
        });

        static HierarchyItem? Find(HierarchyItem item, VSHierarchyNode node) {
            return item is SolutionHierarchyItem solutionItem && solutionItem.Node == node
                ? item
                : item.Children.Select(x => Find(x, node)).FirstOrDefault(x => x is not null);
        }

        void ShowSelectedProperties() {
            if (state.Selected is null) {
                View.Properties();
            } else {
                View.Properties(state.Selected);
            }
        }

        async Task OpenAsync(HierarchyItem item) {
            if (item is SolutionHierarchyItem { Node: SolutionItemNode { IsFile: true, FilePath: string path } }) {
                await Host.OpenFileAsync(new UPath(path));
            } else if (item is SolutionHierarchyItem { Node: ProjectItemNode { IsFolder: false } file }) {
                await Host.OpenFileAsync(file.FullPath);
            } else if (item is SolutionHierarchyItem { Node: CustomHierarchyNode { CanOpen: true } custom }) {
                await Host.TryAsync(custom.OpenAsync);
            }
        }

        async Task CommitRenameAsync(HierarchyItem item, string newName) {
            state.Renaming = null;
            StateHasChanged();
            if (item is SolutionHierarchyItem { Node: SolutionItemNode node }) {
                await Host.TryAsync(() => Workspace.Rename(node, newName));
            } else if (item is SolutionHierarchyItem { Node: CustomHierarchyNode custom } && newName != custom.Name) {
                await Host.TryAsync(() => custom.SetProperty((int)__VSHPROPID.VSHPROPID_EditLabel, newName));
            }
        }

        async Task RemoveAsync(SolutionItemNode node, bool deleteFile) {
            string question = deleteFile
                ? $"'{node.Name}' will be deleted permanently."
                : $"'{node.Name}' will be removed from the solution.";
            IronDialogResult answer = await IronMessageBox.ShowAsync(question, "RuntimeSpy", IronMessageBoxButtons.OKCancel, IronMessageBoxIcon.Warning);
            // The window is not modal, so the node may be gone by now.
            if (answer == IronDialogResult.OK && node.IsAttached) {
                await Host.TryAsync(() => Workspace.Remove(node, deleteFile));
            }
        }

        async Task DropAsync(CustomHierarchyNode target, DragEventArgs e) {
            if (e.DataTransfer.Files.Length > 0) {
                // From the user's computer. The contents follow, see OnFilesDroppedAsync.
                dropTarget = target;
                droppedCount = e.DataTransfer.Files.Length;
            } else if (StorageDrag.Paths.Count > 0) {
                IReadOnlyList<UPath> paths = StorageDrag.Paths;
                await Host.TryAsync(() => target.DropAsync(paths));
            }
        }

        async Task OnFilesDroppedAsync(InputFileChangeEventArgs e) {
            CustomHierarchyNode? target = dropTarget;
            dropTarget = null;
            if (target is null) {
                return;
            }
            if (e.FileCount > 0) {
                await Host.TryAsync(async () => {
                    IReadOnlyList<IBrowserFile> files = e.GetMultipleFiles(e.FileCount);
                    await Workspace.AddFilesAsync(files.Select(x => x.Size), async () => {
                        if (await ReadAsync(files) is IReadOnlyList<DroppedFile> contents && target.IsAttached) {
                            await target.DropAsync(contents);
                        }
                    });
                });
            }
            if (e.FileCount < droppedCount) {
                await IronMessageBox.ShowAsync("Folders cannot be dropped here. Drop the files in them instead.", "RuntimeSpy", IronMessageBoxButtons.OK, IronMessageBoxIcon.Information);
            }
        }

        /// <returns>The files with their contents, or null if the user cancelled.</returns>
        async Task<IReadOnlyList<DroppedFile>?> ReadAsync(IReadOnlyList<IBrowserFile> files) {
            List<DroppedFile> result = new();
            await using IronWaitDialog wait = Host.Iron.StartWaitDialog("RuntimeSpy", new IronWaitDialogProgress("Copying files...", IsCancelable: true, TotalSteps: files.Count));
            try {
                foreach (IBrowserFile file in files) {
                    wait.Report(wait.Progress with { ProgressText = file.Name, CurrentStep = result.Count });
                    using MemoryStream buffer = new();
                    await using (Stream stream = file.OpenReadStream(maxAllowedSize: file.Size)) {
                        await stream.CopyToAsync(buffer, wait.CancellationToken);
                    }
                    result.Add(new DroppedFile(file.Name, buffer.ToArray()));
                }
                return result;
            } catch (OperationCanceledException) {
                return null;
            }
        }

        async Task OnKeyDownAsync(KeyboardEventArgs e) {
            HierarchyItem? selected = state.Selected;
            switch (e.Key) {
                case "ArrowDown":
                    MoveSelection(1);
                    break;
                case "ArrowUp":
                    MoveSelection(-1);
                    break;
                case "ArrowRight" when selected is not null && !selected.IsExpanded:
                    selected.Expand();
                    break;
                case "ArrowLeft" when selected is not null && selected.IsExpanded:
                    selected.Collapse();
                    break;
                case "Enter" when selected is not null:
                    await OpenAsync(selected);
                    break;
                case "F2" when selected is { IsRenameable: true }:
                    state.Renaming = selected;
                    break;
                case "Delete" when SelectedNode is SolutionItemNode node:
                    await RemoveAsync(node, deleteFile: false);
                    break;
            }
        }

        void MoveSelection(int offset) {
            List<HierarchyItem> rows = new();
            foreach (HierarchyItem item in View.VisibleItems) {
                AddRows(item);
            }
            int index = state.Selected is null ? -1 : rows.IndexOf(state.Selected);
            int next = index < 0 ? 0 : Math.Clamp(index + offset, 0, rows.Count - 1);
            if (next < rows.Count) {
                state.Selected = rows[next];
            }

            void AddRows(HierarchyItem item) {
                rows.Add(item);
                if (state.IsExpanded(item)) {
                    foreach (HierarchyItem child in item.Children) {
                        AddRows(child);
                    }
                }
            }
        }

        async Task ShowContextMenuAsync(HierarchyItem item, MouseEventArgs e) {
            state.Selected = item;
            if (item is not SolutionHierarchyItem { Node: VSHierarchyNode node }) {
                return;
            }

            List<IronMenuItem> menu = new();
            SolutionItemNode? solutionItem = node as SolutionItemNode;
            if (solutionItem is { IsFile: true }) {
                menu.Add(new IronMenuItem("Open", () => OpenAsync(item)));
                menu.Add(new IronMenuItem("Preview", () => Host.PreviewFileAsync(new UPath(solutionItem.FilePath!))));
                menu.Add(IronMenuItem.Separator);
            } else if (node is ProjectItemNode { IsFolder: false } file) {
                menu.Add(new IronMenuItem("Open", () => OpenAsync(item)));
                menu.Add(new IronMenuItem("Preview", () => Host.PreviewFileAsync(file.FullPath)));
            } else if (node is CustomHierarchyNode custom) {
                if (custom is { CanOpen: true, OpensOnClick: false }) {
                    menu.Add(new IronMenuItem("Open", () => OpenAsync(item)));
                }
                foreach (HierarchyNodeCommand command in custom.GetCommands()) {
                    menu.Add(new IronMenuItem(command.Text, () => Host.TryAsync(command.Execute)) { IsDisabled = !command.IsEnabled });
                }
                if (custom.CanRename) {
                    menu.Add(new IronMenuItem("Rename", () => Reveal(node, rename: true)) { Shortcut = "F2" });
                }
            }
            if (node == Workspace.Solution.VSHierarchy.Root || solutionItem is { IsFolder: true }) {
                IronMenuItem add = new("Add");
                add.Items.Add(new IronMenuItem("New Item...", Host.ShowAddNewItemAsync));
                add.Items.Add(new IronMenuItem("Existing Item...", Host.ShowAddExistingItemAsync));
                add.Items.Add(IronMenuItem.Separator);
                add.Items.Add(new IronMenuItem("New Solution Folder", Host.AddSolutionFolderAsync));
                menu.Add(add);
                menu.Add(new IronMenuItem("Scope to This", () => View.ScopeToThis(item)));
                menu.Add(IronMenuItem.Separator);
            }
            if (node == Workspace.Solution.VSHierarchy.Root) {
                menu.Add(new IronMenuItem("Save Solution", Host.SaveSolutionAsync) { IsDisabled = !Workspace.HasUnsavedChanges });
                menu.Add(new IronMenuItem("Close Solution", Host.CloseSolutionAsync));
            } else if (solutionItem is not null) {
                menu.Add(new IronMenuItem("Remove", () => RemoveAsync(solutionItem, deleteFile: false)) { Shortcut = "Del" });
                if (solutionItem.IsFile) {
                    menu.Add(new IronMenuItem("Delete File", () => RemoveAsync(solutionItem, deleteFile: true)));
                }
                if (item.IsRenameable) {
                    menu.Add(new IronMenuItem("Rename", () => Reveal(node, rename: true)) { Shortcut = "F2" });
                }
            }
            if (menu.Count > 0) {
                menu.Add(IronMenuItem.Separator);
            }
            menu.Add(new IronMenuItem("Properties", () => View.Properties(item)));
            await Host.Iron.ShowContextMenuAsync(e.ClientX, e.ClientY, menu);
        }
    }
}
