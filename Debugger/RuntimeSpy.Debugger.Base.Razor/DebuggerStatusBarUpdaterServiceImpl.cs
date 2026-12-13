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

using RuntimeSpy.UI.Razor.Iron;
using System.ComponentModel.Composition;

namespace RuntimeSpy.Debugger.Base.Razor {
    [Export(typeof(IDebuggerStatusBarUpdaterService))]
    public class DebuggerStatusBarUpdaterServiceImpl : IDebuggerStatusBarUpdaterService {
        public void BackToReady() {
            if (IronRuntime.Current is IronRuntime runtime) {
                runtime.StatusBar.SetStateAsync(IronStatusState.Ready);
            }
        }

        public void SetDebuggerStatusBar() {
            if (IronRuntime.Current is IronRuntime runtime) {
                runtime.StatusBar.SetStateAsync(IronStatusState.Debug);
            }
        }
    }
}
