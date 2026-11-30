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
        // dwOptions (winnt.h).
        private const uint DUPLICATE_CLOSE_SOURCE = 0x1;
        private const uint DUPLICATE_SAME_ACCESS = 0x2;

        /// <remarks>
        /// Only the current process exists, so both process handles must refer to it.
        /// The source can be a real handle, or the current-process or current-thread
        /// pseudo-handle, which gives a real handle to the process or thread. Without
        /// DUPLICATE_SAME_ACCESS, the duplicate
        /// can't have more access than the source. <paramref name="bInheritHandle"/> is
        /// ignored, since there are no child processes.
        /// </remarks>
        public bool DuplicateHandle(ulong hSourceProcessHandle, ulong hSourceHandle, ulong hTargetProcessHandle, ulong lpTargetHandle, uint dwDesiredAccess, bool bInheritHandle, uint dwOptions) {
            if (!IsCurrentProcess(hSourceProcessHandle) || !IsCurrentProcess(hTargetProcessHandle)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            if ((dwOptions & ~(DUPLICATE_CLOSE_SOURCE | DUPLICATE_SAME_ACCESS)) != 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            bool result = TryDuplicate(hSourceHandle, lpTargetHandle, dwDesiredAccess, (dwOptions & DUPLICATE_SAME_ACCESS) != 0);

            // DUPLICATE_CLOSE_SOURCE closes the source whether or not duplicating succeeded.
            if ((dwOptions & DUPLICATE_CLOSE_SOURCE) != 0 && !IsCurrentProcessPseudoHandle(hSourceHandle) && !IsCurrentThreadPseudoHandle(hSourceHandle))
                handles.TryClose(hSourceHandle);

            return result;
        }

        private bool TryDuplicate(ulong sourceHandle, ulong lpTargetHandle, uint desiredAccess, bool sameAccess) {
            KernelObject? source;
            HandleAccess sourceAccess;

            if (IsCurrentProcessPseudoHandle(sourceHandle)) {
                source = currentProcess;
                sourceAccess = HandleAccess.All;
            } else if (IsCurrentThreadPseudoHandle(sourceHandle)) {
                source = CurrentThreadObject;
                sourceAccess = HandleAccess.All;
            } else if (!handles.TryGet(sourceHandle, out source, out sourceAccess)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            // Access masks mean different things for files and for waitable objects.
            HandleAccess access = sameAccess ? sourceAccess
                : source is WaitableObject ? WaitableObject.MapAccess(desiredAccess)
                : GetRequestedAccess(desiredAccess);

            if ((access & ~sourceAccess) != 0) {
                SetLastError(ERROR_ACCESS_DENIED);
                return false;
            }

            // With a NULL lpTargetHandle, Windows creates the duplicate without telling
            // the caller its value; nobody could ever use or close it, so skip creating it.
            if (lpTargetHandle == 0)
                return true;

            source.AddReference();

            if (!handles.TryAdd(source, access, out ulong duplicate)) {
                source.Release();
                SetLastError(ERROR_TOO_MANY_OPEN_FILES);
                return false;
            }

            if (!memory.TryWritePointer(lpTargetHandle, duplicate, pointerSize)) {
                handles.TryClose(duplicate);
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Returns the current-process pseudo-handle, (HANDLE)-1. It needs no closing.
        /// </summary>
        public ulong GetCurrentProcess() {
            return ulong.MaxValue;
        }
    }
}
