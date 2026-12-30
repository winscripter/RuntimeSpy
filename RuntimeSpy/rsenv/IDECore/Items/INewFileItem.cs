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

using System.IO;

namespace RuntimeSpy.IDECore.Items {
    /// <summary>
    /// Represents an item that's referenced in the New File Dialog (File -&gt; New -&gt; File...)
    /// </summary>
    public interface INewFileItem {
        /// <summary>
        /// Path to it in the virtual machine
        /// </summary>
        string Path { get; }

        /// <summary>
        /// Its name
        /// </summary>
        string Name { get; }

        /// <summary>
        /// Its icon
        /// </summary>
        string Icon { get; }

        /// <summary>
        /// Opens a stream for the new file item (the stream is read-only, you can't write to it).
        /// </summary>
        /// <returns>The stream</returns>
        Stream OpenReadOnlyStream();
    }
}
