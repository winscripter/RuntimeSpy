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
using RuntimeSpy.ExternalServices.VisualStudio.Shell;
using System.ComponentModel.Composition;

namespace RuntimeSpy.VisualStudio.Shell.Help {
    /// <summary>
    /// Implementation of the VSShell IHelp.
    /// </summary>
    public sealed class HelpImpl : IHelp {
        string helpFile;
        uint helpInfo;

        public HelpImpl(string helpFile, uint helpInfo) {
            this.helpFile = helpFile;
            this.helpInfo = helpInfo;
        }

        public void Update(string helpFile, uint helpInfo) {
            this.helpFile = helpFile;
            this.helpInfo = helpInfo;
        }

        [Import]
        public IShowHelpService ShowHelpService { get; set; } = null!;

        public int GetHelpFile(out string pbstr) {
            if (helpFile is null) {
                pbstr = null!;
                return HRESULT.E_FAIL;
            }

            pbstr = helpFile;
            return HRESULT.S_OK;
        }

        public int GetHelpInfo(out uint pdwHelpInfo) {
            pdwHelpInfo = helpInfo;
            return HRESULT.S_OK;
        }

        public int ShowHelp(string szHelp, uint fuCommand, uint dwHelpContext) {
            if (ShowHelpService is null)
                return HRESULT.E_FAIL;

            ShowHelpData data = new(this, szHelp, fuCommand, dwHelpContext);
            ShowHelpService.ShowHelp(data);
            return HRESULT.S_OK;
        }
    }
}
