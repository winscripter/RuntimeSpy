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

using Microsoft.JSInterop;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace RuntimeSpy.UI.Razor {
    /// <summary>
    /// Controls the overall shell of the development environment.
    /// </summary>
    public class RsRazorShell {
        private readonly IJSRuntime jsRuntime;

        public RsRazorShell(IJSRuntime jsr) {
            jsRuntime = jsr;
        }

        public async Task SetCursorAsync(string cursor) {
            await jsRuntime.InvokeVoidAsync("FeGlobalShell.FeSetCursor", cursor);
        }

        public async Task ResetCursorAsync() {
            await jsRuntime.InvokeVoidAsync("FeGlobalShell.FeResetCursor");
        }

        public async Task SetTitleAsync(string title) {
            await jsRuntime.InvokeVoidAsync("FeGlobalShell.FeSetTitle", title);
        }

        /// <summary>
        /// Rebuilds the toolbar from groups of items.
        /// </summary>
        /// <param name="array">The groups, each an array of items with icon, label, toolTip, group and index.</param>
        /// <param name="clickHandler">
        /// A <see cref="DotNetObjectReference{TValue}"/> whose <c>OnItemClicked(group, index)</c> method
        /// is invoked when an item is clicked, or <see langword="null"/> for no click handling.
        /// </param>
        public async Task RebuildToolbarAsync(JsonArray array, object? clickHandler = null) {
            await jsRuntime.InvokeVoidAsync("FeRebuildToolbar", array, clickHandler);
        }
    }
}
