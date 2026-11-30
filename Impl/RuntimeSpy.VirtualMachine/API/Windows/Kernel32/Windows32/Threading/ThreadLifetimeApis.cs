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
    // Threads run on the VM's one virtual processor, taking turns: a thread runs until it
    // blocks, yields, exits, is suspended, or has run for its quantum (100,000
    // instructions). Every decision depends only on what the threads do, so every run of
    // a program interleaves its threads the same way.
    //
    // A thread starts by notifying the DLLs (DLL_THREAD_ATTACH, with their TLS callbacks)
    // and getting its static TLS blocks; it ends by calling its FLS callbacks and notifying
    // the DLLs (DLL_THREAD_DETACH). The process's last thread to exit exits the process,
    // as ExitProcess does.
    //
    // Thread-specific access rights (THREAD_SUSPEND_RESUME, THREAD_GET_CONTEXT and so on)
    // aren't checked: every thread handle allows them.
    public partial class WindowsMethods {
        // CreateThread flags.
        private const uint CREATE_SUSPENDED = 0x00000004;
        private const uint STACK_SIZE_PARAM_IS_A_RESERVATION = 0x00010000;

        /// <summary>
        /// What SuspendThread and ResumeThread return when they fail: (DWORD)-1.
        /// </summary>
        private const uint SuspendFailed = 0xFFFFFFFF;

        /// <summary>
        /// Creates a thread that runs <paramref name="lpStartAddress"/>(<paramref name="lpParameter"/>).
        /// When the procedure returns, the thread exits with its return value.
        /// </summary>
        /// <param name="lpThreadAttributes">Security attributes; ignored, since the VM has no security or child processes.</param>
        /// <param name="dwStackSize">
        /// How much stack to commit at first, or with STACK_SIZE_PARAM_IS_A_RESERVATION how
        /// much to reserve; 0 for the executable's defaults. Committing at least the default
        /// reservation reserves that much, rounded up to a megabyte, as on Windows.
        /// </param>
        /// <param name="lpStartAddress">The thread procedure: DWORD WINAPI ThreadProc(LPVOID).</param>
        /// <param name="lpParameter">Its argument.</param>
        /// <param name="dwCreationFlags">0, CREATE_SUSPENDED (it runs once ResumeThread is called) and STACK_SIZE_PARAM_IS_A_RESERVATION.</param>
        /// <param name="lpThreadId">Receives the thread's ID, or NULL.</param>
        /// <returns>
        /// A handle with full access, or NULL with the last error set: ERROR_NOACCESS if
        /// <paramref name="lpThreadId"/> isn't writable, ERROR_TOO_MANY_OPEN_FILES if the
        /// handle table is full, ERROR_NOT_ENOUGH_MEMORY without VM memory for the stack and TEB.
        /// </returns>
        /// <remarks>
        /// The new thread runs once the threads already ready to run have had their turns;
        /// the creating thread goes on until its quantum is up or it waits.
        /// </remarks>
        public ulong CreateThread(ulong lpThreadAttributes, ulong dwStackSize, ulong lpStartAddress, ulong lpParameter, uint dwCreationFlags, ulong lpThreadId) {
            // Checked first, as on Windows: a thread that exists can't be taken back.
            if (lpThreadId != 0 && !memory.TryWriteUInt32(lpThreadId, 0)) {
                SetLastError(ERROR_NOACCESS);
                return 0;
            }

            if (handles.IsFull) {
                SetLastError(ERROR_TOO_MANY_OPEN_FILES);
                return 0;
            }

            bool isReservation = (dwCreationFlags & STACK_SIZE_PARAM_IS_A_RESERVATION) != 0;
            bool suspended = (dwCreationFlags & CREATE_SUSPENDED) != 0;
            uint error = threads.TryCreateThread(lpStartAddress, lpParameter, isReservation ? dwStackSize : 0, isReservation ? 0 : dwStackSize, suspended, out uint id);

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                return 0;
            }

            ThreadObject thread = GetThreadObject(id);
            thread.AddReference();
            handles.TryAdd(thread, HandleAccess.All, out ulong handle);

            if (lpThreadId != 0)
                memory.TryWriteUInt32(lpThreadId, id);

            return handle;
        }

        /// <summary>
        /// Ends the calling thread once the call returns: its FLS callbacks and the DLLs'
        /// DLL_THREAD_DETACH run first, then its stack and TEB are freed, and waits on it
        /// are satisfied. When it's the process's last thread, the process exits with
        /// <paramref name="dwExitCode"/>, as with ExitProcess.
        /// </summary>
        /// <param name="dwExitCode">The thread's exit code, which GetExitCodeThread returns.</param>
        public void ExitThread(uint dwExitCode) {
            uint id = processService.CurrentThreadId;
            threads.ExitCurrentThread(dwExitCode, cycles => MarkThreadExited(id, dwExitCode, cycles));
        }

        /// <summary>
        /// Opens a handle to a thread of the process.
        /// </summary>
        /// <param name="dwDesiredAccess">The access wanted; SYNCHRONIZE (or THREAD_ALL_ACCESS) lets the handle be waited on.</param>
        /// <param name="bInheritHandle">Ignored: there are no child processes.</param>
        /// <param name="dwThreadId">The thread's ID.</param>
        /// <returns>The handle, or NULL with ERROR_INVALID_PARAMETER if no thread has the ID, or ERROR_TOO_MANY_OPEN_FILES.</returns>
        public ulong OpenThread(uint dwDesiredAccess, bool bInheritHandle, uint dwThreadId) {
            if (!threads.ThreadExists(dwThreadId)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            ThreadObject thread = GetThreadObject(dwThreadId);
            thread.AddReference();

            if (!handles.TryAdd(thread, WaitableObject.MapAccess(dwDesiredAccess), out ulong handle)) {
                thread.Release();
                SetLastError(ERROR_TOO_MANY_OPEN_FILES);
                return 0;
            }

            return handle;
        }

        /// <summary>
        /// Suspends a thread once more: it doesn't run until it's resumed as many times.
        /// A thread that suspends itself stops once the call returns.
        /// </summary>
        /// <param name="hThread">The thread: its pseudo-handle or a real handle.</param>
        /// <returns>
        /// Its previous suspend count, or (DWORD)-1 with the last error set:
        /// ERROR_INVALID_HANDLE, ERROR_SIGNAL_REFUSED if it's suspended
        /// MAXIMUM_SUSPEND_COUNT (127) times already, ERROR_ACCESS_DENIED if it has exited.
        /// </returns>
        public uint SuspendThread(ulong hThread) {
            if (!TryGetThread(hThread, out ThreadObject? thread)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return SuspendFailed;
            }

            uint error = threads.TrySuspendThread(thread.Id, out uint previousCount);

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                return SuspendFailed;
            }

            return previousCount;
        }

        /// <summary>
        /// Resumes a thread once: when its suspend count reaches 0, it can run again.
        /// </summary>
        /// <param name="hThread">The thread: its pseudo-handle or a real handle.</param>
        /// <returns>Its previous suspend count (0 if it wasn't suspended, or has exited), or (DWORD)-1 with ERROR_INVALID_HANDLE.</returns>
        public uint ResumeThread(ulong hThread) {
            if (!TryGetThread(hThread, out ThreadObject? thread)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return SuspendFailed;
            }

            threads.TryResumeThread(thread.Id, out uint previousCount);
            return previousCount;
        }

        /// <summary>
        /// Gets a thread's exit code.
        /// </summary>
        /// <param name="hThread">The thread: its pseudo-handle or a real handle.</param>
        /// <param name="lpExitCode">Receives its exit code, or STILL_ACTIVE (259) while it runs.</param>
        /// <returns>Whether it's a thread handle; otherwise ERROR_INVALID_HANDLE.</returns>
        /// <exception cref="VMAccessViolationException"><paramref name="lpExitCode"/> isn't writable; on Windows the program would crash too.</exception>
        public bool GetExitCodeThread(ulong hThread, ulong lpExitCode) {
            if (!TryGetThread(hThread, out ThreadObject? thread)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            WriteGuestUInt32(lpExitCode, thread.Exited ? thread.ExitCode : STILL_ACTIVE);
            return true;
        }

        /// <summary>
        /// Gets a thread's ID.
        /// </summary>
        /// <param name="Thread">The thread: its pseudo-handle or a real handle.</param>
        /// <returns>Its ID, which stays valid after it exits for as long as handles to it are open; 0 with ERROR_INVALID_HANDLE otherwise.</returns>
        public uint GetThreadId(ulong Thread) {
            if (!TryGetThread(Thread, out ThreadObject? thread)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return 0;
            }

            return thread.Id;
        }

        /// <summary>
        /// The object of a thread that hasn't exited, created when it first needs one. The
        /// thread itself holds the reference it's created with.
        /// </summary>
        /// <param name="id">The thread's ID.</param>
        /// <returns>The object.</returns>
        internal ThreadObject GetThreadObject(uint id) {
            if (!threadObjects.TryGetValue(id, out ThreadObject? thread)) {
                thread = new ThreadObject(id);
                threadObjects.Add(id, thread);
            }

            return thread;
        }

        /// <summary>
        /// A thread has ended: its mutexes are abandoned, and its object is signaled, has
        /// its exit code, and loses the thread's own reference.
        /// </summary>
        /// <param name="id">The thread's ID.</param>
        /// <param name="exitCode">Its exit code.</param>
        /// <param name="cycles">The cycles it spent running.</param>
        private void MarkThreadExited(uint id, uint exitCode, ulong cycles) {
            // Its mutexes are abandoned: threads waiting for them can take them now.
            if (Namespace.Mutexes.AbandonAll(id))
                waits.Notify();

            // As on Windows, the overlapped I/O it started is cancelled.
            CancelPendingIo(o => o.ThreadId == id && o.Async);

            // Its C runtime state (errno) goes, and it leaves its COM apartment.
            ReleaseCrtThread(id);
            ReleaseComThread(id);

            if (!threadObjects.Remove(id, out ThreadObject? thread))
                return;

            thread.ExitCode = exitCode;
            thread.Cycles = cycles;
            thread.Exited = true;
            thread.Release();
        }
    }
}
