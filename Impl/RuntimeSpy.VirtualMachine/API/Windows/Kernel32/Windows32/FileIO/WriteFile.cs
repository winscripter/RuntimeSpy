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
    public partial class WindowsMethods {
        /// <summary>
        /// Writes to a file, pipe or the console.
        /// </summary>
        /// <param name="hFile">The handle; it needs write access.</param>
        /// <param name="lpBuffer">The data.</param>
        /// <param name="nNumberOfBytesToWrite">How many bytes to write.</param>
        /// <param name="lpNumberOfBytesWritten">Receives how many were written, or NULL (it must be for a pending overlapped write).</param>
        /// <param name="lpOverlapped">
        /// An OVERLAPPED, which a handle opened with FILE_FLAG_OVERLAPPED needs. For a file,
        /// it gives the offset to write at. See OverlappedIo.cs.
        /// </param>
        /// <returns>
        /// Whether it succeeded: ERROR_DISK_FULL when the VM's disk is; for pipes,
        /// ERROR_IO_PENDING (overlapped, completes later), ERROR_NO_DATA when the reader
        /// closed its end, and the like (see NamedPipeApis.cs).
        /// </returns>
        /// <exception cref="VMAccessViolationException">The OVERLAPPED's offset isn't readable; on Windows the program would crash too.</exception>
        public bool WriteFile(ulong hFile, ulong lpBuffer, uint nNumberOfBytesToWrite, ulong lpNumberOfBytesWritten, ulong lpOverlapped) {
            return WriteCore(hFile, lpBuffer, nNumberOfBytesToWrite, lpNumberOfBytesWritten, lpOverlapped, 0);
        }

        /// <summary>
        /// Starts an overlapped write whose completion routine runs as an APC on the calling
        /// thread, once it completes and the thread waits alertably.
        /// </summary>
        /// <param name="hFile">The handle; it needs write access.</param>
        /// <param name="lpBuffer">The data.</param>
        /// <param name="nNumberOfBytesToWrite">How many bytes to write.</param>
        /// <param name="lpOverlapped">An OVERLAPPED; its hEvent is left to the program.</param>
        /// <param name="lpCompletionRoutine">VOID CALLBACK Routine(DWORD dwErrorCode, DWORD dwNumberOfBytesTransfered, LPOVERLAPPED).</param>
        /// <returns>TRUE if the write started (the routine reports how it went); FALSE with the error if it failed at once.</returns>
        /// <exception cref="VMAccessViolationException">The OVERLAPPED's offset isn't readable; on Windows the program would crash too.</exception>
        public bool WriteFileEx(ulong hFile, ulong lpBuffer, uint nNumberOfBytesToWrite, ulong lpOverlapped, ulong lpCompletionRoutine) {
            if (lpCompletionRoutine == 0 || lpOverlapped == 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            return WriteCore(hFile, lpBuffer, nNumberOfBytesToWrite, 0, lpOverlapped, lpCompletionRoutine);
        }

        private bool WriteCore(ulong hFile, ulong lpBuffer, uint nNumberOfBytesToWrite, ulong lpNumberOfBytesWritten, ulong lpOverlapped, ulong completionRoutine) {
            if (!TryBeginTransfer(lpNumberOfBytesWritten))
                return false;

            if (!handles.TryGet(hFile, out KernelObject? target, out HandleAccess access) || target is not (ConsoleObject or FileObject or PipeEndObject)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            if ((access & HandleAccess.Write) == 0) {
                SetLastError(ERROR_ACCESS_DENIED);
                return false;
            }

            IoOperation operation = new(this, target, IoKind.Write, processService.CurrentThreadId, lpBuffer, nNumberOfBytesToWrite) {
                Overlapped = lpOverlapped,
                CompletionRoutine = completionRoutine,
            };

            if (target is PipeEndObject)
                return StartPipeIo(operation, hFile, lpOverlapped, lpNumberOfBytesWritten, completionRoutine);

            FileObject? file = target as FileObject;

            if (file is not null && (file.Overlapped || completionRoutine != 0) && lpOverlapped == 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            // Views straight into guest RAM, one per page: nothing is copied or allocated,
            // and a buffer that isn't fully readable fails here before anything is written.
            if (!memory.TryGetRange(lpBuffer, nNumberOfBytesToWrite, MemoryAccessKind.Read, out GuestRange data)) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            if (target is ConsoleObject consoleObject) {
                foreach (Span<byte> chunk in data)
                    console.Write(consoleObject.Stream, chunk);
            } else {
                long filePointer = file!.Stream.Position;

                if (lpOverlapped != 0)
                    file.Stream.Position = ReadOverlappedOffset(lpOverlapped);

                bool written = TryWriteToFile(file, data);

                // An overlapped handle has no file pointer to move; otherwise it moves past
                // what was written, from the OVERLAPPED's offset if there's one.
                if (file.Overlapped || !written)
                    file.Stream.Position = filePointer;

                if (!written)
                    return false;
            }

            return FinishAtOnce(operation, STATUS_SUCCESS, nNumberOfBytesToWrite, lpNumberOfBytesWritten);
        }

        /// <summary>
        /// Writes at the file pointer. If the file grows, the disk quota is charged
        /// first, so a full disk fails the write instead of using more host memory.
        /// </summary>
        private bool TryWriteToFile(FileObject file, GuestRange data) {
            long oldLength = file.Stream.Length;
            long end = file.Stream.Position + (long)data.Length;
            bool grows = end > oldLength;

            if (grows && !disk.TryResize(oldLength, end)) {
                SetLastError(ERROR_DISK_FULL);
                return false;
            }

            try {
                foreach (Span<byte> chunk in data)
                    file.Stream.Write(chunk);
            } catch (IOException) {
                if (grows)
                    _ = disk.TryResize(end, oldLength); // Shrinking always succeeds.

                SetLastError(ERROR_WRITE_FAULT);
                return false;
            }

            return true;
        }
    }
}
