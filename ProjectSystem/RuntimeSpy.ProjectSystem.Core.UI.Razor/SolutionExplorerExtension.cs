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

using RuntimeSpy.Contracts.Application.Extensibility;
using RuntimeSpy.Contracts.Application.Menus;
using RuntimeSpy.UI.Razor.Iron;
using RuntimeSpy.UI.Razor.Menus;

namespace RuntimeSpy.ProjectSystem.Core.UI.Razor {
    /// <summary>
    /// Adds the project system to the IDE: the Solution Explorer window, and the solution commands of the
    /// File and Project menus.
    /// </summary>
    public sealed class SolutionExplorerExtension : Extension {
        /// <summary>
        /// The tool window that View > Solution Explorer shows and hides.
        /// </summary>
        public const string ToolWindowId = "solution";

        /// <summary>
        /// The project system. It is also available to extensions as a miscellaneous service.
        /// </summary>
        public ProjectSystemHost Host { get; } = new(VM.Instance.Disk);

        protected override void InitializeCore(ExtensionServices extensionServices) {
            extensionServices.MiscellaneousServices.MapService(Host);

            IMenuService menus = extensionServices.MenuService;
            if (menus.TryGet(KnownMenuIds.File, out IMenu? file)) {
                IMenuGroup newAndOpen = file.GetOrAddGroup(0);
                Add(newAndOpen, 0, "New Project...", "Ctrl+Shift+N", () => Host.ShowNewProjectAsync());
                Add(newAndOpen, 1, "Open Project/Solution...", "Ctrl+Shift+O", Host.ShowOpenSolutionAsync);
                Add(file.GetOrAddGroup(20), 0, "Close Solution", null, Host.CloseSolutionAsync);
            }
            if (BuiltInMenus.SaveAll is IMenuItem saveAll) {
                saveAll.Clicked += _ => Host.SaveSolutionAsync();
            }

            IMenu project = menus.TryGet(KnownMenuIds.Project, out IMenu? existing)
                ? existing
                : menus.Register(KnownMenuIds.Project, "Project", 3);
            IMenuGroup items = project.GetOrAddGroup(0);
            Add(items, 0, "Add New Item...", "Ctrl+Shift+A", Host.ShowAddNewItemAsync);
            Add(items, 1, "Add Existing Item...", "Shift+Alt+A", Host.ShowAddExistingItemAsync);
            Add(project.GetOrAddGroup(10), 0, "New Solution Folder", null, Host.AddSolutionFolderAsync);
        }

        /// <summary>
        /// Creates the Solution Explorer tool window. Call this after <see cref="Extension.Execute"/>.
        /// </summary>
        /// <param name="iron">The windowing system.</param>
        /// <returns>A task that completes when the window is shown.</returns>
        public Task ShowToolWindowAsync(IronRuntime iron) {
            return iron.Dock.AddAsync<SolutionExplorerView>(ToolWindowId, "Solution Explorer", IronDockSide.Right,
                new Dictionary<string, object?> { [nameof(SolutionExplorerView.Host)] = Host });
        }

        static void Add(IMenuGroup group, int index, string text, string? shortcut, Func<Task> action) {
            IMenuItem item = group.CreateNewClickableMenu(index, text);
            if (shortcut is not null) {
                item.Shortcut = MenuShortcut.Parse(shortcut);
            }
            item.Clicked += _ => action();
        }
    }
}
