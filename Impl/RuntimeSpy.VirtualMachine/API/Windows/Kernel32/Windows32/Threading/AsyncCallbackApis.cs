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

using RuntimeSpy.VirtualMachine.Memory;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // Callbacks the system calls later: user-mode APCs, which run on a given thread when
    // it waits alertably (see WaitApis.cs), and thread-pool timers, whose callbacks run on
    // the thread pool's worker thread (see Threading/ThreadPool.cs) when they're due on the
    // VM's clock.
    //
    // Callback environments (custom pools, cleanup groups, priorities) aren't supported:
    // every timer uses the default pool, whatever pcbe says.
    public partial class WindowsMethods {
        /// <summary>
        /// Queues a user-mode APC to a thread. It runs on that thread when it next waits
        /// alertably (SleepEx, WaitForSingleObjectEx and the like), or, for a thread that
        /// hasn't started yet, before its procedure.
        /// </summary>
        /// <param name="pfnAPC">The APC function: VOID NTAPI Apc(ULONG_PTR).</param>
        /// <param name="hThread">The thread: its pseudo-handle or a real handle.</param>
        /// <param name="dwData">The function's argument.</param>
        /// <returns>
        /// Nonzero if it was queued; 0 with ERROR_INVALID_HANDLE, ERROR_ACCESS_DENIED for a
        /// thread that has exited, or ERROR_NOT_ENOUGH_MEMORY if too many are queued to it.
        /// </returns>
        public uint QueueUserAPC(ulong pfnAPC, ulong hThread, ulong dwData) {
            if (!TryGetThread(hThread, out ThreadObject? thread)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return 0;
            }

            uint error = threads.TryQueueApc(thread.Id, pfnAPC, new[] { dwData });

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                return 0;
            }

            // An alertable wait it's in ends now.
            waits.Notify();
            return 1;
        }

        /// <summary>
        /// Creates a thread-pool timer, not set yet.
        /// </summary>
        /// <param name="pfnti">Its callback: VOID CALLBACK TimerCallback(PTP_CALLBACK_INSTANCE, PVOID, PTP_TIMER).</param>
        /// <param name="pv">The callback's second argument.</param>
        /// <param name="pcbe">The callback environment; ignored, so the default pool is used.</param>
        /// <returns>The timer (PTP_TIMER), or NULL with ERROR_NOT_ENOUGH_MEMORY if there are too many timers.</returns>
        public ulong CreateThreadpoolTimer(ulong pfnti, ulong pv, ulong pcbe) {
            uint error = threadPool.TryCreateTimer(pfnti, pv, out ulong timer);

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                return 0;
            }

            return timer;
        }

        /// <summary>
        /// Sets a thread-pool timer, or cancels it.
        /// </summary>
        /// <param name="pti">The timer.</param>
        /// <param name="pftDueTime">
        /// A FILETIME: when the timer fires, as a UTC time, or, if negative, in 100-nanosecond
        /// intervals from now. A time that has passed (0 included) fires at once. NULL
        /// cancels the timer: it won't fire again, though a callback already running finishes.
        /// </param>
        /// <param name="msPeriod">How often it fires again afterwards, in milliseconds, or 0 for once.</param>
        /// <param name="msWindowLength">How late it may fire, for batching timers; ignored, since timers fire exactly when due.</param>
        /// <exception cref="VMAccessViolationException">The FILETIME isn't readable; on Windows the program would crash too.</exception>
        public void SetThreadpoolTimer(ulong pti, ulong pftDueTime, uint msPeriod, uint msWindowLength) {
            if (pftDueTime == 0) {
                threadPool.SetTimer(pti, null, 0);
                return;
            }

            if (!memory.TryReadUInt64(pftDueTime, out ulong raw))
                throw new VMAccessViolationException(pftDueTime, MemoryAccessKind.Read);

            long due = (long)raw;
            ulong intervals;

            if (due < 0) {
                intervals = due == long.MinValue ? (ulong)long.MaxValue + 1 : (ulong)(-due);
            } else {
                ulong now = clock.SystemTimeAsFileTime;
                intervals = (ulong)due > now ? (ulong)due - now : 0;
            }

            ulong nanoseconds = intervals > ulong.MaxValue / 100 ? ulong.MaxValue : intervals * 100;
            threadPool.SetTimer(pti, nanoseconds, msPeriod);
        }

        /// <summary>
        /// Whether a thread-pool timer is set: it will fire.
        /// </summary>
        /// <param name="pti">The timer.</param>
        /// <returns>Whether it's set.</returns>
        public bool IsThreadpoolTimerSet(ulong pti) {
            return threadPool.IsTimerSet(pti);
        }

        /// <summary>
        /// Waits until a thread-pool timer's callback isn't running, if it is. Called from
        /// the callback itself, it waits forever, as on Windows: a deadlock.
        /// </summary>
        /// <param name="pti">The timer.</param>
        /// <param name="fCancelPendingCallbacks">Whether to cancel the timer first, so that it doesn't fire again.</param>
        public void WaitForThreadpoolTimerCallbacks(ulong pti, bool fCancelPendingCallbacks) {
            threadPool.WaitForTimerCallbacks(pti, fCancelPendingCallbacks);
        }

        /// <summary>
        /// Cancels a thread-pool timer and frees it, once its callback isn't running any more.
        /// The timer can't be used afterwards.
        /// </summary>
        /// <param name="pti">The timer.</param>
        public void CloseThreadpoolTimer(ulong pti) {
            threadPool.CloseTimer(pti);
        }
    }
}
