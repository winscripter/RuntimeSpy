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
        /// Reads from a file, pipe or the console.
        /// </summary>
        /// <param name="hFile">The handle; it needs read access.</param>
        /// <param name="lpBuffer">Receives the data.</param>
        /// <param name="nNumberOfBytesToRead">How many bytes to read at most.</param>
        /// <param name="lpNumberOfBytesRead">Receives how many were read, or NULL (it must be for a pending overlapped read).</param>
        /// <param name="lpOverlapped">
        /// An OVERLAPPED, which a handle opened with FILE_FLAG_OVERLAPPED needs. For a file,
        /// it gives the offset to read at. See OverlappedIo.cs.
        /// </param>
        /// <returns>
        /// Whether it succeeded. A read at the end of a file succeeds with 0 bytes, but fails
        /// with ERROR_HANDLE_EOF on an overlapped handle. Pipes: ERROR_IO_PENDING (overlapped,
        /// completes later), ERROR_MORE_DATA (a message longer than the buffer: the bytes that
        /// fit are read), ERROR_BROKEN_PIPE and the like (see NamedPipeApis.cs).
        /// </returns>
        /// <remarks>
        /// There is no console input yet, so reading standard input behaves like an empty
        /// redirected input: it succeeds with zero bytes (end of file).
        /// </remarks>
        /// <exception cref="VMAccessViolationException">The OVERLAPPED's offset isn't readable; on Windows the program would crash too.</exception>
        public bool ReadFile(ulong hFile, ulong lpBuffer, uint nNumberOfBytesToRead, ulong lpNumberOfBytesRead, ulong lpOverlapped) {
            return ReadCore(hFile, lpBuffer, nNumberOfBytesToRead, lpNumberOfBytesRead, lpOverlapped, 0);
        }

        /// <summary>
        /// Starts an overlapped read whose completion routine runs as an APC on the calling
        /// thread, once it completes and the thread waits alertably.
        /// </summary>
        /// <param name="hFile">The handle; it needs read access.</param>
        /// <param name="lpBuffer">Receives the data.</param>
        /// <param name="nNumberOfBytesToRead">How many bytes to read at most.</param>
        /// <param name="lpOverlapped">An OVERLAPPED; its hEvent is left to the program.</param>
        /// <param name="lpCompletionRoutine">VOID CALLBACK Routine(DWORD dwErrorCode, DWORD dwNumberOfBytesTransfered, LPOVERLAPPED).</param>
        /// <returns>TRUE if the read started (the routine reports how it went); FALSE with the error if it failed at once.</returns>
        /// <exception cref="VMAccessViolationException">The OVERLAPPED's offset isn't readable; on Windows the program would crash too.</exception>
        public bool ReadFileEx(ulong hFile, ulong lpBuffer, uint nNumberOfBytesToRead, ulong lpOverlapped, ulong lpCompletionRoutine) {
            if (lpCompletionRoutine == 0 || lpOverlapped == 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            return ReadCore(hFile, lpBuffer, nNumberOfBytesToRead, 0, lpOverlapped, lpCompletionRoutine);
        }

        private bool ReadCore(ulong hFile, ulong lpBuffer, uint nNumberOfBytesToRead, ulong lpNumberOfBytesRead, ulong lpOverlapped, ulong completionRoutine) {
            if (!TryBeginTransfer(lpNumberOfBytesRead))
                return false;

            if (!handles.TryGet(hFile, out KernelObject? target, out HandleAccess access) || target is not (ConsoleObject or FileObject or PipeEndObject)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            if ((access & HandleAccess.Read) == 0) {
                SetLastError(ERROR_ACCESS_DENIED);
                return false;
            }

            IoOperation operation = new(this, target, IoKind.Read, processService.CurrentThreadId, lpBuffer, nNumberOfBytesToRead) {
                Overlapped = lpOverlapped,
                CompletionRoutine = completionRoutine,
            };

            if (target is PipeEndObject)
                return StartPipeIo(operation, hFile, lpOverlapped, lpNumberOfBytesRead, completionRoutine);

            if (target is ConsoleObject)
                return FinishAtOnce(operation, STATUS_SUCCESS, 0, lpNumberOfBytesRead);

            FileObject file = (FileObject)target;
            bool overlapped = file.Overlapped || completionRoutine != 0;

            if (overlapped && lpOverlapped == 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            // Read straight into guest RAM, one page at a time; a buffer that isn't fully
            // writable fails here before anything is read.
            if (!memory.TryGetRange(lpBuffer, nNumberOfBytesToRead, MemoryAccessKind.Write, out GuestRange buffer)) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            long filePointer = file.Stream.Position;
            uint total = 0;

            try {
                if (lpOverlapped != 0)
                    file.Stream.Position = ReadOverlappedOffset(lpOverlapped);

                foreach (Span<byte> chunk in buffer) {
                    int filled = ReadFully(file.Stream, chunk);
                    total += (uint)filled;

                    if (filled < chunk.Length)
                        break; // End of file.
                }
            } catch (IOException) {
                file.Stream.Position = filePointer;
                SetLastError(ERROR_READ_FAULT);
                return false;
            }

            // An overlapped handle has no file pointer to move; otherwise it moves past what
            // was read, from the OVERLAPPED's offset if there's one.
            if (file.Overlapped)
                file.Stream.Position = filePointer;

            uint status = overlapped && total == 0 && nNumberOfBytesToRead > 0 ? STATUS_END_OF_FILE : STATUS_SUCCESS;
            return FinishAtOnce(operation, status, total, lpNumberOfBytesRead);
        }

        /// <summary>
        /// Reads the 64-bit offset an OVERLAPPED gives for file I/O.
        /// </summary>
        /// <exception cref="VMAccessViolationException">It isn't readable.</exception>
        private long ReadOverlappedOffset(ulong overlapped) {
            ulong offset = ReadGuestUInt32(OverlappedOffset(overlapped)) | ((ulong)ReadGuestUInt32(OverlappedOffset(overlapped) + 4) << 32);
            return (long)Math.Min(offset, long.MaxValue);
        }

        /// <summary>
        /// Reads from a stream until <paramref name="buffer"/> is full or the stream ends.
        /// </summary>
        /// <param name="stream">The stream to read.</param>
        /// <param name="buffer">Where to put the bytes.</param>
        /// <returns>The number of bytes read; less than the buffer's length only at the end of the stream.</returns>
        private static int ReadFully(Stream stream, Span<byte> buffer) {
            int filled = 0;

            while (filled < buffer.Length) {
                int read = stream.Read(buffer.Slice(filled));

                if (read == 0)
                    break;

                filled += read;
            }

            return filled;
        }

        /// <summary>
        /// Shared start of the read and write functions: reports zero bytes transferred until
        /// the operation succeeds, like Windows.
        /// </summary>
        private bool TryBeginTransfer(ulong lpNumberOfBytesTransferred) {
            if (lpNumberOfBytesTransferred != 0 && !memory.TryWriteUInt32(lpNumberOfBytesTransferred, 0)) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            return true;
        }
    }
}
