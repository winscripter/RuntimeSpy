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
//  Implementation of api-ms-win-crt-filesystem-l1-1-0.dll
//

// Almost all CRT methods aren't PascalCase, but casing must match with
// the generated ABI code.
#pragma warning disable IDE1006 // Naming rule violation

using Zio;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // Removing and renaming files, as DeleteFile and MoveFile do; Win32 errors become errno
    // values as the UCRT maps them.
    public partial class WindowsMethods {
        /// <summary>
        /// Deletes a file.
        /// </summary>
        /// <param name="path">The file's path.</param>
        /// <returns>0, or -1 with errno set: ENOENT, or EACCES for a directory or an open file. NULL fails fast.</returns>
        public int _wremove(ulong path) {
            if (!TryReadCrtPath(path, out string? fileName))
                return -1;

            if (!DeleteFileCore(fileName)) {
                SetErrno(MapWin32ErrorToErrno(GetLastError()));
                return -1;
            }

            return 0;
        }

        /// <summary>
        /// Renames or moves a file or directory on the VM's disk.
        /// </summary>
        /// <param name="oldname">Its path.</param>
        /// <param name="newname">Its new path, which mustn't exist (a change of case only is fine).</param>
        /// <returns>
        /// 0, or -1 with errno set: ENOENT if it or the new path's directory doesn't exist,
        /// EEXIST if the new path does, EACCES if it's open, or holds the current directory.
        /// NULL fails fast.
        /// </returns>
        public int _wrename(ulong oldname, ulong newname) {
            if (!TryReadCrtPath(oldname, out string? oldName) || !TryReadCrtPath(newname, out string? newName))
                return -1;

            uint error = TryMoveDiskEntry(oldName, newName);

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                SetErrno(MapWin32ErrorToErrno(error));
                return -1;
            }

            return 0;
        }

        /// <summary>
        /// Moves a file or directory, as MoveFile does.
        /// </summary>
        /// <returns>ERROR_SUCCESS, or the Win32 error.</returns>
        private uint TryMoveDiskEntry(string oldName, string newName) {
            uint error = TryGetFullPath(oldName, out string oldPath);

            if (error != ERROR_SUCCESS)
                return error;

            error = TryGetFullPath(newName, out string newPath);

            if (error != ERROR_SUCCESS)
                return error;

            if (!disk.TryResolve(oldPath, out DiskPath source))
                return ERROR_PATH_NOT_FOUND;

            if (!source.Exists)
                return ERROR_FILE_NOT_FOUND;

            if (!disk.TryResolve(newPath, out DiskPath target))
                return ERROR_PATH_NOT_FOUND;

            bool sameEntry = string.Equals(oldPath, newPath, StringComparison.OrdinalIgnoreCase);

            if (target.Exists && !sameEntry)
                return ERROR_ALREADY_EXISTS;

            if (oldPath.Length <= 3)
                return ERROR_ACCESS_DENIED;

            if (source.IsDirectory) {
                string prefix = oldPath + "\\";

                // Into itself, or holding the current directory or an open file.
                if (newPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                    currentDirectory.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                    handles.OpenFiles.Any(f => f.Path.FullName.StartsWith(source.Path.FullName + "/", StringComparison.Ordinal)))
                    return ERROR_SHARING_VIOLATION;
            } else if (handles.OpenFiles.Any(f => f.Path == source.Path)) {
                return ERROR_SHARING_VIOLATION;
            }

            // A change of case only: TryResolve found the old entry, with the old casing, so
            // the destination is its directory and the new name as the program wrote it.
            UPath destination = sameEntry ? UPath.Combine(source.Path.GetDirectory(), newPath.Substring(newPath.LastIndexOf('\\') + 1)) : target.Path;

            if (destination == source.Path)
                return ERROR_SUCCESS;

            try {
                if (source.IsDirectory)
                    disk.FileSystem.MoveDirectory(source.Path, destination);
                else
                    disk.FileSystem.MoveFile(source.Path, destination);
            } catch (IOException) {
                return ERROR_SHARING_VIOLATION;
            } catch (UnauthorizedAccessException) {
                return ERROR_ACCESS_DENIED;
            }

            return ERROR_SUCCESS;
        }

        /// <summary>
        /// Reads a C runtime function's path argument. NULL fails fast; a path that isn't
        /// readable or is too long sets errno.
        /// </summary>
        private bool TryReadCrtPath(ulong address, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? path) {
            path = null;

            if (address == 0) {
                PrintfInvalidParameter();
                return false;
            }

            GuestStringStatus status = memory.TryReadWideString(address, MaxPathChars, out path);

            if (status != GuestStringStatus.Ok) {
                SetLastError(GetStringReadError(status));
                SetErrno(status == GuestStringStatus.TooLong ? ENOENT : EINVAL);
                path = null;
                return false;
            }

            return path is not null;
        }
    }
}
