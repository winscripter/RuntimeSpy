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

using System.Runtime.InteropServices;
using System.Text;
using RuntimeSpy.Contracts.VirtualMachine;
using RuntimeSpy.VirtualMachine.Memory;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // Reading what the user types in the console.
    //
    // Reads take at most one line, which ends with "\r\n", and wait until the user finishes
    // it; what doesn't fit the buffer is left for the next read. Echoing and editing are the
    // console's (see VMConsoleInput). Ctrl+Z at a line's start makes a read succeed with
    // nothing, the end of the input; so does every read on a console that has no input.
    //
    // As for output, the console's bytes are UTF-8. ReadConsoleW converts them to UTF-16;
    // ReadConsoleA and ReadFile pass them on as they are.
    //
    // A wait for the console is never a deadlock: the user can always end it.
    public partial class WindowsMethods {
        /// <summary>
        /// The most bytes one read takes from the console, however large the program's buffer
        /// is; no line is longer.
        /// </summary>
        private const int MaxConsoleRead = VMConsoleInput.MaxPendingBytes;

        /// <summary>
        /// Decodes what ReadConsoleW reads. A character can be split between two reads.
        /// </summary>
        private readonly Decoder consoleDecoder = Encoding.UTF8.GetDecoder();

        /// <summary>
        /// Characters ReadConsoleW decoded that didn't fit the program's buffer.
        /// </summary>
        private readonly Queue<char> consoleChars = new();

        /// <summary>
        /// Reads characters the user typed, in the console's code page (UTF-8 in the VM).
        /// </summary>
        /// <param name="hConsoleInput">A console input handle, such as GetStdHandle(STD_INPUT_HANDLE) returns while it isn't redirected.</param>
        /// <param name="lpBuffer">Receives them.</param>
        /// <param name="nNumberOfCharsToRead">How many to read at most.</param>
        /// <param name="lpNumberOfCharsRead">Receives how many were read; 0 at the end of the input.</param>
        /// <param name="pInputControl">Ignored: a CONSOLE_READCONSOLE_CONTROL, or NULL.</param>
        /// <returns>
        /// Whether it worked; otherwise the last error is set: ERROR_INVALID_HANDLE if it isn't
        /// a console input handle, ERROR_ACCESS_DENIED without read access, ERROR_NOACCESS if a
        /// buffer isn't accessible.
        /// </returns>
        public bool ReadConsoleA(ulong hConsoleInput, ulong lpBuffer, uint nNumberOfCharsToRead, ulong lpNumberOfCharsRead, ulong pInputControl) {
            if (!CheckConsoleRead(hConsoleInput, lpBuffer, nNumberOfCharsToRead, lpNumberOfCharsRead))
                return false;

            IoOperation operation = new(this, currentProcess, IoKind.Read, processService.CurrentThreadId, lpBuffer, nNumberOfCharsToRead);
            return ReadConsoleBytes(operation, lpNumberOfCharsRead);
        }

        /// <summary>
        /// Reads characters the user typed, as UTF-16.
        /// </summary>
        /// <inheritdoc cref="ReadConsoleA"/>
        public bool ReadConsoleW(ulong hConsoleInput, ulong lpBuffer, uint nNumberOfCharsToRead, ulong lpNumberOfCharsRead, ulong pInputControl) {
            if (!CheckConsoleRead(hConsoleInput, lpBuffer, (ulong)nNumberOfCharsToRead * 2, lpNumberOfCharsRead))
                return false;

            if (consoleInput is null || nNumberOfCharsToRead == 0)
                return true;

            uint read = 0;
            bool written = true;

            // All at once when a line is there, so that two threads can't take the same one.
            bool TryRead() {
                if (!TryReadConsoleChars((int)Math.Min(nNumberOfCharsToRead, MaxConsoleRead), out string text))
                    return false;

                read = (uint)text.Length;

                // As they are: Encoding.Unicode would replace half of a surrogate pair.
                written = memory.TryWrite(lpBuffer, MemoryMarshal.AsBytes(text.AsSpan()));
                return true;
            }

            ulong Report() {
                if (written && (lpNumberOfCharsRead == 0 || memory.TryWriteUInt32(lpNumberOfCharsRead, read)))
                    return 1;

                SetLastError(ERROR_NOACCESS);
                return 0;
            }

            if (TryRead())
                return Report() != 0;

            waits.Block(TryRead, null, _ => Report(), hostCanEnd: true);
            return false;
        }

        private bool CheckConsoleRead(ulong hConsoleInput, ulong lpBuffer, ulong byteCount, ulong lpNumberOfCharsRead) {
            if (!handles.TryGet(hConsoleInput, out ConsoleObject? target, out HandleAccess access) || target.Stream != VMStandardStream.Input) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            if ((access & HandleAccess.Read) == 0) {
                SetLastError(ERROR_ACCESS_DENIED);
                return false;
            }

            if (!TryBeginTransfer(lpNumberOfCharsRead))
                return false;

            if (!memory.TryGetRange(lpBuffer, byteCount, MemoryAccessKind.Write, out _)) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Performs a read of the console's bytes, waiting for a line if there's none.
        /// </summary>
        /// <param name="operation">The read, with its OVERLAPPED and completion routine set. The console ignores FILE_FLAG_OVERLAPPED: a read of it always blocks.</param>
        /// <param name="lpNumberOfBytesRead">Receives the bytes read, or 0.</param>
        /// <returns>The call's return value.</returns>
        private bool ReadConsoleBytes(IoOperation operation, ulong lpNumberOfBytesRead) {
            if (consoleInput is null || operation.Length == 0)
                return FinishAtOnce(operation, STATUS_SUCCESS, 0, lpNumberOfBytesRead);

            if (!memory.TryGetRange(operation.Buffer, operation.Length, MemoryAccessKind.Write, out _)) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            uint read = 0;
            uint status = STATUS_SUCCESS;

            // All at once when a line is there, so that two threads can't take the same one.
            bool TryRead() {
                if (!consoleInput.HasInput)
                    return false;

                byte[] bytes = new byte[Math.Min(operation.Length, MaxConsoleRead)];
                read = (uint)consoleInput.Read(bytes);

                // The program may have taken the memory away while it waited.
                if (!memory.TryWrite(operation.Buffer, bytes.AsSpan(0, (int)read))) {
                    read = 0;
                    status = STATUS_ACCESS_VIOLATION;
                }

                return true;
            }

            if (TryRead())
                return FinishAtOnce(operation, status, read, lpNumberOfBytesRead);

            waits.Block(TryRead, null, _ => FinishAtOnce(operation, status, read, lpNumberOfBytesRead) ? 1UL : 0, hostCanEnd: true);
            return false;
        }

        /// <summary>
        /// Reads UTF-16 characters from the console's current line.
        /// </summary>
        /// <param name="maxChars">How many at most, at least 1.</param>
        /// <param name="text">The characters; empty at the end of the input.</param>
        /// <returns>False if the user hasn't finished a line yet.</returns>
        private bool TryReadConsoleChars(int maxChars, out string text) {
            StringBuilder read = new();
            byte[] bytes = new byte[maxChars];

            // Usually once; again only if all it got was part of a character.
            while (consoleChars.Count == 0) {
                if (!consoleInput!.HasInput) {
                    text = string.Empty;
                    return false;
                }

                int count = consoleInput.Read(bytes);

                if (count == 0)
                    break;

                char[] chars = new char[Encoding.UTF8.GetMaxCharCount(count)];
                int decoded = consoleDecoder.GetChars(bytes, 0, count, chars, 0);

                for (int i = 0; i < decoded; i++)
                    consoleChars.Enqueue(chars[i]);
            }

            while (read.Length < maxChars && consoleChars.TryDequeue(out char c))
                read.Append(c);

            text = read.ToString();
            return true;
        }
    }
}
