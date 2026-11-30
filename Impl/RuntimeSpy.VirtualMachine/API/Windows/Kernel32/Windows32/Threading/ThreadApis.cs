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
        // Thread priorities (winbase.h).
        private const int THREAD_PRIORITY_IDLE = -15;
        private const int THREAD_PRIORITY_LOWEST = -2;
        private const int THREAD_PRIORITY_HIGHEST = 2;
        private const int THREAD_PRIORITY_TIME_CRITICAL = 15;
        private const int THREAD_PRIORITY_ERROR_RETURN = int.MaxValue;
        private const int THREAD_MODE_BACKGROUND_BEGIN = 0x00010000;
        private const int THREAD_MODE_BACKGROUND_END = 0x00020000;

        private const uint ERROR_THREAD_MODE_ALREADY_BACKGROUND = 400;
        private const uint ERROR_THREAD_MODE_NOT_BACKGROUND = 401;

        /// <summary>
        /// Gets a thread's priority.
        /// </summary>
        /// <param name="hThread">The thread: its pseudo-handle or a real handle.</param>
        /// <returns>The priority, or THREAD_PRIORITY_ERROR_RETURN with ERROR_INVALID_HANDLE.</returns>
        public int GetThreadPriority(ulong hThread) {
            if (!TryGetThread(hThread, out ThreadObject? thread)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return THREAD_PRIORITY_ERROR_RETURN;
            }

            return thread.Priority;
        }

        /// <summary>
        /// Sets a thread's priority, or enters or leaves background mode.
        /// </summary>
        /// <param name="hThread">The thread: its pseudo-handle or a real handle.</param>
        /// <param name="nPriority">-15, -2 to 2, 15, THREAD_MODE_BACKGROUND_BEGIN or THREAD_MODE_BACKGROUND_END.</param>
        /// <returns>
        /// Whether it succeeded: ERROR_INVALID_HANDLE, ERROR_INVALID_PARAMETER for another
        /// priority, ERROR_THREAD_MODE_ALREADY_BACKGROUND or ERROR_THREAD_MODE_NOT_BACKGROUND.
        /// </returns>
        public bool SetThreadPriority(ulong hThread, int nPriority) {
            if (!TryGetThread(hThread, out ThreadObject? thread)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            if (nPriority == THREAD_MODE_BACKGROUND_BEGIN || nPriority == THREAD_MODE_BACKGROUND_END) {
                bool begin = nPriority == THREAD_MODE_BACKGROUND_BEGIN;

                if (begin == thread.BackgroundMode) {
                    SetLastError(begin ? ERROR_THREAD_MODE_ALREADY_BACKGROUND : ERROR_THREAD_MODE_NOT_BACKGROUND);
                    return false;
                }

                thread.BackgroundMode = begin;
                return true;
            }

            if (nPriority != THREAD_PRIORITY_IDLE && nPriority != THREAD_PRIORITY_TIME_CRITICAL &&
                (nPriority < THREAD_PRIORITY_LOWEST || nPriority > THREAD_PRIORITY_HIGHEST)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            thread.Priority = nPriority;
            return true;
        }

        /// <summary>
        /// Sets the stack space kept for handling a stack overflow. It can only grow, and
        /// takes effect the next time the stack grows: the guard region becomes this much
        /// larger than a page.
        /// </summary>
        /// <param name="StackSizeInBytes">In: the size wanted, or 0 to only ask. Out: the previous size.</param>
        /// <returns>TRUE.</returns>
        /// <exception cref="Memory.VMAccessViolationException">The size isn't accessible; on Windows the program would crash too.</exception>
        public bool SetThreadStackGuarantee(ulong StackSizeInBytes) {
            uint wanted = ReadGuestUInt32(StackSizeInBytes);
            // TEB.GuaranteedStackBytes, where stack growth looks for it.
            ulong field = processService.CurrentThreadEnvironmentBlock + (pointerSize == 4 ? 0xF78UL : 0x1748UL);
            uint current = ReadGuestUInt32(field);

            WriteGuestUInt32(StackSizeInBytes, current);
            WriteGuestUInt32(field, Math.Max(current, wanted));
            return true;
        }

        /// <summary>
        /// Gets the ID of the calling thread.
        /// </summary>
        /// <returns>The thread's ID, which is also in its TEB (ClientId.UniqueThread).</returns>
        public uint GetCurrentThreadId() {
            return processService.CurrentThreadId;
        }

        /// <summary>
        /// Returns the current-thread pseudo-handle, (HANDLE)-2. It needs no closing.
        /// </summary>
        /// <returns>The pseudo-handle.</returns>
        public ulong GetCurrentThread() {
            return pointerSize == 4 ? 0xFFFFFFFEUL : 0xFFFFFFFFFFFFFFFEUL;
        }

        /// <summary>
        /// Gets the ID of the process.
        /// </summary>
        /// <returns>The process's ID, which is also in each TEB (ClientId.UniqueProcess).</returns>
        public uint GetCurrentProcessId() {
            return processService.ProcessId;
        }
    }
}
