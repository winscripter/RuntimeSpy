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

using System;

namespace RuntimeSpy.Contracts.VirtualMachine {
    /// <summary>
    /// Creates, controls and ends the process's threads, which the VM's scheduler runs.
    /// </summary>
    /// <remarks>
    /// Error codes are Win32 ones: ERROR_SUCCESS (0), ERROR_NOT_ENOUGH_MEMORY (8),
    /// ERROR_INVALID_PARAMETER (87), ERROR_SIGNAL_REFUSED (156) and ERROR_ACCESS_DENIED (5).
    /// </remarks>
    public interface IVMThreadService {
        /// <summary>
        /// Creates a thread that starts by notifying the DLLs (DLL_THREAD_ATTACH), then
        /// calls <paramref name="startAddress"/> with <paramref name="parameter"/>, as a
        /// thread procedure: when it returns, the thread exits with its return value. It's
        /// ready to run after the threads already ready, unless it starts suspended.
        /// </summary>
        /// <param name="startAddress">The thread procedure.</param>
        /// <param name="parameter">Its argument.</param>
        /// <param name="stackReserve">How much stack to reserve, or 0 for the executable's default.</param>
        /// <param name="stackCommit">How much stack to commit at first, or 0 for the executable's default.</param>
        /// <param name="suspended">Whether it starts suspended once, until it's resumed.</param>
        /// <param name="threadId">The new thread's ID, or 0.</param>
        /// <returns>ERROR_SUCCESS, or ERROR_NOT_ENOUGH_MEMORY without enough VM memory or with too many threads.</returns>
        uint TryCreateThread(ulong startAddress, ulong parameter, ulong stackReserve, ulong stackCommit, bool suspended, out uint threadId);

        /// <summary>
        /// Ends the calling thread, once the API call returns: first its FLS callbacks and
        /// the DLLs' DLL_THREAD_DETACH run on it, then it ends and its stack and TEB are
        /// freed. When it's the process's last thread, the process exits with its exit
        /// code instead, as with <see cref="ExitProcess"/>. A thread that's already
        /// exiting ends at once.
        /// </summary>
        /// <param name="exitCode">The thread's exit code.</param>
        /// <param name="exited">Runs once the thread has ended, unless the process exits instead, with the cycles it spent running.</param>
        void ExitCurrentThread(uint exitCode, Action<ulong> exited);

        /// <summary>
        /// Ends the process as ExitProcess does: every other thread ends at once; once the
        /// API call returns, the DLLs get DLL_PROCESS_DETACH on the calling thread; then the
        /// process exits. Called again while that runs, the process exits at once.
        /// </summary>
        /// <param name="exitCode">The process's exit code.</param>
        /// <param name="threadEnded">Runs for each thread that ends at once, with its ID, right before it ends.</param>
        void ExitProcess(uint exitCode, Action<uint> threadEnded);

        /// <summary>
        /// Lets another thread run once the API call returns, if one is ready. The calling
        /// thread goes after the threads already ready.
        /// </summary>
        /// <returns>Whether another thread was ready.</returns>
        bool YieldCurrentThread();

        /// <summary>
        /// Whether a thread with this ID exists: it has started and not yet ended.
        /// </summary>
        /// <param name="threadId">The ID.</param>
        /// <returns>Whether it exists.</returns>
        bool ThreadExists(uint threadId);

        /// <summary>
        /// The cycles a thread has spent running, for QueryThreadCycleTime: one per
        /// instruction it retired.
        /// </summary>
        /// <param name="threadId">The thread's ID.</param>
        /// <returns>The cycles, or 0 if it has ended.</returns>
        ulong GetThreadCycles(uint threadId);

        /// <summary>
        /// Suspends a thread once more. The calling thread stops once the API call returns.
        /// </summary>
        /// <param name="threadId">The thread's ID.</param>
        /// <param name="previousCount">Its suspend count before, or 0.</param>
        /// <returns>ERROR_SUCCESS; ERROR_SIGNAL_REFUSED if it's suspended MAXIMUM_SUSPEND_COUNT (127) times already; ERROR_ACCESS_DENIED if it has ended.</returns>
        uint TrySuspendThread(uint threadId, out uint previousCount);

        /// <summary>
        /// Resumes a thread once: when its suspend count reaches 0, it can run again.
        /// </summary>
        /// <param name="threadId">The thread's ID.</param>
        /// <param name="previousCount">Its suspend count before: 0 if it wasn't suspended, or has ended.</param>
        /// <returns>ERROR_SUCCESS.</returns>
        uint TryResumeThread(uint threadId, out uint previousCount);

        /// <summary>
        /// Writes another thread's state to a CONTEXT: where it is while it's not running.
        /// </summary>
        /// <param name="threadId">The thread's ID; not the calling thread's.</param>
        /// <param name="context">A whole CONTEXT, every section of which is written.</param>
        /// <returns>ERROR_SUCCESS; ERROR_INVALID_PARAMETER for the calling thread; ERROR_ACCESS_DENIED if it has ended.</returns>
        uint TryGetThreadContext(uint threadId, Span<byte> context);

        /// <summary>
        /// Loads sections of a CONTEXT into another thread's state: it continues with them
        /// when it next runs.
        /// </summary>
        /// <param name="threadId">The thread's ID; not the calling thread's.</param>
        /// <param name="context">A whole CONTEXT.</param>
        /// <param name="sections">The CONTEXT_* section flags to load; the other sections keep the thread's state.</param>
        /// <returns>ERROR_SUCCESS; ERROR_INVALID_PARAMETER for the calling thread; ERROR_ACCESS_DENIED if it has ended.</returns>
        uint TrySetThreadContext(uint threadId, ReadOnlySpan<byte> context, uint sections);

        /// <summary>
        /// Queues a user-mode APC to a thread: <paramref name="function"/> runs with
        /// <paramref name="arguments"/> on it when it next waits alertably, or before its procedure if it hasn't
        /// started yet. A thread's APCs run in the order they were queued, and are dropped if
        /// it exits first.
        /// </summary>
        /// <param name="threadId">The thread's ID.</param>
        /// <param name="function">The APC function, such as VOID NTAPI Apc(ULONG_PTR), or an I/O completion routine.</param>
        /// <param name="arguments">Its arguments, at most four.</param>
        /// <returns>ERROR_SUCCESS; ERROR_ACCESS_DENIED if the thread has ended; ERROR_NOT_ENOUGH_MEMORY if too many are queued to it.</returns>
        uint TryQueueApc(uint threadId, ulong function, ulong[] arguments);

        /// <summary>
        /// Whether APCs are queued to a thread.
        /// </summary>
        /// <param name="threadId">The thread's ID.</param>
        /// <returns>Whether any are.</returns>
        bool HasPendingApcs(uint threadId);

        /// <summary>
        /// Runs every APC queued to the calling thread, in order, once the API call returns
        /// (or its wait ends); then the thread goes on with what the call returned. APCs
        /// queued meanwhile wait for its next alertable wait.
        /// </summary>
        void DeliverApcs();
    }
}
