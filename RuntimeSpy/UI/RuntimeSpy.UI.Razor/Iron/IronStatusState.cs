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

namespace RuntimeSpy.UI.Razor.Iron {
    /// <summary>
    /// The color of the status bar, like Visual Studio uses to show what the IDE is doing.
    /// </summary>
    public enum IronStatusState {
        /// <summary>
        /// Blue: ready.
        /// </summary>
        Ready,

        /// <summary>
        /// Orange: debugging.
        /// </summary>
        Debug,

        /// <summary>
        /// Purple: idle, for example no solution loaded.
        /// </summary>
        Idle
    }
}
