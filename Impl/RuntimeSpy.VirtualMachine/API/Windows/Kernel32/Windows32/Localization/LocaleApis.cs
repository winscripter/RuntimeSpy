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
using System.Buffers.Binary;
using System.Text;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // The VM's locale is en-US, for the user and the system; never the host's. Two
    // locales exist: en-US and the invariant locale (""), each with the most common
    // LOCALE_* fields. Names match case-insensitively.
    public partial class WindowsMethods {
        private const uint ERROR_INVALID_FLAGS = 1004;

        /// <summary>
        /// LOCALE_NAME_MAX_LENGTH, terminator included.
        /// </summary>
        private const int LocaleNameMaxLength = 85;

        private const string UserDefaultLocale = "en-US";
        private const string SystemDefaultLocaleAlias = "!x-sys-default-locale";

        // LCTYPE flags.
        private const uint LOCALE_NOUSEROVERRIDE = 0x80000000;
        private const uint LOCALE_USE_CP_ACP = 0x40000000;
        private const uint LOCALE_RETURN_NUMBER = 0x20000000;

        /// <summary>
        /// The fields of each locale: LCTYPE, its text, and its number for
        /// LOCALE_RETURN_NUMBER (null for text-only fields). The values are Windows' own
        /// for these locales. "en" is the neutral English locale, en-US's parent.
        /// </summary>
        private static readonly Dictionary<string, Dictionary<uint, (string Text, uint? Number)>> Locales = BuildLocales();

        private static Dictionary<string, Dictionary<uint, (string Text, uint? Number)>> BuildLocales() {
            Dictionary<uint, (string Text, uint? Number)> enUS = new() {
                [0x0001] = ("0409", 0x0409u),                    // LOCALE_ILANGUAGE
                [0x0002] = ("English (United States)", null),   // LOCALE_SLOCALIZEDDISPLAYNAME
                [0x0003] = ("ENU", null),                       // LOCALE_SABBREVLANGNAME
                [0x0004] = ("English", null),                   // LOCALE_SNATIVELANGNAME
                [0x0006] = ("United States", null),             // LOCALE_SLOCALIZEDCOUNTRYNAME
                [0x0007] = ("USA", null),                       // LOCALE_SABBREVCTRYNAME
                [0x0008] = ("United States", null),             // LOCALE_SNATIVECTRYNAME
                [0x000B] = ("437", 437u),                        // LOCALE_IDEFAULTCODEPAGE
                [0x000C] = (",", null),                         // LOCALE_SLIST
                [0x000D] = ("1", 1u),                            // LOCALE_IMEASURE: U.S.
                [0x000E] = (".", null),                         // LOCALE_SDECIMAL
                [0x000F] = (",", null),                         // LOCALE_STHOUSAND
                [0x0010] = ("3;0", null),                       // LOCALE_SGROUPING
                [0x0011] = ("2", 2u),                            // LOCALE_IDIGITS
                [0x0012] = ("1", 1u),                            // LOCALE_ILZERO
                [0x0013] = ("0123456789", null),                // LOCALE_SNATIVEDIGITS
                [0x0014] = ("$", null),                         // LOCALE_SCURRENCY
                [0x0015] = ("USD", null),                       // LOCALE_SINTLSYMBOL
                [0x0016] = (".", null),                         // LOCALE_SMONDECIMALSEP
                [0x0017] = (",", null),                         // LOCALE_SMONTHOUSANDSEP
                [0x0018] = ("3;0", null),                       // LOCALE_SMONGROUPING
                [0x0019] = ("2", 2u),                            // LOCALE_ICURRDIGITS
                [0x001B] = ("0", 0u),                            // LOCALE_ICURRENCY: $1.1
                [0x001C] = ("0", 0u),                            // LOCALE_INEGCURR: ($1.1)
                [0x001D] = ("/", null),                         // LOCALE_SDATE
                [0x001E] = (":", null),                         // LOCALE_STIME
                [0x001F] = ("M/d/yyyy", null),                  // LOCALE_SSHORTDATE
                [0x0020] = ("dddd, MMMM d, yyyy", null),        // LOCALE_SLONGDATE
                [0x0028] = ("AM", null),                        // LOCALE_S1159
                [0x0029] = ("PM", null),                        // LOCALE_S2359
                [0x0050] = ("", null),                          // LOCALE_SPOSITIVESIGN
                [0x0051] = ("-", null),                         // LOCALE_SNEGATIVESIGN
                [0x0059] = ("en", null),                        // LOCALE_SISO639LANGNAME
                [0x005A] = ("US", null),                        // LOCALE_SISO3166CTRYNAME
                [0x005B] = ("244", 244u),                        // LOCALE_IGEOID: United States
                [0x005C] = ("en-US", null),                     // LOCALE_SNAME
                [0x0067] = ("eng", null),                       // LOCALE_SISO639LANGNAME2
                [0x0068] = ("USA", null),                       // LOCALE_SISO3166CTRYNAME2
                [0x0069] = ("NaN", null),                       // LOCALE_SNAN
                [0x006A] = ("\u221E", null),                    // LOCALE_SPOSINFINITY
                [0x006B] = ("-\u221E", null),                   // LOCALE_SNEGINFINITY
                [0x006C] = ("Latn;", null),                     // LOCALE_SSCRIPTS
                [0x006D] = ("en", null),                        // LOCALE_SPARENT
                [0x006E] = ("en-US", null),                     // LOCALE_SCONSOLEFALLBACKNAME
                [0x006F] = ("English", null),                   // LOCALE_SLOCALIZEDLANGUAGENAME
                [0x0070] = ("0", 0u),                            // LOCALE_IREADINGLAYOUT: left to right
                [0x0071] = ("0", 0u),                            // LOCALE_INEUTRAL: specific
                [0x0072] = ("English (United States)", null),   // LOCALE_SENGLISHDISPLAYNAME
                [0x0073] = ("English (United States)", null),   // LOCALE_SNATIVEDISPLAYNAME
                [0x0074] = ("1", 1u),                            // LOCALE_INEGATIVEPERCENT: -n%
                [0x0075] = ("1", 1u),                            // LOCALE_IPOSITIVEPERCENT: n%
                [0x0076] = ("%", null),                         // LOCALE_SPERCENT
                [0x0077] = ("\u2030", null),                    // LOCALE_SPERMILLE
                [0x0078] = ("MMMM d", null),                    // LOCALE_SMONTHDAY
                [0x0079] = ("h:mm tt", null),                   // LOCALE_SSHORTTIME
                [0x1001] = ("English", null),                   // LOCALE_SENGLISHLANGUAGENAME
                [0x1002] = ("United States", null),             // LOCALE_SENGLISHCOUNTRYNAME
                [0x1003] = ("h:mm:ss tt", null),                // LOCALE_STIMEFORMAT
                [0x1004] = ("1252", 1252u),                      // LOCALE_IDEFAULTANSICODEPAGE
                [0x1006] = ("MMMM yyyy", null),                 // LOCALE_SYEARMONTH
                [0x1007] = ("US Dollar", null),                 // LOCALE_SENGCURRNAME
                [0x1008] = ("US Dollar", null),                 // LOCALE_SNATIVECURRNAME
                [0x1009] = ("1", 1u),                            // LOCALE_ICALENDARTYPE: Gregorian
                [0x100A] = ("1", 1u),                            // LOCALE_IPAPERSIZE: letter
                [0x100B] = ("0", 0u),                            // LOCALE_IOPTIONALCALENDAR: none
                [0x100C] = ("6", 6u),                            // LOCALE_IFIRSTDAYOFWEEK: Sunday
                [0x100D] = ("0", 0u),                            // LOCALE_IFIRSTWEEKOFYEAR: the week of January 1
                [0x1010] = ("1", 1u),                            // LOCALE_INEGNUMBER: -1.1
                [0x1011] = ("10000", 10000u),                    // LOCALE_IDEFAULTMACCODEPAGE
                [0x1012] = ("037", 37u),                         // LOCALE_IDEFAULTEBCDICCODEPAGE
                [0x1014] = ("1", 1u),                            // LOCALE_IDIGITSUBSTITUTION: none
            };

            // The neutral English locale: en-US's data, but its own names, and neutral.
            Dictionary<uint, (string Text, uint? Number)> en = new(enUS) {
                [0x0001] = ("0009", 0x0009u),
                [0x0002] = ("English", null),
                [0x005C] = ("en", null),
                [0x006D] = ("", null),
                [0x006E] = ("en", null),
                [0x0071] = ("1", 1u),
                [0x0072] = ("English", null),
                [0x0073] = ("English", null),
            };

            Dictionary<uint, (string Text, uint? Number)> invariant = new(enUS) {
                [0x0001] = ("007f", 0x007Fu),
                [0x0002] = ("Invariant Language (Invariant Country)", null),
                [0x0003] = ("IVL", null),
                [0x0004] = ("Invariant Language", null),
                [0x0006] = ("Invariant Country", null),
                [0x0007] = ("IVC", null),
                [0x0008] = ("Invariant Country", null),
                [0x000D] = ("0", 0u),                            // Metric.
                [0x0014] = ("\u00A4", null),                    // The currency sign.
                [0x0015] = ("XDR", null),
                [0x001C] = ("0", 0u),
                [0x001F] = ("MM/dd/yyyy", null),
                [0x0020] = ("dddd, dd MMMM yyyy", null),
                [0x0050] = ("+", null),
                [0x0059] = ("iv", null),
                [0x005A] = ("IV", null),
                [0x005B] = ("244", 244u),
                [0x005C] = ("", null),
                [0x0067] = ("ivl", null),
                [0x0068] = ("ivc", null),
                [0x006A] = ("Infinity", null),
                [0x006B] = ("-Infinity", null),
                [0x006D] = ("", null),
                [0x006E] = ("", null),
                [0x006F] = ("Invariant Language", null),
                [0x0071] = ("0", 0u),
                [0x0072] = ("Invariant Language (Invariant Country)", null),
                [0x0073] = ("Invariant Language (Invariant Country)", null),
                [0x0074] = ("0", 0u),                            // -n %
                [0x0075] = ("0", 0u),                            // n %
                [0x0077] = ("\u2030", null),
                [0x0078] = ("MMMM dd", null),
                [0x0079] = ("HH:mm", null),
                [0x1001] = ("Invariant Language", null),
                [0x1002] = ("Invariant Country", null),
                [0x1003] = ("HH:mm:ss", null),
                [0x1006] = ("yyyy MMMM", null),
                [0x1007] = ("International Monetary Fund", null),
                [0x1008] = ("International Monetary Fund", null),
                [0x100A] = ("9", 9u),                            // A4.
                [0x100C] = ("0", 0u),                            // Monday.
            };

            return new(StringComparer.OrdinalIgnoreCase) {
                [UserDefaultLocale] = enUS,
                ["en"] = en,
                [""] = invariant,
            };
        }

        /// <summary>
        /// The LCID of each locale.
        /// </summary>
        private static readonly Dictionary<string, uint> LocaleIds = new(StringComparer.OrdinalIgnoreCase) {
            [UserDefaultLocale] = 0x0409,
            ["en"] = 0x0009,
            [""] = 0x007F,
        };

        /// <summary>
        /// Gets the user's default locale name.
        /// </summary>
        /// <param name="lpLocaleName">Receives the name: en-US.</param>
        /// <param name="cchLocaleName">The buffer's size in characters.</param>
        /// <returns>
        /// The characters written, terminator included; 0 with ERROR_INSUFFICIENT_BUFFER if
        /// it doesn't fit. Unlike GetLocaleInfoEx, a size of 0 doesn't ask for the size.
        /// </returns>
        public int GetUserDefaultLocaleName(ulong lpLocaleName, int cchLocaleName) {
            if (cchLocaleName < UserDefaultLocale.Length + 1) {
                SetLastError(ERROR_INSUFFICIENT_BUFFER);
                return 0;
            }

            return WriteLocaleString(UserDefaultLocale, lpLocaleName, cchLocaleName);
        }

        /// <summary>
        /// Gets a field of a locale.
        /// </summary>
        /// <param name="lpLocaleName">The locale's name: en-US, "" (LOCALE_NAME_INVARIANT), "!x-sys-default-locale" (LOCALE_NAME_SYSTEM_DEFAULT), or NULL (LOCALE_NAME_USER_DEFAULT).</param>
        /// <param name="LCType">A LOCALE_* field, optionally with LOCALE_RETURN_NUMBER, LOCALE_NOUSEROVERRIDE or LOCALE_USE_CP_ACP.</param>
        /// <param name="lpLCData">Receives the text, or with LOCALE_RETURN_NUMBER a DWORD.</param>
        /// <param name="cchData">The buffer's size in characters, or 0 to ask for the size needed.</param>
        /// <returns>
        /// The characters written (2 for a number), terminator included, or needed if
        /// <paramref name="cchData"/> is 0. 0 on failure: ERROR_INSUFFICIENT_BUFFER,
        /// ERROR_INVALID_PARAMETER for an unknown locale, ERROR_INVALID_FLAGS for an
        /// unknown field or a number asked of a text field.
        /// </returns>
        public int GetLocaleInfoEx(ulong lpLocaleName, uint LCType, ulong lpLCData, int cchData) {
            string localeName = UserDefaultLocale;

            if (lpLocaleName != 0) {
                if (memory.TryReadWideString(lpLocaleName, LocaleNameMaxLength, out string? name) != GuestStringStatus.Ok) {
                    SetLastError(ERROR_INVALID_PARAMETER);
                    return 0;
                }

                localeName = name == SystemDefaultLocaleAlias ? UserDefaultLocale : name!;
            }

            if (!Locales.TryGetValue(localeName, out Dictionary<uint, (string Text, uint? Number)>? fields) || cchData < 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            bool asNumber = (LCType & LOCALE_RETURN_NUMBER) != 0;
            uint field = LCType & ~(LOCALE_RETURN_NUMBER | LOCALE_NOUSEROVERRIDE | LOCALE_USE_CP_ACP);
            CallDetail = $"{localeName} | LCType 0x{LCType:X}";

            if (!fields.TryGetValue(field, out (string Text, uint? Number) value) || (asNumber && value.Number is null)) {
                SetLastError(ERROR_INVALID_FLAGS);
                return 0;
            }

            if (!asNumber)
                return WriteLocaleString(value.Text, lpLCData, cchData);

            // A DWORD takes two WCHARs.
            if (cchData == 0)
                return 2;

            if (cchData < 2) {
                SetLastError(ERROR_INSUFFICIENT_BUFFER);
                return 0;
            }

            Span<byte> number = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(number, value.Number!.Value);

            if (!memory.TryWrite(lpLCData, number)) {
                SetLastError(ERROR_NOACCESS);
                return 0;
            }

            return 2;
        }

        /// <summary>
        /// Gets the system's default locale name: en-US, as the user's.
        /// </summary>
        /// <inheritdoc cref="GetUserDefaultLocaleName"/>
        public int GetSystemDefaultLocaleName(ulong lpLocaleName, int cchLocaleName) {
            return GetUserDefaultLocaleName(lpLocaleName, cchLocaleName);
        }

        /// <summary>
        /// Gets the user's preferred UI languages: en-US only.
        /// </summary>
        /// <param name="dwFlags">MUI_LANGUAGE_NAME (names, the default) or MUI_LANGUAGE_ID (hex LANGIDs); other flags change nothing.</param>
        /// <param name="pulNumLanguages">Receives how many languages there are: 1.</param>
        /// <param name="pwszLanguagesBuffer">Receives the languages as a double-terminated list, or NULL to ask for the size.</param>
        /// <param name="pcchLanguagesBuffer">The buffer's size in characters; receives the size needed (or written).</param>
        /// <returns>Whether it worked; otherwise ERROR_INSUFFICIENT_BUFFER, ERROR_INVALID_PARAMETER or ERROR_NOACCESS.</returns>
        public bool GetUserPreferredUILanguages(uint dwFlags, ulong pulNumLanguages, ulong pwszLanguagesBuffer, ulong pcchLanguagesBuffer) {
            const uint MUI_LANGUAGE_ID = 0x4;

            if (pulNumLanguages == 0 || pcchLanguagesBuffer == 0 || !memory.TryReadUInt32(pcchLanguagesBuffer, out uint size)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            string language = (dwFlags & MUI_LANGUAGE_ID) != 0 ? "0409" : UserDefaultLocale;
            uint needed = (uint)language.Length + 2;

            if (!memory.TryWriteUInt32(pulNumLanguages, 1) || !memory.TryWriteUInt32(pcchLanguagesBuffer, needed)) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            if (pwszLanguagesBuffer == 0)
                return true;

            if (size < needed) {
                SetLastError(ERROR_INSUFFICIENT_BUFFER);
                return false;
            }

            if (!memory.TryWrite(pwszLanguagesBuffer, Encoding.Unicode.GetBytes(language + "\0\0"))) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Finds the locale a name stands for: a locale the VM has, or for another English
        /// name ("en-GB", say) en-US, the only specific English locale.
        /// </summary>
        /// <param name="lpNameToResolve">The name, or NULL for the user's locale.</param>
        /// <param name="lpLocaleName">Receives the locale's name.</param>
        /// <param name="cchLocaleName">The buffer's size in characters, or 0 to ask for the size.</param>
        /// <returns>The characters written with the terminator, or needed; 0 for a name the VM can't resolve (ERROR_INVALID_PARAMETER), or ERROR_INSUFFICIENT_BUFFER.</returns>
        public int ResolveLocaleName(ulong lpNameToResolve, ulong lpLocaleName, int cchLocaleName) {
            string? resolved = UserDefaultLocale;

            if (lpNameToResolve != 0) {
                if (!TryReadLocaleName(lpNameToResolve, out string? name)) {
                    SetLastError(ERROR_INVALID_PARAMETER);
                    return 0;
                }

                resolved = Locales.ContainsKey(name) ? CanonicalLocaleName(name)
                    : name.StartsWith("en-", StringComparison.OrdinalIgnoreCase) ? UserDefaultLocale : null;
            }

            if (resolved is null) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            return WriteLocaleString(resolved, lpLocaleName, cchLocaleName);
        }

        /// <summary>
        /// Whether the VM has a locale.
        /// </summary>
        /// <param name="lpLocaleName">The locale's name.</param>
        /// <returns>Whether it's en-US, en or the invariant locale.</returns>
        public bool IsValidLocaleName(ulong lpLocaleName) {
            return lpLocaleName != 0 && TryReadLocaleName(lpLocaleName, out string? name) && Locales.ContainsKey(name);
        }

        /// <summary>
        /// Gets a locale's LCID.
        /// </summary>
        /// <param name="lpName">The locale's name, or NULL for the user's.</param>
        /// <param name="dwFlags">LOCALE_ALLOW_NEUTRAL_NAMES and the like; they change nothing.</param>
        /// <returns>The LCID (0x0409 for en-US, 0x0009 for en, 0x007F for the invariant locale), or 0 with ERROR_INVALID_PARAMETER for a locale the VM doesn't have.</returns>
        public uint LocaleNameToLCID(ulong lpName, uint dwFlags) {
            string name = UserDefaultLocale;

            if (lpName != 0 && !TryReadLocaleName(lpName, out name!)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            if (!LocaleIds.TryGetValue(name, out uint lcid)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            return lcid;
        }

        /// <summary>
        /// Gets a locale's name from its LCID.
        /// </summary>
        /// <param name="Locale">The LCID; LOCALE_USER_DEFAULT (0x400), LOCALE_SYSTEM_DEFAULT (0x800) and LANG_ENGLISH variants mean en-US.</param>
        /// <param name="lpName">Receives the name.</param>
        /// <param name="cchName">The buffer's size in characters, or 0 to ask for the size.</param>
        /// <param name="dwFlags">LOCALE_ALLOW_NEUTRAL_NAMES and the like; they change nothing.</param>
        /// <returns>The characters written with the terminator, or needed; 0 with ERROR_INVALID_PARAMETER for an LCID the VM doesn't have, or ERROR_INSUFFICIENT_BUFFER.</returns>
        public int LCIDToLocaleName(uint Locale, ulong lpName, int cchName, uint dwFlags) {
            string? name = Locale switch {
                0x0400 or 0x0800 or 0x0409 => UserDefaultLocale,
                0x0009 => "en",
                0x007F => "",
                _ => null,
            };

            if (name is null) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            return WriteLocaleString(name, lpName, cchName);
        }

        /// <summary>
        /// Gets the version of a locale's sorting: the VM's collation's (see Collation.cs),
        /// the same for every locale.
        /// </summary>
        /// <param name="function">COMPARE_STRING (1).</param>
        /// <param name="lpLocaleName">The locale, or NULL for the user's.</param>
        /// <param name="lpVersionInformation">An NLSVERSIONINFOEX, its size (32) filled in, which receives the version.</param>
        /// <returns>Whether it worked; otherwise ERROR_INVALID_FLAGS for another function, ERROR_INVALID_PARAMETER, or ERROR_INSUFFICIENT_BUFFER for a wrong size.</returns>
        public bool GetNLSVersionEx(uint function, ulong lpLocaleName, ulong lpVersionInformation) {
            const uint COMPARE_STRING = 1;
            const uint NlsVersionInfoExSize = 32;

            if (function != COMPARE_STRING) {
                SetLastError(ERROR_INVALID_FLAGS);
                return false;
            }

            string name = UserDefaultLocale;

            if ((lpLocaleName != 0 && !TryReadLocaleName(lpLocaleName, out name!)) || !LocaleIds.TryGetValue(name, out uint lcid) ||
                lpVersionInformation == 0 || !memory.TryReadUInt32(lpVersionInformation, out uint size)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            if (size != NlsVersionInfoExSize) {
                SetLastError(ERROR_INSUFFICIENT_BUFFER);
                return false;
            }

            // dwNLSVersionInfoSize, dwNLSVersion, dwDefinedVersion, dwEffectiveId, guidCustomVersion.
            Span<byte> info = stackalloc byte[(int)NlsVersionInfoExSize];
            info.Clear();
            BinaryPrimitives.WriteUInt32LittleEndian(info, NlsVersionInfoExSize);
            BinaryPrimitives.WriteUInt32LittleEndian(info.Slice(4), CollationVersion);
            BinaryPrimitives.WriteUInt32LittleEndian(info.Slice(8), CollationVersion);
            BinaryPrimitives.WriteUInt32LittleEndian(info.Slice(12), lcid);
            CollationGuid.TryWriteBytes(info.Slice(16));

            if (!memory.TryWrite(lpVersionInformation, info)) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Reads a locale name the program passed, resolving LOCALE_NAME_SYSTEM_DEFAULT.
        /// </summary>
        private bool TryReadLocaleName(ulong address, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? name) {
            if (memory.TryReadWideString(address, LocaleNameMaxLength, out name) != GuestStringStatus.Ok || name is null)
                return false;

            if (name == SystemDefaultLocaleAlias)
                name = UserDefaultLocale;

            return true;
        }

        /// <summary>
        /// A known locale's name as Windows writes it: "en-US", not "en-us".
        /// </summary>
        private static string CanonicalLocaleName(string name) => Locales[name][0x005C].Text;

        /// <summary>
        /// Writes a NUL-terminated string the way the NLS APIs do.
        /// </summary>
        /// <returns>The characters written with the terminator; for a size of 0, the size needed; 0 with the last error set on failure.</returns>
        private int WriteLocaleString(string text, ulong buffer, int size) {
            int needed = text.Length + 1;

            if (size == 0)
                return needed;

            if (size < needed) {
                SetLastError(ERROR_INSUFFICIENT_BUFFER);
                return 0;
            }

            if (!memory.TryWrite(buffer, Encoding.Unicode.GetBytes(text + "\0"))) {
                SetLastError(ERROR_NOACCESS);
                return 0;
            }

            return needed;
        }
    }
}
