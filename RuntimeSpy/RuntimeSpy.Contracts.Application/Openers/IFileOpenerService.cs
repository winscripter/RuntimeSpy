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

namespace RuntimeSpy.Contracts.Application.Openers {
    /// <summary>
    /// Opens files with the default application.
    /// </summary>
    public interface IFileOpenerService {
        /// <summary>
        /// Determines whether the specified file is likely a binary file.
        /// </summary>
        /// <param name="fileStream">The file.</param>
        /// <returns>True if likely binary, false if unlikely to be binary.</returns>
        bool IsLikelyBinary(Stream fileStream);

        /// <summary>
        /// Assess what happens when this file is opened.
        /// </summary>
        /// <param name="fileName">
        /// The path to the file; it may or may not live in the VM storage. If it doesn't,
        /// assess purely based on the filename.
        /// </param>
        /// <returns>What likely happens when opened.</returns>
        FileLaunchPayload GetOpenPayload(string fileName);

        /// <summary>
        /// Opens this file in the VM.
        /// </summary>
        /// <param name="fileName">The filename; file shall exist in the storage.</param>
        /// <returns>Result of the open operation.</returns>
        IFileOpenResult Open(string fileName);
    }
}
