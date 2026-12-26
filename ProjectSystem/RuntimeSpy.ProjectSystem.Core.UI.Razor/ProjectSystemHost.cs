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
using Microsoft.VisualStudio.Shell.Interop;
using RuntimeSpy.IDECore;
using RuntimeSpy.ProjectSystem.Core;
using RuntimeSpy.UI.Razor.Iron;
using RuntimeSpy.VirtualMachine;
using System.Diagnostics.CodeAnalysis;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core.UI.Razor {
    /// <summary>
    /// <para>
    ///   Connects the project system to the IDE: it owns the open solution and Solution Explorer, and shows
    ///   the windows the project system asks for. None of them are modal.
    /// </para>
    /// </summary>
    public sealed class ProjectSystemHost : IProjectSystemUtilityService {
        const string CAPTION = "RuntimeSpy";
        IronWindow? newProjectWindow;

        /// <summary>
        /// Creates the host. No solution is open yet.
        /// </summary>
        /// <param name="disk">The disk solutions are stored on.</param>
        public ProjectSystemHost(VMDisk disk) {
            Workspace = new SolutionWorkspace(disk, this);
            SolutionExplorer = new SolutionExplorer(new HierarchySolutionViewFactory(Workspace.Solution, IconMapper.GetIconForExtensionString));
            SolutionView.PropertiesRequested += item => _ = ShowPropertiesAsync(item);
        }

        public SolutionWorkspace Workspace { get; }
        public SolutionExplorer SolutionExplorer { get; }
        public HierarchySolutionView SolutionView => (HierarchySolutionView)SolutionExplorer.SolutionView;

        /// <summary>
        /// The entries of the "Create a new project" list.
        /// </summary>
        public NewProjectTemplateCatalog Templates { get; } = new();

        /// <summary>
        /// Opens a file of the virtual disk for editing. The IDE sets this.
        /// </summary>
        public Func<UPath, Task>? FileOpener { get; set; }

        /// <summary>
        /// Shows the contents of a file of the virtual disk, without editing it. The IDE sets this.
        /// </summary>
        public Func<UPath, Task>? FilePreviewer { get; set; }

        internal IronRuntime Iron => IronRuntime.Current ?? throw new InvalidOperationException("Iron has not been started");

        /// <summary>
        /// The Solution Explorer window, while it exists.
        /// </summary>
        internal SolutionExplorerView? Explorer { get; set; }

        public Task OpenFileAsync(UPath path) => OpenFileAsync(path, FileOpener);
        public Task PreviewFileAsync(UPath path) => OpenFileAsync(path, FilePreviewer);

        Task OpenFileAsync(UPath path, Func<UPath, Task>? opener) => TryAsync(async () => {
            if (!Workspace.FileSystem.FileExists(path)) {
                throw new FileNotFoundException($"'{StoragePaths.ToDisplay(path)}' does not exist.");
            }
            if (opener is not null) {
                await opener(path);
            }
        });

        #region Commands

        /// <summary>
        /// Shows the "Create a new project" window, or brings it forward if it is open.
        /// </summary>
        /// <param name="title">The window title, or null for the default.</param>
        /// <returns>A task that completes when the window is shown.</returns>
        public async Task ShowNewProjectAsync(string? title = null) {
            if (newProjectWindow is { IsClosed: false }) {
                await newProjectWindow.FocusAsync();
                return;
            }
            newProjectWindow = await Iron.CreateWindowAsync<NewProjectDialog>(
                new IronWindowOptions { Title = title ?? "Create a new project", Width = 720, Height = 480, CanMinimize = false },
                new Dictionary<string, object?> { [nameof(NewProjectDialog.Host)] = this });
        }

        public async Task ShowOpenSolutionAsync() {
            UPath? file = await PickAsync("Open Project/Solution", null, new[] { ".sln", ".slnx" });
            if (file is not null) {
                await OpenSolutionAsync(file.Value);
            }
        }

        async Task OpenSolutionAsync(UPath file) {
            if (await CloseSolutionAsync()) {
                await TryAsync(() => Workspace.OpenAsync(file));
            }
        }

        public Task SaveSolutionAsync() => Workspace.IsOpen ? TryAsync(Workspace.SaveAsync) : Task.CompletedTask;

        /// <summary>
        /// Closes the solution, asking about unsaved changes first.
        /// </summary>
        /// <returns>False if the user cancelled, or saving failed; the solution is still open then.</returns>
        public async Task<bool> CloseSolutionAsync() {
            if (Workspace.IsOpen && Workspace.Solution.IsDirty) {
                IronDialogResult answer = await IronMessageBox.ShowAsync(
                    $"Save changes to the solution '{Workspace.Solution.SolutionName}'?",
                    CAPTION, IronMessageBoxButtons.YesNoCancel, IronMessageBoxIcon.Warning);
                if (answer == IronDialogResult.Cancel || (answer == IronDialogResult.Yes && !await TryAsync(Workspace.SaveAsync))) {
                    return false;
                }
            }
            return await TryAsync(Workspace.CloseWithoutSaving);
        }

        public async Task AddSolutionFolderAsync() {
            SolutionItemNode? node = null;
            await TryAsync(() => {
                node = Workspace.AddSolutionFolder(Explorer?.SelectedNode);
            });
            await RevealAsync(node, rename: true);
        }

        public async Task ShowAddNewItemAsync() {
            // The selection may change while the window is open.
            VSHierarchyNode? target = Explorer?.SelectedNode;
            string? name = await ShowDialogAsync<NamePromptDialog, string>("Add New Item", 420, 150, new() {
                [nameof(NamePromptDialog.Label)] = "Name:",
                [nameof(NamePromptDialog.InitialValue)] = "TextFile1.txt"
            });
            if (name is null) {
                return;
            }
            SolutionItemNode? node = null;
            await TryAsync(() => {
                node = Workspace.AddNewItem(Attached(target), name);
            });
            await RevealAsync(node, rename: false);
        }

        public async Task ShowAddExistingItemAsync() {
            VSHierarchyNode? target = Explorer?.SelectedNode;
            UPath? file = await PickAsync("Add Existing Item", null, null);
            if (file is null) {
                return;
            }
            SolutionItemNode? node = null;
            await TryAsync(() => {
                node = Workspace.AddExistingItem(Attached(target), file.Value);
            });
            await RevealAsync(node, rename: false);
        }

        static VSHierarchyNode? Attached(VSHierarchyNode? node) => node is { IsAttached: true } ? node : null;

        async Task RevealAsync(VSHierarchyNode? node, bool rename) {
            if (node is not null) {
                await Iron.Dock.ShowAsync(SolutionExplorerExtension.ToolWindowId);
                Explorer?.Reveal(node, rename);
            }
        }

        async Task ShowPropertiesAsync(HierarchyItem? item) {
            VSHierarchyNode node = (item as SolutionHierarchyItem)?.Node ?? Workspace.Solution.VSHierarchy.Root;
            string? path = node == Workspace.Solution.VSHierarchy.Root
                ? Workspace.Solution.SolutionFile.FullName
                : (node as SolutionItemNode)?.FilePath;
            string text = $"Name: {node.Name}";
            if (path is not null) {
                text += $"\nFull path: {StoragePaths.ToDisplay(path)}";
            }
            await IronMessageBox.ShowAsync(text, "Properties", IronMessageBoxButtons.OK, IronMessageBoxIcon.Information);
        }

        #endregion

        #region Helpers

        /// <summary>
        /// Runs an operation, and shows the error to the user if it fails.
        /// </summary>
        /// <param name="operation">The operation.</param>
        /// <returns>True if it succeeded.</returns>
        internal async Task<bool> TryAsync(Func<Task> operation) {
            try {
                await operation();
                return true;
            } catch (Exception ex) {
                Console.WriteLine(ex);
                await IronMessageBox.ShowAsync(ex.Message, CAPTION, IronMessageBoxButtons.OK, IronMessageBoxIcon.Error);
                return false;
            }
        }

        internal Task<bool> TryAsync(Action operation) => TryAsync(() => {
            operation();
            return Task.CompletedTask;
        });

        /// <summary>
        /// Lets the user pick a file or folder of the virtual disk.
        /// </summary>
        /// <param name="title">The window title.</param>
        /// <param name="startFolder">The folder to start in, or null for that of the solution.</param>
        /// <param name="extensions">The extensions to show, with their dots, or null for every file.</param>
        /// <param name="pickFolder">Whether to pick a folder instead of a file.</param>
        /// <returns>The path, or null if the user cancelled.</returns>
        internal async Task<UPath?> PickAsync(string title, UPath? startFolder, IReadOnlyList<string>? extensions, bool pickFolder = false) {
            UPath start = startFolder ?? (Workspace.IsOpen ? Workspace.Solution.SolutionDirectoryPath : SolutionWorkspace.DefaultLocation);
            string? path = await ShowDialogAsync<StoragePickerDialog, string>(title, 560, 400, new() {
                [nameof(StoragePickerDialog.FileSystem)] = Workspace.FileSystem,
                [nameof(StoragePickerDialog.StartFolder)] = start,
                [nameof(StoragePickerDialog.Extensions)] = extensions,
                [nameof(StoragePickerDialog.PickFolder)] = pickFolder
            });
            // UPath converts from string, so a plain null here would become new UPath(null).
            return path is null ? (UPath?)null : new UPath(path);
        }

        /// <summary>
        /// Shows a window whose component reports its result through an OnResult parameter.
        /// </summary>
        /// <returns>The result, or null if the window was closed without one.</returns>
        async Task<TResult?> ShowDialogAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TDialog, TResult>(
            string title, int width, int height, Dictionary<string, object?> parameters)
            where TDialog : IComponent
            where TResult : class {
            TaskCompletionSource<TResult?> result = new(TaskCreationOptions.RunContinuationsAsynchronously);
            parameters["OnResult"] = (Action<TResult>)(x => result.TrySetResult(x));
            IronWindow window = await Iron.CreateWindowAsync<TDialog>(
                new IronWindowOptions { Title = title, Width = width, Height = height, CanMinimize = false }, parameters);
            window.Closed += (_, _) => result.TrySetResult(null);
            if (window.IsClosed) {
                result.TrySetResult(null);
            }
            return await result.Task;
        }

        #endregion

        #region IProjectSystemUtilityService

        public void ShowSaveAllChanges(IEnumerable<VSHierarchyNode> unsavedFilesAndProjects, Action onSave, Action onDontSave, Action onCancel) {
            string names = string.Join("\n", unsavedFilesAndProjects.Select(x => "    " + x.Name));
            _ = TryAsync(async () => {
                IronDialogResult answer = await IronMessageBox.ShowAsync(
                    "Save changes to the following items?\n\n" + names,
                    CAPTION, IronMessageBoxButtons.YesNoCancel, IronMessageBoxIcon.Warning);
                Action chosen = answer switch {
                    IronDialogResult.Yes => onSave,
                    IronDialogResult.No => onDontSave,
                    _ => onCancel
                };
                chosen();
            });
        }

        /// <summary>
        /// Shows the "Create a new project" window. There are no project templates with a template file yet,
        /// so <paramref name="onCreate"/> is never called: the entries of the list create what they stand for themselves.
        /// </summary>
        public void ShowNewProjectDialog(string? title, string? templateDirectory, string? expand, string? select, uint flags, Action<string, string, string> onCreate) {
            _ = TryAsync(() => ShowNewProjectAsync(title));
        }

        public void ShowOpenSolutionDialog(string? startDirectory, bool defaultToAllProjectsFilter, Action<string> onOpen) {
            PickThen("Open Project/Solution", startDirectory, defaultToAllProjectsFilter ? null : new[] { ".sln", ".slnx" }, onOpen);
        }

        public void ShowBrowseForProject(string? title, string? startDirectory, Guid preferredProjectType, Action<string> onSelected) {
            PickThen(title ?? "Add Existing Project", startDirectory, null, onSelected);
        }

        /// <summary>
        /// Lets the user add an existing file. Adding new items needs item templates, which the IDE does not have yet.
        /// </summary>
        public void ShowAddProjectItemDialog(AddProjectItemDialogOptions options, Action<AddProjectItemDialogResult> onAdd) {
            PickThen(options.Title ?? "Add Existing Item", options.Location, null, file => onAdd(AddProjectItemDialogResult.ExistingItems(new[] { file })));
        }

        /// <summary>
        /// Opens a document. The window has no IVsWindowFrame yet, so this returns null.
        /// </summary>
        public IVsWindowFrame? OpenDocument(string path, Guid editorType, string? physicalView, Guid logicalView) {
            _ = OpenFileAsync(new UPath(path));
            return null;
        }

        void PickThen(string title, string? startDirectory, IReadOnlyList<string>? extensions, Action<string> then) {
            _ = TryAsync(async () => {
                UPath? file = await PickAsync(title, string.IsNullOrEmpty(startDirectory) ? (UPath?)null : new UPath(startDirectory), extensions);
                if (file is not null) {
                    then(file.Value.FullName);
                }
            });
        }

        #endregion
    }
}
