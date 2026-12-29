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
    public partial class ConsoleComponent : IAsyncDisposable {
        private readonly string bindingName = "Terminal-" + Guid.NewGuid().ToString("N");
        private readonly TaskCompletionSource attached = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private DotNetObjectReference<ConsoleComponent>? reference;

        public ElementReference RootElement { get; private set; }

        [Parameter]
        public IJSRuntime? JSRuntime { get; set; }

        /// <summary>
        /// Whether the terminal always has as many columns and rows as fit its parent, which
        /// needs a height. Otherwise it keeps xterm's 80 by 24.
        /// </summary>
        [Parameter]
        public bool FitToHost { get; set; }

        /// <summary>
        /// Called with what the user types or pastes, as the terminal sends it: Enter is "\r",
        /// Backspace is "\x7F", and keys such as the arrows are escape sequences. The terminal
        /// shows none of it by itself. Don't use it together with <see cref="ReadLineAsync"/>
        /// and <see cref="ReadKeyAsync"/>.
        /// </summary>
        [Parameter]
        public Action<string>? InputReceived { get; set; }

        /// <summary>
        /// Completes once the xterm terminal is attached, after the first render.
        /// The read and write methods only work after that.
        /// </summary>
        public Task WhenAttached => attached.Task;

        protected override async Task OnAfterRenderAsync(bool firstRender) {
            if (firstRender) {
                Assumes.NotNull(this.JSRuntime);
                try {
                    if (InputReceived is not null)
                        reference = DotNetObjectReference.Create(this);

                    await JSRuntime.InvokeVoidAsync("XTattach", this.RootElement, bindingName, new { fit = FitToHost, input = reference });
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

        /// <summary>
        /// Writes UTF-8 text and escape sequences. A character may be split between two calls.
        /// </summary>
        /// <param name="bytes">The bytes.</param>
        /// <returns>A task that completes once the terminal has taken them in, so waiting for it keeps a program from writing faster than the terminal can show.</returns>
        public async Task WriteBytesAsync(byte[] bytes) {
            Assumes.NotNull(this.JSRuntime);
            await JSRuntime.InvokeVoidAsync("XTwriteBytes", bindingName, bytes);
        }

        /// <summary>
        /// Gives the terminal the keyboard focus.
        /// </summary>
        public async Task FocusAsync() {
            Assumes.NotNull(this.JSRuntime);
            await JSRuntime.InvokeVoidAsync("XTfocus", bindingName);
        }

        /// <summary>
        /// Called by the terminal with what the user typed.
        /// </summary>
        /// <param name="data">What it sent.</param>
        [JSInvokable]
        public void OnTerminalInput(string data) => InputReceived?.Invoke(data);

        /// <summary>
        /// Removes the terminal.
        /// </summary>
        public async ValueTask DisposeAsync() {
            GC.SuppressFinalize(this);

            try {
                if (JSRuntime is not null)
                    await JSRuntime.InvokeVoidAsync("XTdispose", bindingName);
            } catch (JSException e) {
                Console.WriteLine(e);
            }

            reference?.Dispose();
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
