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

namespace RuntimeSpy.VirtualMachine.API.Windows {
    public partial class WindowsMethods {
        /// <summary>
        /// The longest path Windows accepts, in UTF-16 characters. Also the limit for
        /// reading path strings from guest memory.
        /// </summary>
        private const int MaxPathChars = Win32Path.MaxPathChars;

        /// <summary>
        /// Turns a path as a program passed it into a normalized full path such as
        /// <c>C:\Dir\File.txt</c>, against the process's current directory. See
        /// <see cref="Win32Path.TryGetFullPath"/>.
        /// </summary>
        /// <param name="path">The path.</param>
        /// <param name="fullPath">The normalized full path, or an empty string on failure.</param>
        /// <param name="validateNames">Whether to reject characters that can't appear in file names.</param>
        /// <returns>ERROR_SUCCESS, or a Win32 error code.</returns>
        private uint TryGetFullPath(string path, out string fullPath, bool validateNames = true) {
            return Win32Path.TryGetFullPath(path, currentDirectory, out fullPath, validateNames);
        }

        /// <summary>
        /// Maps a guest string read result to the Win32 error a path API reports.
        /// </summary>
        private static uint GetStringReadError(GuestStringStatus status) {
            return status == GuestStringStatus.TooLong ? ERROR_FILENAME_EXCED_RANGE : ERROR_NOACCESS;
        }
    }
}
