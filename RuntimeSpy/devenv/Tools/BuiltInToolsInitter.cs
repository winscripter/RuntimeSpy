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

using ClassicUI.Core;
using devenv.Programs;
using RuntimeSpy.Contracts.Application.Menus;
using RuntimeSpy.UI.Razor.Iron;

namespace devenv.Tools {
    /// <summary>
    /// Sets up built in tools.
    /// </summary>
    static class BuiltInToolsInitter {
        public static void InstallAll(IScopedClassicUIComponents components, IronRuntime iron, ProgramService programs) {
            IMenu menu = KnownMenus.Tools;
            IMenuGroup group = menu.GetOrAddGroup(6);

            // Create GUID
            IMenuItem createGuidTool = group.CreateNewClickableMenu(0, "Create GUID...");
            createGuidTool.Clicked += (s) => {
                CreateGUIDTool.ShowWindow(components);
                return Task.CompletedTask;
            };

            // Error Lookup
            IMenuItem errlookTool = group.CreateNewClickableMenu(1, "Error Lookup...");
            errlookTool.Clicked += (s) => {
                ErrorLookupTool.ShowWindow(components);
                return Task.CompletedTask;
            };

            // Encoding and Conversion
            //IMenuItem eacTool = group.CreateNewClickableMenu(2, "Encoding and Conversion...");
            //eacTool.Clicked += (s) => {
            //    EaCTool.ShowWindow(components);
            //    return Task.CompletedTask;
            //};

            // The virtual machine's tools, in a group of their own
            IMenuGroup vmGroup = menu.GetOrAddGroup(7);

            IMenuItem taskManager = vmGroup.CreateNewClickableMenu(0, "Task Manager");
            taskManager.Clicked += (s) => TaskManagerView.ShowAsync(iron);

            IMenuItem environmentTool = vmGroup.CreateNewClickableMenu(1, "Environment Variables...");
            environmentTool.Clicked += (s) => {
                EnvironmentVariablesTool.ShowWindow(components);
                return Task.CompletedTask;
            };

            IMenuItem dotNet = vmGroup.CreateNewClickableMenu(2, ".NET...");
            dotNet.Clicked += (s) => DotNetView.ShowAsync(iron);

            IMenuItem keepWindowsOpen = vmGroup.CreateNewCheckableMenu(3, "Keep Console Windows Open", programs.KeepWindowsOpen);
            keepWindowsOpen.Clicked += (s) => programs.SetKeepWindowsOpenAsync(keepWindowsOpen.IsChecked);
        }
    }
}
