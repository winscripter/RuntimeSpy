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
    /// The tabbed document area in the middle of the shell (<c>FeCreateDocumentWell</c>).
    /// </summary>
    public sealed class IronDocumentWell {
        private readonly IronRuntime runtime;
        private readonly Dictionary<string, IronDocumentTab> tabs = new();

        internal IronDocumentWell(IronRuntime runtime) {
            this.runtime = runtime;
        }

        /// <summary>
        /// Opens a document tab showing Razor content, or selects it if a tab with this id
        /// was already opened from C#.
        /// </summary>
        /// <param name="id">The tab id. Must not be the id of a tab iron.js opened itself, such as <c>box-welcome</c>.</param>
        /// <param name="title">The tab title.</param>
        /// <param name="content">The Razor content.</param>
        /// <returns>The tab, after its content rendered for the first time.</returns>
        public Task<IronDocumentTab> OpenAsync(string id, string title, RenderFragment content) {
            return OpenCoreAsync(id, title, _ => content);
        }

        /// <summary>
        /// Opens a document tab showing a component, or selects it if a tab with this id
        /// was already opened from C#.
        /// </summary>
        /// <typeparam name="TComponent">The component to show.</typeparam>
        /// <param name="id">The tab id. Must not be the id of a tab iron.js opened itself, such as <c>box-welcome</c>.</param>
        /// <param name="title">The tab title.</param>
        /// <param name="parameters">Component parameters by name, or <see langword="null"/>.</param>
        /// <returns>The tab, after its content rendered for the first time. See <see cref="IronContentHandle.GetComponent{TComponent}"/>.</returns>
        public Task<IronDocumentTab> OpenAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TComponent>(
            string id,
            string title,
            IReadOnlyDictionary<string, object?>? parameters = null)
            where TComponent : IComponent {
            return OpenCoreAsync(id, title, t => IronRuntime.ForComponent<TComponent>(t, parameters));
        }

        /// <summary>
        /// Gets an open document tab that was opened from C#.
        /// </summary>
        /// <param name="id">The tab id.</param>
        /// <param name="tab">The tab, if found.</param>
        /// <returns>Whether an open tab with this id was opened from C#.</returns>
        public bool TryGet(string id, [NotNullWhen(true)] out IronDocumentTab? tab) {
            return tabs.TryGetValue(id, out tab);
        }

        /// <summary>
        /// Gets the id of the tab that menu commands such as Save are meant for.
        /// </summary>
        /// <param name="lastFocusedId">The tab that had the focus last, if known. It wins if it was dragged out of the well.</param>
        /// <returns>The id, or null if there is none.</returns>
        public Task<string?> GetActiveIdAsync(string? lastFocusedId = null) {
            return runtime.InvokeAsync<string?>("getActiveDocumentId", lastFocusedId);
        }

        /// <summary>
        /// Makes a tab the active one. Works for any tab, including code editors.
        /// </summary>
        /// <param name="id">The tab id.</param>
        public Task SelectAsync(string id) {
            return runtime.InvokeVoidAsync("selectDocument", id);
        }

        /// <summary>
        /// Closes a tab. Works for any tab, including code editors.
        /// </summary>
        /// <param name="id">The tab id.</param>
        public async Task CloseAsync(string id) {
            await runtime.InvokeVoidAsync("closeDocument", id);
            if (tabs.TryGetValue(id, out IronDocumentTab? tab)) {
                tab.MarkClosed();
            }
        }

        /// <summary>
        /// Closes every tab in the well, like "Close All Documents".
        /// </summary>
        public Task CloseAllAsync() {
            return runtime.InvokeVoidAsync("closeAllDocuments");
        }

        private async Task<IronDocumentTab> OpenCoreAsync(string id, string title, Func<IronDocumentTab, RenderFragment> contentFactory) {
            if (tabs.TryGetValue(id, out IronDocumentTab? existing)) {
                await SelectAsync(id);
                return existing;
            }
            IronDocumentTab tab = new(runtime, id, title);
            tab.Closed += (_, _) => {
                if (tabs.TryGetValue(id, out IronDocumentTab? current) && ReferenceEquals(current, tab)) {
                    tabs.Remove(id);
                }
            };
            runtime.Register(tab, contentFactory(tab));
            tabs[id] = tab;
            try {
                await runtime.InvokeVoidAsync("openDocument", id, title, tab.HostId, tab.ClosedCallback);
            } catch {
                tab.MarkClosed();
                throw;
            }
            return tab;
        }
    }
}
