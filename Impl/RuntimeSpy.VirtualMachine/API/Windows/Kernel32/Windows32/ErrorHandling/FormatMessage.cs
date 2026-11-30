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
using System.Globalization;
using System.Text;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    public partial class WindowsMethods {
        private const uint ERROR_MORE_DATA = 234;
        private const uint ERROR_MR_MID_NOT_FOUND = 317;
        private const uint ERROR_RESOURCE_TYPE_NOT_FOUND = 1813;
        private const uint ERROR_RESOURCE_LANG_NOT_FOUND = 1815;

        // FormatMessage flags.
        private const uint FORMAT_MESSAGE_MAX_WIDTH_MASK = 0xFF;
        private const uint FORMAT_MESSAGE_ALLOCATE_BUFFER = 0x100;
        private const uint FORMAT_MESSAGE_IGNORE_INSERTS = 0x200;
        private const uint FORMAT_MESSAGE_FROM_STRING = 0x400;
        private const uint FORMAT_MESSAGE_FROM_HMODULE = 0x800;
        private const uint FORMAT_MESSAGE_FROM_SYSTEM = 0x1000;
        private const uint FORMAT_MESSAGE_ARGUMENT_ARRAY = 0x2000;

        /// <summary>
        /// The longest message FormatMessage produces, in characters: its output is limited
        /// to 64 KiB.
        /// </summary>
        private const int MaxMessageLength = 32 * 1024 - 1;

        /// <summary>
        /// The system's messages, in English, for the error codes the VM itself reports.
        /// As on Windows, each ends with a line break.
        /// </summary>
        private static readonly Dictionary<uint, string> SystemMessages = new() {
            [0] = "The operation completed successfully.",
            [1] = "Incorrect function.",
            [2] = "The system cannot find the file specified.",
            [3] = "The system cannot find the path specified.",
            [4] = "The system cannot open the file.",
            [5] = "Access is denied.",
            [6] = "The handle is invalid.",
            [8] = "Not enough memory resources are available to process this command.",
            [24] = "The program issued a command but the command length is incorrect.",
            [29] = "The system cannot write to the specified device.",
            [30] = "The system cannot read from the specified device.",
            [32] = "The process cannot access the file because it is being used by another process.",
            [50] = "The request is not supported.",
            [53] = "The network path was not found.",
            [80] = "The file exists.",
            [87] = "The parameter is incorrect.",
            [112] = "There is not enough space on the disk.",
            [122] = "The data area passed to a system call is too small.",
            [123] = "The filename, directory name, or volume label syntax is incorrect.",
            [126] = "The specified module could not be found.",
            [127] = "The specified procedure could not be found.",
            [131] = "An attempt was made to move the file pointer before the beginning of the file.",
            [158] = "The segment is already unlocked.",
            [183] = "Cannot create a file when that file already exists.",
            [193] = "%1 is not a valid Win32 application.",
            [203] = "The system could not find the environment option that was entered.",
            [206] = "The filename or extension is too long.",
            [234] = "More data is available.",
            [258] = "The wait operation timed out.",
            [259] = "No more data is available.",
            [298] = "Too many posts were made to a semaphore.",
            [317] = "The system cannot find message text for message number 0x%1 in the message file for %2.",
            [487] = "Attempt to access invalid address.",
            [534] = "Arithmetic result exceeded 32 bits.",
            [998] = "Invalid access to memory location.",
            [1004] = "Invalid flags.",
            [1113] = "No mapping for the Unicode character exists in the target multi-byte code page.",
            [1114] = "A dynamic link library (DLL) initialization routine failed.",
            [1131] = "A potential deadlock condition has been detected.",
            [1150] = "The specified program requires a newer version of Windows.",
            [1455] = "The paging file is too small for this operation to complete.",
            [1460] = "This operation returned because the timeout period expired.",
        };

        /// <summary>
        /// Formats a message: one of the system's, or the program's own format string, with
        /// inserts.
        /// </summary>
        /// <param name="dwFlags">
        /// FORMAT_MESSAGE_FROM_SYSTEM or FORMAT_MESSAGE_FROM_STRING, with ALLOCATE_BUFFER,
        /// IGNORE_INSERTS, ARGUMENT_ARRAY and the width in the low byte: 0xFF turns the
        /// message's own line breaks into spaces; other widths don't wrap lines yet.
        /// Modules have no message tables, so FROM_HMODULE alone finds nothing.
        /// </param>
        /// <param name="lpSource">The format string, for FROM_STRING.</param>
        /// <param name="dwMessageId">The error code, for FROM_SYSTEM.</param>
        /// <param name="dwLanguageId">0, or a neutral or English language; the messages are in English.</param>
        /// <param name="lpBuffer">Receives the message; with ALLOCATE_BUFFER, receives a pointer to it, to free with LocalFree.</param>
        /// <param name="nSize">The buffer's size in characters; with ALLOCATE_BUFFER, the least to allocate.</param>
        /// <param name="Arguments">The inserts' values: an array of pointer-sized values with ARGUMENT_ARRAY, otherwise a pointer to a va_list.</param>
        /// <returns>
        /// The message's length without the terminator, or 0 with the last error set:
        /// ERROR_MR_MID_NOT_FOUND for an unknown message, ERROR_INSUFFICIENT_BUFFER,
        /// ERROR_MORE_DATA past 64 KiB, ERROR_INVALID_PARAMETER for bad flags or inserts.
        /// </returns>
        /// <exception cref="VMAccessViolationException">An argument isn't accessible; on Windows the program would crash too.</exception>
        public uint FormatMessageW(uint dwFlags, ulong lpSource, uint dwMessageId, uint dwLanguageId, ulong lpBuffer, uint nSize, ulong Arguments) {
            string source;

            if ((dwFlags & FORMAT_MESSAGE_FROM_STRING) != 0) {
                GuestStringStatus status = memory.TryReadWideString(lpSource, MaxMessageLength, out string? text);

                if (status != GuestStringStatus.Ok) {
                    SetLastError(status == GuestStringStatus.TooLong ? ERROR_MORE_DATA : ERROR_NOACCESS);
                    return 0;
                }

                source = text!;
            } else if ((dwFlags & FORMAT_MESSAGE_FROM_SYSTEM) != 0) {
                int primaryLanguage = (int)(dwLanguageId & 0x3FF);

                if (dwLanguageId != 0 && primaryLanguage != 0x00 && primaryLanguage != 0x09) {
                    SetLastError(ERROR_RESOURCE_LANG_NOT_FOUND);
                    return 0;
                }

                if (!SystemMessages.TryGetValue(dwMessageId, out string? message)) {
                    SetLastError(ERROR_MR_MID_NOT_FOUND);
                    return 0;
                }

                source = message + "\r\n";
            } else {
                SetLastError((dwFlags & FORMAT_MESSAGE_FROM_HMODULE) != 0 ? ERROR_RESOURCE_TYPE_NOT_FOUND : ERROR_INVALID_PARAMETER);
                return 0;
            }

            // With the width 0xFF, the message's own line breaks become spaces; %n still breaks.
            if ((dwFlags & FORMAT_MESSAGE_MAX_WIDTH_MASK) == FORMAT_MESSAGE_MAX_WIDTH_MASK)
                source = source.Replace("\r\n", " ");

            uint error = (dwFlags & FORMAT_MESSAGE_IGNORE_INSERTS) != 0
                ? ERROR_SUCCESS
                : TryExpandInserts(source, Arguments, (dwFlags & FORMAT_MESSAGE_ARGUMENT_ARRAY) != 0, out source);

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                return 0;
            }

            if (source.Length > MaxMessageLength) {
                SetLastError(ERROR_MORE_DATA);
                return 0;
            }

            byte[] bytes = Encoding.Unicode.GetBytes(source + "\0");

            if ((dwFlags & FORMAT_MESSAGE_ALLOCATE_BUFFER) != 0) {
                ulong size = Math.Max((ulong)bytes.Length, (ulong)nSize * 2);

                if (!heaps.TryAllocate(processHeap, size, false, out ulong block)) {
                    SetLastError(ERROR_NOT_ENOUGH_MEMORY);
                    return 0;
                }

                if (!memory.TryWrite(block, bytes) || !memory.TryWritePointer(lpBuffer, block, pointerSize)) {
                    heaps.TryFree(processHeap, block);
                    throw new VMAccessViolationException(lpBuffer, MemoryAccessKind.Write);
                }
            } else {
                if ((ulong)source.Length + 1 > nSize) {
                    SetLastError(ERROR_INSUFFICIENT_BUFFER);
                    return 0;
                }

                if (!memory.TryWrite(lpBuffer, bytes))
                    throw new VMAccessViolationException(lpBuffer, MemoryAccessKind.Write);
            }

            return (uint)source.Length;
        }

        /// <summary>
        /// Expands a message's escape sequences and inserts: %1 to %99, each optionally
        /// with a printf format between exclamation marks (!s! is the default), %0 to end
        /// the message without a line break, %n for a line break, %t for a tab, %r for a
        /// carriage return, and "%%", "% ", "%." and "%!" for those characters.
        /// </summary>
        /// <param name="source">The message.</param>
        /// <param name="arguments">The inserts' values, as passed to FormatMessage.</param>
        /// <param name="isArray">Whether <paramref name="arguments"/> is an array, rather than a pointer to a va_list.</param>
        /// <param name="result">The expanded message.</param>
        /// <returns>ERROR_SUCCESS, ERROR_INVALID_PARAMETER for an insert without values or with an unsupported format, or ERROR_MORE_DATA past 64 KiB.</returns>
        /// <exception cref="VMAccessViolationException">The values aren't readable; on Windows the program would crash too.</exception>
        private uint TryExpandInserts(string source, ulong arguments, bool isArray, out string result) {
            StringBuilder output = new();
            result = string.Empty;
            ulong values = 0;

            for (int i = 0; i < source.Length; i++) {
                if (output.Length > MaxMessageLength)
                    return ERROR_MORE_DATA;

                char c = source[i];

                if (c != '%' || i + 1 >= source.Length) {
                    output.Append(c);
                    continue;
                }

                char next = source[++i];

                switch (next) {
                    case '0':
                        result = output.ToString();
                        return ERROR_SUCCESS;
                    case 'n':
                        output.Append("\r\n");
                        continue;
                    case 't':
                        output.Append('\t');
                        continue;
                    case 'r':
                        output.Append('\r');
                        continue;
                }

                if (next < '1' || next > '9') {
                    // %%, "% ", %., %! and any other character stand for themselves.
                    output.Append(next);
                    continue;
                }

                int number = next - '0';

                if (i + 1 < source.Length && char.IsAsciiDigit(source[i + 1]))
                    number = (number * 10) + (source[++i] - '0');

                string format = "s";

                if (i + 1 < source.Length && source[i + 1] == '!') {
                    int end = source.IndexOf('!', i + 2);

                    if (end < 0)
                        return ERROR_INVALID_PARAMETER;

                    format = source.Substring(i + 2, end - i - 2);
                    i = end;
                }

                if (arguments == 0)
                    return ERROR_INVALID_PARAMETER;

                // A va_list is a pointer to the values, which are pointer-sized slots on
                // both x86 and x64, just like the array.
                if (values == 0)
                    values = isArray ? arguments : ReadGuestPointer(arguments);

                ulong value = ReadGuestPointer(values + ((ulong)(number - 1) * (ulong)pointerSize));
                uint error = TryFormatInsert(format, value, output);

                if (error != ERROR_SUCCESS)
                    return error;
            }

            if (output.Length > MaxMessageLength)
                return ERROR_MORE_DATA;

            result = output.ToString();
            return ERROR_SUCCESS;
        }

        /// <summary>
        /// Formats one insert with a printf format: s (a UTF-16 string), c, d, i, u, x or X,
        /// optionally with an l or h size prefix.
        /// </summary>
        private uint TryFormatInsert(string format, ulong value, StringBuilder output) {
            string conversion = format.TrimStart('l', 'h', 'w');

            switch (conversion) {
                case "s": {
                    GuestStringStatus status = memory.TryReadWideString(value, MaxMessageLength, out string? text);

                    if (status == GuestStringStatus.TooLong)
                        return ERROR_MORE_DATA;

                    if (status != GuestStringStatus.Ok)
                        throw new VMAccessViolationException(value, MemoryAccessKind.Read);

                    output.Append(text);
                    return ERROR_SUCCESS;
                }
                case "c":
                    output.Append((char)value);
                    return ERROR_SUCCESS;
                case "d":
                case "i":
                    output.Append(((int)(uint)value).ToString(CultureInfo.InvariantCulture));
                    return ERROR_SUCCESS;
                case "u":
                    output.Append(((uint)value).ToString(CultureInfo.InvariantCulture));
                    return ERROR_SUCCESS;
                case "x":
                    output.Append(((uint)value).ToString("x", CultureInfo.InvariantCulture));
                    return ERROR_SUCCESS;
                case "X":
                    output.Append(((uint)value).ToString("X", CultureInfo.InvariantCulture));
                    return ERROR_SUCCESS;
                default:
                    return ERROR_INVALID_PARAMETER;
            }
        }
    }
}
