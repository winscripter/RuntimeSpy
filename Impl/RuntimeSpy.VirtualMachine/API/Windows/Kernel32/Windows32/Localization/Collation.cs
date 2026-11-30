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

using System.Numerics;
using System.Text;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // Culture-aware string comparison (CompareStringEx, FindNLSStringEx, sort keys).
    //
    // The VM has one collation, the same for every locale and every host. It compares in
    // levels, as Windows does:
    //   1. Base characters: case-folded and without accents, ordered by class (white space
    //      and symbols, then digits, then letters, then the rest) and then by code.
    //   2. Accents (diacritics), unless NORM_IGNORENONSPACE or LINGUISTIC_IGNOREDIACRITIC.
    //   3. Case (lowercase first), unless NORM_IGNORECASE or LINGUISTIC_IGNORECASE.
    //   4. The word-sort characters ('-', '\'' and the soft hyphen), which the other levels
    //      ignore, unless SORT_STRINGSORT makes them ordinary symbols.
    // Control characters (NUL included) are ignored, and with NORM_IGNORESYMBOLS white space,
    // punctuation and symbols too. It isn't Windows' table: strings sort the same way in
    // general, but not always, and expansions (like "æ" = "ae") aren't known.
    //
    // A sort key holds the same weights, level by level, with 0x01 between levels and 0x00
    // at the end, so that comparing two keys byte by byte agrees with CompareStringEx.
    public partial class WindowsMethods {
        // CompareStringEx results.
        private const int CSTR_LESS_THAN = 1;
        private const int CSTR_EQUAL = 2;
        private const int CSTR_GREATER_THAN = 3;

        // Comparison flags.
        private const uint NORM_IGNORECASE = 0x00000001;
        private const uint NORM_IGNORENONSPACE = 0x00000002;
        private const uint NORM_IGNORESYMBOLS = 0x00000004;
        private const uint SORT_DIGITSASNUMBERS = 0x00000008;
        private const uint LINGUISTIC_IGNORECASE = 0x00000010;
        private const uint LINGUISTIC_IGNOREDIACRITIC = 0x00000020;
        private const uint SORT_STRINGSORT = 0x00001000;
        private const uint NORM_IGNOREKANATYPE = 0x00010000;
        private const uint NORM_IGNOREWIDTH = 0x00020000;
        private const uint NORM_LINGUISTIC_CASING = 0x08000000;

        private const uint ComparisonFlags = NORM_IGNORECASE | NORM_IGNORENONSPACE | NORM_IGNORESYMBOLS | SORT_DIGITSASNUMBERS |
            LINGUISTIC_IGNORECASE | LINGUISTIC_IGNOREDIACRITIC | SORT_STRINGSORT | NORM_IGNOREKANATYPE | NORM_IGNOREWIDTH | NORM_LINGUISTIC_CASING;

        // FindNLSStringEx's flags.
        private const uint FIND_STARTSWITH = 0x00100000;
        private const uint FIND_ENDSWITH = 0x00200000;
        private const uint FIND_FROMSTART = 0x00400000;
        private const uint FIND_FROMEND = 0x00800000;

        // LCMapStringEx's sorting flags.
        private const uint LCMAP_SORTKEY = 0x00000400;
        private const uint LCMAP_SORTHANDLE = 0x20000000;

        /// <summary>
        /// The VM collation's version, for GetNLSVersionEx, and its GUID.
        /// </summary>
        private const uint CollationVersion = 0x00010000;
        private static readonly Guid CollationGuid = new("5e5a1c7e-0b1d-4c3e-9a77-52756e536f7c");

        /// <summary>
        /// The sort handle LCMapStringEx(LCMAP_SORTHANDLE) gives: there's one collation, so one handle.
        /// </summary>
        private const ulong CollationSortHandle = 0x5052;

        /// <summary>
        /// The longest strings FindNLSStringEx's value and sort keys are made from, so a program can't make the host allocate without bound.
        /// </summary>
        private const int MaxCollationChars = 1 << 20;

        /// <summary>
        /// Compares two strings, culture-aware (see the class remarks for the VM's collation).
        /// </summary>
        /// <param name="lpLocaleName">The locale, or NULL for the user's: en-US, en or the invariant locale. They all sort alike.</param>
        /// <param name="dwCmpFlags">NORM_* and LINGUISTIC_* flags, SORT_STRINGSORT and the like.</param>
        /// <param name="lpString1">The first string.</param>
        /// <param name="cchCount1">Its length, or -1 if it's terminated.</param>
        /// <param name="lpString2">The second string.</param>
        /// <param name="cchCount2">Its length, or -1 if it's terminated.</param>
        /// <param name="lpVersionInformation">Must be NULL.</param>
        /// <param name="lpReserved">Must be NULL.</param>
        /// <param name="lParam">A sort handle, or 0; there's one collation, so it changes nothing.</param>
        /// <returns>CSTR_LESS_THAN (1), CSTR_EQUAL (2) or CSTR_GREATER_THAN (3); 0 with ERROR_INVALID_FLAGS or ERROR_INVALID_PARAMETER.</returns>
        /// <exception cref="VMAccessViolationException">A string isn't readable; on Windows the program would crash too.</exception>
        public int CompareStringEx(ulong lpLocaleName, uint dwCmpFlags, ulong lpString1, int cchCount1, ulong lpString2, int cchCount2,
            ulong lpVersionInformation, ulong lpReserved, ulong lParam) {
            if ((dwCmpFlags & ~ComparisonFlags) != 0) {
                SetLastError(ERROR_INVALID_FLAGS);
                return 0;
            }

            if (!IsKnownLocale(lpLocaleName) || lpVersionInformation != 0 || lpReserved != 0 ||
                lpString1 == 0 || lpString2 == 0 || cchCount1 < -1 || cchCount2 < -1) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            int order = CompareCollated(lpString1, cchCount1, lpString2, cchCount2, dwCmpFlags);
            return order < 0 ? CSTR_LESS_THAN : order > 0 ? CSTR_GREATER_THAN : CSTR_EQUAL;
        }

        /// <summary>
        /// Compares two strings code unit by code unit, as String.CompareOrdinal does.
        /// </summary>
        /// <param name="lpString1">The first string.</param>
        /// <param name="cchCount1">Its length, or -1 if it's terminated.</param>
        /// <param name="lpString2">The second string.</param>
        /// <param name="cchCount2">Its length, or -1 if it's terminated.</param>
        /// <param name="bIgnoreCase">Whether to compare uppercased (with the invariant casing).</param>
        /// <returns>CSTR_LESS_THAN, CSTR_EQUAL or CSTR_GREATER_THAN; 0 with ERROR_INVALID_PARAMETER.</returns>
        /// <exception cref="VMAccessViolationException">A string isn't readable; on Windows the program would crash too.</exception>
        public int CompareStringOrdinal(ulong lpString1, int cchCount1, ulong lpString2, int cchCount2, bool bIgnoreCase) {
            if (lpString1 == 0 || lpString2 == 0 || cchCount1 < -1 || cchCount2 < -1) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            using IEnumerator<char> a = ReadCollationText(lpString1, cchCount1).GetEnumerator();
            using IEnumerator<char> b = ReadCollationText(lpString2, cchCount2).GetEnumerator();

            while (true) {
                bool hasA = a.MoveNext(), hasB = b.MoveNext();

                if (!hasA || !hasB)
                    return hasA == hasB ? CSTR_EQUAL : hasA ? CSTR_GREATER_THAN : CSTR_LESS_THAN;

                char x = bIgnoreCase ? char.ToUpperInvariant(a.Current) : a.Current;
                char y = bIgnoreCase ? char.ToUpperInvariant(b.Current) : b.Current;

                if (x != y)
                    return x < y ? CSTR_LESS_THAN : CSTR_GREATER_THAN;
            }
        }

        /// <summary>
        /// Finds a string in another, culture-aware: characters match if they're equal at the
        /// levels the flags compare (see the class remarks).
        /// </summary>
        /// <param name="lpLocaleName">The locale, or NULL for the user's.</param>
        /// <param name="dwFindNLSStringFlags">FIND_STARTSWITH, FIND_ENDSWITH, FIND_FROMSTART (the default) or FIND_FROMEND, with comparison flags.</param>
        /// <param name="lpStringSource">The string to search.</param>
        /// <param name="cchSource">Its length, or -1 if it's terminated.</param>
        /// <param name="lpStringValue">The string to find.</param>
        /// <param name="cchValue">Its length, or -1 if it's terminated.</param>
        /// <param name="pcchFound">Receives the length matched, or NULL.</param>
        /// <param name="lpVersionInformation">Must be NULL.</param>
        /// <param name="lpReserved">Must be NULL.</param>
        /// <param name="sortHandle">A sort handle, or 0; it changes nothing.</param>
        /// <returns>The index where it was found, or -1 if it wasn't (the last error is ERROR_SUCCESS then); -1 with ERROR_INVALID_FLAGS or ERROR_INVALID_PARAMETER.</returns>
        /// <exception cref="VMAccessViolationException">A string isn't readable; on Windows the program would crash too.</exception>
        public int FindNLSStringEx(ulong lpLocaleName, uint dwFindNLSStringFlags, ulong lpStringSource, int cchSource, ulong lpStringValue, int cchValue,
            ulong pcchFound, ulong lpVersionInformation, ulong lpReserved, ulong sortHandle) {
            uint findFlags = dwFindNLSStringFlags & (FIND_STARTSWITH | FIND_ENDSWITH | FIND_FROMSTART | FIND_FROMEND);
            uint compareFlags = dwFindNLSStringFlags & ~findFlags;

            if ((compareFlags & ~ComparisonFlags) != 0 || BitOperations.PopCount(findFlags) > 1) {
                SetLastError(ERROR_INVALID_FLAGS);
                return -1;
            }

            if (!IsKnownLocale(lpLocaleName) || lpVersionInformation != 0 || lpReserved != 0 ||
                lpStringSource == 0 || lpStringValue == 0 || cchSource < -1 || cchValue < -1) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return -1;
            }

            string? source = ReadCollationString(lpStringSource, cchSource);
            string? value = ReadCollationString(lpStringValue, cchValue);

            if (source is null || value is null) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return -1;
            }

            int last = source.Length - value.Length;
            int index = -1;

            if (last >= 0) {
                switch (findFlags) {
                    case FIND_STARTSWITH:
                        index = MatchesAt(source, 0, value, compareFlags) ? 0 : -1;
                        break;
                    case FIND_ENDSWITH:
                        index = MatchesAt(source, last, value, compareFlags) ? last : -1;
                        break;
                    case FIND_FROMEND:
                        for (int i = last; i >= 0 && index < 0; i--)
                            index = MatchesAt(source, i, value, compareFlags) ? i : -1;
                        break;
                    default:
                        for (int i = 0; i <= last && index < 0; i++)
                            index = MatchesAt(source, i, value, compareFlags) ? i : -1;
                        break;
                }
            }

            if (index >= 0 && pcchFound != 0)
                memory.TryWriteUInt32(pcchFound, (uint)value.Length);

            SetLastError(ERROR_SUCCESS);
            return index;
        }

        /// <summary>
        /// LCMapStringEx(LCMAP_SORTHANDLE): writes the sort handle, which is pointer-sized.
        /// </summary>
        /// <returns>The handle's size, or 0 with ERROR_INSUFFICIENT_BUFFER or ERROR_NOACCESS.</returns>
        private int WriteSortHandle(ulong destination, int destinationSize) {
            if (destination == 0 || destinationSize < pointerSize) {
                SetLastError(ERROR_INSUFFICIENT_BUFFER);
                return 0;
            }

            if (!memory.TryWritePointer(destination, CollationSortHandle, pointerSize)) {
                SetLastError(ERROR_NOACCESS);
                return 0;
            }

            return pointerSize;
        }

        /// <summary>
        /// LCMapStringEx(LCMAP_SORTKEY): writes a string's sort key.
        /// </summary>
        /// <param name="source">The string.</param>
        /// <param name="sourceLength">Its length, or -1 if it's terminated.</param>
        /// <param name="flags">The comparison flags.</param>
        /// <param name="destination">Receives the key's bytes.</param>
        /// <param name="destinationSize">The buffer's size in bytes, or 0 to ask for the size.</param>
        /// <returns>The key's size in bytes, or 0 with ERROR_INSUFFICIENT_BUFFER, ERROR_INVALID_PARAMETER (too long) or ERROR_NOACCESS.</returns>
        private int WriteSortKey(ulong source, int sourceLength, uint flags, ulong destination, int destinationSize) {
            string? text = ReadCollationString(source, sourceLength);

            if (text is null) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            List<CollationElement> elements = new();

            foreach (char c in text) {
                if (TryGetCollationElement(c, flags, out CollationElement element))
                    elements.Add(element);
            }

            List<byte> key = new();

            foreach (CollationElement e in elements) {
                if (!e.Special) {
                    key.Add((byte)(e.Class + 2));
                    key.Add((byte)(e.Primary >> 8));
                    key.Add((byte)e.Primary);
                }
            }

            key.Add(1);

            if (!IgnoresDiacritics(flags)) {
                foreach (CollationElement e in elements) {
                    if (!e.Special) {
                        key.Add((byte)((e.Diacritic >> 8) + 2));
                        key.Add((byte)e.Diacritic);
                    }
                }
            }

            key.Add(1);

            if (!IgnoresCase(flags)) {
                foreach (CollationElement e in elements) {
                    if (!e.Special)
                        key.Add((byte)(e.Case + 2));
                }
            }

            key.Add(1);

            foreach (CollationElement e in elements) {
                if (e.Special) {
                    key.Add((byte)((e.Primary >> 8) + 2));
                    key.Add((byte)e.Primary);
                }
            }

            key.Add(0);

            if (destinationSize == 0)
                return key.Count;

            if (destinationSize < key.Count) {
                SetLastError(ERROR_INSUFFICIENT_BUFFER);
                return 0;
            }

            if (!memory.TryWrite(destination, key.ToArray())) {
                SetLastError(ERROR_NOACCESS);
                return 0;
            }

            return key.Count;
        }

        /// <summary>
        /// Compares two strings in guest memory level by level, reading them again for each level.
        /// </summary>
        /// <returns>Below 0, 0 or above 0.</returns>
        private int CompareCollated(ulong string1, int count1, ulong string2, int count2, uint flags) {
            int order = CompareLevel(string1, count1, string2, count2, flags, special: false, e => (e.Class << 16) | e.Primary);

            if (order == 0 && !IgnoresDiacritics(flags))
                order = CompareLevel(string1, count1, string2, count2, flags, special: false, e => e.Diacritic);

            if (order == 0 && !IgnoresCase(flags))
                order = CompareLevel(string1, count1, string2, count2, flags, special: false, e => e.Case);

            if (order == 0)
                order = CompareLevel(string1, count1, string2, count2, flags, special: true, e => e.Primary);

            return order;
        }

        /// <summary>
        /// Compares the weights of one level: the elements that aren't (or, for the last level, are) special.
        /// </summary>
        private int CompareLevel(ulong string1, int count1, ulong string2, int count2, uint flags, bool special, Func<CollationElement, int> weight) {
            using IEnumerator<CollationElement> a = ReadCollationElements(string1, count1, flags, special).GetEnumerator();
            using IEnumerator<CollationElement> b = ReadCollationElements(string2, count2, flags, special).GetEnumerator();

            while (true) {
                bool hasA = a.MoveNext(), hasB = b.MoveNext();

                if (!hasA || !hasB)
                    return hasA == hasB ? 0 : hasA ? 1 : -1;

                int difference = weight(a.Current) - weight(b.Current);

                if (difference != 0)
                    return difference;
            }
        }

        /// <summary>
        /// Whether two characters match at the levels the flags compare, for FindNLSStringEx.
        /// </summary>
        private static bool MatchesAt(string source, int index, string value, uint flags) {
            for (int i = 0; i < value.Length; i++) {
                char x = source[index + i], y = value[i];

                if (x == y)
                    continue;

                bool hasX = TryGetCollationElement(x, flags, out CollationElement a);
                bool hasY = TryGetCollationElement(y, flags, out CollationElement b);

                if (!hasX || !hasY || a.Class != b.Class || a.Primary != b.Primary || a.Special != b.Special ||
                    (!IgnoresDiacritics(flags) && a.Diacritic != b.Diacritic) || (!IgnoresCase(flags) && a.Case != b.Case))
                    return false;
            }

            return true;
        }

        private IEnumerable<CollationElement> ReadCollationElements(ulong address, int count, uint flags, bool special) {
            foreach (char c in ReadCollationText(address, count)) {
                if (TryGetCollationElement(c, flags, out CollationElement element) && element.Special == special)
                    yield return element;
            }
        }

        /// <summary>
        /// A string's characters, read from guest memory in chunks (a terminated one up to its terminator, which isn't returned).
        /// </summary>
        private IEnumerable<char> ReadCollationText(ulong address, int count) {
            GuestTextReader reader = new(memory, address, count, 2);

            for (int read = reader.Read(out byte[] chunk); read > 0; read = reader.Read(out chunk)) {
                for (int i = 0; i + 1 < read; i += 2) {
                    char c = (char)(chunk[i] | (chunk[i + 1] << 8));

                    if (count == -1 && c == '\0')
                        yield break;

                    yield return c;
                }
            }
        }

        /// <summary>
        /// A string, read whole, for searching and sort keys; null if it's longer than MaxCollationChars.
        /// </summary>
        private string? ReadCollationString(ulong address, int count) {
            StringBuilder text = new();

            foreach (char c in ReadCollationText(address, count)) {
                if (text.Length >= MaxCollationChars)
                    return null;

                text.Append(c);
            }

            return text.ToString();
        }

        private static bool IgnoresCase(uint flags) => (flags & (NORM_IGNORECASE | LINGUISTIC_IGNORECASE)) != 0;

        private static bool IgnoresDiacritics(uint flags) => (flags & (NORM_IGNORENONSPACE | LINGUISTIC_IGNOREDIACRITIC)) != 0;

        /// <summary>
        /// A character's weights, or false if the comparison ignores it.
        /// </summary>
        private static bool TryGetCollationElement(char c, uint flags, out CollationElement element) {
            element = default;
            System.Globalization.UnicodeCategory category = char.GetUnicodeCategory(c);

            // Control characters (NUL among them) are always ignored.
            if (category == System.Globalization.UnicodeCategory.Control)
                return false;

            bool symbol = char.IsWhiteSpace(c) || char.IsPunctuation(c) || char.IsSymbol(c);

            if ((flags & NORM_IGNORESYMBOLS) != 0 && symbol)
                return false;

            // A combining mark on its own.
            if (category == System.Globalization.UnicodeCategory.NonSpacingMark) {
                if (IgnoresDiacritics(flags))
                    return false;

                element = new CollationElement(0, 0, c, 0, special: false);
                return true;
            }

            // Word sort: these only count once everything else is equal.
            if ((flags & SORT_STRINGSORT) == 0 && c is '-' or '\'' or '­') {
                element = new CollationElement(0, c, 0, 0, special: true);
                return true;
            }

            // A precomposed accented letter: its base letter, and the accent.
            char baseChar = c;
            char diacritic = '\0';

            if (c > 0x7F && !char.IsSurrogate(c)) {
                string decomposed = c.ToString().Normalize(NormalizationForm.FormD);

                if (decomposed.Length > 1 && decomposed[0] != c) {
                    baseChar = decomposed[0];
                    diacritic = decomposed[1];
                }
            }

            char lower = char.ToLowerInvariant(baseChar);
            byte charClass = symbol ? (byte)0 : char.IsDigit(baseChar) ? (byte)1 : char.IsLetter(baseChar) ? (byte)2 : (byte)3;

            element = new CollationElement(charClass, lower, diacritic, lower != baseChar ? (byte)1 : (byte)0, special: false);
            return true;
        }

        /// <summary>
        /// A character's weights at each level.
        /// </summary>
        private readonly struct CollationElement {
            /// <summary>
            /// 0 for white space and symbols, 1 digits, 2 letters, 3 the rest.
            /// </summary>
            public readonly byte Class;

            /// <summary>
            /// The case-folded base character.
            /// </summary>
            public readonly ushort Primary;

            /// <summary>
            /// The accent (a combining mark), or 0.
            /// </summary>
            public readonly ushort Diacritic;

            /// <summary>
            /// 1 for an uppercase letter, else 0.
            /// </summary>
            public readonly byte Case;

            /// <summary>
            /// Whether it's a word-sort character, which only the last level compares.
            /// </summary>
            public readonly bool Special;

            public CollationElement(byte charClass, ushort primary, ushort diacritic, byte caseWeight, bool special) {
                Class = charClass;
                Primary = primary;
                Diacritic = diacritic;
                Case = caseWeight;
                Special = special;
            }
        }
    }
}
