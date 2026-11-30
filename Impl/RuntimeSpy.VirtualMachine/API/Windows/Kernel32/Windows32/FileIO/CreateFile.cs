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

using Zio;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    public partial class WindowsMethods {
        // dwDesiredAccess (winnt.h).
        private const uint GENERIC_READ = 0x80000000;
        private const uint GENERIC_WRITE = 0x40000000;
        private const uint GENERIC_ALL = 0x10000000;
        private const uint FILE_READ_DATA = 0x1;
        private const uint FILE_WRITE_DATA = 0x2;
        private const uint FILE_APPEND_DATA = 0x4;

        // dwShareMode: FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE. These have
        // the same values as System.IO.FileShare.Read, Write and Delete.
        private const uint FILE_SHARE_VALID_FLAGS = 0x7;

        // dwCreationDisposition (fileapi.h).
        private const uint CREATE_NEW = 1;
        private const uint CREATE_ALWAYS = 2;
        private const uint OPEN_EXISTING = 3;
        private const uint OPEN_ALWAYS = 4;
        private const uint TRUNCATE_EXISTING = 5;

        /// <remarks>
        /// <para>
        /// A name starting with <c>\\.\pipe\</c> connects to a named pipe instead (see
        /// NamedPipeApis.cs).
        /// </para>
        /// <para>
        /// Of <paramref name="dwFlagsAndAttributes"/>, only FILE_FLAG_OVERLAPPED is used: the
        /// handle is for overlapped I/O (see OverlappedIo.cs). <paramref name="lpSecurityAttributes"/>
        /// and <paramref name="hTemplateFile"/> are ignored. FILE_FLAG_DELETE_ON_CLOSE and
        /// opening directories aren't supported yet.
        /// </para>
        /// </remarks>
        public ulong CreateFileW(ulong lpFileName, uint dwDesiredAccess, uint dwShareMode, ulong lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, ulong hTemplateFile) {
            GuestStringStatus status = memory.TryReadWideString(lpFileName, MaxPathChars, out string? fileName);

            if (status != GuestStringStatus.Ok) {
                SetLastError(GetStringReadError(status));
                return INVALID_HANDLE_VALUE;
            }

            return CreateFileCore(fileName!, dwDesiredAccess, dwShareMode, dwCreationDisposition, dwFlagsAndAttributes);
        }

        /// <inheritdoc cref="CreateFileW"/>
        public ulong CreateFileA(ulong lpFileName, uint dwDesiredAccess, uint dwShareMode, ulong lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, ulong hTemplateFile) {
            GuestStringStatus status = memory.TryReadAnsiString(lpFileName, MaxPathChars, out string? fileName);

            if (status != GuestStringStatus.Ok) {
                SetLastError(GetStringReadError(status));
                return INVALID_HANDLE_VALUE;
            }

            return CreateFileCore(fileName!, dwDesiredAccess, dwShareMode, dwCreationDisposition, dwFlagsAndAttributes);
        }

        private ulong CreateFileCore(string fileName, uint desiredAccess, uint shareMode, uint disposition, uint flags) {
            CallDetail = fileName;

            if (disposition is < CREATE_NEW or > TRUNCATE_EXISTING) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return INVALID_HANDLE_VALUE;
            }

            HandleAccess access = GetRequestedAccess(desiredAccess);

            if (IsPipePath(fileName))
                return OpenPipeClient(fileName, access, (flags & FILE_FLAG_OVERLAPPED) != 0);

            bool canRead = (access & HandleAccess.Read) != 0;
            bool canWrite = (access & HandleAccess.Write) != 0;

            if (disposition == TRUNCATE_EXISTING && !canWrite) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return INVALID_HANDLE_VALUE;
            }

            uint error = TryGetFullPath(fileName, out string fullPath);

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                return INVALID_HANDLE_VALUE;
            }

            if (!disk.TryResolve(fullPath, out DiskPath target)) {
                SetLastError(ERROR_PATH_NOT_FOUND);
                return INVALID_HANDLE_VALUE;
            }

            // Opening a directory needs FILE_FLAG_BACKUP_SEMANTICS, which isn't supported yet.
            if (target.IsDirectory) {
                SetLastError(ERROR_ACCESS_DENIED);
                return INVALID_HANDLE_VALUE;
            }

            bool exists = target.Exists;

            if (exists && disposition == CREATE_NEW) {
                SetLastError(ERROR_FILE_EXISTS);
                return INVALID_HANDLE_VALUE;
            }

            if (!exists && (disposition is OPEN_EXISTING or TRUNCATE_EXISTING)) {
                SetLastError(ERROR_FILE_NOT_FOUND);
                return INVALID_HANDLE_VALUE;
            }

            bool truncate = exists && (disposition is CREATE_ALWAYS or TRUNCATE_EXISTING);
            FileShare share = (FileShare)(shareMode & FILE_SHARE_VALID_FLAGS);
            IFileSystem fs = disk.FileSystem;
            Stream stream;

            try {
                // Creating and truncating need write access, which the program's own
                // handle might not have, so do them first with a short-lived stream.
                if (!exists) {
                    if (!disk.TryAddFile()) {
                        SetLastError(ERROR_DISK_FULL);
                        return INVALID_HANDLE_VALUE;
                    }

                    try {
                        fs.OpenFile(target.Path, FileMode.CreateNew, FileAccess.Write, share).Dispose();
                    } catch {
                        disk.RemoveFile(0);
                        throw;
                    }
                } else if (truncate) {
                    long oldLength = fs.GetFileLength(target.Path);
                    fs.OpenFile(target.Path, FileMode.Truncate, FileAccess.Write, share).Dispose();
                    _ = disk.TryResize(oldLength, 0); // Shrinking always succeeds.
                }

                stream = fs.OpenFile(target.Path, FileMode.Open, GetFileAccess(canRead, canWrite), share);
            } catch (FileNotFoundException) {
                SetLastError(ERROR_FILE_NOT_FOUND);
                return INVALID_HANDLE_VALUE;
            } catch (DirectoryNotFoundException) {
                SetLastError(ERROR_PATH_NOT_FOUND);
                return INVALID_HANDLE_VALUE;
            } catch (UnauthorizedAccessException) {
                SetLastError(ERROR_ACCESS_DENIED);
                return INVALID_HANDLE_VALUE;
            } catch (IOException) {
                // The file is open elsewhere with a share mode that doesn't allow this access.
                SetLastError(ERROR_SHARING_VIOLATION);
                return INVALID_HANDLE_VALUE;
            }

            FileObject file = new(stream, target.Path) { Overlapped = (flags & FILE_FLAG_OVERLAPPED) != 0 };

            if (!handles.TryAdd(file, access, out ulong handle)) {
                stream.Dispose();
                SetLastError(ERROR_TOO_MANY_OPEN_FILES);
                return INVALID_HANDLE_VALUE;
            }

            // Windows reports ERROR_ALREADY_EXISTS on success when CREATE_ALWAYS or
            // OPEN_ALWAYS found an existing file.
            SetLastError(exists && (disposition is CREATE_ALWAYS or OPEN_ALWAYS) ? ERROR_ALREADY_EXISTS : ERROR_SUCCESS);
            return handle;
        }

        /// <summary>
        /// Maps a Win32 access mask (dwDesiredAccess) to what a handle allows.
        /// </summary>
        private static HandleAccess GetRequestedAccess(uint desiredAccess) {
            HandleAccess access = HandleAccess.None;

            if ((desiredAccess & (GENERIC_READ | GENERIC_ALL | FILE_READ_DATA)) != 0)
                access |= HandleAccess.Read;

            if ((desiredAccess & (GENERIC_WRITE | GENERIC_ALL | FILE_WRITE_DATA | FILE_APPEND_DATA)) != 0)
                access |= HandleAccess.Write;

            return access;
        }

        private static FileAccess GetFileAccess(bool canRead, bool canWrite) {
            if (canRead && canWrite)
                return FileAccess.ReadWrite;

            // A handle with neither read nor write access (for example only to query
            // attributes) still needs some stream; the handle's flags keep it from reading.
            return canWrite ? FileAccess.Write : FileAccess.Read;
        }
    }
}
