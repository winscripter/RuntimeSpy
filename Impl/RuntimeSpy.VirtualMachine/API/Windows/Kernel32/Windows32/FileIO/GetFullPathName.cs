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
        /// Combines a path with the current directory and normalizes it, without
        /// checking whether it exists.
        /// </summary>
        /// <returns>
        /// The length of the full path in characters, without the terminator. If
        /// <paramref name="nBufferLength"/> (in characters) is too small, the size
        /// needed including the terminator, and nothing is written. 0 on failure.
        /// </returns>
        /// <remarks>
        /// Unlike CreateFile, wildcards and other characters that can't appear in file
        /// names are accepted, a trailing separator is kept, and paths starting with
        /// <c>\\?\</c> are returned unchanged.
        /// </remarks>
        public uint GetFullPathNameW(ulong lpFileName, uint nBufferLength, ulong lpBuffer, ulong lpFilePart) {
            GuestStringStatus status = memory.TryReadWideString(lpFileName, MaxPathChars, out string? fileName);

            if (status != GuestStringStatus.Ok) {
                SetLastError(GetStringReadError(status));
                return 0;
            }

            if (fileName!.Length == 0) {
                SetLastError(ERROR_INVALID_NAME);
                return 0;
            }

            string fullPath;

            if (fileName.StartsWith(@"\\?\", StringComparison.Ordinal)) {
                fullPath = fileName;
            } else {
                uint error = TryGetFullPath(fileName, out fullPath, validateNames: false);

                if (error != ERROR_SUCCESS) {
                    SetLastError(error);
                    return 0;
                }

                // A trailing separator marks a directory and is kept.
                char last = fileName[fileName.Length - 1];

                if ((last == '\\' || last == '/') && !fullPath.EndsWith('\\'))
                    fullPath += '\\';
            }

            uint required = (uint)fullPath.Length + 1;

            if (nBufferLength < required)
                return required;

            // The path plus its terminator. The path is at most MaxPathChars long, so this
            // buffer is bounded no matter what the program asked for.
            byte[] encoded = new byte[required * 2];
            Encoding.Unicode.GetBytes(fullPath, encoded);

            if (!memory.TryWrite(lpBuffer, encoded)) {
                SetLastError(ERROR_NOACCESS);
                return 0;
            }

            if (lpFilePart != 0) {
                // The last component, or NULL if the path ends with a separator.
                ulong filePart = fullPath.EndsWith('\\')
                    ? 0
                    : lpBuffer + ((ulong)(fullPath.LastIndexOf('\\') + 1) * 2);

                if (!memory.TryWritePointer(lpFilePart, filePart, pointerSize)) {
                    SetLastError(ERROR_NOACCESS);
                    return 0;
                }
            }

            return (uint)fullPath.Length;
        }
    }
}
