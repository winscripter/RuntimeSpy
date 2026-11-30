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
using Zio;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // Directories on the VM's disk. Each one takes a cluster of the disk's quota, as a file
    // does, so a program can't use up host memory by creating directories without end.
    public partial class WindowsMethods {
        private const uint ERROR_DIR_NOT_EMPTY = 145;

        /// <summary>
        /// Creates a directory.
        /// </summary>
        /// <param name="lpPathName">Its path; its parent must exist.</param>
        /// <param name="lpSecurityAttributes">Security attributes; ignored, since the VM has no security.</param>
        /// <returns>
        /// Whether it was created; otherwise the last error is set: ERROR_ALREADY_EXISTS if
        /// something has that name, ERROR_PATH_NOT_FOUND if the parent doesn't exist,
        /// ERROR_DISK_FULL, or a path error.
        /// </returns>
        public bool CreateDirectoryW(ulong lpPathName, ulong lpSecurityAttributes) {
            if (!TryReadDirectoryPath(lpPathName, out string? fullPath))
                return false;

            if (!disk.TryResolve(fullPath, out DiskPath target)) {
                SetLastError(ERROR_PATH_NOT_FOUND);
                return false;
            }

            if (target.Exists) {
                SetLastError(ERROR_ALREADY_EXISTS);
                return false;
            }

            if (!disk.TryAddFile()) {
                SetLastError(ERROR_DISK_FULL);
                return false;
            }

            try {
                disk.FileSystem.CreateDirectory(target.Path);
            } catch (IOException) {
                disk.RemoveFile(0);
                SetLastError(ERROR_ACCESS_DENIED);
                return false;
            } catch (UnauthorizedAccessException) {
                disk.RemoveFile(0);
                SetLastError(ERROR_ACCESS_DENIED);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Removes an empty directory.
        /// </summary>
        /// <param name="lpPathName">Its path.</param>
        /// <returns>
        /// Whether it was removed; otherwise the last error is set: ERROR_FILE_NOT_FOUND,
        /// ERROR_PATH_NOT_FOUND, ERROR_DIRECTORY if it's a file, ERROR_DIR_NOT_EMPTY,
        /// ERROR_SHARING_VIOLATION if it's (or holds) the current directory, ERROR_ACCESS_DENIED
        /// for a drive's root, or a path error.
        /// </returns>
        public bool RemoveDirectoryW(ulong lpPathName) {
            if (!TryReadDirectoryPath(lpPathName, out string? fullPath))
                return false;

            if (!disk.TryResolve(fullPath, out DiskPath target)) {
                SetLastError(ERROR_PATH_NOT_FOUND);
                return false;
            }

            if (!target.Exists) {
                SetLastError(ERROR_FILE_NOT_FOUND);
                return false;
            }

            if (!target.IsDirectory) {
                SetLastError(ERROR_DIRECTORY);
                return false;
            }

            if (fullPath.Length <= 3) {
                SetLastError(ERROR_ACCESS_DENIED);
                return false;
            }

            // The process has its current directory open, as on Windows.
            if (currentDirectory.StartsWith(fullPath + "\\", StringComparison.OrdinalIgnoreCase)) {
                SetLastError(ERROR_SHARING_VIOLATION);
                return false;
            }

            if (disk.FileSystem.EnumeratePaths(target.Path).Any()) {
                SetLastError(ERROR_DIR_NOT_EMPTY);
                return false;
            }

            try {
                disk.FileSystem.DeleteDirectory(target.Path, false);
            } catch (IOException) {
                SetLastError(ERROR_SHARING_VIOLATION);
                return false;
            } catch (UnauthorizedAccessException) {
                SetLastError(ERROR_ACCESS_DENIED);
                return false;
            }

            disk.RemoveFile(0);
            return true;
        }

        /// <summary>
        /// Gets the directory for temporary files: the TMP, TEMP or USERPROFILE variable,
        /// the first that's set, or else the Windows directory. It isn't checked to exist.
        /// </summary>
        /// <param name="nBufferLength">The buffer's size in characters.</param>
        /// <param name="lpBuffer">Receives the directory, ending in a backslash.</param>
        /// <returns>
        /// Its length without the terminator; if the buffer is too small, the size needed
        /// with it, and nothing is written. 0 with ERROR_NOACCESS if the buffer isn't writable.
        /// </returns>
        public uint GetTempPathW(uint nBufferLength, ulong lpBuffer) {
            string directory = @"C:\Windows";

            foreach (string name in new[] { "TMP", "TEMP", "USERPROFILE" }) {
                if (environment.TryGetVariable(name, out string? value) && !string.IsNullOrEmpty(value)) {
                    directory = value;
                    break;
                }
            }

            if (TryGetFullPath(directory, out string fullPath, validateNames: false) == ERROR_SUCCESS)
                directory = fullPath;

            if (!directory.EndsWith('\\'))
                directory += "\\";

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
        /// Reads a path argument and makes it a full path; on failure the last error is set.
        /// </summary>
        private bool TryReadDirectoryPath(ulong address, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? fullPath) {
            fullPath = null;
            GuestStringStatus status = memory.TryReadWideString(address, MaxPathChars, out string? path);

            if (status != GuestStringStatus.Ok) {
                SetLastError(GetStringReadError(status));
                return false;
            }

            uint error = TryGetFullPath(path!, out string full);

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                return false;
            }

            fullPath = full;
            return true;
        }
    }
}
