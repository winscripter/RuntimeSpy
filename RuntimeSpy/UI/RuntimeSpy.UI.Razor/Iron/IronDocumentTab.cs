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

using System;
using System.Threading.Tasks;

namespace RuntimeSpy.UI.Razor.Iron {
    /// <summary>
    /// A tab in the document well (next to "Welcome" and the code editors) showing Razor content.
    /// </summary>
    /// <remarks>
    /// The tab is closed, and its content disposed, by its X button, a middle click,
    /// "Close All Documents", or <see cref="CloseAsync"/>. Dragging it out into a floating
    /// window and back keeps the content alive.
    /// </remarks>
    public sealed class IronDocumentTab : IronContentHandle {
        internal IronDocumentTab(IronRuntime runtime, string id, string title)
            : base(runtime, title) {
            Id = id;
        }

        /// <summary>
        /// Gets the tab id used by the document well.
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// Makes this the active tab.
        /// </summary>
        public Task SelectAsync() {
            return IsClosed ? Task.CompletedTask : Runtime.Documents.SelectAsync(Id);
        }

        /// <summary>
        /// Changes the tab title.
        /// </summary>
        /// <param name="title">The new title.</param>
        public async Task SetTitleAsync(string title) {
            Title = title;
            if (!IsClosed) {
                await Runtime.InvokeVoidAsync("setDocumentTitle", Id, title);
            }
        }

        /// <summary>
        /// Raised when the user tried to close the tab while its close guard was on, so it stayed open.
        /// Ask what to do, then call <see cref="CloseAsync"/> to close it.
        /// </summary>
        public event EventHandler? CloseRequested;

        /// <summary>
        /// Keeps the user from closing the tab, for example while it has unsaved changes: closing it raises
        /// <see cref="CloseRequested"/> instead. <see cref="CloseAsync"/> closes it anyway.
        /// </summary>
        /// <param name="enabled">Whether the guard is on.</param>
        public Task SetCloseGuardAsync(bool enabled) {
            return IsClosed ? Task.CompletedTask : Runtime.InvokeVoidAsync("setDocumentCloseGuard", Id, enabled);
        }

        private protected override void OnCloseRequested() {
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Closes the tab and disposes its Razor content. Does nothing if already closed.
        /// </summary>
        public async Task CloseAsync() {
            if (!IsClosed) {
                await Runtime.Documents.CloseAsync(Id);
            }
            MarkClosed();
        }
    }
}
