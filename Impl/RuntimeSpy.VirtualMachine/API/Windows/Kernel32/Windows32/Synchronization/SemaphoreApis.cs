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
        private const uint ERROR_TOO_MANY_POSTS = 298;

        /// <summary>
        /// Creates a semaphore, or opens the existing semaphore of that name.
        /// </summary>
        /// <param name="lpSemaphoreAttributes">Security attributes; ignored, since there are no child processes to inherit handles.</param>
        /// <param name="lInitialCount">The starting count, from 0 to <paramref name="lMaximumCount"/>.</param>
        /// <param name="lMaximumCount">The largest count, above 0.</param>
        /// <param name="lpName">The semaphore's name, or NULL for an unnamed one.</param>
        /// <returns>
        /// A handle with full access, or NULL with the last error set: ERROR_INVALID_PARAMETER
        /// for bad counts. Names work as for <see cref="CreateEventW"/>.
        /// </returns>
        public ulong CreateSemaphoreW(ulong lpSemaphoreAttributes, int lInitialCount, int lMaximumCount, ulong lpName) {
            return CreateSemaphoreCore(lInitialCount, lMaximumCount, lpName, HandleAccess.All);
        }

        /// <summary>
        /// Creates a semaphore, or opens the existing semaphore of that name, with the
        /// access asked for.
        /// </summary>
        /// <param name="lpSemaphoreAttributes">Security attributes; ignored, since there are no child processes to inherit handles.</param>
        /// <param name="lInitialCount">The starting count, from 0 to <paramref name="lMaximumCount"/>.</param>
        /// <param name="lMaximumCount">The largest count, above 0.</param>
        /// <param name="lpName">The semaphore's name, or NULL for an unnamed one.</param>
        /// <param name="dwFlags">Reserved; must be 0.</param>
        /// <param name="dwDesiredAccess">SYNCHRONIZE, SEMAPHORE_MODIFY_STATE, or SEMAPHORE_ALL_ACCESS.</param>
        /// <returns>A handle, or NULL with the last error set; see <see cref="CreateSemaphoreW"/>.</returns>
        public ulong CreateSemaphoreExW(ulong lpSemaphoreAttributes, int lInitialCount, int lMaximumCount, ulong lpName, uint dwFlags, uint dwDesiredAccess) {
            if (dwFlags != 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            return CreateSemaphoreCore(lInitialCount, lMaximumCount, lpName, WaitableObject.MapAccess(dwDesiredAccess));
        }

        /// <summary>
        /// Opens an existing named semaphore.
        /// </summary>
        /// <param name="dwDesiredAccess">SYNCHRONIZE, SEMAPHORE_MODIFY_STATE, or SEMAPHORE_ALL_ACCESS.</param>
        /// <param name="bInheritHandle">Ignored, since there are no child processes.</param>
        /// <param name="lpName">The semaphore's name.</param>
        /// <returns>A handle, or NULL; see <see cref="OpenEventW"/>.</returns>
        public ulong OpenSemaphoreW(uint dwDesiredAccess, bool bInheritHandle, ulong lpName) {
            return OpenNamedObject<SemaphoreObject>(dwDesiredAccess, lpName);
        }

        /// <summary>
        /// Raises a semaphore's count.
        /// </summary>
        /// <param name="hSemaphore">The semaphore; the handle needs SEMAPHORE_MODIFY_STATE.</param>
        /// <param name="lReleaseCount">How much to add, above 0.</param>
        /// <param name="lpPreviousCount">Receives the count before, or NULL.</param>
        /// <returns>
        /// Whether it succeeded. ERROR_TOO_MANY_POSTS if the count would pass the maximum,
        /// ERROR_INVALID_PARAMETER for a count of 0 or less; the count is unchanged then.
        /// </returns>
        public bool ReleaseSemaphore(ulong hSemaphore, int lReleaseCount, ulong lpPreviousCount) {
            if (!handles.TryGet(hSemaphore, out SemaphoreObject? semaphore, out HandleAccess access)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            if ((access & HandleAccess.ModifyState) == 0) {
                SetLastError(ERROR_ACCESS_DENIED);
                return false;
            }

            if (lReleaseCount <= 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            if (lReleaseCount > semaphore.Maximum - semaphore.Count) {
                SetLastError(ERROR_TOO_MANY_POSTS);
                return false;
            }

            // Written first: if it can't be, nothing changes.
            if (lpPreviousCount != 0 && !memory.TryWriteUInt32(lpPreviousCount, (uint)semaphore.Count)) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            semaphore.Count += lReleaseCount;
            waits.Notify();
            return true;
        }

        private ulong CreateSemaphoreCore(int initialCount, int maximumCount, ulong lpName, HandleAccess access) {
            if (maximumCount <= 0 || initialCount < 0 || initialCount > maximumCount) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            return CreateNamedObject(lpName, access, () => new SemaphoreObject(initialCount, maximumCount));
        }
    }
}
