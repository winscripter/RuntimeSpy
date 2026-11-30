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
//  Implementation of api-ms-win-crt-locale-l1-1-0.dll
//

// Almost all CRT methods aren't PascalCase, but casing must match with
// the generated ABI code.
#pragma warning disable IDE1006 // Naming rule violation

using RuntimeSpy.VirtualMachine.Memory;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // C runtime locales. Only the "C" locale exists.
    //
    // A _locale_t is laid out as the UCRT's headers expect, since their inline functions
    // (such as _isdigit_l) read it: __crt_locale_pointers { locinfo, mbcinfo }, where
    // locinfo starts with __crt_locale_data_public { _locale_pctype, _locale_mb_cur_max,
    // _locale_lc_codepage }. The rest of both structures is zeros. _locale_pctype points
    // into the C locale's character type table, which has room before it so that EOF (-1)
    // and other negative chars can index it, as the UCRT's does.
    public partial class WindowsMethods {
        // Locale categories.
        private const int LC_ALL = 0;
        private const int LC_MAX = 5;

        /// <summary>
        /// The size of each _locale_t block: the two pointers, then locinfo, then mbcinfo.
        /// </summary>
        private const ulong CrtLocaleSize = 0x400;
        private const ulong CrtLocaleDataOffset = 0x10;
        private const ulong CrtMultibyteDataOffset = 0x200;

        /// <summary>
        /// The character type table: 384 entries, for chars -128 to 255.
        /// </summary>
        private const int CTypeTableEntries = 384;
        private const int CTypeTableNegativeEntries = 128;

        /// <summary>
        /// The _locale_t blocks _create_locale made.
        /// </summary>
        private readonly HashSet<ulong> crtLocales = new();

        /// <summary>
        /// The "C" locale's character type table; 0 until first needed.
        /// </summary>
        private ulong cTypeTable;

        /// <summary>
        /// Creates a locale object.
        /// </summary>
        /// <param name="category">LC_ALL (0) to LC_TIME (5).</param>
        /// <param name="locale">The locale's name; only "C" exists.</param>
        /// <returns>The locale, for the _l functions and _free_locale; NULL for another name or category, or without memory.</returns>
        /// <exception cref="VMAccessViolationException">The name isn't readable; on Windows the program would crash too.</exception>
        public ulong _create_locale(int category, ulong locale) {
            if (category < LC_ALL || category > LC_MAX || locale == 0)
                return 0;

            GuestStringStatus status = memory.TryReadAnsiString(locale, 64, out string? name);

            // A name too long to be "C" isn't it.
            if (status == GuestStringStatus.TooLong)
                return 0;

            if (status != GuestStringStatus.Ok)
                throw new VMAccessViolationException(locale, Memory.MemoryAccessKind.Read);

            if (name != "C")
                return 0;

            ulong table = GetCTypeTable();

            if (table == 0 || !heaps.TryAllocate(processHeap, CrtLocaleSize, zero: true, out ulong block)) {
                SetErrno(ENOMEM);
                return 0;
            }

            ulong data = block + CrtLocaleDataOffset;
            memory.TryWritePointer(block, data, pointerSize);
            memory.TryWritePointer(block + (ulong)pointerSize, block + CrtMultibyteDataOffset, pointerSize);

            // __crt_locale_data_public: the pctype pointer, mb_cur_max 1, code page 0 (none, for "C").
            memory.TryWritePointer(data, table + (CTypeTableNegativeEntries * 2), pointerSize);
            memory.TryWriteUInt32(data + (ulong)pointerSize, 1);
            memory.TryWriteUInt32(data + (ulong)pointerSize + 4, 0);

            crtLocales.Add(block);
            return block;
        }

        /// <summary>
        /// Frees a locale object _create_locale made. NULL, or anything else, is ignored.
        /// </summary>
        /// <param name="plocinfo">The locale.</param>
        public void _free_locale(ulong plocinfo) {
            if (crtLocales.Remove(plocinfo))
                heaps.TryFree(processHeap, plocinfo);
        }

        /// <summary>
        /// Sets or asks the program's locale. Only "C" exists; "" (the user's default) is
        /// "C" too, since the VM's C runtime has no other.
        /// </summary>
        /// <param name="category">LC_ALL (0) to LC_TIME (5).</param>
        /// <param name="locale">"C" or "" to set it, or NULL to ask.</param>
        /// <returns>The locale's name, "C"; or NULL for another locale, which is left unchanged. Another category fails fast.</returns>
        /// <exception cref="VMAccessViolationException">The name isn't readable; on Windows the program would crash too.</exception>
        public ulong setlocale(int category, ulong locale) {
            if (category < LC_ALL || category > LC_MAX) {
                PrintfInvalidParameter();
                return 0;
            }

            if (!TryGetCLocaleData(out ulong data))
                return 0;

            if (locale != 0) {
                GuestStringStatus status = memory.TryReadAnsiString(locale, 256, out string? name);

                if (status == GuestStringStatus.TooLong)
                    return 0;

                if (status != GuestStringStatus.Ok)
                    throw new VMAccessViolationException(locale, MemoryAccessKind.Read);

                if (name is not ("C" or ""))
                    return 0;
            }

            return data + CLocaleNameOffset;
        }

        /// <summary>
        /// Gets the locale's number and currency formatting: the "C" locale's, with "." as
        /// the decimal point, empty strings for the rest, and CHAR_MAX for the numbers.
        /// </summary>
        /// <returns>The struct lconv, or NULL without memory for it.</returns>
        public ulong localeconv() {
            return TryGetCLocaleData(out ulong data) ? data + CLocaleConvOffset : 0;
        }

        /// <summary>
        /// Gets the character type table that the is* functions and macros index.
        /// </summary>
        /// <returns>The "C" locale's table (entry 0), which also has entries for -128 to -1; or NULL without memory for it.</returns>
        public ulong __pctype_func() {
            ulong table = GetCTypeTable();
            return table == 0 ? 0 : table + (CTypeTableNegativeEntries * 2);
        }

        /// <summary>
        /// Gets the locale's code page.
        /// </summary>
        /// <returns>0: the "C" locale has none.</returns>
        public uint ___lc_codepage_func() {
            return 0;
        }

        /// <summary>
        /// Gets the most bytes a character takes in the locale.
        /// </summary>
        /// <returns>1, as in the "C" locale.</returns>
        public int ___mb_cur_max_func() {
            return 1;
        }

        /// <summary>
        /// Gets the locale's names, one per category.
        /// </summary>
        /// <returns>An array of six wchar_t*, all NULL, as for the "C" locale; or NULL without memory for it.</returns>
        public ulong ___lc_locale_name_func() {
            return TryGetCLocaleData(out ulong data) ? data + CLocaleNamesOffset : 0;
        }

        /// <summary>
        /// Locks the locale against changes by other threads. Each call runs on its own, so
        /// there's nothing to lock.
        /// </summary>
        public void _lock_locales() {
        }

        /// <summary>
        /// Unlocks what _lock_locales locked: nothing.
        /// </summary>
        public void _unlock_locales() {
        }

        // The "C" locale's data block: its name, the strings its lconv points to, the lconv,
        // and the locale names array.
        private const ulong CLocaleNameOffset = 0;      // "C"
        private const ulong CLocaleDotOffset = 8;       // "."
        private const ulong CLocaleEmptyOffset = 10;    // ""
        private const ulong CLocaleWideDotOffset = 16;  // L"."
        private const ulong CLocaleWideEmptyOffset = 20; // L""
        private const ulong CLocaleConvOffset = 32;     // struct lconv, at most 152 bytes
        private const ulong CLocaleNamesOffset = 192;   // wchar_t* [6]
        private const ulong CLocaleDataSize = 256;

        /// <summary>
        /// The "C" locale's data block; 0 until first needed.
        /// </summary>
        private ulong cLocaleData;

        /// <summary>
        /// The "C" locale's data block, made the first time.
        /// </summary>
        private bool TryGetCLocaleData(out ulong data) {
            data = cLocaleData;

            if (data != 0)
                return true;

            if (!heaps.TryAllocate(processHeap, CLocaleDataSize, zero: true, out data))
                return false;

            WriteByte(data + CLocaleNameOffset, (byte)'C');
            WriteByte(data + CLocaleDotOffset, (byte)'.');
            WriteWideChar(data + CLocaleWideDotOffset, '.');

            // struct lconv: ten char*, eight chars, then eight wchar_t*. Only the decimal
            // points aren't empty.
            ulong size = (ulong)pointerSize;
            ulong conv = data + CLocaleConvOffset;

            for (ulong i = 0; i < 10; i++)
                WriteGuestPointer(conv + (i * size), data + (i == 0 ? CLocaleDotOffset : CLocaleEmptyOffset));

            for (ulong i = 0; i < 8; i++)
                WriteByte(conv + (10 * size) + i, 127); // CHAR_MAX: not available.

            ulong wide = conv + (10 * size) + 8;

            for (ulong i = 0; i < 8; i++)
                WriteGuestPointer(wide + (i * size), data + (i == 0 ? CLocaleWideDotOffset : CLocaleWideEmptyOffset));

            // The names array stays all NULL.
            cLocaleData = data;
            return true;
        }

        /// <summary>
        /// The "C" locale's character type table, made the first time: _UPPER, _LOWER,
        /// _DIGIT, _SPACE, _PUNCT, _CONTROL, _BLANK, _HEX and _ALPHA flags (the CT_CTYPE1
        /// bits) for chars 0 to 127, and 0 for the others.
        /// </summary>
        /// <returns>The table's start (entry -128), or 0 without memory.</returns>
        private ulong GetCTypeTable() {
            if (cTypeTable != 0)
                return cTypeTable;

            if (!heaps.TryAllocate(processHeap, CTypeTableEntries * 2, zero: true, out ulong table))
                return 0;

            for (int c = 0; c < 128; c++) {
                ushort flags = (ushort)(GetCharType1((char)c) & ~C1_DEFINED);
                WriteWideChar(table + (ulong)((CTypeTableNegativeEntries + c) * 2), flags);
            }

            cTypeTable = table;
            return table;
        }
    }
}
