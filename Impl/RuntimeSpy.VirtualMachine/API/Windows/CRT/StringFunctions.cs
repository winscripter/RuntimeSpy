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
//  Implementation of api-ms-win-crt-string-l1-1-0.dll and api-ms-win-crt-convert-l1-1-0.dll:
//  the functions coreclr and clrjit need
//

// Almost all CRT methods aren't PascalCase, but casing must match with
// the generated ABI code.
#pragma warning disable IDE1006 // Naming rule violation

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // More C string functions, char and wchar_t alike (see Strings.cs for how strings are
    // read). The "C" locale: case changes only 'A' to 'Z'; the narrow is* functions know
    // only ASCII, and the wide isw* functions classify by Unicode, as GetStringTypeW does.
    //
    // The secure functions (_s) check their arguments as the UCRT does. A NULL pointer, a
    // buffer that isn't terminated, or a result that doesn't fit empties the destination
    // and calls the invalid parameter handler, which fails fast; with _TRUNCATE a result
    // that doesn't fit is cut off instead, and STRUNCATE returned.
    public partial class WindowsMethods {
        private const int STRUNCATE = 80;

        // The character type flags the is* functions test.
        private const int _UPPER = 0x1;
        private const int _LOWER = 0x2;
        private const int _DIGIT = 0x4;
        private const int _SPACE = 0x8;
        private const int _ALPHA = 0x100 | _UPPER | _LOWER;

        /// <summary>
        /// _TRUNCATE: (size_t)-1, for the program's size_t.
        /// </summary>
        private ulong CrtTruncate => pointerSize == 4 ? uint.MaxValue : ulong.MaxValue;

        /// <summary>Counts a string's characters.</summary>
        /// <exception cref="VMAccessViolationException">The string isn't readable; on Windows the program would crash too.</exception>
        public ulong strlen(ulong str) => CountUnits(str, ulong.MaxValue, wide: false);

        /// <summary>Counts a string's characters, up to a limit.</summary>
        /// <exception cref="VMAccessViolationException">The string isn't readable; on Windows the program would crash too.</exception>
        public ulong strnlen(ulong str, ulong numberOfElements) => CountUnits(str, numberOfElements, wide: false);

        /// <summary>Compares two strings as unsigned chars.</summary>
        /// <returns>-1, 0 or 1.</returns>
        /// <exception cref="VMAccessViolationException">A string isn't readable; on Windows the program would crash too.</exception>
        public int strcmp(ulong string1, ulong string2) => Math.Sign(CompareUnits(string1, string2, ulong.MaxValue, wide: false, ignoreCase: false));

        /// <summary>Compares up to a number of characters of two strings, as unsigned chars.</summary>
        /// <returns>Below 0, 0 or above 0.</returns>
        /// <exception cref="VMAccessViolationException">A string isn't readable; on Windows the program would crash too.</exception>
        public int strncmp(ulong string1, ulong string2, ulong count) => CompareUnits(string1, string2, count, wide: false, ignoreCase: false);

        /// <summary>Compares two wide strings as unsigned code units.</summary>
        /// <returns>-1, 0 or 1.</returns>
        /// <exception cref="VMAccessViolationException">A string isn't readable; on Windows the program would crash too.</exception>
        public int wcscmp(ulong string1, ulong string2) => Math.Sign(CompareUnits(string1, string2, ulong.MaxValue, wide: true, ignoreCase: false));

        /// <summary>Compares two strings, ignoring case in the "C" locale.</summary>
        /// <returns>Below 0, 0 or above 0. A NULL string fails fast.</returns>
        /// <exception cref="VMAccessViolationException">A string isn't readable; on Windows the program would crash too.</exception>
        public int _stricmp(ulong string1, ulong string2) => CompareIgnoringCase(string1, string2, ulong.MaxValue, wide: false);

        /// <summary>Compares up to a number of characters of two strings, ignoring case in the "C" locale.</summary>
        /// <returns>Below 0, 0 or above 0. A NULL string fails fast.</returns>
        /// <exception cref="VMAccessViolationException">A string isn't readable; on Windows the program would crash too.</exception>
        public int _strnicmp(ulong string1, ulong string2, ulong count) => count == 0 ? 0 : CompareIgnoringCase(string1, string2, count, wide: false);

        /// <summary>
        /// Copies a string into a new block from malloc.
        /// </summary>
        /// <param name="strSource">The string, or NULL.</param>
        /// <returns>The copy, or NULL for NULL, or with errno ENOMEM.</returns>
        /// <exception cref="VMAccessViolationException">The string isn't readable; on Windows the program would crash too.</exception>
        public ulong _strdup(ulong strSource) {
            if (strSource == 0)
                return 0;

            ulong length = CountUnits(strSource, ulong.MaxValue - 1, wide: false);
            ulong copy = malloc(length + 1);

            if (copy != 0)
                CopyUnits(copy, strSource, length, wide: false);

            return copy;
        }

        /// <summary>
        /// Finds a string's next token, between characters of a set, as strtok does but
        /// with its place kept in <paramref name="context"/>. The token is terminated in place.
        /// </summary>
        /// <param name="strToken">The string to start with, or NULL to go on from <paramref name="context"/>.</param>
        /// <param name="strDelimit">The delimiters.</param>
        /// <param name="context">Holds the place between calls.</param>
        /// <returns>The token, or NULL when there are no more. A NULL delimiter set or context, or nothing to go on from, fails fast.</returns>
        /// <exception cref="VMAccessViolationException">An argument isn't accessible; on Windows the program would crash too.</exception>
        public ulong strtok_s(ulong strToken, ulong strDelimit, ulong context) => Tokenize(strToken, strDelimit, context, wide: false);

        /// <inheritdoc cref="strtok_s"/>
        public ulong wcstok_s(ulong strToken, ulong strDelimit, ulong context) => Tokenize(strToken, strDelimit, context, wide: true);

        /// <summary>Appends a string to a buffer of a known size.</summary>
        /// <returns>0. See the class remarks for bad arguments.</returns>
        /// <exception cref="VMAccessViolationException">An argument isn't accessible; on Windows the program would crash too.</exception>
        public int strcat_s(ulong strDestination, ulong numberOfElements, ulong strSource) => SecureCopy(strDestination, numberOfElements, strSource, null, append: true, wide: false);

        /// <inheritdoc cref="strcat_s"/>
        public int wcscat_s(ulong strDestination, ulong numberOfElements, ulong strSource) => SecureCopy(strDestination, numberOfElements, strSource, null, append: true, wide: true);

        /// <summary>Copies a wide string into a buffer of a known size.</summary>
        /// <returns>0. See the class remarks for bad arguments.</returns>
        /// <exception cref="VMAccessViolationException">An argument isn't accessible; on Windows the program would crash too.</exception>
        public int wcscpy_s(ulong strDestination, ulong numberOfElements, ulong strSource) => SecureCopy(strDestination, numberOfElements, strSource, null, append: false, wide: true);

        /// <summary>Appends up to a number of characters of a string to a buffer of a known size.</summary>
        /// <returns>0, or STRUNCATE if <paramref name="count"/> is _TRUNCATE and it was cut off. See the class remarks for bad arguments.</returns>
        /// <exception cref="VMAccessViolationException">An argument isn't accessible; on Windows the program would crash too.</exception>
        public int strncat_s(ulong strDest, ulong numberOfElements, ulong strSource, ulong count) => SecureCopy(strDest, numberOfElements, strSource, count, append: true, wide: false);

        /// <inheritdoc cref="strncat_s"/>
        public int wcsncat_s(ulong strDest, ulong numberOfElements, ulong strSource, ulong count) => SecureCopy(strDest, numberOfElements, strSource, count, append: true, wide: true);

        /// <summary>Copies up to a number of characters of a string into a buffer of a known size.</summary>
        /// <returns>0, or STRUNCATE if <paramref name="count"/> is _TRUNCATE and it was cut off. See the class remarks for bad arguments.</returns>
        /// <exception cref="VMAccessViolationException">An argument isn't accessible; on Windows the program would crash too.</exception>
        public int strncpy_s(ulong strDest, ulong numberOfElements, ulong strSource, ulong count) => SecureCopy(strDest, numberOfElements, strSource, count, append: false, wide: false);

        /// <inheritdoc cref="strncpy_s"/>
        public int wcsncpy_s(ulong strDest, ulong numberOfElements, ulong strSource, ulong count) => SecureCopy(strDest, numberOfElements, strSource, count, append: false, wide: true);

        /// <summary>Whether a character is a letter, in the "C" locale.</summary>
        /// <returns>Nonzero if it is.</returns>
        public int isalpha(int c) => CTypeFlags(c) & _ALPHA;

        /// <summary>Whether a character is a decimal digit.</summary>
        /// <returns>Nonzero if it is.</returns>
        public int isdigit(int c) => CTypeFlags(c) & _DIGIT;

        /// <summary>Whether a character is white space, in the "C" locale: space, and \t \n \v \f \r.</summary>
        /// <returns>Nonzero if it is.</returns>
        public int isspace(int c) => CTypeFlags(c) & _SPACE;

        /// <summary>Whether a wide character is ASCII.</summary>
        /// <returns>Nonzero if it is.</returns>
        public int iswascii(uint c) => (ushort)c < 0x80 ? 1 : 0;

        /// <summary>Whether a wide character is white space, by Unicode.</summary>
        /// <returns>Nonzero if it is; 0 for WEOF.</returns>
        public int iswspace(uint c) => WideCTypeFlags(c) & C1_SPACE;

        /// <summary>Whether a wide character is an uppercase letter, by Unicode.</summary>
        /// <returns>Nonzero if it is; 0 for WEOF.</returns>
        public int iswupper(uint c) => WideCTypeFlags(c) & C1_UPPER;

        /// <summary>Makes a wide character lowercase, in the "C" locale ('A' to 'Z' only).</summary>
        /// <returns>The character.</returns>
        public ushort towlower(uint c) => (ushort)ToLowerC((ushort)c);

        /// <summary>Makes a wide character uppercase, in the "C" locale ('a' to 'z' only).</summary>
        /// <returns>The character.</returns>
        public ushort towupper(uint c) => (ushort)toupper((ushort)c);

        /// <summary>
        /// Converts a string to a long (32 bits), as strtol does in base 10.
        /// </summary>
        /// <returns>The number, clamped to the long range (with errno ERANGE), or 0 if it doesn't start with one.</returns>
        /// <exception cref="VMAccessViolationException">The string isn't readable; on Windows the program would crash too.</exception>
        public int atol(ulong str) {
            ParseInteger(str, 10, wide: false, out bool negative, out ulong magnitude, out bool overflow, out _);

            if (overflow || magnitude > (negative ? 2147483648UL : int.MaxValue)) {
                SetErrno(ERANGE);
                return negative ? int.MinValue : int.MaxValue;
            }

            return negative ? (int)(0 - (long)magnitude) : (int)magnitude;
        }

        /// <summary>
        /// Converts a string to a 64-bit integer, as strtoll does in base 10.
        /// </summary>
        /// <returns>The number, clamped to the 64-bit range (with errno ERANGE), or 0 if it doesn't start with one.</returns>
        /// <exception cref="VMAccessViolationException">The string isn't readable; on Windows the program would crash too.</exception>
        public long _atoi64(ulong str) {
            ParseInteger(str, 10, wide: false, out bool negative, out ulong magnitude, out bool overflow, out _);

            if (overflow || magnitude > (negative ? 9223372036854775808UL : long.MaxValue)) {
                SetErrno(ERANGE);
                return negative ? long.MinValue : long.MaxValue;
            }

            return negative ? unchecked((long)(0 - magnitude)) : (long)magnitude;
        }

        /// <summary>
        /// Converts a string to an unsigned long (32 bits), as wcstoul does.
        /// </summary>
        /// <inheritdoc cref="wcstoul"/>
        public uint strtoul(ulong strSource, ulong endptr, int radix) => (uint)ParseUnsigned(strSource, endptr, radix, wide: false, uint.MaxValue);

        /// <summary>
        /// Converts a string to an unsigned 64-bit integer.
        /// </summary>
        /// <param name="strSource">The string: spaces, a sign, then digits of the base (with "0x" allowed for base 16 or 0).</param>
        /// <param name="endptr">Receives where the number ended (or <paramref name="strSource"/> if there's none), or NULL.</param>
        /// <param name="radix">2 to 36, or 0 to tell from the prefix.</param>
        /// <returns>The number (negated, as unsigned, after a '-'); ULLONG_MAX with errno ERANGE if it doesn't fit; 0 with errno EINVAL for a bad base.</returns>
        /// <exception cref="VMAccessViolationException">An argument isn't accessible; on Windows the program would crash too.</exception>
        public ulong strtoull(ulong strSource, ulong endptr, int radix) => ParseUnsigned(strSource, endptr, radix, wide: false, ulong.MaxValue);

        /// <inheritdoc cref="strtoull"/>
        public ulong _wcstoui64(ulong strSource, ulong endptr, int radix) => ParseUnsigned(strSource, endptr, radix, wide: true, ulong.MaxValue);

        /// <summary>
        /// Writes an int as a wide string in a base.
        /// </summary>
        /// <param name="value">The number; negative ones get a '-' only in base 10, and are unsigned in the others.</param>
        /// <param name="buffer">Receives the string.</param>
        /// <param name="sizeInCharacters">The buffer's size in characters.</param>
        /// <param name="radix">2 to 36.</param>
        /// <returns>0. A NULL buffer, a bad base or a buffer too small fails fast (the buffer is emptied).</returns>
        /// <exception cref="VMAccessViolationException">The buffer isn't writable; on Windows the program would crash too.</exception>
        public int _itow_s(int value, ulong buffer, ulong sizeInCharacters, int radix) => FormatIntegerInto(value, buffer, sizeInCharacters, radix);

        /// <inheritdoc cref="_itow_s"/>
        public int _ltow_s(int value, ulong buffer, ulong sizeInCharacters, int radix) => FormatIntegerInto(value, buffer, sizeInCharacters, radix);

        private int FormatIntegerInto(int value, ulong buffer, ulong size, int radix) {
            if (buffer == 0 || size == 0) {
                PrintfInvalidParameter();
                return EINVAL;
            }

            WriteWideChar(buffer, 0);

            if (radix < 2 || radix > 36) {
                PrintfInvalidParameter();
                return EINVAL;
            }

            bool negative = radix == 10 && value < 0;
            ulong magnitude = negative ? (ulong)(-(long)value) : (uint)value;
            string digits = string.Empty;

            do {
                int digit = (int)(magnitude % (ulong)radix);
                digits = (char)(digit < 10 ? '0' + digit : 'a' + digit - 10) + digits;
                magnitude /= (ulong)radix;
            } while (magnitude != 0);

            if (negative)
                digits = "-" + digits;

            if ((ulong)digits.Length + 1 > size) {
                SetErrno(ERANGE);
                CrtFailFast(FAST_FAIL_INVALID_ARG);
                return ERANGE;
            }

            for (int i = 0; i < digits.Length; i++)
                WriteWideChar(buffer + ((ulong)i * 2), digits[i]);

            WriteWideChar(buffer + ((ulong)digits.Length * 2), 0);
            return 0;
        }

        /// <summary>
        /// strtoul and its kind: parses an unsigned number, which must fit in <paramref name="max"/>.
        /// </summary>
        private ulong ParseUnsigned(ulong str, ulong endptr, int radix, bool wide, ulong max) {
            if (radix != 0 && (radix < 2 || radix > 36)) {
                SetErrno(EINVAL);

                if (endptr != 0)
                    WriteGuestPointer(endptr, str);

                return 0;
            }

            ParseInteger(str, radix, wide, out bool negative, out ulong magnitude, out bool overflow, out ulong end);

            if (endptr != 0)
                WriteGuestPointer(endptr, end);

            if (overflow || magnitude > max) {
                SetErrno(ERANGE);
                return max;
            }

            return negative ? unchecked(0 - magnitude) & max : magnitude;
        }

        /// <summary>
        /// The "C" locale's type flags of a char (as an unsigned char, or EOF): only ASCII has any.
        /// </summary>
        private static int CTypeFlags(int c) {
            return c >= 0 && c < 128 ? GetCharType1((char)c) & ~C1_DEFINED : 0;
        }

        /// <summary>
        /// A wide character's CT_CTYPE1 flags; 0 for WEOF.
        /// </summary>
        private static int WideCTypeFlags(uint c) {
            ushort unit = (ushort)c;
            return unit == WEOF ? 0 : GetCharType1((char)unit);
        }

        /// <summary>
        /// Counts a string's units up to a limit.
        /// </summary>
        private ulong CountUnits(ulong str, ulong max, bool wide) {
            ulong unit = wide ? 2UL : 1UL;
            ulong length = 0;

            while (length < max && ReadUnit(str + (length * unit), wide) != 0)
                length++;

            return length;
        }

        /// <summary>
        /// Copies units, then a terminator.
        /// </summary>
        private void CopyUnits(ulong destination, ulong source, ulong count, bool wide) {
            ulong unit = wide ? 2UL : 1UL;

            for (ulong i = 0; i < count; i++)
                WriteUnit(destination, i, ReadUnit(source + (i * unit), wide), wide);

            WriteUnit(destination, count, 0, wide);
        }

        /// <summary>
        /// Compares up to a number of units of two strings, as unsigned values.
        /// </summary>
        private int CompareUnits(ulong string1, ulong string2, ulong count, bool wide, bool ignoreCase) {
            ulong unit = wide ? 2UL : 1UL;

            for (ulong i = 0; i < count; i++) {
                int a = ReadUnit(string1 + (i * unit), wide);
                int b = ReadUnit(string2 + (i * unit), wide);

                if (ignoreCase) {
                    a = ToLowerC((ushort)a);
                    b = ToLowerC((ushort)b);
                }

                if (a != b)
                    return a - b;

                if (a == 0)
                    return 0;
            }

            return 0;
        }

        private int CompareIgnoringCase(ulong string1, ulong string2, ulong count, bool wide) {
            if (string1 == 0 || string2 == 0) {
                PrintfInvalidParameter();
                return int.MaxValue;
            }

            return CompareUnits(string1, string2, count, wide, ignoreCase: true);
        }

        private ulong Tokenize(ulong str, ulong delimiters, ulong context, bool wide) {
            if (context == 0 || delimiters == 0) {
                PrintfInvalidParameter();
                return 0;
            }

            ulong current = str != 0 ? str : ReadGuestPointer(context);

            if (current == 0) {
                PrintfInvalidParameter();
                return 0;
            }

            // The delimiters: at most 65536 different ones.
            ulong unit = wide ? 2UL : 1UL;
            HashSet<ushort> set = new();

            for (ulong i = 0; ; i++) {
                ushort d = ReadUnit(delimiters + (i * unit), wide);

                if (d == 0)
                    break;

                set.Add(d);
            }

            ushort c = ReadUnit(current, wide);

            while (c != 0 && set.Contains(c)) {
                current += unit;
                c = ReadUnit(current, wide);
            }

            if (c == 0) {
                WriteGuestPointer(context, current);
                return 0;
            }

            ulong token = current;

            while (c != 0 && !set.Contains(c)) {
                current += unit;
                c = ReadUnit(current, wide);
            }

            if (c != 0) {
                WriteUnit(current, 0, 0, wide);
                current += unit;
            }

            WriteGuestPointer(context, current);
            return token;
        }

        /// <summary>
        /// The secure copy and append functions: strcpy_s and strcat_s (<paramref name="count"/>
        /// null), and strncpy_s and strncat_s.
        /// </summary>
        private int SecureCopy(ulong destination, ulong size, ulong source, ulong? count, bool append, bool wide) {
            // Copying nothing to nowhere is fine.
            if (count == 0 && destination == 0 && size == 0)
                return 0;

            if (destination == 0 || size == 0) {
                PrintfInvalidParameter();
                return EINVAL;
            }

            if (count == 0 && !append) {
                WriteUnit(destination, 0, 0, wide);
                return 0;
            }

            if (source == 0 && count != 0) {
                WriteUnit(destination, 0, 0, wide);
                PrintfInvalidParameter();
                return EINVAL;
            }

            ulong start = 0;

            if (append) {
                start = CountUnits(destination, size, wide);

                // The destination isn't terminated within its size.
                if (start == size) {
                    WriteUnit(destination, 0, 0, wide);
                    PrintfInvalidParameter();
                    return EINVAL;
                }
            }

            ulong available = size - start;
            bool truncate = count == CrtTruncate;
            ulong limit = count is ulong n && !truncate ? n : ulong.MaxValue;

            // Counted only as far as could matter: one more than fits tells it doesn't.
            ulong length = source == 0 ? 0 : CountUnits(source, Math.Min(limit, truncate ? available : ulong.MaxValue), wide);

            if (length >= available) {
                if (truncate) {
                    CopyUnitsAt(destination, start, source, available - 1, wide);
                    return STRUNCATE;
                }

                WriteUnit(destination, 0, 0, wide);
                SetErrno(ERANGE);
                CrtFailFast(FAST_FAIL_INVALID_ARG);
                return ERANGE;
            }

            CopyUnitsAt(destination, start, source, length, wide);
            return 0;
        }

        /// <summary>
        /// Copies units to a destination, from an index of it on, then a terminator.
        /// </summary>
        private void CopyUnitsAt(ulong destination, ulong index, ulong source, ulong count, bool wide) {
            ulong unit = wide ? 2UL : 1UL;

            for (ulong i = 0; i < count; i++)
                WriteUnit(destination, index + i, ReadUnit(source + (i * unit), wide), wide);

            WriteUnit(destination, index + count, 0, wide);
        }
    }
}
