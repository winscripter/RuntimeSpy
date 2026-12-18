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

namespace ClassicUI {
    static class ClassicJs {
        public const string ModulePath = "./_content/ClassicUI/js/classicui.js";

        public static async ValueTask<IJSObjectReference?> TryImportAsync(IJSRuntime js) {
            try {
                return await js.InvokeAsync<IJSObjectReference>("import", ModulePath);
            } catch (JSDisconnectedException) {
                return null;
            } catch (InvalidOperationException) {
                // JS interop is unavailable during static prerendering.
                return null;
            }
        }

        public static async ValueTask TryInvokeVoidAsync(IJSObjectReference? module, string identifier, params object?[] args) {
            if (module is null)
                return;
            try {
                await module.InvokeVoidAsync(identifier, args);
            } catch (JSDisconnectedException) {
            } catch (JSException) {
            } catch (TaskCanceledException) {
            }
        }

        public static async ValueTask<T?> TryInvokeAsync<T>(IJSObjectReference? module, string identifier, params object?[] args) {
            if (module is null)
                return default;
            try {
                return await module.InvokeAsync<T>(identifier, args);
            } catch (JSDisconnectedException) {
            } catch (JSException) {
            } catch (TaskCanceledException) {
            }
            return default;
        }

        public static async ValueTask TryDisposeAsync(IJSObjectReference? module) {
            if (module is null)
                return;
            try {
                await module.DisposeAsync();
            } catch (JSDisconnectedException) {
            }
        }
    }
}
