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
//  Implementation of api-ms-win-crt-string-l1-1-0.dll and api-ms-win-crt-convert-l1-1-0.dll
//

// Almost all CRT methods aren't PascalCase, but casing must match with
// the generated ABI code.
#pragma warning disable IDE1006 // Naming rule violation

using RuntimeSpy.VirtualMachine.Memory;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // C strings: char strings byte by byte, wchar_t strings in UTF-16 code units, read and
    // written in place in guest memory. Nothing is copied to the host, so a long string
    // costs no host memory; a string that runs into memory that isn't readable is an access
    // violation, as on Windows.
    //
    // The locale is always "C": toupper changes only 'a' to 'z'.
    //
    // The secure functions (strcpy_s) call the invalid parameter handler for a bad
    // argument, which with no handler set fails fast (FAST_FAIL_INVALID_ARG), as the UCRT
    // does in a program with no handler.
    public partial class WindowsMethods {
        private const int ERANGE = 34;

        /// <summary>
        /// Counts a wide string's characters, up to a limit.
        /// </summary>
        /// <param name="str">The string.</param>
        /// <param name="numberOfElements">The most characters to count.</param>
        /// <returns>Its length without the terminator, or the limit if it's that long.</returns>
        /// <exception cref="VMAccessViolationException">The string isn't readable; on Windows the program would crash too.</exception>
        public ulong wcsnlen(ulong str, ulong numberOfElements) {
            ulong length = 0;

            while (length < numberOfElements && ReadWideChar(str + (length * 2)) != 0)
                length++;

            return length;
        }

        /// <summary>
        /// Copies a string into a buffer of a known size.
        /// </summary>
        /// <param name="dest">The buffer.</param>
        /// <param name="destSize">Its size in bytes.</param>
        /// <param name="src">The string.</param>
        /// <returns>0. A NULL argument, or a string that doesn't fit (the buffer is emptied then), fails fast instead.</returns>
        /// <exception cref="VMAccessViolationException">An argument isn't accessible; on Windows the program would crash too.</exception>
        public int strcpy_s(ulong dest, ulong destSize, ulong src) {
            if (dest == 0 || destSize == 0 || src == 0) {
                if (dest != 0 && destSize != 0)
                    WriteByte(dest, 0);

                CrtFailFast(FAST_FAIL_INVALID_ARG);
                return EINVAL;
            }

            ulong length = 0;

            while (ReadByte(src + length) != 0) {
                if (++length >= destSize) {
                    WriteByte(dest, 0);
                    CrtFailFast(FAST_FAIL_INVALID_ARG);
                    return ERANGE;
                }
            }

            for (ulong i = 0; i <= length; i++)
                WriteByte(dest + i, i == length ? (byte)0 : ReadByte(src + i));

            return 0;
        }

        /// <summary>
        /// Copies a wide string into a new block from malloc.
        /// </summary>
        /// <param name="strSource">The string, or NULL.</param>
        /// <returns>The copy, or NULL for NULL, or with errno ENOMEM.</returns>
        /// <exception cref="VMAccessViolationException">The string isn't readable; on Windows the program would crash too.</exception>
        public ulong _wcsdup(ulong strSource) {
            if (strSource == 0)
                return 0;

            ulong length = wcsnlen(strSource, (ulong.MaxValue / 2) - 1);
            ulong copy = malloc((length + 1) * 2);

            if (copy == 0)
                return 0;

            for (ulong i = 0; i <= length; i++)
                WriteWideChar(copy + (i * 2), i == length ? (ushort)0 : ReadWideChar(strSource + (i * 2)));

            return copy;
        }

        /// <summary>
        /// Finds how long a string's start is that has none of some characters.
        /// </summary>
        /// <param name="str">The string.</param>
        /// <param name="strCharSet">The characters to stop at.</param>
        /// <returns>The index of the first character of <paramref name="str"/> in the set, or its length.</returns>
        /// <exception cref="VMAccessViolationException">A string isn't readable; on Windows the program would crash too.</exception>
        public ulong strcspn(ulong str, ulong strCharSet) {
            // The set, as bytes: at most 256 distinct ones matter.
            Span<bool> stop = stackalloc bool[256];

            for (ulong i = 0; ; i++) {
                byte c = ReadByte(strCharSet + i);

                if (c == 0)
                    break;

                stop[c] = true;
            }

            ulong index = 0;

            while (true) {
                byte c = ReadByte(str + index);

                if (c == 0 || stop[c])
                    return index;

                index++;
            }
        }

        /// <summary>
        /// Compares up to a number of characters of two wide strings.
        /// </summary>
        /// <param name="string1">The first string.</param>
        /// <param name="string2">The second string.</param>
        /// <param name="count">The most characters to compare.</param>
        /// <returns>Below 0, 0 or above 0 as the first is less than, equal to or greater than the second, comparing code units as unsigned.</returns>
        /// <exception cref="VMAccessViolationException">A string isn't readable; on Windows the program would crash too.</exception>
        public int wcsncmp(ulong string1, ulong string2, ulong count) {
            for (ulong i = 0; i < count; i++) {
                ushort a = ReadWideChar(string1 + (i * 2));
                ushort b = ReadWideChar(string2 + (i * 2));

                if (a != b)
                    return a - b;

                if (a == 0)
                    return 0;
            }

            return 0;
        }

        /// <summary>
        /// Whether a character is a lowercase letter, in the "C" locale ('a' to 'z').
        /// </summary>
        /// <param name="c">The character as an unsigned char, or EOF.</param>
        /// <returns>_LOWER (2) if it is, else 0.</returns>
        public int islower(int c) {
            return c >= 'a' && c <= 'z' ? 2 : 0;
        }

        /// <summary>
        /// Whether a character is an uppercase letter, in the "C" locale ('A' to 'Z').
        /// </summary>
        /// <param name="c">The character as an unsigned char, or EOF.</param>
        /// <returns>_UPPER (1) if it is, else 0.</returns>
        public int isupper(int c) {
            return c >= 'A' && c <= 'Z' ? 1 : 0;
        }

        /// <summary>
        /// Makes a character lowercase, in the "C" locale.
        /// </summary>
        /// <param name="c">The character, or EOF.</param>
        /// <returns>Its lowercase form for 'A' to 'Z'; otherwise <paramref name="c"/>.</returns>
        public int tolower(int c) {
            return c >= 'A' && c <= 'Z' ? c + ('a' - 'A') : c;
        }

        /// <summary>
        /// Counts a string's characters, up to a limit: the C runtime's internal strnlen.
        /// </summary>
        /// <param name="str">The string.</param>
        /// <param name="count">The most characters to count.</param>
        /// <returns>Its length without the terminator, or the limit if it's that long.</returns>
        /// <exception cref="VMAccessViolationException">The string isn't readable; on Windows the program would crash too.</exception>
        public ulong __strncnt(ulong str, ulong count) {
            ulong length = 0;

            while (length < count && ReadByte(str + length) != 0)
                length++;

            return length;
        }

        /// <summary>
        /// Counts a wide string's characters.
        /// </summary>
        /// <param name="str">The string.</param>
        /// <returns>Its length without the terminator.</returns>
        /// <exception cref="VMAccessViolationException">The string isn't readable; on Windows the program would crash too.</exception>
        public ulong wcslen(ulong str) {
            return wcsnlen(str, ulong.MaxValue);
        }

        /// <summary>
        /// Compares two wide strings, ignoring case in the "C" locale ('A' to 'Z' only).
        /// </summary>
        /// <param name="string1">The first string.</param>
        /// <param name="string2">The second string.</param>
        /// <returns>Below 0, 0 or above 0, comparing the lowercased code units as unsigned. A NULL string fails fast (the invalid parameter handler).</returns>
        /// <exception cref="VMAccessViolationException">A string isn't readable; on Windows the program would crash too.</exception>
        public int _wcsicmp(ulong string1, ulong string2) {
            return CompareWideIgnoringCase(string1, string2, ulong.MaxValue);
        }

        /// <summary>
        /// Compares up to a number of characters of two wide strings, ignoring case in the "C" locale ('A' to 'Z' only).
        /// </summary>
        /// <param name="string1">The first string.</param>
        /// <param name="string2">The second string.</param>
        /// <param name="count">The most characters to compare.</param>
        /// <returns>Below 0, 0 or above 0, comparing the lowercased code units as unsigned. A NULL string fails fast (the invalid parameter handler).</returns>
        /// <exception cref="VMAccessViolationException">A string isn't readable; on Windows the program would crash too.</exception>
        public int _wcsnicmp(ulong string1, ulong string2, ulong count) {
            return count == 0 ? 0 : CompareWideIgnoringCase(string1, string2, count);
        }

        private int CompareWideIgnoringCase(ulong string1, ulong string2, ulong count) {
            if (string1 == 0 || string2 == 0) {
                SetErrno(EINVAL);
                CrtFailFast(FAST_FAIL_INVALID_ARG);
                return int.MaxValue;
            }

            for (ulong i = 0; i < count; i++) {
                int a = ToLowerC(ReadWideChar(string1 + (i * 2)));
                int b = ToLowerC(ReadWideChar(string2 + (i * 2)));

                if (a != b)
                    return a - b;

                if (a == 0)
                    return 0;
            }

            return 0;
        }

        private static int ToLowerC(ushort c) {
            return c >= 'A' && c <= 'Z' ? c + ('a' - 'A') : c;
        }

        /// <summary>
        /// Makes a character uppercase, in the "C" locale.
        /// </summary>
        /// <param name="c">The character, or EOF.</param>
        /// <returns>Its uppercase form for 'a' to 'z'; otherwise <paramref name="c"/>.</returns>
        public int toupper(int c) {
            return c >= 'a' && c <= 'z' ? c - ('a' - 'A') : c;
        }

        /// <summary>
        /// Converts a wide string to an int, as wcstol does in base 10.
        /// </summary>
        /// <param name="str">The string.</param>
        /// <returns>The number, clamped to the int range (with errno ERANGE), or 0 if it doesn't start with one.</returns>
        /// <exception cref="VMAccessViolationException">The string isn't readable; on Windows the program would crash too.</exception>
        public int _wtoi(ulong str) {
            ParseWideInteger(str, 10, out bool negative, out ulong magnitude, out bool overflow, out _);

            if (overflow || magnitude > (negative ? 2147483648UL : int.MaxValue)) {
                SetErrno(ERANGE);
                return negative ? int.MinValue : int.MaxValue;
            }

            return negative ? (int)(0 - (long)magnitude) : (int)magnitude;
        }

        /// <summary>
        /// Converts a wide string to an unsigned long (32 bits on Windows).
        /// </summary>
        /// <param name="strSource">The string: spaces, a sign, then digits of the base (with "0x" allowed for base 16 or 0).</param>
        /// <param name="endptr">Receives where the number ended (or <paramref name="strSource"/> if there's none), or NULL.</param>
        /// <param name="radix">2 to 36, or 0 to tell from the prefix: "0x" is 16, "0" is 8, anything else 10.</param>
        /// <returns>The number (negated, as unsigned, after a '-'); ULONG_MAX with errno ERANGE if it doesn't fit; 0 with errno EINVAL for a bad base.</returns>
        /// <exception cref="VMAccessViolationException">An argument isn't accessible; on Windows the program would crash too.</exception>
        public uint wcstoul(ulong strSource, ulong endptr, int radix) {
            if (radix != 0 && (radix < 2 || radix > 36)) {
                SetErrno(EINVAL);

                if (endptr != 0)
                    WriteGuestPointer(endptr, strSource);

                return 0;
            }

            ParseWideInteger(strSource, radix, out bool negative, out ulong magnitude, out bool overflow, out ulong end);

            if (endptr != 0)
                WriteGuestPointer(endptr, end);

            if (overflow || magnitude > uint.MaxValue) {
                SetErrno(ERANGE);
                return uint.MaxValue;
            }

            return negative ? unchecked(0u - (uint)magnitude) : (uint)magnitude;
        }

        /// <inheritdoc cref="ParseInteger"/>
        private void ParseWideInteger(ulong str, int numberBase, out bool negative, out ulong magnitude, out bool overflow, out ulong end) {
            ParseInteger(str, numberBase, wide: true, out negative, out magnitude, out overflow, out end);
        }

        /// <summary>
        /// Parses an integer at the start of a string, as the strto* functions do: leading
        /// white space, an optional sign, an optional "0x" (base 16 or 0) or "0" (base 0)
        /// prefix, then digits.
        /// </summary>
        /// <param name="str">The string.</param>
        /// <param name="numberBase">2 to 36, or 0 to tell from the prefix.</param>
        /// <param name="wide">Whether it's a wide string.</param>
        /// <param name="negative">Whether there was a '-'.</param>
        /// <param name="magnitude">The digits' value, without the sign.</param>
        /// <param name="overflow">Whether the value doesn't fit in 64 bits.</param>
        /// <param name="end">Where the number ended, or <paramref name="str"/> if there were no digits.</param>
        private void ParseInteger(ulong str, int numberBase, bool wide, out bool negative, out ulong magnitude, out bool overflow, out ulong end) {
            negative = false;
            magnitude = 0;
            overflow = false;
            end = str;

            ulong unit = wide ? 2UL : 1UL;
            ulong position = str;
            ushort c = ReadUnit(position, wide);

            // Spaces, tabs, and \n \v \f \r.
            while (c == ' ' || (c >= 9 && c <= 13)) {
                position += unit;
                c = ReadUnit(position, wide);
            }

            if (c == '+' || c == '-') {
                negative = c == '-';
                position += unit;
                c = ReadUnit(position, wide);
            }

            if ((numberBase == 0 || numberBase == 16) && c == '0') {
                ushort x = ReadUnit(position + unit, wide);

                if ((x == 'x' || x == 'X') && DigitValue(ReadUnit(position + (2 * unit), wide)) < 16) {
                    numberBase = 16;
                    position += 2 * unit;
                    c = ReadUnit(position, wide);
                } else if (numberBase == 0) {
                    numberBase = 8;
                }
            }

            if (numberBase == 0)
                numberBase = 10;

            bool any = false;

            while (DigitValue(c) < numberBase) {
                ulong digit = (ulong)DigitValue(c);

                if (magnitude > (ulong.MaxValue - digit) / (ulong)numberBase)
                    overflow = true;
                else
                    magnitude = (magnitude * (ulong)numberBase) + digit;

                any = true;
                position += unit;
                c = ReadUnit(position, wide);
            }

            if (any)
                end = position;
        }

        /// <summary>
        /// A digit's value in bases up to 36 ('0'-'9', then 'a'/'A' for 10 up to 'z'/'Z'), or 36 for a character that isn't one.
        /// </summary>
        private static int DigitValue(ushort c) {
            if (c >= '0' && c <= '9')
                return c - '0';

            if (c >= 'a' && c <= 'z')
                return c - 'a' + 10;

            if (c >= 'A' && c <= 'Z')
                return c - 'A' + 10;

            return 36;
        }

        /// <exception cref="VMAccessViolationException">The byte isn't readable.</exception>
        private byte ReadByte(ulong address) {
            Span<byte> value = stackalloc byte[1];

            if (!memory.TryRead(address, value))
                throw new VMAccessViolationException(address, MemoryAccessKind.Read);

            return value[0];
        }

        /// <exception cref="VMAccessViolationException">The byte isn't writable.</exception>
        private void WriteByte(ulong address, byte value) {
            Span<byte> bytes = stackalloc byte[1];
            bytes[0] = value;

            if (!memory.TryWrite(address, bytes))
                throw new VMAccessViolationException(address, MemoryAccessKind.Write);
        }

        /// <exception cref="VMAccessViolationException">The character isn't readable.</exception>
        private ushort ReadWideChar(ulong address) {
            Span<byte> value = stackalloc byte[2];

            if (!memory.TryRead(address, value))
                throw new VMAccessViolationException(address, MemoryAccessKind.Read);

            return (ushort)(value[0] | (value[1] << 8));
        }

        /// <exception cref="VMAccessViolationException">The character isn't writable.</exception>
        private void WriteWideChar(ulong address, ushort value) {
            Span<byte> bytes = stackalloc byte[2];
            bytes[0] = (byte)value;
            bytes[1] = (byte)(value >> 8);

            if (!memory.TryWrite(address, bytes))
                throw new VMAccessViolationException(address, MemoryAccessKind.Write);
        }
    }
}
