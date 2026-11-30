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
    // Mutexes (see MutexObject): a wait takes one, its owner can take it again, and it's
    // released as many times. A thread that exits owning one abandons it: the next wait
    // to take it returns WAIT_ABANDONED.
    public partial class WindowsMethods {
        private const uint ERROR_NOT_OWNER = 288;

        /// <summary>
        /// CreateMutexEx's flag to own the mutex at once.
        /// </summary>
        private const uint CREATE_MUTEX_INITIAL_OWNER = 0x1;

        /// <summary>
        /// Creates a mutex, or opens the existing mutex of that name.
        /// </summary>
        /// <param name="lpMutexAttributes">Security attributes; ignored, since there are no child processes to inherit handles.</param>
        /// <param name="bInitialOwner">Whether the calling thread owns a mutex it creates.</param>
        /// <param name="lpName">The mutex's name, or NULL for an unnamed one.</param>
        /// <returns>
        /// A handle with full access, or NULL with the last error set. If a mutex of that
        /// name exists, the handle refers to it, <paramref name="bInitialOwner"/> is ignored
        /// and the last error is ERROR_ALREADY_EXISTS. A name taken by an object of another
        /// type fails with ERROR_INVALID_HANDLE.
        /// </returns>
        public ulong CreateMutexW(ulong lpMutexAttributes, bool bInitialOwner, ulong lpName) {
            return CreateMutexCore(lpName, bInitialOwner, HandleAccess.All, ansi: false);
        }

        /// <inheritdoc cref="CreateMutexW"/>
        /// <param name="lpMutexAttributes">Security attributes; ignored, since there are no child processes to inherit handles.</param>
        /// <param name="bInitialOwner">Whether the calling thread owns a mutex it creates.</param>
        /// <param name="lpName">The mutex's name in the ANSI code page, or NULL for an unnamed one.</param>
        public ulong CreateMutexA(ulong lpMutexAttributes, bool bInitialOwner, ulong lpName) {
            return CreateMutexCore(lpName, bInitialOwner, HandleAccess.All, ansi: true);
        }

        /// <summary>
        /// Creates a mutex, or opens the existing mutex of that name, with the access asked for.
        /// </summary>
        /// <param name="lpMutexAttributes">Security attributes; ignored, since there are no child processes to inherit handles.</param>
        /// <param name="lpName">The mutex's name, or NULL for an unnamed one.</param>
        /// <param name="dwFlags">0, or CREATE_MUTEX_INITIAL_OWNER for the calling thread to own a mutex it creates.</param>
        /// <param name="dwDesiredAccess">SYNCHRONIZE to wait on it and release it, or MUTEX_ALL_ACCESS.</param>
        /// <returns>As <see cref="CreateMutexW"/>; ERROR_INVALID_PARAMETER for unknown flags.</returns>
        public ulong CreateMutexExW(ulong lpMutexAttributes, ulong lpName, uint dwFlags, uint dwDesiredAccess) {
            if ((dwFlags & ~CREATE_MUTEX_INITIAL_OWNER) != 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            return CreateMutexCore(lpName, (dwFlags & CREATE_MUTEX_INITIAL_OWNER) != 0, WaitableObject.MapAccess(dwDesiredAccess), ansi: false);
        }

        /// <summary>
        /// Opens an existing named mutex.
        /// </summary>
        /// <param name="dwDesiredAccess">SYNCHRONIZE to wait on it and release it, or MUTEX_ALL_ACCESS.</param>
        /// <param name="bInheritHandle">Ignored, since there are no child processes.</param>
        /// <param name="lpName">The mutex's name.</param>
        /// <returns>
        /// A handle, or NULL: ERROR_FILE_NOT_FOUND if there's no such object,
        /// ERROR_INVALID_HANDLE if it isn't a mutex.
        /// </returns>
        public ulong OpenMutexW(uint dwDesiredAccess, bool bInheritHandle, ulong lpName) {
            return OpenNamedObject<MutexObject>(dwDesiredAccess, lpName);
        }

        /// <summary>
        /// Releases a mutex the calling thread owns, once. Its last release lets the thread
        /// that has waited longest take it.
        /// </summary>
        /// <param name="hMutex">The mutex; the handle needs SYNCHRONIZE.</param>
        /// <returns>Whether it succeeded: ERROR_INVALID_HANDLE, ERROR_ACCESS_DENIED, or ERROR_NOT_OWNER if the calling thread doesn't own it.</returns>
        public bool ReleaseMutex(ulong hMutex) {
            if (!handles.TryGet(hMutex, out MutexObject? mutex, out HandleAccess access)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            if ((access & HandleAccess.Synchronize) == 0) {
                SetLastError(ERROR_ACCESS_DENIED);
                return false;
            }

            if (!mutex.TryRelease(processService.CurrentThreadId)) {
                SetLastError(ERROR_NOT_OWNER);
                return false;
            }

            waits.Notify();
            return true;
        }

        private ulong CreateMutexCore(ulong lpName, bool initialOwner, HandleAccess access, bool ansi) {
            uint owner = initialOwner ? processService.CurrentThreadId : 0;
            return CreateNamedObject(lpName, access, () => new MutexObject(Namespace.Mutexes, owner), ansi);
        }
    }
}
