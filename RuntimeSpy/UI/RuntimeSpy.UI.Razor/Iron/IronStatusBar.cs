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

using System.Threading.Tasks;

namespace RuntimeSpy.UI.Razor.Iron {
    /// <summary>
    /// The status bar at the bottom of the shell (<c>FeCreateStatusBar</c>).
    /// </summary>
    public sealed class IronStatusBar {
        private readonly IronRuntime runtime;

        internal IronStatusBar(IronRuntime runtime) {
            this.runtime = runtime;
        }

        /// <summary>
        /// Sets the text on the left, such as "Ready".
        /// </summary>
        /// <param name="text">The text to show.</param>
        public Task SetTextAsync(string text) {
            return runtime.InvokeVoidAsync("setStatusText", text);
        }

        /// <summary>
        /// Sets the text of a panel on the right, creating the panel the first time.
        /// The built-in panels are <c>vm.state</c>, <c>ln</c> and <c>col</c>.
        /// </summary>
        /// <param name="id">The panel id.</param>
        /// <param name="text">The text to show.</param>
        public Task SetPanelAsync(string id, string text) {
            return runtime.InvokeVoidAsync("setStatusPanel", id, text);
        }

        /// <summary>
        /// Sets the status bar color.
        /// </summary>
        /// <param name="state">The state to show.</param>
        public Task SetStateAsync(IronStatusState state) {
            string value = state switch {
                IronStatusState.Debug => "debug",
                IronStatusState.Idle => "idle",
                _ => "ready"
            };
            return runtime.InvokeVoidAsync("setStatusState", value);
        }
    }
}
