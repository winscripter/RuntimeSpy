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

using System.Text;
using RuntimeSpy.Contracts.VirtualMachine;
using RuntimeSpy.VirtualMachine.Memory;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // Writing characters to the console.
    //
    // WriteConsole only works on console handles, as on Windows: a standard handle that was
    // redirected to a file or pipe fails with ERROR_INVALID_HANDLE, which is how programs
    // tell the console from a redirection. So does a console input handle.
    //
    // The VM's console takes bytes and decodes them as UTF-8 (see TextVMConsole), so
    // WriteConsoleW converts its UTF-16 text to UTF-8 (an unpaired surrogate becomes U+FFFD),
    // a few hundred characters at a time so the host never holds more than that.
    // WriteConsoleA passes its bytes on as they are, as WriteFile does for the console.
    public partial class WindowsMethods {
        /// <summary>
        /// How many characters WriteConsoleW converts at a time.
        /// </summary>
        private const int ConsoleChunkChars = 256;

        /// <summary>
        /// Writes characters of the console output code page to the console.
        /// </summary>
        /// <param name="hConsoleOutput">A console output handle, such as GetStdHandle(STD_OUTPUT_HANDLE) returns while it isn't redirected.</param>
        /// <param name="lpBuffer">The characters.</param>
        /// <param name="nNumberOfCharsToWrite">How many there are.</param>
        /// <param name="lpNumberOfCharsWritten">Receives how many were written, or NULL.</param>
        /// <param name="lpReserved">Must be NULL.</param>
        /// <returns>
        /// Whether it worked; otherwise the last error is set: ERROR_INVALID_HANDLE if it isn't
        /// a console output handle, ERROR_ACCESS_DENIED without write access, ERROR_NOACCESS if
        /// a buffer isn't accessible, ERROR_INVALID_PARAMETER if <paramref name="lpReserved"/> isn't NULL.
        /// </returns>
        public bool WriteConsoleA(ulong hConsoleOutput, ulong lpBuffer, uint nNumberOfCharsToWrite, ulong lpNumberOfCharsWritten, ulong lpReserved) {
            return WriteConsoleCore(hConsoleOutput, lpBuffer, nNumberOfCharsToWrite, lpNumberOfCharsWritten, lpReserved, wide: false);
        }

        /// <summary>
        /// Writes UTF-16 characters to the console.
        /// </summary>
        /// <inheritdoc cref="WriteConsoleA"/>
        public bool WriteConsoleW(ulong hConsoleOutput, ulong lpBuffer, uint nNumberOfCharsToWrite, ulong lpNumberOfCharsWritten, ulong lpReserved) {
            return WriteConsoleCore(hConsoleOutput, lpBuffer, nNumberOfCharsToWrite, lpNumberOfCharsWritten, lpReserved, wide: true);
        }

        private bool WriteConsoleCore(ulong hConsoleOutput, ulong lpBuffer, uint count, ulong lpNumberOfCharsWritten, ulong lpReserved, bool wide) {
            if (lpReserved != 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            if (!handles.TryGet(hConsoleOutput, out ConsoleObject? target, out HandleAccess access) || target.Stream == VMStandardStream.Input) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            if ((access & HandleAccess.Write) == 0) {
                SetLastError(ERROR_ACCESS_DENIED);
                return false;
            }

            if (lpNumberOfCharsWritten != 0 && !memory.TryWriteUInt32(lpNumberOfCharsWritten, 0)) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            // Checked whole first, so a buffer that isn't fully readable writes nothing.
            ulong byteCount = wide ? (ulong)count * 2 : count;

            if (!memory.TryGetRange(lpBuffer, byteCount, MemoryAccessKind.Read, out GuestRange data)) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            if (wide) {
                WriteWideToConsole(target.Stream, lpBuffer, count);
            } else {
                foreach (Span<byte> chunk in data)
                    console.Write(target.Stream, chunk);
            }

            if (lpNumberOfCharsWritten != 0)
                memory.TryWriteUInt32(lpNumberOfCharsWritten, count);

            return true;
        }

        /// <summary>
        /// Converts UTF-16 characters in guest memory to UTF-8 and writes them, a chunk at a time.
        /// </summary>
        private void WriteWideToConsole(VMStandardStream stream, ulong address, uint count) {
            Encoder encoder = Encoding.UTF8.GetEncoder();
            Span<byte> raw = stackalloc byte[ConsoleChunkChars * 2];
            Span<char> chars = stackalloc char[ConsoleChunkChars];
            Span<byte> utf8 = stackalloc byte[(ConsoleChunkChars * 3) + 4];
            uint done = 0;

            do {
                int take = (int)Math.Min(count - done, ConsoleChunkChars);
                Span<byte> rawChunk = raw.Slice(0, take * 2);

                // Checked readable already, and nothing runs in between; this is only a safeguard.
                if (!memory.TryRead(address + ((ulong)done * 2), rawChunk))
                    throw new VMAccessViolationException(address + ((ulong)done * 2), MemoryAccessKind.Read);

                for (int i = 0; i < take; i++)
                    chars[i] = (char)(rawChunk[i * 2] | (rawChunk[(i * 2) + 1] << 8));

                done += (uint)take;
                bool last = done == count;
                ReadOnlySpan<char> pending = chars.Slice(0, take);

                // A high surrogate at a chunk's end waits in the encoder for its pair.
                while (true) {
                    encoder.Convert(pending, utf8, flush: last, out int charsUsed, out int bytesUsed, out bool completed);

                    if (bytesUsed != 0)
                        console.Write(stream, utf8.Slice(0, bytesUsed));

                    pending = pending.Slice(charsUsed);

                    if (completed && pending.IsEmpty)
                        break;
                }
            } while (done < count);
        }
    }
}
