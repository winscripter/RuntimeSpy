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

namespace RuntimeSpy.Contracts.Application.Openers {
    /// <summary>
    /// Describes what likely happens when such a file is launched.
    /// </summary>
    public enum FileLaunchPayload {
        /// <summary>
        /// File opens with text editor.
        /// </summary>
        TextEditor,

        /// <summary>
        /// File opens with code editor.
        /// </summary>
        CodeEditor,

        /// <summary>
        /// File opens with hex editor.
        /// </summary>
        HexEditor,

        /// <summary>
        /// File treated as a program.
        /// </summary>
        Executable,

        /// <summary>
        /// File can't open. (ex.: dll file)
        /// </summary>
        CannotOpen,

        /// <summary>
        /// File handled by a built-in IDE feature.
        /// </summary>
        IntegratedFeature,

        /// <summary>
        /// File handled by extension.
        /// </summary>
        ExtensionHandler,

        /// <summary>
        /// File handled by IDE feature built on top of the
        /// extension framework (e.g. an optional feature).
        /// </summary>
        FeatureHandler,

        /// <summary>
        /// Indicates the payload may not be accurate.
        /// </summary>
        Flag_Unsure = 1 << 31
    }
}
