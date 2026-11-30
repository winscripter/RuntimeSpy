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
        private const uint INVALID_FILE_SIZE = 0xFFFFFFFF;

        /// <remarks>
        /// Like SetFilePointer, a size whose low half is 0xFFFFFFFF is valid; the last
        /// error is ERROR_SUCCESS on success.
        /// </remarks>
        public uint GetFileSize(ulong hFile, ulong lpFileSizeHigh) {
            if (!handles.TryGet(hFile, out FileObject? file)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return INVALID_FILE_SIZE;
            }

            ulong length = (ulong)file.Stream.Length;

            if (lpFileSizeHigh != 0 && !memory.TryWriteUInt32(lpFileSizeHigh, (uint)(length >> 32))) {
                SetLastError(ERROR_NOACCESS);
                return INVALID_FILE_SIZE;
            }

            SetLastError(ERROR_SUCCESS);
            return (uint)length;
        }

        /// <summary>
        /// Tells what kind of file a handle is: how .NET's console, for one, decides between
        /// the console (WriteConsole) and a redirection (WriteFile).
        /// </summary>
        /// <param name="hFile">The handle.</param>
        /// <returns>
        /// FILE_TYPE_CHAR (2) for the console, FILE_TYPE_DISK (1) for a file on the VM's disk,
        /// FILE_TYPE_PIPE (3) for a pipe; FILE_TYPE_UNKNOWN (0) with ERROR_INVALID_HANDLE for a
        /// handle that isn't a file's.
        /// </returns>
        public uint GetFileType(ulong hFile) {
            const uint FILE_TYPE_UNKNOWN = 0;
            const uint FILE_TYPE_DISK = 1;
            const uint FILE_TYPE_CHAR = 2;
            const uint FILE_TYPE_PIPE = 3;

            if (!handles.TryGet(hFile, out KernelObject? target)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return FILE_TYPE_UNKNOWN;
            }

            uint type = target switch {
                ConsoleObject => FILE_TYPE_CHAR,
                FileObject => FILE_TYPE_DISK,
                PipeEndObject => FILE_TYPE_PIPE,
                _ => FILE_TYPE_UNKNOWN,
            };

            SetLastError(type == FILE_TYPE_UNKNOWN ? ERROR_INVALID_HANDLE : ERROR_SUCCESS);
            return type;
        }

        /// <summary>
        /// Gets a file's size.
        /// </summary>
        /// <param name="hFile">The file.</param>
        /// <param name="lpFileSize">Receives the size, a LARGE_INTEGER.</param>
        /// <returns>Whether it's a file handle; otherwise ERROR_INVALID_HANDLE, or ERROR_NOACCESS if <paramref name="lpFileSize"/> isn't writable.</returns>
        public bool GetFileSizeEx(ulong hFile, ulong lpFileSize) {
            if (!handles.TryGet(hFile, out FileObject? file)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            if (!memory.TryWrite(lpFileSize, BitConverter.GetBytes(file.Stream.Length))) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            return true;
        }
    }
}
