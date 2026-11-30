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

using System.Collections.Generic;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace RuntimeSpy.UI.Razor.Iron {
    /// <summary>
    /// The IDE main window created by <c>FeCreateShell</c>: title bar, menu bar and toolbar.
    /// </summary>
    public sealed class IronShell {
        private readonly IronRuntime runtime;

        internal IronShell(IronRuntime runtime) {
            this.runtime = runtime;
        }

        /// <summary>
        /// Sets the title bar text, which is also the browser tab title.
        /// </summary>
        /// <param name="title">The new title.</param>
        public Task SetTitleAsync(string title) {
            return runtime.InvokeVoidAsync("setShellTitle", title);
        }

        /// <summary>
        /// Sets the mouse cursor over the whole shell, for example <c>wait</c>.
        /// </summary>
        /// <param name="cursor">A CSS cursor value.</param>
        public Task SetCursorAsync(string cursor) {
            return runtime.InvokeVoidAsync("setShellCursor", cursor);
        }

        /// <summary>
        /// Restores the default mouse cursor.
        /// </summary>
        public Task ResetCursorAsync() {
            return runtime.InvokeVoidAsync("resetShellCursor");
        }

        /// <summary>
        /// Minimizes the shell into a chip.
        /// </summary>
        public Task MinimizeAsync() {
            return runtime.InvokeVoidAsync("minimizeShell");
        }

        /// <summary>
        /// Restores a minimized or closed shell.
        /// </summary>
        public Task RestoreAsync() {
            return runtime.InvokeVoidAsync("restoreShell");
        }

        /// <summary>
        /// Closes the shell, leaving a "Reopen" button.
        /// </summary>
        public Task CloseAsync() {
            return runtime.InvokeVoidAsync("closeShell");
        }

        /// <summary>
        /// Toggles browser full screen.
        /// </summary>
        /// <remarks>
        /// Browsers only allow full screen shortly after a user gesture, so call this from a click handler.
        /// </remarks>
        public Task ToggleFullscreenAsync() {
            return runtime.InvokeVoidAsync("toggleFullscreen");
        }

        /// <summary>
        /// Replaces the whole menu bar, including its keyboard shortcuts.
        /// </summary>
        /// <param name="menus">The top-level menus, such as File and Edit, with their items.</param>
        public Task SetMenuBarAsync(IEnumerable<IronMenuItem> menus) {
            runtime.Callbacks.ReleaseScope(IronCallbackDispatcher.MenuBarScope);
            JsonArray json = IronMenuItem.ToJson(menus, runtime.Callbacks, IronCallbackDispatcher.MenuBarScope);
            return runtime.InvokeVoidAsync("setMenuBar", json, runtime.CallbacksReference);
        }

        /// <summary>
        /// Replaces the whole toolbar.
        /// </summary>
        /// <param name="items">The toolbar buttons and separators.</param>
        /// <remarks>
        /// This replaces the same element as <c>IToolBarService.UpdateAsync</c>, whichever runs last wins.
        /// </remarks>
        public Task SetToolbarAsync(IEnumerable<IronToolbarItem> items) {
            runtime.Callbacks.ReleaseScope(IronCallbackDispatcher.ToolbarScope);
            JsonArray json = IronToolbarItem.ToJson(items, runtime.Callbacks, IronCallbackDispatcher.ToolbarScope);
            return runtime.InvokeVoidAsync("setToolbar", json, runtime.CallbacksReference);
        }
    }
}
