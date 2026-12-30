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
using RuntimeSpy.VirtualMachine.Memory;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // The I/O manager: reads, writes and connects (IoOperation) that complete now or later.
    //
    // A handle opened with FILE_FLAG_OVERLAPPED is asynchronous: an operation on it with an
    // OVERLAPPED that can't complete at once returns ERROR_IO_PENDING, and completes later
    // in the background. Completing writes OVERLAPPED.Internal (the NTSTATUS) and
    // InternalHigh (the bytes transferred), signals OVERLAPPED.hEvent, and, for ReadFileEx
    // and WriteFileEx, queues the completion routine as an APC to the thread that started
    // it. An operation that completes at once does all that too, and returns its result.
    // On other handles, an operation blocks the thread until it completes.
    //
    // File reads and writes always complete at once, which Windows allows even on
    // overlapped handles. Pipe operations wait for the other end (see NamedPipeApis.cs).
    //
    // Closing the last handle to a file or pipe end cancels its pending operations, and so
    // does the starting thread's exit, as on Windows.
    public partial class WindowsMethods {
        // NTSTATUS values operations complete with.
        internal const uint STATUS_SUCCESS = 0;
        internal const uint STATUS_PENDING = 0x103;
        internal const uint STATUS_BUFFER_OVERFLOW = 0x80000005;
        internal const uint STATUS_END_OF_FILE = 0xC0000011;
        internal const uint STATUS_PIPE_DISCONNECTED = 0xC00000B0;
        internal const uint STATUS_PIPE_CLOSING = 0xC00000B1;
        internal const uint STATUS_PIPE_LISTENING = 0xC00000B3;
        internal const uint STATUS_CANCELLED = 0xC0000120;
        internal const uint STATUS_PIPE_BROKEN = 0xC000014B;

        private const uint ERROR_HANDLE_EOF = 38;
        private const uint ERROR_BROKEN_PIPE = 109;
        private const uint ERROR_NO_DATA = 232;
        private const uint ERROR_PIPE_NOT_CONNECTED = 233;
        private const uint ERROR_PIPE_LISTENING = 536;
        private const uint ERROR_OPERATION_ABORTED = 995;
        private const uint ERROR_IO_INCOMPLETE = 996;
        private const uint ERROR_IO_PENDING = 997;
        private const uint ERROR_NOT_FOUND = 1168;

        /// <summary>
        /// Most overlapped operations pending at once, so a program can't fill host memory
        /// by starting reads that never complete.
        /// </summary>
        private const int MaxPendingIo = 65536;

        // OVERLAPPED's fields.
        private ulong OverlappedInternal(ulong overlapped) => overlapped;
        private ulong OverlappedInternalHigh(ulong overlapped) => overlapped + (ulong)pointerSize;
        private ulong OverlappedOffset(ulong overlapped) => overlapped + (2 * (ulong)pointerSize);
        private ulong OverlappedEvent(ulong overlapped) => overlapped + (2 * (ulong)pointerSize) + 8;

        /// <summary>
        /// Gets the result of an overlapped operation, waiting for it if asked to.
        /// </summary>
        /// <param name="hFile">The file or pipe it was started on; not checked, as on Windows.</param>
        /// <param name="lpOverlapped">Its OVERLAPPED.</param>
        /// <param name="lpNumberOfBytesTransferred">Receives the bytes it transferred.</param>
        /// <param name="bWait">Whether to wait for it to complete.</param>
        /// <returns>
        /// TRUE if it succeeded; otherwise FALSE with its error (ERROR_MORE_DATA for a
        /// message longer than the buffer, ERROR_OPERATION_ABORTED if it was cancelled), or
        /// ERROR_IO_INCOMPLETE if it hasn't completed and <paramref name="bWait"/> is FALSE.
        /// </returns>
        /// <exception cref="VMAccessViolationException">The OVERLAPPED isn't accessible; on Windows the program would crash too.</exception>
        public bool GetOverlappedResult(ulong hFile, ulong lpOverlapped, ulong lpNumberOfBytesTransferred, bool bWait) {
            uint status = (uint)ReadGuestPointer(OverlappedInternal(lpOverlapped));

            if (status != STATUS_PENDING)
                return ReportOverlappedResult(lpOverlapped, lpNumberOfBytesTransferred) != 0;

            IoOperation? operation = Namespace.PendingIo.Find(o => o.Owner == this && o.Async && o.Overlapped == lpOverlapped);

            if (!bWait || operation is null) {
                SetLastError(ERROR_IO_INCOMPLETE);
                return false;
            }

            waits.Block(() => operation.Completed, null, outcome => {
                if (!operation.Completed) {
                    SetLastError(ERROR_POSSIBLE_DEADLOCK);
                    RaiseDeadlock(lpOverlapped);
                    return 0;
                }

                return ReportOverlappedResult(lpOverlapped, lpNumberOfBytesTransferred);
            });

            return false;
        }

        /// <summary>
        /// Cancels the pending overlapped operations on a file or pipe, whichever thread
        /// started them. They complete with ERROR_OPERATION_ABORTED.
        /// </summary>
        /// <param name="hFile">The file or pipe.</param>
        /// <param name="lpOverlapped">The one operation to cancel, or NULL for all of them.</param>
        /// <returns>Whether any was cancelled: ERROR_NOT_FOUND if none was pending; ERROR_INVALID_HANDLE.</returns>
        public bool CancelIoEx(ulong hFile, ulong lpOverlapped) {
            if (!handles.TryGet(hFile, out KernelObject? target)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            if (CancelPendingIo(o => o.Target == target && o.Async && (lpOverlapped == 0 || o.Overlapped == lpOverlapped)) == 0) {
                SetLastError(ERROR_NOT_FOUND);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Cancels the pending overlapped operations the calling thread started on a file or pipe.
        /// </summary>
        /// <param name="hFile">The file or pipe.</param>
        /// <returns>Whether it's a handle; otherwise ERROR_INVALID_HANDLE.</returns>
        public bool CancelIo(ulong hFile) {
            if (!handles.TryGet(hFile, out KernelObject? target)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            uint thread = processService.CurrentThreadId;
            CancelPendingIo(o => o.Target == target && o.Async && o.ThreadId == thread);
            return true;
        }

        /// <summary>
        /// Gets an operation's OVERLAPPED ready, for one that may complete later: Internal is
        /// STATUS_PENDING, and hEvent (unless it's for a completion routine, which leaves
        /// hEvent to the program) is reset and kept until it completes.
        /// </summary>
        /// <returns>False if the OVERLAPPED isn't writable.</returns>
        private bool PrepareOverlapped(IoOperation operation) {
            ulong overlapped = operation.Overlapped;

            if (!memory.TryWritePointer(OverlappedInternal(overlapped), STATUS_PENDING, pointerSize) ||
                !memory.TryWritePointer(OverlappedInternalHigh(overlapped), 0, pointerSize))
                return false;

            if (operation.CompletionRoutine != 0)
                return true;

            ulong eventHandle;

            if (pointerSize == 4) {
                if (!memory.TryReadUInt32(OverlappedEvent(overlapped), out uint narrow))
                    return false;

                eventHandle = narrow;
            } else if (!memory.TryReadUInt64(OverlappedEvent(overlapped), out eventHandle)) {
                return false;
            }

            // The low bit asks I/O completion ports to skip the operation; it isn't part of
            // the handle.
            if (handles.TryGet(eventHandle & ~1UL, out EventObject? signal)) {
                signal.AddReference();
                signal.Signaled = false;
                operation.Event = signal;
            }

            return true;
        }

        /// <summary>
        /// Completes an operation: fills in its OVERLAPPED, signals its event, queues its
        /// completion routine, and lets the threads waiting for it go on.
        /// </summary>
        private void CompleteOperation(IoOperation operation, uint status, uint bytes) {
            operation.Completed = true;
            operation.Status = status;
            operation.Bytes = bytes;
            Namespace.PendingIo.Remove(operation);

            if (operation.Overlapped != 0) {
                memory.TryWritePointer(OverlappedInternal(operation.Overlapped), status, pointerSize);
                memory.TryWritePointer(OverlappedInternalHigh(operation.Overlapped), bytes, pointerSize);
            }

            if (operation.Event is EventObject signal) {
                signal.Signaled = true;
                signal.Release();
                operation.Event = null;
            }

            if (operation.CompletionRoutine != 0)
                threads.TryQueueApc(operation.ThreadId, operation.CompletionRoutine, new[] { (ulong)ToWin32Error(status), bytes, operation.Overlapped });

            waits.Notify();
        }

        /// <summary>
        /// Cancels the pending operations that match, completing them with STATUS_CANCELLED.
        /// </summary>
        /// <returns>How many were cancelled.</returns>
        private int CancelPendingIo(Predicate<IoOperation> match) {
            List<IoOperation> cancelled = Namespace.PendingIo.FindAll(match);

            foreach (IoOperation operation in cancelled)
                operation.Owner.CompleteOperation(operation, STATUS_CANCELLED, 0);

            return cancelled.Count;
        }

        /// <summary>
        /// Gives the result of a completed operation as a synchronous call does: the bytes
        /// transferred, and TRUE, or FALSE with the error.
        /// </summary>
        private ulong ReportCompleted(IoOperation operation, ulong lpNumberOfBytes) {
            if (lpNumberOfBytes != 0)
                memory.TryWriteUInt32(lpNumberOfBytes, operation.Bytes);

            if (operation.Status == STATUS_SUCCESS)
                return 1;

            SetLastError(ToWin32Error(operation.Status));
            return 0;
        }

        /// <summary>
        /// Reports what an OVERLAPPED says about its completed operation.
        /// </summary>
        private ulong ReportOverlappedResult(ulong overlapped, ulong lpNumberOfBytes) {
            uint status = (uint)ReadGuestPointer(OverlappedInternal(overlapped));
            uint bytes = (uint)ReadGuestPointer(OverlappedInternalHigh(overlapped));

            if (lpNumberOfBytes != 0)
                WriteGuestUInt32(lpNumberOfBytes, bytes);

            if (status == STATUS_SUCCESS)
                return 1;

            SetLastError(ToWin32Error(status));
            return 0;
        }

        /// <summary>
        /// The Win32 error an operation's NTSTATUS means.
        /// </summary>
        private static uint ToWin32Error(uint status) {
            return status switch {
                STATUS_SUCCESS => ERROR_SUCCESS,
                STATUS_PENDING => ERROR_IO_PENDING,
                STATUS_BUFFER_OVERFLOW => ERROR_MORE_DATA,
                STATUS_END_OF_FILE => ERROR_HANDLE_EOF,
                STATUS_PIPE_DISCONNECTED => ERROR_PIPE_NOT_CONNECTED,
                STATUS_PIPE_CLOSING => ERROR_NO_DATA,
                STATUS_PIPE_LISTENING => ERROR_PIPE_LISTENING,
                STATUS_CANCELLED => ERROR_OPERATION_ABORTED,
                STATUS_PIPE_BROKEN => ERROR_BROKEN_PIPE,
                STATUS_ACCESS_VIOLATION => ERROR_NOACCESS,
                _ => ERROR_INVALID_PARAMETER,
            };
        }

        /// <summary>
        /// Whether an NTSTATUS is an error rather than a success or a warning: an operation
        /// that fails with one at once returns it, without completing.
        /// </summary>
        private static bool IsError(uint status) => status >= 0xC0000000;

        /// <summary>
        /// Starts an operation that completed at once, given its result: fills in its
        /// OVERLAPPED and so on as <see cref="CompleteOperation"/> does if it's overlapped or
        /// has one, and reports the result.
        /// </summary>
        /// <param name="operation">The operation, with its OVERLAPPED and completion routine set.</param>
        /// <param name="status">Its NTSTATUS.</param>
        /// <param name="bytes">The bytes it transferred.</param>
        /// <param name="lpNumberOfBytes">Receives them, or 0.</param>
        /// <returns>The call's return value: TRUE or FALSE; TRUE for ReadFileEx and WriteFileEx, whose routine reports the result.</returns>
        private bool FinishAtOnce(IoOperation operation, uint status, uint bytes, ulong lpNumberOfBytes) {
            if (operation.Overlapped != 0 && !PrepareOverlapped(operation)) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            CompleteOperation(operation, status, bytes);

            if (operation.CompletionRoutine != 0)
                return true;

            return ReportCompleted(operation, lpNumberOfBytes) != 0;
        }
    }
}
