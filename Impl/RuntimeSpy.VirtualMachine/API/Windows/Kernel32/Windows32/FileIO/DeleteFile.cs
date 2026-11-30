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
        public bool DeleteFileW(ulong lpFileName) {
            GuestStringStatus status = memory.TryReadWideString(lpFileName, MaxPathChars, out string? fileName);

            if (status != GuestStringStatus.Ok) {
                SetLastError(GetStringReadError(status));
                return false;
            }

            return DeleteFileCore(fileName!);
        }

        public bool DeleteFileA(ulong lpFileName) {
            GuestStringStatus status = memory.TryReadAnsiString(lpFileName, MaxPathChars, out string? fileName);

            if (status != GuestStringStatus.Ok) {
                SetLastError(GetStringReadError(status));
                return false;
            }

            return DeleteFileCore(fileName!);
        }

        private bool DeleteFileCore(string fileName) {
            uint error = TryGetFullPath(fileName, out string fullPath);

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                return false;
            }

            if (!disk.TryResolve(fullPath, out DiskPath target)) {
                SetLastError(ERROR_PATH_NOT_FOUND);
                return false;
            }

            if (!target.Exists) {
                SetLastError(ERROR_FILE_NOT_FOUND);
                return false;
            }

            // DeleteFile doesn't delete directories.
            if (target.IsDirectory) {
                SetLastError(ERROR_ACCESS_DENIED);
                return false;
            }

            // Windows lets a file opened with FILE_SHARE_DELETE be deleted, and removes it
            // once its last handle closes. Until that's supported, deleting an open file fails.
            foreach (FileObject open in handles.OpenFiles) {
                if (open.Path == target.Path) {
                    SetLastError(ERROR_SHARING_VIOLATION);
                    return false;
                }
            }

            long length = disk.FileSystem.GetFileLength(target.Path);

            try {
                disk.FileSystem.DeleteFile(target.Path);
            } catch (UnauthorizedAccessException) {
                SetLastError(ERROR_ACCESS_DENIED);
                return false;
            } catch (IOException) {
                SetLastError(ERROR_SHARING_VIOLATION);
                return false;
            }

            disk.RemoveFile(length);
            return true;
        }
    }
}
