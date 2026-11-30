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
using System.Threading.Tasks;

namespace RuntimeSpy.UI.Razor.Iron {
    /// <summary>
    /// A floating iron window (<c>FeCreateWindow</c>) showing Razor content.
    /// </summary>
    public sealed class IronWindow : IronContentHandle {
        private IJSObjectReference? api;

        internal IronWindow(IronRuntime runtime, string title)
            : base(runtime, title) {
        }

        internal void Attach(IJSObjectReference windowApi) {
            api = windowApi;
            if (IsClosed) {
                // Closed by the user before creation finished.
                IronRuntime.ReleaseQuietly(windowApi);
                api = null;
            }
        }

        /// <summary>
        /// Brings the window to the front.
        /// </summary>
        public Task FocusAsync() {
            return CallAsync("FeFocus");
        }

        /// <summary>
        /// Toggles between minimized and normal.
        /// </summary>
        public Task ToggleMinimizedAsync() {
            return CallAsync("FeMinimize");
        }

        /// <summary>
        /// Toggles between maximized and normal.
        /// </summary>
        public Task ToggleMaximizedAsync() {
            return CallAsync("FeMaximize");
        }

        /// <summary>
        /// Changes the window title.
        /// </summary>
        /// <param name="title">The new title.</param>
        public async Task SetTitleAsync(string title) {
            Title = title;
            if (api != null && !IsClosed) {
                await api.InvokeVoidAsync("FeSetTitle", title);
            }
        }

        /// <summary>
        /// Closes the window and disposes its Razor content. Does nothing if already closed.
        /// </summary>
        public async Task CloseAsync() {
            if (api != null && !IsClosed) {
                await api.InvokeVoidAsync("FeClose");
            }
            MarkClosed();
        }

        private async Task CallAsync(string method) {
            if (api != null && !IsClosed) {
                await api.InvokeVoidAsync(method);
            }
        }

        private protected override void OnClosed() {
            if (api != null) {
                IronRuntime.ReleaseQuietly(api);
                api = null;
            }
        }
    }
}
