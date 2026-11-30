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

using RuntimeSpy.Contracts.Application.Menus;
using RuntimeSpy.UI.Razor.Iron;
using System;
using System.Threading.Tasks;

namespace RuntimeSpy.UI.Razor.Menus {
    /// <summary>
    /// Registers the IDE's own menus: File, Edit, View, Debug, Window and Help.
    /// </summary>
    /// <remarks>
    /// <para>
    /// They are registered through <see cref="IMenuService"/> like any extension's menu, so
    /// extensions can add items to them, or menus between them. Positions:
    /// File 0, Edit 1, View 2, Debug 3, Window 4, Help 5.
    /// </para>
    /// <para>
    /// Groups are numbered in tens (0, 10, 20, ...) so that extensions can add a group between
    /// two built-in ones, for example group 15 of File between Save and Close.
    /// </para>
    /// </remarks>
    public static class BuiltInMenus {
        /// <summary>
        /// The group of the View menu that lists the tool windows. Extensions that add a tool window
        /// can add its item here.
        /// </summary>
        public const int ViewToolWindowsGroup = 0;

        public static void Register(IMenuService menus, IronRuntime iron) {
            Func<Task> Command(string name, params object?[] args) {
                return () => iron.ExecuteCommandAsync(name, args);
            }

            IMenu file = menus.Register(KnownMenuIds.File, "File", 0);
            Add(file.GetOrAddGroup(0), "New File", "📄", "Ctrl+N", Command("newFile"));
            Add(file.GetOrAddGroup(0), "Open File...", "📂", "Ctrl+O", Command("openFile"));
            Add(file.GetOrAddGroup(10), "Save File", "💾", "Ctrl+S", Command("save"));
            Add(file.GetOrAddGroup(10), "Save All", null, "Ctrl+Shift+S", Command("saveAll"));
            Add(file.GetOrAddGroup(20), "Close All Documents", null, null, Command("closeAllDocuments"));
            Add(file.GetOrAddGroup(20), "Exit", null, "Alt+F4", Command("exit"));

            IMenu edit = menus.Register(KnownMenuIds.Edit, "Edit", 1);
            Add(edit.GetOrAddGroup(0), "Undo", "↶", "Ctrl+Z", Command("undo"));
            Add(edit.GetOrAddGroup(0), "Redo", "↷", "Ctrl+Y", Command("redo"));
            Add(edit.GetOrAddGroup(10), "Select All", null, "Ctrl+A", Command("selectAll"));

            IMenu view = menus.Register(KnownMenuIds.View, "View", 2);
            IMenuGroup toolWindows = view.GetOrAddGroup(ViewToolWindowsGroup);
            Add(toolWindows, "Solution Explorer", "🗃️", "Ctrl+Alt+L", Command("toggleToolWindow", "solution"));
            Add(toolWindows, "Toolbox", "🧰", "Ctrl+Alt+X", Command("toggleToolWindow", "toolbox"));
            Add(toolWindows, "Output", null, "Ctrl+Alt+O", Command("toggleToolWindow", "output"));
            Add(toolWindows, "Error List", null, "Ctrl+E", Command("toggleToolWindow", "errors"));
            Add(view.GetOrAddGroup(10), "Full Screen", "⛶", "Shift+Alt+Enter", Command("toggleFullscreen"));

            IMenu debug = menus.Register(KnownMenuIds.Debug, "Debug", 3);
            Add(debug.GetOrAddGroup(0), "Start Debugging", "▶", "F5", Command("startDebugging"));
            Add(debug.GetOrAddGroup(0), "Start Without Debugging", null, "Ctrl+F5", Command("startDebugging"));
            IMenuItem windows = debug.GetOrAddGroup(10).CreateNewMenuWithChildren(0, "Windows");
            Add(windows.Children.GetOrAddGroup(0), "Output", null, null, Command("toggleToolWindow", "output"));
            Add(windows.Children.GetOrAddGroup(0), "Error List", null, null, Command("toggleToolWindow", "errors"));

            IMenu window = menus.Register(KnownMenuIds.Window, "Window", 4);
            Add(window.GetOrAddGroup(0), "New Floating Window", null, null, Command("newFloatingWindow"));
            Add(window.GetOrAddGroup(10), "Close All Documents", null, null, Command("closeAllDocuments"));

            IMenu help = menus.Register(KnownMenuIds.Help, "Help", 5);
            Add(help.GetOrAddGroup(0), "About Iron", "🐤", null, Command("about"));
        }

        private static void Add(IMenuGroup group, string text, string? icon, string? shortcut, Func<Task> action) {
            IMenuItem item = group.CreateNewClickableMenu(group.Items.Count, text);
            item.Icon = icon;
            if (shortcut != null) {
                item.Shortcut = MenuShortcut.Parse(shortcut);
            }
            item.Clicked += _ => action();
        }
    }
}
