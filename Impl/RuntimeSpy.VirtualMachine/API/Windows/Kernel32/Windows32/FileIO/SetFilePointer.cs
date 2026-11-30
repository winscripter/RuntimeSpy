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
        private const uint INVALID_SET_FILE_POINTER = 0xFFFFFFFF;

        // dwMoveMethod (fileapi.h).
        private const uint FILE_BEGIN = 0;
        private const uint FILE_CURRENT = 1;
        private const uint FILE_END = 2;

        /// <remarks>
        /// With <paramref name="lpDistanceToMoveHigh"/>, the distance is the 64-bit value
        /// formed from both halves; without it, <paramref name="lDistanceToMove"/> is a
        /// signed 32-bit distance and the new position must fit in 32 bits. A position
        /// whose low half is 0xFFFFFFFF is valid; callers tell it apart from failure
        /// because the last error is then ERROR_SUCCESS.
        /// </remarks>
        public uint SetFilePointer(ulong hFile, int lDistanceToMove, ulong lpDistanceToMoveHigh, uint dwMoveMethod) {
            if (!handles.TryGet(hFile, out FileObject? file)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return INVALID_SET_FILE_POINTER;
            }

            long distance = lDistanceToMove;

            if (lpDistanceToMoveHigh != 0) {
                if (!memory.TryReadUInt32(lpDistanceToMoveHigh, out uint high)) {
                    SetLastError(ERROR_NOACCESS);
                    return INVALID_SET_FILE_POINTER;
                }

                distance = (long)(((ulong)high << 32) | (uint)lDistanceToMove);
            }

            uint error = TryMoveFilePointer(file, distance, dwMoveMethod, lpDistanceToMoveHigh == 0 ? uint.MaxValue : long.MaxValue, out long target);

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                return INVALID_SET_FILE_POINTER;
            }

            if (lpDistanceToMoveHigh != 0)
                memory.TryWriteUInt32(lpDistanceToMoveHigh, (uint)((ulong)target >> 32));

            SetLastError(ERROR_SUCCESS);
            return (uint)target;
        }

        /// <summary>
        /// Moves a file's pointer, by a 64-bit distance.
        /// </summary>
        /// <param name="hFile">The file.</param>
        /// <param name="liDistanceToMove">The distance, a LARGE_INTEGER: negative moves back.</param>
        /// <param name="lpNewFilePointer">Receives the new position, a LARGE_INTEGER, or NULL.</param>
        /// <param name="dwMoveMethod">FILE_BEGIN, FILE_CURRENT or FILE_END.</param>
        /// <returns>
        /// Whether it moved; otherwise ERROR_INVALID_HANDLE for a handle that isn't a file's
        /// (such as the console's), ERROR_NEGATIVE_SEEK for a position before the start,
        /// ERROR_INVALID_PARAMETER, or ERROR_NOACCESS. Moving past the end is allowed.
        /// </returns>
        public bool SetFilePointerEx(ulong hFile, long liDistanceToMove, ulong lpNewFilePointer, uint dwMoveMethod) {
            if (!handles.TryGet(hFile, out FileObject? file)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            uint error = TryMoveFilePointer(file, liDistanceToMove, dwMoveMethod, long.MaxValue, out long target);

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                return false;
            }

            if (lpNewFilePointer != 0 && !memory.TryWrite(lpNewFilePointer, BitConverter.GetBytes(target))) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Moves a file's pointer to <paramref name="distance"/> from where <paramref name="moveMethod"/> says.
        /// </summary>
        /// <param name="file">The file.</param>
        /// <param name="distance">How far, negative to move back.</param>
        /// <param name="moveMethod">FILE_BEGIN, FILE_CURRENT or FILE_END.</param>
        /// <param name="limit">The highest position allowed.</param>
        /// <param name="target">The new position.</param>
        /// <returns>ERROR_SUCCESS, or the error to report.</returns>
        private static uint TryMoveFilePointer(FileObject file, long distance, uint moveMethod, long limit, out long target) {
            target = 0;
            long origin;

            switch (moveMethod) {
                case FILE_BEGIN:
                    origin = 0;
                    break;
                case FILE_CURRENT:
                    origin = file.Stream.Position;
                    break;
                case FILE_END:
                    origin = file.Stream.Length;
                    break;
                default:
                    return ERROR_INVALID_PARAMETER;
            }

            try {
                target = checked(origin + distance);
            } catch (OverflowException) {
                return ERROR_INVALID_PARAMETER;
            }

            if (target < 0)
                return ERROR_NEGATIVE_SEEK;

            if (target > limit)
                return ERROR_INVALID_PARAMETER;

            // Moving past the end is allowed; the file only grows when written to.
            try {
                file.Stream.Position = target;
            } catch (Exception e) when (e is IOException or ArgumentOutOfRangeException) {
                return ERROR_INVALID_PARAMETER;
            }

            return ERROR_SUCCESS;
        }
    }
}
