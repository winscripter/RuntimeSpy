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
