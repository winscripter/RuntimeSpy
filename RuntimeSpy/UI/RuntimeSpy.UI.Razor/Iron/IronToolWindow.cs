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
    /// A dockable tool window (Solution Explorer, Output, ...) showing Razor content.
    /// </summary>
    /// <remarks>
    /// Hiding a tool window (its X button, or <see cref="HideAsync"/>) keeps the Razor content
    /// alive, just like Visual Studio keeps a closed tool window around. The content is only
    /// disposed by <see cref="RemoveAsync"/>, after which <see cref="IronContentHandle.IsClosed"/> is true.
    /// </remarks>
    public sealed class IronToolWindow : IronContentHandle {
        internal IronToolWindow(IronRuntime runtime, string id, string title)
            : base(runtime, title) {
            Id = id;
        }

        /// <summary>
        /// Gets the tool window id used by the iron dock.
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// Shows the tool window, or focuses it if it floats.
        /// </summary>
        public Task ShowAsync() {
            return IsClosed ? Task.CompletedTask : Runtime.Dock.ShowAsync(Id);
        }

        /// <summary>
        /// Hides the tool window, keeping its content.
        /// </summary>
        public Task HideAsync() {
            return IsClosed ? Task.CompletedTask : Runtime.Dock.HideAsync(Id);
        }

        /// <summary>
        /// Shows the tool window if hidden, hides it otherwise.
        /// </summary>
        public Task ToggleAsync() {
            return IsClosed ? Task.CompletedTask : Runtime.Dock.ToggleAsync(Id);
        }

        /// <summary>
        /// Gets whether the tool window is shown, docked or floating.
        /// </summary>
        /// <returns><see langword="true"/> if the tool window is visible.</returns>
        public Task<bool> IsVisibleAsync() {
            return IsClosed ? Task.FromResult(false) : Runtime.Dock.IsVisibleAsync(Id);
        }

        /// <summary>
        /// Moves the tool window to a dock side.
        /// </summary>
        /// <param name="side">Where to dock it.</param>
        public Task DockAsync(IronDockSide side) {
            return IsClosed ? Task.CompletedTask : Runtime.Dock.DockAsync(Id, side);
        }

        /// <summary>
        /// Undocks the tool window into a floating window.
        /// </summary>
        public Task FloatAsync() {
            return IsClosed ? Task.CompletedTask : Runtime.Dock.FloatAsync(Id);
        }

        /// <summary>
        /// Pins an auto-hidden tool window back into its panel.
        /// </summary>
        public Task PinAsync() {
            return IsClosed ? Task.CompletedTask : Runtime.Dock.PinAsync(Id);
        }

        /// <summary>
        /// Auto-hides the tool window. Only left and right tool windows can auto-hide.
        /// </summary>
        public Task UnpinAsync() {
            return IsClosed ? Task.CompletedTask : Runtime.Dock.UnpinAsync(Id);
        }

        /// <summary>
        /// Removes the tool window from the dock and disposes its Razor content.
        /// </summary>
        public Task RemoveAsync() {
            return IsClosed ? Task.CompletedTask : Runtime.Dock.RemoveAsync(Id);
        }
    }
}
