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
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using RuntimeSpy.UI.Razor.Iron;
using System.Threading.Tasks;

namespace RuntimeSpy.WebBrowser {
    public sealed partial class WebBrowserControl {
        const string FileProtocolsAreNotSupported = "/_content/rsenvblazor/webBrowser/fileNotSupported.html";
        const string Home = "/_content/rsenvblazor/webBrowser/home.html";

        string iframeURL = Home;
        int refreshKey;
        string url = string.Empty;
        ElementReference iframeElement;
        IJSObjectReference? module;

        protected override async Task OnAfterRenderAsync(bool firstRender) {
            if (firstRender) {
                module = await JS.InvokeAsync<IJSObjectReference>("import", "./_content/rsenvblazor/webBrowser/webBrowser.js");
                if (!await module.InvokeAsync<bool>("isntHTTPS")) {
                    // Many websites don't want to load in an iframe that's in a non-https website.
                    _ = IronMessageBox.ShowAsync(
                        """
                        RuntimeSpy is currently running in a non-https website. While this is generally fine,
                        most websites will refuse to connect in the Integrated web browser and will likely
                        result in "refused to connect" errors.
                        If possible, you can fix this by running RuntimeSpy in https.
                        """,
                        "RuntimeSpy",
                        IronMessageBoxButtons.OK,
                        IronMessageBoxIcon.Warning);
                }
            }
        }

        /// <summary>
        /// Used to trigger navigation when enter is pressed.
        /// </summary>
        /// <param name="e">The keyboard event args.</param>
        async Task KeyDown(KeyboardEventArgs e) {
            if (e.Key == "Enter") {
                await Task.Yield();
                Navigate();
            }
        }

        /// <summary>
        /// Refreshes the iframe.
        /// </summary>
        void Refresh() {
            refreshKey++;
            StateHasChanged();
        }

        /// <summary>
        /// Aborts the webpage currently being loaded.
        /// </summary>
        async Task Abort() {
            if (module is not null)
                await module.InvokeVoidAsync("abortIframe", iframeElement);
        }

        void Navigate() {
            StateHasChanged();
            url = url.Replace("\r\n", string.Empty)
                .Replace("\n", string.Empty)
                .Replace("\r", string.Empty);

            if (url.StartsWith("file:///")) {
                url = FileProtocolsAreNotSupported;
            }

            if (string.IsNullOrWhiteSpace(url)) {
                url = Home;
            }

            iframeURL = url;
            StateHasChanged();
        }

        public async ValueTask DisposeAsync() {
            if (module is not null)
                await module.DisposeAsync();
        }
    }
}
