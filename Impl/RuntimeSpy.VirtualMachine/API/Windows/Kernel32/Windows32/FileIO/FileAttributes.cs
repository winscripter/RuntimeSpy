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

using System.Buffers.Binary;
using Zio;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // File attributes and times.
    //
    // The disk doesn't keep file times of its own: its file system would stamp files with
    // the host's clock, which programs in the VM must not see. Every file and directory
    // reports the time the process started, from the VM's clock, as its creation, last
    // access and last write time.
    public partial class WindowsMethods {
        private const uint FILE_ATTRIBUTE_READONLY = 0x1;
        private const uint FILE_ATTRIBUTE_HIDDEN = 0x2;
        private const uint FILE_ATTRIBUTE_SYSTEM = 0x4;
        private const uint FILE_ATTRIBUTE_DIRECTORY = 0x10;
        private const uint FILE_ATTRIBUTE_ARCHIVE = 0x20;
        private const uint FILE_ATTRIBUTE_NORMAL = 0x80;
        private const uint FILE_ATTRIBUTE_TEMPORARY = 0x100;

        /// <summary>
        /// The attributes the disk keeps; the others (compressed, reparse point and so on) are never set.
        /// </summary>
        private const uint StoredFileAttributes = FILE_ATTRIBUTE_READONLY | FILE_ATTRIBUTE_HIDDEN | FILE_ATTRIBUTE_SYSTEM |
            FILE_ATTRIBUTE_DIRECTORY | FILE_ATTRIBUTE_ARCHIVE | FILE_ATTRIBUTE_TEMPORARY;

        /// <summary>
        /// INVALID_FILE_ATTRIBUTES, what GetFileAttributes returns when it fails.
        /// </summary>
        private const uint INVALID_FILE_ATTRIBUTES = 0xFFFFFFFF;

        /// <summary>
        /// GetFileExInfoStandard, the only GET_FILEEX_INFO_LEVELS value.
        /// </summary>
        private const int GetFileExInfoStandard = 0;

        /// <summary>
        /// sizeof(WIN32_FILE_ATTRIBUTE_DATA), the same for 32-bit and 64-bit programs.
        /// </summary>
        private const int FileAttributeDataSize = 36;

        /// <summary>
        /// Gets a file's or directory's attributes.
        /// </summary>
        /// <param name="lpFileName">Its path.</param>
        /// <returns>
        /// Its attributes (FILE_ATTRIBUTE_NORMAL for a file with none), or
        /// INVALID_FILE_ATTRIBUTES with the last error set: ERROR_FILE_NOT_FOUND,
        /// ERROR_PATH_NOT_FOUND if a parent directory doesn't exist, ERROR_INVALID_NAME,
        /// ERROR_NOACCESS if the path isn't readable.
        /// </returns>
        public uint GetFileAttributesW(ulong lpFileName) {
            GuestStringStatus status = memory.TryReadWideString(lpFileName, MaxPathChars, out string? fileName);

            if (status != GuestStringStatus.Ok) {
                SetLastError(GetStringReadError(status));
                return INVALID_FILE_ATTRIBUTES;
            }

            uint error = TryFindDiskEntry(fileName!, out DiskPath target);

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                return INVALID_FILE_ATTRIBUTES;
            }

            return GetDiskAttributes(target.Path, target.IsDirectory);
        }

        /// <summary>
        /// Gets a file's or directory's attributes, times and size.
        /// </summary>
        /// <param name="lpFileName">Its path.</param>
        /// <param name="fInfoLevelId">GetFileExInfoStandard (0).</param>
        /// <param name="lpFileInformation">Receives a WIN32_FILE_ATTRIBUTE_DATA.</param>
        /// <returns>
        /// Whether it worked; otherwise the last error is set as by GetFileAttributesW, or
        /// to ERROR_INVALID_PARAMETER for another info level, or ERROR_NOACCESS if
        /// <paramref name="lpFileInformation"/> isn't writable.
        /// </returns>
        public bool GetFileAttributesExW(ulong lpFileName, int fInfoLevelId, ulong lpFileInformation) {
            if (fInfoLevelId != GetFileExInfoStandard) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            GuestStringStatus status = memory.TryReadWideString(lpFileName, MaxPathChars, out string? fileName);

            if (status != GuestStringStatus.Ok) {
                SetLastError(GetStringReadError(status));
                return false;
            }

            uint error = TryFindDiskEntry(fileName!, out DiskPath target);

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                return false;
            }

            Span<byte> data = stackalloc byte[FileAttributeDataSize];
            WriteAttributeData(data, target.Path, target.IsDirectory);

            if (!memory.TryWrite(lpFileInformation, data)) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Finds an existing file or directory on the disk.
        /// </summary>
        /// <returns>ERROR_SUCCESS, or the error to report.</returns>
        private uint TryFindDiskEntry(string fileName, out DiskPath target) {
            CallDetail = fileName;
            target = default;
            uint error = TryGetFullPath(fileName, out string fullPath);

            if (error != ERROR_SUCCESS)
                return error;

            if (!disk.TryResolve(fullPath, out target))
                return ERROR_PATH_NOT_FOUND;

            return target.Exists ? ERROR_SUCCESS : ERROR_FILE_NOT_FOUND;
        }

        /// <summary>
        /// An entry's attributes, as GetFileAttributes reports them.
        /// </summary>
        private uint GetDiskAttributes(UPath path, bool isDirectory) {
            uint attributes;

            try {
                attributes = (uint)disk.FileSystem.GetAttributes(path) & StoredFileAttributes;
            } catch (IOException) {
                attributes = 0;
            } catch (UnauthorizedAccessException) {
                attributes = 0;
            }

            if (isDirectory)
                attributes |= FILE_ATTRIBUTE_DIRECTORY;
            else
                attributes &= ~FILE_ATTRIBUTE_DIRECTORY;

            return attributes == 0 ? FILE_ATTRIBUTE_NORMAL : attributes;
        }

        /// <summary>
        /// A file's size in bytes; 0 for a directory.
        /// </summary>
        private ulong GetDiskFileSize(UPath path, bool isDirectory) {
            if (isDirectory)
                return 0;

            try {
                return (ulong)disk.FileSystem.GetFileLength(path);
            } catch (IOException) {
                return 0;
            } catch (UnauthorizedAccessException) {
                return 0;
            }
        }

        /// <summary>
        /// Fills in the start of a WIN32_FILE_ATTRIBUTE_DATA or WIN32_FIND_DATA, which have
        /// the same layout: dwFileAttributes, three FILETIMEs, nFileSizeHigh, nFileSizeLow.
        /// </summary>
        private void WriteAttributeData(Span<byte> data, UPath path, bool isDirectory) {
            ulong size = GetDiskFileSize(path, isDirectory);

            BinaryPrimitives.WriteUInt32LittleEndian(data.Slice(0), GetDiskAttributes(path, isDirectory));
            BinaryPrimitives.WriteUInt64LittleEndian(data.Slice(4), diskFileTime);  // ftCreationTime
            BinaryPrimitives.WriteUInt64LittleEndian(data.Slice(12), diskFileTime); // ftLastAccessTime
            BinaryPrimitives.WriteUInt64LittleEndian(data.Slice(20), diskFileTime); // ftLastWriteTime
            BinaryPrimitives.WriteUInt32LittleEndian(data.Slice(28), (uint)(size >> 32));
            BinaryPrimitives.WriteUInt32LittleEndian(data.Slice(32), (uint)size);
        }
    }
}
