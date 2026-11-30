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
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;

namespace RuntimeSpy.UI.Razor.Iron {
    /// <summary>
    /// The docking area around the document well (<c>FeCreateDock</c>), holding tool windows.
    /// </summary>
    /// <remarks>
    /// The id-based methods work for every tool window, including the ones iron.js creates
    /// itself: <c>solution</c>, <c>toolbox</c>, <c>output</c>, <c>errors</c> and <c>processes</c>.
    /// </remarks>
    public sealed class IronDock {
        private readonly IronRuntime runtime;
        private readonly Dictionary<string, IronToolWindow> windows = new();

        internal IronDock(IronRuntime runtime) {
            this.runtime = runtime;
        }

        /// <summary>
        /// Adds a tool window showing Razor content. An existing tool window with the same id is replaced.
        /// </summary>
        /// <param name="id">The tool window id.</param>
        /// <param name="title">The title shown in the panel header and tab.</param>
        /// <param name="side">Where to dock it.</param>
        /// <param name="content">The Razor content.</param>
        /// <param name="visible">Whether to show it right away.</param>
        /// <returns>The tool window, after its content rendered for the first time.</returns>
        public Task<IronToolWindow> AddAsync(string id, string title, IronDockSide side, RenderFragment content, bool visible = true) {
            return AddCoreAsync(id, title, side, visible, _ => content);
        }

        /// <summary>
        /// Adds a tool window showing a component. An existing tool window with the same id is replaced.
        /// </summary>
        /// <typeparam name="TComponent">The component to show.</typeparam>
        /// <param name="id">The tool window id.</param>
        /// <param name="title">The title shown in the panel header and tab.</param>
        /// <param name="side">Where to dock it.</param>
        /// <param name="parameters">Component parameters by name, or <see langword="null"/>.</param>
        /// <param name="visible">Whether to show it right away.</param>
        /// <returns>The tool window, after its content rendered for the first time. See <see cref="IronContentHandle.GetComponent{TComponent}"/>.</returns>
        public Task<IronToolWindow> AddAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TComponent>(
            string id,
            string title,
            IronDockSide side,
            IReadOnlyDictionary<string, object?>? parameters = null,
            bool visible = true)
            where TComponent : IComponent {
            return AddCoreAsync(id, title, side, visible, w => IronRuntime.ForComponent<TComponent>(w, parameters));
        }

        /// <summary>
        /// Gets a tool window that was added from C#.
        /// </summary>
        /// <param name="id">The tool window id.</param>
        /// <param name="window">The tool window, if found.</param>
        /// <returns>Whether a tool window with this id was added from C#.</returns>
        public bool TryGet(string id, [NotNullWhen(true)] out IronToolWindow? window) {
            return windows.TryGetValue(id, out window);
        }

        /// <summary>
        /// Shows a tool window, or focuses it if it floats.
        /// </summary>
        /// <param name="id">The tool window id.</param>
        public Task ShowAsync(string id) {
            return runtime.InvokeVoidAsync("showToolWindow", id);
        }

        /// <summary>
        /// Hides a tool window, keeping its content.
        /// </summary>
        /// <param name="id">The tool window id.</param>
        public Task HideAsync(string id) {
            return runtime.InvokeVoidAsync("hideToolWindow", id);
        }

        /// <summary>
        /// Shows a tool window if hidden, hides it otherwise.
        /// </summary>
        /// <param name="id">The tool window id.</param>
        public Task ToggleAsync(string id) {
            return runtime.InvokeVoidAsync("toggleToolWindow", id);
        }

        /// <summary>
        /// Gets whether a tool window is shown, docked or floating.
        /// </summary>
        /// <param name="id">The tool window id.</param>
        /// <returns><see langword="true"/> if the tool window is visible.</returns>
        public Task<bool> IsVisibleAsync(string id) {
            return runtime.InvokeAsync<bool>("isToolWindowVisible", id);
        }

        /// <summary>
        /// Moves a tool window to a dock side.
        /// </summary>
        /// <param name="id">The tool window id.</param>
        /// <param name="side">Where to dock it.</param>
        public Task DockAsync(string id, IronDockSide side) {
            return runtime.InvokeVoidAsync("dockToolWindow", id, side.ToJs());
        }

        /// <summary>
        /// Undocks a tool window into a floating window.
        /// </summary>
        /// <param name="id">The tool window id.</param>
        public Task FloatAsync(string id) {
            return runtime.InvokeVoidAsync("floatToolWindow", id);
        }

        /// <summary>
        /// Pins an auto-hidden tool window back into its panel.
        /// </summary>
        /// <param name="id">The tool window id.</param>
        public Task PinAsync(string id) {
            return runtime.InvokeVoidAsync("pinToolWindow", id);
        }

        /// <summary>
        /// Auto-hides a tool window. Only left and right tool windows can auto-hide.
        /// </summary>
        /// <param name="id">The tool window id.</param>
        public Task UnpinAsync(string id) {
            return runtime.InvokeVoidAsync("unpinToolWindow", id);
        }

        /// <summary>
        /// Removes a tool window from the dock. Razor content added from C# is disposed.
        /// </summary>
        /// <param name="id">The tool window id.</param>
        public async Task RemoveAsync(string id) {
            await runtime.InvokeVoidAsync("removeToolWindow", id);
            if (windows.TryGetValue(id, out IronToolWindow? window)) {
                windows.Remove(id);
                window.MarkClosed();
            }
        }

        private async Task<IronToolWindow> AddCoreAsync(
            string id,
            string title,
            IronDockSide side,
            bool visible,
            Func<IronToolWindow, RenderFragment> contentFactory) {
            if (windows.TryGetValue(id, out IronToolWindow? previous)) {
                // The JS side unmounts the previous content when it replaces the tool window.
                windows.Remove(id);
                previous.MarkClosed();
            }
            IronToolWindow window = new(runtime, id, title);
            runtime.Register(window, contentFactory(window));
            windows[id] = window;
            try {
                await runtime.InvokeVoidAsync("addToolWindow", id, title, window.HostId, side.ToJs(), visible);
            } catch {
                windows.Remove(id);
                window.MarkClosed();
                throw;
            }
            return window;
        }
    }
}
