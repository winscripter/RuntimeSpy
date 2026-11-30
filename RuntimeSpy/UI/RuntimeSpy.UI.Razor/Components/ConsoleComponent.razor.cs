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

using Microsoft;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using System;
using System.Threading.Tasks;

namespace RuntimeSpy.UI.Razor.Components {
    public partial class ConsoleComponent {
        private readonly string bindingName = "Terminal-" + Guid.NewGuid().ToString("N");
        private readonly TaskCompletionSource attached = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public ElementReference RootElement { get; private set; }

        [Parameter]
        public IJSRuntime? JSRuntime { get; set; }

        /// <summary>
        /// Completes once the xterm terminal is attached, after the first render.
        /// The read and write methods only work after that.
        /// </summary>
        public Task WhenAttached => attached.Task;

        protected override async Task OnAfterRenderAsync(bool firstRender) {
            if (firstRender) {
                Assumes.NotNull(this.JSRuntime);
                try {
                    await JSRuntime.InvokeVoidAsync("XTattach", this.RootElement, bindingName);
                    attached.TrySetResult();
                } catch (Exception e) {
                    attached.TrySetException(e);
                    throw;
                }
            }
        }

        public async Task WriteLineAsync(string text) {
            Assumes.NotNull(this.JSRuntime);
            await JSRuntime.InvokeVoidAsync("XTwriteLine", bindingName, text);
        }

        public async Task WriteAsync(string text) {
            Assumes.NotNull(this.JSRuntime);
            await JSRuntime.InvokeVoidAsync("XTwriteText", bindingName, text);
        }

        public async Task SetCursorBlinkAsync(bool blink) {
            Assumes.NotNull(this.JSRuntime);
            await JSRuntime.InvokeVoidAsync("XTsetCursorBlink", bindingName, blink);
        }

        public async Task<string> ReadLineAsync() {
            Assumes.NotNull(this.JSRuntime);
            return await JSRuntime.InvokeAsync<string>("XTreadLine", bindingName);
        }

        public async Task<string> ReadKeyAsync() {
            Assumes.NotNull(this.JSRuntime);
            return await JSRuntime.InvokeAsync<string>("XTreadKey", bindingName);
        }
    }
}
