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

using System.Text;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    public partial class WindowsMethods {
        /// <summary>
        /// Gets the process's current directory, which relative paths resolve against.
        /// </summary>
        /// <param name="nBufferLength">The buffer's size in characters.</param>
        /// <param name="lpBuffer">Receives the directory, without a trailing backslash unless it's a drive's root.</param>
        /// <returns>
        /// Its length without the terminator; if the buffer is too small, the size needed
        /// with it, and nothing is written. 0 with ERROR_NOACCESS if the buffer isn't writable.
        /// </returns>
        public uint GetCurrentDirectoryW(uint nBufferLength, ulong lpBuffer) {
            string directory = currentDirectory.Length > 3 ? currentDirectory.TrimEnd('\\') : currentDirectory;
            uint required = (uint)directory.Length + 1;

            if (nBufferLength < required)
                return required;

            // The path is at most MaxPathChars long, so this buffer is bounded.
            byte[] encoded = new byte[required * 2];
            Encoding.Unicode.GetBytes(directory, encoded);

            if (!memory.TryWrite(lpBuffer, encoded)) {
                SetLastError(ERROR_NOACCESS);
                return 0;
            }

            return (uint)directory.Length;
        }

        /// <summary>
        /// Changes the process's current directory.
        /// </summary>
        /// <param name="lpPathName">The directory, full or relative to the current one; it must exist on the VM's disk.</param>
        /// <returns>Whether it changed: ERROR_FILE_NOT_FOUND if there's no such directory, or a path error.</returns>
        public bool SetCurrentDirectoryW(ulong lpPathName) {
            GuestStringStatus status = memory.TryReadWideString(lpPathName, MaxPathChars, out string? path);

            if (status != GuestStringStatus.Ok) {
                SetLastError(GetStringReadError(status));
                return false;
            }

            uint error = TryGetFullPath(path!, out string fullPath);

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                return false;
            }

            if (!disk.TryResolve(fullPath, out DiskPath target) || !target.Exists || !target.IsDirectory) {
                SetLastError(ERROR_FILE_NOT_FOUND);
                return false;
            }

            SetInitialCurrentDirectory(fullPath);
            return true;
        }
    }
}
