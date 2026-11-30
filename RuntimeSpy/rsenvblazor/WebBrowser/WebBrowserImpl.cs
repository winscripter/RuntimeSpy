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

using Microsoft.VisualStudio.Shell.Interop;
using RuntimeSpy.COM;

namespace RuntimeSpy.WebBrowser {
    /// <summary>
    /// Implements the VSSHell IVsWebBrowser interface for Blazor.
    /// </summary>
    public class WebBrowserImpl : IVsWebBrowser {
        readonly WebBrowserControl control;

        internal WebBrowserImpl(WebBrowserControl control) => this.control = control;

        /// <summary>
        /// Navigates to the specified URL.
        /// </summary>
        /// <param name="dwFlags">We don't support these yet. See <see cref="__VSWBNAVIGATEFLAGS"/>.</param>
        /// <param name="lpszURL">The target URL.</param>
        /// <returns>
        /// E_NOTIMPL if the URL uses an unsupported protocol (file:/// or ftp:///). Otherwise S_OK.
        /// </returns>
        public int Navigate(uint dwFlags, string lpszURL) {
            if (lpszURL.StartsWith("file:///") || lpszURL.StartsWith("ftp:///")) {
                return HRESULT.E_NOTIMPL;
            }

            control.url = lpszURL;
            control.Navigate();
            return HRESULT.S_OK;
        }

        /// <inheritdoc cref="Navigate(uint, string)" />
        /// <remarks>
        /// We don't support features of NavigateEx; this function calls into Navigate.
        /// </remarks>
        public int NavigateEx(uint dwFlags, string lpszURL, ref object pvarTargetFrame, ref object pvarPostData, ref object pvarHeaders) {
            return Navigate(dwFlags, lpszURL);
        }

        /// <summary>
        /// Aborts any active webpage being loaded.
        /// </summary>
        /// <returns>S_OK</returns>
        public int Stop() {
            // Abort is asynchronous, but we don't wait for it here.
            _ = control.Abort();
            return HRESULT.S_OK;
        }

        /// <summary>
        /// Refreshes the current webpage.
        /// </summary>
        /// <param name="dwRefreshType">Not supported. See <see cref="__VSWBREFRESHTYPE"/>.</param>
        /// <returns>S_OK</returns>
        public int Refresh(uint dwRefreshType) {
            control.Refresh();
            return HRESULT.S_OK;
        }

        /// <summary>
        /// Not implemented.
        /// </summary>
        /// <param name="dwInfoIndex"></param>
        /// <param name="pvarInfo"></param>
        /// <returns>E_NOTIMPL</returns>
        public int GetDocumentInfo(uint dwInfoIndex, out object pvarInfo) {
            pvarInfo = null!;
            return HRESULT.E_NOTIMPL;
        }
    }
}
