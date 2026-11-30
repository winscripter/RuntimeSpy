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

// Suppress because the lstrlenA and lstrlenW functions aren't PascalCase,
// but their casing must match to be identical to the generated ABI code.
#pragma warning disable IDE1006 // Naming rule violation

using RuntimeSpy.VirtualMachine.Memory;
using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    /// <summary>
    /// A code page the VM supports: UTF-8, or a single-byte code page with its own table.
    /// The tables are the VM's, not the host's, so conversions are the same everywhere.
    /// </summary>
    internal sealed class CodePage {
        private readonly Dictionary<char, byte>? encode;

        private CodePage(int number, char[]? decode) {
            Number = number;
            Decode = decode;

            if (decode is not null) {
                encode = new Dictionary<char, byte>(256);

                for (int b = 0; b < 256; b++)
                    encode.TryAdd(decode[b], (byte)b);
            }
        }

        public int Number { get; }

        public bool IsUtf8 => Decode is null;

        /// <summary>
        /// For single-byte code pages, the character each byte stands for; null for UTF-8.
        /// </summary>
        public char[]? Decode { get; }

        /// <summary>
        /// The byte a character becomes in a single-byte code page.
        /// </summary>
        public bool TryEncode(char c, out byte b) {
            b = 0;
            return encode is not null && encode.TryGetValue(c, out b);
        }

        public const int Utf8 = 65001;
        public const int Ansi = 1252;
        public const int Oem = 437;
        public const int Latin1 = 28591;

        // Code page aliases.
        private const uint CP_ACP = 0;
        private const uint CP_OEMCP = 1;
        private const uint CP_THREAD_ACP = 3;

        private static readonly CodePage Utf8Page = new(Utf8, null);
        private static readonly CodePage AnsiPage = new(Ansi, BuildTable(Windows1252High));
        private static readonly CodePage OemPage = new(Oem, BuildTable(Ibm437High));
        private static readonly CodePage Latin1Page = new(Latin1, BuildTable(null));

        /// <summary>
        /// Finds a code page by number or alias: CP_ACP and CP_THREAD_ACP are 1252,
        /// CP_OEMCP is 437. CP_MACCP and code pages the VM doesn't have aren't valid.
        /// </summary>
        public static bool TryGet(uint number, [NotNullWhen(true)] out CodePage? page) {
            page = number switch {
                CP_ACP or CP_THREAD_ACP or Ansi => AnsiPage,
                CP_OEMCP or Oem => OemPage,
                Utf8 => Utf8Page,
                Latin1 => Latin1Page,
                _ => null,
            };

            return page is not null;
        }

        /// <summary>
        /// The low half of every supported single-byte code page is ASCII; the high half
        /// comes from <paramref name="high"/>, or is Latin-1 if it's null.
        /// </summary>
        private static char[] BuildTable(string? high) {
            char[] table = new char[256];

            for (int b = 0; b < 256; b++)
                table[b] = b < 0x80 || high is null ? (char)b : high[b - 0x80];

            return table;
        }

        /// <summary>
        /// Windows-1252, bytes 0x80 to 0xFF. The five bytes 1252 doesn't define (0x81,
        /// 0x8D, 0x8F, 0x90, 0x9D) become the C1 controls of the same value, as on Windows.
        /// </summary>
        private const string Windows1252High =
            "\u20AC\u0081\u201A\u0192\u201E\u2026\u2020\u2021\u02C6\u2030\u0160\u2039\u0152\u008D\u017D\u008F" +
            "\u0090\u2018\u2019\u201C\u201D\u2022\u2013\u2014\u02DC\u2122\u0161\u203A\u0153\u009D\u017E\u0178" +
            "\u00A0\u00A1\u00A2\u00A3\u00A4\u00A5\u00A6\u00A7\u00A8\u00A9\u00AA\u00AB\u00AC\u00AD\u00AE\u00AF" +
            "\u00B0\u00B1\u00B2\u00B3\u00B4\u00B5\u00B6\u00B7\u00B8\u00B9\u00BA\u00BB\u00BC\u00BD\u00BE\u00BF" +
            "\u00C0\u00C1\u00C2\u00C3\u00C4\u00C5\u00C6\u00C7\u00C8\u00C9\u00CA\u00CB\u00CC\u00CD\u00CE\u00CF" +
            "\u00D0\u00D1\u00D2\u00D3\u00D4\u00D5\u00D6\u00D7\u00D8\u00D9\u00DA\u00DB\u00DC\u00DD\u00DE\u00DF" +
            "\u00E0\u00E1\u00E2\u00E3\u00E4\u00E5\u00E6\u00E7\u00E8\u00E9\u00EA\u00EB\u00EC\u00ED\u00EE\u00EF" +
            "\u00F0\u00F1\u00F2\u00F3\u00F4\u00F5\u00F6\u00F7\u00F8\u00F9\u00FA\u00FB\u00FC\u00FD\u00FE\u00FF";

        /// <summary>
        /// IBM437 (the console's OEM code page), bytes 0x80 to 0xFF.
        /// </summary>
        private const string Ibm437High =
            "\u00C7\u00FC\u00E9\u00E2\u00E4\u00E0\u00E5\u00E7\u00EA\u00EB\u00E8\u00EF\u00EE\u00EC\u00C4\u00C5" +
            "\u00C9\u00E6\u00C6\u00F4\u00F6\u00F2\u00FB\u00F9\u00FF\u00D6\u00DC\u00A2\u00A3\u00A5\u20A7\u0192" +
            "\u00E1\u00ED\u00F3\u00FA\u00F1\u00D1\u00AA\u00BA\u00BF\u2310\u00AC\u00BD\u00BC\u00A1\u00AB\u00BB" +
            "\u2591\u2592\u2593\u2502\u2524\u2561\u2562\u2556\u2555\u2563\u2551\u2557\u255D\u255C\u255B\u2510" +
            "\u2514\u2534\u252C\u251C\u2500\u253C\u255E\u255F\u255A\u2554\u2569\u2566\u2560\u2550\u256C\u2567" +
            "\u2568\u2564\u2565\u2559\u2558\u2552\u2553\u256B\u256A\u2518\u250C\u2588\u2584\u258C\u2590\u2580" +
            "\u03B1\u00DF\u0393\u03C0\u03A3\u03C3\u00B5\u03C4\u03A6\u0398\u03A9\u03B4\u221E\u03C6\u03B5\u2229" +
            "\u2261\u00B1\u2265\u2264\u2320\u2321\u00F7\u2248\u00B0\u2219\u00B7\u221A\u207F\u00B2\u25A0\u00A0";
    }

    // The VM's code pages: 1252 for ANSI, 437 for OEM and the console, plus UTF-8 and
    // Latin-1 (28591). They follow the VM's en-US locale, never the host's.
    public partial class WindowsMethods {
        /// <summary>
        /// Gets the ANSI code page.
        /// </summary>
        /// <returns>1252.</returns>
        public uint GetACP() => CodePage.Ansi;

        /// <summary>
        /// Gets the OEM code page.
        /// </summary>
        /// <returns>437.</returns>
        public uint GetOEMCP() => CodePage.Oem;

        /// <summary>
        /// Gets the console's input code page.
        /// </summary>
        /// <returns>437.</returns>
        public uint GetConsoleCP() => CodePage.Oem;

        /// <summary>
        /// Gets the console's output code page.
        /// </summary>
        /// <returns>437.</returns>
        public uint GetConsoleOutputCP() => CodePage.Oem;

        /// <summary>
        /// Whether a code page is installed.
        /// </summary>
        /// <param name="CodePage">The code page.</param>
        /// <returns>Whether the VM has it: 437, 1252, 28591 or 65001. Aliases such as CP_ACP aren't code pages.</returns>
        public bool IsValidCodePage(uint CodePage) {
            return CodePage > 3 && Windows.CodePage.TryGet(CodePage, out _);
        }

        /// <summary>
        /// Describes a code page.
        /// </summary>
        /// <param name="CodePage">The code page, or an alias such as CP_ACP.</param>
        /// <param name="lpCPInfo">Receives the CPINFO: UINT MaxCharSize, BYTE DefaultChar[2], BYTE LeadByte[12].</param>
        /// <returns>Whether the code page exists; otherwise ERROR_INVALID_PARAMETER.</returns>
        /// <exception cref="VMAccessViolationException">The CPINFO isn't writable; on Windows the program would crash too.</exception>
        public bool GetCPInfo(uint CodePage, ulong lpCPInfo) {
            if (!Windows.CodePage.TryGet(CodePage, out Windows.CodePage? page)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            // Single-byte code pages have no lead bytes, and '?' is the default character.
            Span<byte> info = stackalloc byte[20];
            info.Clear();
            BinaryPrimitives.WriteUInt32LittleEndian(info, page.IsUtf8 ? 4u : 1u);
            info[4] = (byte)'?';

            if (!memory.TryWrite(lpCPInfo, info))
                throw new VMAccessViolationException(lpCPInfo, MemoryAccessKind.Write);

            return true;
        }

        /// <summary>
        /// Implements the kernel32.dll!lstrlenA function, which is the ANSI-based
        /// function used to find the length of a null-terminated string.
        /// </summary>
        /// <param name="lpString">Pointer to a null-terminated string.</param>
        /// <returns>Length of the provided null-terminated ANSI string.</returns>
        public int lstrlenA(ulong lpString) {
            return LstrlenX(lpString, 1);
        }

        /// <summary>
        /// Implements the kernel32.dll!lstrlenW function, which is the wide
        /// function used to find the length of a null-terminated string.
        /// </summary>
        /// <param name="lpString">Pointer to a null-terminated string.</param>
        /// <returns>Length of the provided null-terminated wide string.</returns>
        public int lstrlenW(ulong lpString) {
            return LstrlenX(lpString, 2);
        }

        private int LstrlenX(ulong lpString, int numChars) {
            // This doesn't allocate, but can slow things down. Strings are generally
            // rare to be millions of characters long, so I think this is a sweet spot.
            const int maxSize = 10_000_000;

            int i = 0;
            ulong address = lpString;

            while (i < maxSize) {
                if (!memory.TryReadChar(address, numChars, out _))
                    break;

                i++;
                address += (ulong)numChars;
            }

            return i;
        }
    }
}
