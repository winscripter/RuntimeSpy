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
using System;

namespace RuntimeSpy.UI.Razor.Iron {
    /// <summary>
    /// Lets iron.js report that a window or document tab was closed on the JS side
    /// (its X button, "Close All Documents", ...).
    /// </summary>
    internal sealed class IronClosedCallback {
        private readonly Action onClosed;
        private readonly Action onCloseRequested;

        public IronClosedCallback(Action onClosed, Action onCloseRequested) {
            this.onClosed = onClosed;
            this.onCloseRequested = onCloseRequested;
        }

        [JSInvokable("OnClosed")]
        public void OnClosed() {
            onClosed();
        }

        [JSInvokable("OnCloseRequested")]
        public void OnCloseRequested() {
            onCloseRequested();
        }
    }
}
