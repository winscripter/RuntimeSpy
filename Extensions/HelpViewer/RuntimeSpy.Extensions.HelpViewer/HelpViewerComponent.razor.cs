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

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using RuntimeSpy.Extensions.HelpViewer.Core;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace RuntimeSpy.Extensions.HelpViewer {
    /// <summary>
    /// Browses a help file: table of contents and index on the left, the page on the right.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Pages are shown in an iframe sandboxed without <c>allow-scripts</c>, so scripts in a help file never
    /// run. Link clicks inside the frame are intercepted by <c>helpViewer.js</c> and resolved here.
    /// </para>
    /// </remarks>
    public partial class HelpViewerComponent : IAsyncDisposable {
        const long MaxFileSize = 256L * 1024 * 1024;
        const int MaxIndexRows = 500;

        enum SidePane {
            Contents,
            Index
        }

        readonly Stack<string> back = new();
        readonly Stack<string> forward = new();
        HelpDocument? document;
        HelpPage? shownPage;
        string? currentPath;
        string? currentPagePath;
        string? fragment;
        bool scrollPending;
        string? message;
        SidePane pane = SidePane.Contents;
        string indexFilter = string.Empty;
        HelpIndexEntry? selectedKeyword;
        ElementReference frame;
        IJSObjectReference? module;
        DotNetObjectReference<HelpViewerComponent>? selfReference;

        [Inject]
        IJSRuntime JS { get; set; } = null!;

        /// <summary>
        /// Gets or sets a document to show when the viewer opens. The viewer takes ownership and disposes it.
        /// </summary>
        [Parameter]
        public HelpDocument? Document { get; set; }

        protected override void OnParametersSet() {
            if ((Document != null) && !ReferenceEquals(Document, document)) {
                Load(Document);
            }
        }

        async Task OpenFileAsync(InputFileChangeEventArgs e) {
            try {
                MemoryStream buffer = new();
                using (Stream stream = e.File.OpenReadStream(MaxFileSize)) {
                    await stream.CopyToAsync(buffer);
                }
                buffer.Position = 0;
                Load(HelpDocument.Open(buffer));
            } catch (Exception ex) when ((ex is InvalidDataException) || (ex is IOException)) {
                message = $"{e.File.Name} could not be opened: {ex.Message}";
            }
        }

        void Load(HelpDocument newDocument) {
            document?.Dispose();
            document = newDocument;
            back.Clear();
            forward.Clear();
            currentPath = null;
            currentPagePath = null;
            shownPage = null;
            selectedKeyword = null;
            message = null;
            if (document.HomePath != null) {
                Show(document.HomePath);
            }
        }

        void NavigateTo(string path) {
            if (currentPath != null) {
                back.Push(currentPath);
            }
            forward.Clear();
            Show(path);
        }

        void GoBack() {
            if (back.Count > 0) {
                if (currentPath != null) {
                    forward.Push(currentPath);
                }
                Show(back.Pop());
            }
        }

        void GoForward() {
            if (forward.Count > 0) {
                if (currentPath != null) {
                    back.Push(currentPath);
                }
                Show(forward.Pop());
            }
        }

        void GoHome() {
            if (document?.HomePath != null) {
                NavigateTo(document.HomePath);
            }
        }

        void Show(string path) {
            if (document == null) {
                return;
            }
            string pagePath = HelpDocument.SplitFragment(path, out string? newFragment);
            if ((shownPage == null) || (pagePath != currentPagePath)) {
                try {
                    HelpPage? newPage = document.GetPage(pagePath);
                    if (newPage == null) {
                        message = $"The page {pagePath} does not exist in this help file.";
                        return;
                    }
                    shownPage = newPage;
                } catch (InvalidDataException ex) {
                    message = $"The page {pagePath} could not be read: {ex.Message}";
                    return;
                }
            }
            currentPath = path;
            currentPagePath = pagePath;
            fragment = newFragment;
            scrollPending = true;
        }

        void SelectKeyword(HelpIndexEntry entry) {
            selectedKeyword = entry;
            if (entry.Targets.Count >= 1) {
                NavigateTo(entry.Targets[0].Value);
            }
        }

        IEnumerable<(HelpIndexEntry Entry, int Depth)> FilteredIndex() {
            if (document == null) {
                return Enumerable.Empty<(HelpIndexEntry, int)>();
            }
            string filter = indexFilter.Trim();
            return Flatten(document.Index, 0)
                .Where(e => (filter.Length == 0) || e.Entry.Keyword.Contains(filter, StringComparison.CurrentCultureIgnoreCase))
                .Take(MaxIndexRows);
        }

        static IEnumerable<(HelpIndexEntry Entry, int Depth)> Flatten(IEnumerable<HelpIndexEntry> entries, int depth) {
            foreach (HelpIndexEntry entry in entries) {
                yield return (entry, depth);
                foreach ((HelpIndexEntry Entry, int Depth) child in Flatten(entry.Children, depth + 1)) {
                    yield return child;
                }
            }
        }

        /// <summary>
        /// Called by <c>helpViewer.js</c> when a link in the page is clicked.
        /// </summary>
        /// <param name="href">The link as written in the page.</param>
        [JSInvokable]
        public Task OnLinkClicked(string href) => InvokeAsync(() => {
            if (document == null) {
                return;
            }
            string? target = document.ResolveLink(currentPagePath ?? "/", href);
            if (target == null) {
                message = $"\"{href}\" leads outside the help file and cannot be opened here.";
            } else {
                NavigateTo(target);
            }
            StateHasChanged();
        });

        protected override async Task OnAfterRenderAsync(bool firstRender) {
            if (shownPage == null) {
                return;
            }
            module ??= await JS.InvokeAsync<IJSObjectReference>("import", "./_content/RuntimeSpy.Extensions.HelpViewer/helpViewer.js");
            selfReference ??= DotNetObjectReference.Create(this);
            await module.InvokeVoidAsync("attach", frame, selfReference);
            if (scrollPending) {
                scrollPending = false;
                await module.InvokeVoidAsync("scrollToFragment", frame, fragment);
            }
        }

        public async ValueTask DisposeAsync() {
            document?.Dispose();
            document = null;
            selfReference?.Dispose();
            if (module != null) {
                try {
                    await module.DisposeAsync();
                } catch (JSDisconnectedException) {
                    // The page is going away.
                }
            }
        }
    }
}
