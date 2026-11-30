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

using RuntimeSpy.Contracts.VirtualMachine;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // A wait that can't be satisfied at once blocks the thread (IVMWaitService) until its
    // objects are signaled or its timeout elapses. While every thread is blocked, the VM's
    // clock moves straight on to the earliest timeout. When nothing could ever wake any
    // thread, the wait that blocked last is a deadlock: STATUS_POSSIBLE_DEADLOCK is raised
    // (with the handle as its parameter), and if a handler continues, the wait returns
    // WAIT_FAILED with ERROR_POSSIBLE_DEADLOCK.
    //
    // Blocked waits are checked in the order they blocked, whenever the scheduler looks for
    // a thread to run and whenever something is signaled or released, so the thread that
    // has waited longest gets what it waits for first.
    //
    // An alertable wait (or sleep) ends when APCs are queued to the thread, unless its
    // objects are signaled first: the APCs run once it ends, in the order they were
    // queued, and it returns WAIT_IO_COMPLETION. APCs already queued when it starts run at
    // once. A wait that isn't alertable leaves them queued.
    public partial class WindowsMethods {
        private const uint WAIT_OBJECT_0 = 0x0;
        private const uint WAIT_ABANDONED_0 = 0x80;
        private const uint WAIT_IO_COMPLETION = 0xC0;
        private const uint WAIT_TIMEOUT = 0x102;
        private const uint WAIT_FAILED = 0xFFFFFFFF;
        private const uint MAXIMUM_WAIT_OBJECTS = 64;

        private const uint ERROR_POSSIBLE_DEADLOCK = 1131;

        /// <summary>
        /// Waits until an object is signaled, or the timeout elapses.
        /// </summary>
        /// <param name="hHandle">An event, semaphore, process or thread (signaled once it exits); the handle needs SYNCHRONIZE.</param>
        /// <param name="dwMilliseconds">The timeout, or INFINITE.</param>
        /// <returns>WAIT_OBJECT_0, WAIT_TIMEOUT, or WAIT_FAILED with the last error set.</returns>
        public uint WaitForSingleObject(ulong hHandle, uint dwMilliseconds) {
            return WaitForSingleObjectEx(hHandle, dwMilliseconds, false);
        }

        /// <inheritdoc cref="WaitForSingleObject"/>
        /// <param name="hHandle">An event, semaphore, process or thread; the handle needs SYNCHRONIZE.</param>
        /// <param name="dwMilliseconds">The timeout, or INFINITE.</param>
        /// <param name="bAlertable">Whether APCs queued to the thread end the wait: they run, and it returns WAIT_IO_COMPLETION.</param>
        public uint WaitForSingleObjectEx(ulong hHandle, uint dwMilliseconds, bool bAlertable) {
            uint error = TryGetWaitable(hHandle, out WaitableObject? obj);

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                return WAIT_FAILED;
            }

            return WaitCore(new[] { obj! }, waitAll: false, dwMilliseconds, hHandle, bAlertable);
        }

        /// <summary>
        /// Waits until one or all of several objects are signaled, or the timeout elapses.
        /// </summary>
        /// <param name="nCount">How many handles, from 1 to MAXIMUM_WAIT_OBJECTS (64).</param>
        /// <param name="lpHandles">The handles; each needs SYNCHRONIZE.</param>
        /// <param name="bWaitAll">Whether all of them must be signaled, instead of any.</param>
        /// <param name="dwMilliseconds">The timeout, or INFINITE.</param>
        /// <returns>
        /// WAIT_OBJECT_0 + the index of the lowest signaled object (WAIT_OBJECT_0 when
        /// waiting for all), WAIT_TIMEOUT, or WAIT_FAILED with the last error set:
        /// ERROR_INVALID_PARAMETER for a bad count, or the same object twice when waiting
        /// for all.
        /// </returns>
        public uint WaitForMultipleObjects(uint nCount, ulong lpHandles, bool bWaitAll, uint dwMilliseconds) {
            return WaitForMultipleObjectsEx(nCount, lpHandles, bWaitAll, dwMilliseconds, false);
        }

        /// <inheritdoc cref="WaitForMultipleObjects"/>
        /// <param name="nCount">How many handles, from 1 to MAXIMUM_WAIT_OBJECTS (64).</param>
        /// <param name="lpHandles">The handles; each needs SYNCHRONIZE.</param>
        /// <param name="bWaitAll">Whether all of them must be signaled, instead of any.</param>
        /// <param name="dwMilliseconds">The timeout, or INFINITE.</param>
        /// <param name="bAlertable">Whether APCs queued to the thread end the wait: they run, and it returns WAIT_IO_COMPLETION.</param>
        public uint WaitForMultipleObjectsEx(uint nCount, ulong lpHandles, bool bWaitAll, uint dwMilliseconds, bool bAlertable) {
            if (nCount == 0 || nCount > MAXIMUM_WAIT_OBJECTS) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return WAIT_FAILED;
            }

            WaitableObject[] objects = new WaitableObject[nCount];

            for (int i = 0; i < objects.Length; i++) {
                ulong address = lpHandles + ((ulong)i * (ulong)pointerSize);
                ulong handle;
                bool read;

                if (pointerSize == 4) {
                    read = memory.TryReadUInt32(address, out uint narrow);
                    handle = narrow;
                } else {
                    read = memory.TryReadUInt64(address, out handle);
                }

                if (!read) {
                    SetLastError(ERROR_NOACCESS);
                    return WAIT_FAILED;
                }

                uint error = TryGetWaitable(handle, out WaitableObject? obj);

                if (error != ERROR_SUCCESS) {
                    SetLastError(error);
                    return WAIT_FAILED;
                }

                // Waiting for all of them can't count one object twice.
                if (bWaitAll && Array.IndexOf(objects, obj, 0, i) >= 0) {
                    SetLastError(ERROR_INVALID_PARAMETER);
                    return WAIT_FAILED;
                }

                objects[i] = obj!;
            }

            return WaitCore(objects, bWaitAll, dwMilliseconds, lpHandles, bAlertable);
        }

        /// <summary>
        /// Signals one object and waits on another, as one step.
        /// </summary>
        /// <param name="hObjectToSignal">An event (set) or semaphore (released by 1); the handle needs MODIFY_STATE access.</param>
        /// <param name="hObjectToWaitOn">The object to wait on; the handle needs SYNCHRONIZE.</param>
        /// <param name="dwMilliseconds">The timeout, or INFINITE.</param>
        /// <param name="bAlertable">Whether APCs queued to the thread end the wait: they run, and it returns WAIT_IO_COMPLETION.</param>
        /// <returns>
        /// As <see cref="WaitForSingleObject"/>. If either handle is bad, nothing is
        /// signaled; a semaphore at its maximum fails with ERROR_TOO_MANY_POSTS.
        /// </returns>
        public uint SignalObjectAndWait(ulong hObjectToSignal, ulong hObjectToWaitOn, uint dwMilliseconds, bool bAlertable) {
            if (!handles.TryGet(hObjectToSignal, out WaitableObject? toSignal, out HandleAccess access) || toSignal is not (EventObject or SemaphoreObject)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return WAIT_FAILED;
            }

            if ((access & HandleAccess.ModifyState) == 0) {
                SetLastError(ERROR_ACCESS_DENIED);
                return WAIT_FAILED;
            }

            uint error = TryGetWaitable(hObjectToWaitOn, out WaitableObject? toWaitOn);

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                return WAIT_FAILED;
            }

            if (toSignal is SemaphoreObject semaphore) {
                if (semaphore.Count >= semaphore.Maximum) {
                    SetLastError(ERROR_TOO_MANY_POSTS);
                    return WAIT_FAILED;
                }

                semaphore.Count++;
            } else {
                ((EventObject)toSignal).Signaled = true;
            }

            // Threads waiting for it get it first.
            waits.Notify();

            return WaitCore(new[] { toWaitOn! }, waitAll: false, dwMilliseconds, hObjectToWaitOn, bAlertable);
        }

        /// <summary>
        /// Suspends the thread for a while. Sleep(0) lets another thread run, if one is
        /// ready. Sleep(INFINITE) with nothing to wake the thread is a deadlock, which raises
        /// STATUS_POSSIBLE_DEADLOCK.
        /// </summary>
        /// <param name="dwMilliseconds">How long, or INFINITE.</param>
        public void Sleep(uint dwMilliseconds) {
            SleepEx(dwMilliseconds, false);
        }

        /// <inheritdoc cref="Sleep"/>
        /// <param name="dwMilliseconds">How long, or INFINITE.</param>
        /// <param name="bAlertable">Whether APCs queued to the thread end the sleep: they run, and it returns WAIT_IO_COMPLETION.</param>
        /// <returns>0 once the time elapsed; WAIT_IO_COMPLETION if APCs ended an alertable sleep.</returns>
        public uint SleepEx(uint dwMilliseconds, bool bAlertable) {
            uint thread = processService.CurrentThreadId;

            if (bAlertable && threads.HasPendingApcs(thread)) {
                threads.DeliverApcs();
                return WAIT_IO_COMPLETION;
            }

            if (dwMilliseconds == 0) {
                threads.YieldCurrentThread();
                return 0;
            }

            waits.Block(() => bAlertable && threads.HasPendingApcs(thread), dwMilliseconds == INFINITE ? null : dwMilliseconds, outcome => {
                switch (outcome) {
                    case VMWaitOutcome.Satisfied:
                        threads.DeliverApcs();
                        return WAIT_IO_COMPLETION;
                    case VMWaitOutcome.Deadlocked:
                        RaiseDeadlock(0);
                        return 0;
                    default:
                        return 0;
                }
            });

            return 0;
        }

        /// <summary>
        /// Lets another thread run, if one is ready; the calling thread goes after the
        /// threads already ready.
        /// </summary>
        /// <returns>Whether another thread was ready to run.</returns>
        public bool SwitchToThread() {
            return threads.YieldCurrentThread();
        }

        /// <summary>
        /// Finds the object a handle to wait on refers to. The process and thread
        /// pseudo-handles work too.
        /// </summary>
        /// <returns>ERROR_SUCCESS, ERROR_INVALID_HANDLE (also for objects that can't be waited on yet, such as files), or ERROR_ACCESS_DENIED without SYNCHRONIZE.</returns>
        private uint TryGetWaitable(ulong handle, out WaitableObject? obj) {
            if (IsCurrentProcessPseudoHandle(handle)) {
                obj = currentProcess;
                return ERROR_SUCCESS;
            }

            if (IsCurrentThreadPseudoHandle(handle)) {
                obj = CurrentThreadObject;
                return ERROR_SUCCESS;
            }

            if (!handles.TryGet(handle, out obj, out HandleAccess access))
                return ERROR_INVALID_HANDLE;

            if ((access & HandleAccess.Synchronize) == 0) {
                obj = null;
                return ERROR_ACCESS_DENIED;
            }

            return ERROR_SUCCESS;
        }

        /// <summary>
        /// Satisfies a wait at once if it can be; otherwise, unless the timeout is 0,
        /// blocks the thread until it can be or the timeout elapses.
        /// </summary>
        /// <param name="objects">The objects.</param>
        /// <param name="waitAll">Whether all must be signaled, instead of any.</param>
        /// <param name="milliseconds">The timeout, or INFINITE.</param>
        /// <param name="deadlockParameter">The parameter of STATUS_POSSIBLE_DEADLOCK: what was waited on.</param>
        /// <param name="alertable">Whether APCs queued to the thread end the wait.</param>
        /// <returns>The result if the wait ended at once; a blocked wait's result comes when it ends.</returns>
        private uint WaitCore(WaitableObject[] objects, bool waitAll, uint milliseconds, ulong deadlockParameter, bool alertable) {
            uint thread = processService.CurrentThreadId;

            if (TrySatisfyWait(objects, waitAll, thread, out uint result))
                return result;

            if (alertable && threads.HasPendingApcs(thread)) {
                threads.DeliverApcs();
                return WAIT_IO_COMPLETION;
            }

            if (milliseconds == 0)
                return WAIT_TIMEOUT;

            bool apcs = false;

            waits.Block(() => {
                if (TrySatisfyWait(objects, waitAll, thread, out result))
                    return true;

                apcs = alertable && threads.HasPendingApcs(thread);
                return apcs;
            }, milliseconds == INFINITE ? null : milliseconds, outcome => {
                switch (outcome) {
                    case VMWaitOutcome.Satisfied when apcs:
                        threads.DeliverApcs();
                        return WAIT_IO_COMPLETION;
                    case VMWaitOutcome.Satisfied:
                        return result;
                    case VMWaitOutcome.TimedOut:
                        return WAIT_TIMEOUT;
                    default:
                        // The return value is in place before the exception is dispatched,
                        // so a handler that continues resumes with it.
                        SetLastError(ERROR_POSSIBLE_DEADLOCK);
                        RaiseDeadlock(deadlockParameter);
                        return WAIT_FAILED;
                }
            });

            return WAIT_TIMEOUT;
        }

        /// <summary>
        /// Satisfies a thread's wait if its objects are signaled, as one step for all of them.
        /// </summary>
        /// <param name="objects">The objects.</param>
        /// <param name="waitAll">Whether all must be signaled, instead of any.</param>
        /// <param name="thread">The waiting thread's ID: a mutex it owns is signaled for it.</param>
        /// <param name="result">
        /// WAIT_OBJECT_0, plus the index of the object that satisfied a wait for any; or
        /// WAIT_ABANDONED_0 plus the index of an abandoned mutex the wait took.
        /// </param>
        /// <returns>Whether it was satisfied.</returns>
        private static bool TrySatisfyWait(WaitableObject[] objects, bool waitAll, uint thread, out uint result) {
            result = WAIT_OBJECT_0;

            if (waitAll) {
                if (!Array.TrueForAll(objects, o => o.IsSignaledFor(thread)))
                    return false;

                for (int i = 0; i < objects.Length; i++) {
                    if (objects[i].OnWaitSatisfiedBy(thread) && result == WAIT_OBJECT_0)
                        result = WAIT_ABANDONED_0 + (uint)i;
                }

                return true;
            }

            for (int i = 0; i < objects.Length; i++) {
                if (objects[i].IsSignaledFor(thread)) {
                    result = (objects[i].OnWaitSatisfiedBy(thread) ? WAIT_ABANDONED_0 : WAIT_OBJECT_0) + (uint)i;
                    return true;
                }
            }

            return false;
        }
    }
}
