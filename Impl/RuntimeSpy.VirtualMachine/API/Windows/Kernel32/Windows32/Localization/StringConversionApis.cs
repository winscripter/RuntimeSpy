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
    // String conversions stream through guest memory a page at a time: however long the
    // program says its string is, the host only ever holds a page of it. A string that
    // runs into memory the program can't access faults, as on Windows.
    //
    // Single-byte code pages have no best-fit mappings: a character the code page lacks
    // becomes the default character, as with WC_NO_BEST_FIT_CHARS on Windows.
    public partial class WindowsMethods {
        private const uint ERROR_NO_UNICODE_TRANSLATION = 1113;
        private const uint ERROR_ARITHMETIC_OVERFLOW = 534;

        // MultiByteToWideChar flags.
        private const uint MB_PRECOMPOSED = 0x1;
        private const uint MB_COMPOSITE = 0x2;
        private const uint MB_USEGLYPHCHARS = 0x4;
        private const uint MB_ERR_INVALID_CHARS = 0x8;

        // WideCharToMultiByte flags.
        private const uint WC_DISCARDNS = 0x10;
        private const uint WC_SEPCHARS = 0x20;
        private const uint WC_DEFAULTCHAR = 0x40;
        private const uint WC_ERR_INVALID_CHARS = 0x80;
        private const uint WC_COMPOSITECHECK = 0x200;
        private const uint WC_NO_BEST_FIT_CHARS = 0x400;

        // LCMapStringEx flags.
        private const uint LCMAP_LOWERCASE = 0x100;
        private const uint LCMAP_UPPERCASE = 0x200;
        private const uint LCMAP_LINGUISTIC_CASING = 0x01000000;

        /// <summary>
        /// The VM's locale, en-US, as an LCID.
        /// </summary>
        private const uint DefaultLcid = 0x0409;

        /// <summary>
        /// Gets the user's default locale.
        /// </summary>
        /// <returns>0x0409, en-US.</returns>
        public uint GetUserDefaultLCID() => DefaultLcid;

        /// <summary>
        /// Gets the system's default locale.
        /// </summary>
        /// <returns>0x0409, en-US.</returns>
        public uint GetSystemDefaultLCID() => DefaultLcid;

        /// <summary>
        /// Converts a string from a code page to UTF-16.
        /// </summary>
        /// <param name="CodePage">437, 1252, 28591, 65001 (UTF-8), or an alias such as CP_ACP.</param>
        /// <param name="dwFlags">MB_ERR_INVALID_CHARS; for single-byte code pages also MB_PRECOMPOSED, MB_COMPOSITE and MB_USEGLYPHCHARS, which change nothing here.</param>
        /// <param name="lpMultiByteStr">The string.</param>
        /// <param name="cbMultiByte">Its length in bytes, or -1 if it's NUL-terminated (the terminator is converted too).</param>
        /// <param name="lpWideCharStr">Receives the UTF-16 string.</param>
        /// <param name="cchWideChar">Its size in characters, or 0 to ask for the size needed.</param>
        /// <returns>
        /// The characters written, or needed. 0 on failure: ERROR_INSUFFICIENT_BUFFER,
        /// ERROR_INVALID_PARAMETER, ERROR_INVALID_FLAGS, or ERROR_NO_UNICODE_TRANSLATION for
        /// invalid UTF-8 with MB_ERR_INVALID_CHARS (otherwise it becomes U+FFFD).
        /// </returns>
        /// <exception cref="VMAccessViolationException">A string isn't accessible; on Windows the program would crash too.</exception>
        public int MultiByteToWideChar(uint CodePage, uint dwFlags, ulong lpMultiByteStr, int cbMultiByte, ulong lpWideCharStr, int cchWideChar) {
            if (!Windows.CodePage.TryGet(CodePage, out Windows.CodePage? page)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            uint allowed = page.IsUtf8 ? MB_ERR_INVALID_CHARS : MB_PRECOMPOSED | MB_COMPOSITE | MB_USEGLYPHCHARS | MB_ERR_INVALID_CHARS;

            if ((dwFlags & ~allowed) != 0 || (dwFlags & (MB_PRECOMPOSED | MB_COMPOSITE)) == (MB_PRECOMPOSED | MB_COMPOSITE)) {
                SetLastError(ERROR_INVALID_FLAGS);
                return 0;
            }

            if (lpMultiByteStr == 0 || cbMultiByte == 0 || cbMultiByte < -1 || cchWideChar < 0 ||
                (cchWideChar > 0 && (lpWideCharStr == 0 || lpWideCharStr == lpMultiByteStr))) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            GuestTextReader reader = new(memory, lpMultiByteStr, cbMultiByte, 1);
            GuestTextWriter writer = new(memory, lpWideCharStr, cchWideChar, 2);
            Decoder? decoder = page.IsUtf8 ? new UTF8Encoding(false, (dwFlags & MB_ERR_INVALID_CHARS) != 0).GetDecoder() : null;
            char[] chars = new char[GuestTextReader.ChunkSize + 4];
            byte[] wide = new byte[chars.Length * 2];

            for (int read = reader.Read(out byte[] input); read > 0 || decoder is not null; read = reader.Read(out input)) {
                int count;

                if (decoder is not null) {
                    try {
                        count = decoder.GetChars(input, 0, read, chars, 0, flush: read == 0);
                    } catch (DecoderFallbackException) {
                        SetLastError(ERROR_NO_UNICODE_TRANSLATION);
                        return 0;
                    }
                } else {
                    for (int i = 0; i < read; i++)
                        chars[i] = page.Decode![input[i]];

                    count = read;
                }

                for (int i = 0; i < count; i++)
                    BinaryPrimitives.WriteUInt16LittleEndian(wide.AsSpan(i * 2), chars[i]);

                if (!writer.TryWrite(wide.AsSpan(0, count * 2)))
                    return FailInsufficientBuffer();

                // UTF-8 needs one last call with flush, to report a truncated sequence.
                if (read == 0)
                    break;
            }

            return FinishWriting(writer);
        }

        /// <summary>
        /// Converts a UTF-16 string to a code page.
        /// </summary>
        /// <param name="CodePage">437, 1252, 28591, 65001 (UTF-8), or an alias such as CP_ACP.</param>
        /// <param name="dwFlags">
        /// For UTF-8: WC_ERR_INVALID_CHARS. For single-byte code pages: WC_COMPOSITECHECK,
        /// WC_DISCARDNS, WC_SEPCHARS, WC_DEFAULTCHAR and WC_NO_BEST_FIT_CHARS, which change
        /// nothing here.
        /// </param>
        /// <param name="lpWideCharStr">The string.</param>
        /// <param name="cchWideChar">Its length in characters, or -1 if it's NUL-terminated (the terminator is converted too).</param>
        /// <param name="lpMultiByteStr">Receives the converted string.</param>
        /// <param name="cbMultiByte">Its size in bytes, or 0 to ask for the size needed.</param>
        /// <param name="lpDefaultChar">For single-byte code pages: the character for ones the code page lacks, or NULL for '?'. Must be NULL for UTF-8.</param>
        /// <param name="lpUsedDefaultChar">For single-byte code pages: receives whether the default character was used, or NULL. Must be NULL for UTF-8.</param>
        /// <returns>
        /// The bytes written, or needed. 0 on failure: ERROR_INSUFFICIENT_BUFFER,
        /// ERROR_INVALID_PARAMETER, ERROR_INVALID_FLAGS, or ERROR_NO_UNICODE_TRANSLATION for
        /// an unpaired surrogate with WC_ERR_INVALID_CHARS (otherwise it becomes U+FFFD).
        /// </returns>
        /// <exception cref="VMAccessViolationException">An argument isn't accessible; on Windows the program would crash too.</exception>
        public int WideCharToMultiByte(uint CodePage, uint dwFlags, ulong lpWideCharStr, int cchWideChar, ulong lpMultiByteStr, int cbMultiByte, ulong lpDefaultChar, ulong lpUsedDefaultChar) {
            if (!Windows.CodePage.TryGet(CodePage, out Windows.CodePage? page)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            uint allowed = page.IsUtf8 ? WC_ERR_INVALID_CHARS : WC_COMPOSITECHECK | WC_DISCARDNS | WC_SEPCHARS | WC_DEFAULTCHAR | WC_NO_BEST_FIT_CHARS;

            if ((dwFlags & ~allowed) != 0) {
                SetLastError(ERROR_INVALID_FLAGS);
                return 0;
            }

            if (lpWideCharStr == 0 || cchWideChar == 0 || cchWideChar < -1 || cbMultiByte < 0 ||
                (cbMultiByte > 0 && (lpMultiByteStr == 0 || lpMultiByteStr == lpWideCharStr)) ||
                (page.IsUtf8 && (lpDefaultChar != 0 || lpUsedDefaultChar != 0))) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            byte defaultChar = (byte)'?';

            if (lpDefaultChar != 0) {
                Span<byte> custom = stackalloc byte[1];

                if (!memory.TryRead(lpDefaultChar, custom))
                    throw new VMAccessViolationException(lpDefaultChar, MemoryAccessKind.Read);

                defaultChar = custom[0];
            }

            GuestTextReader reader = new(memory, lpWideCharStr, cchWideChar, 2);
            GuestTextWriter writer = new(memory, lpMultiByteStr, cbMultiByte, 1);
            Encoder? encoder = page.IsUtf8 ? new UTF8Encoding(false, (dwFlags & WC_ERR_INVALID_CHARS) != 0).GetEncoder() : null;
            char[] chars = new char[GuestTextReader.ChunkSize / 2];
            byte[] output = new byte[(chars.Length * 3) + 4];
            bool usedDefault = false;
            bool pendingHighSurrogate = false;

            for (int read = reader.Read(out byte[] input); read > 0 || encoder is not null; read = reader.Read(out input)) {
                int count = read / 2;

                for (int i = 0; i < count; i++)
                    chars[i] = (char)BinaryPrimitives.ReadUInt16LittleEndian(input.AsSpan(i * 2));

                int length;

                if (encoder is not null) {
                    try {
                        length = encoder.GetBytes(chars, 0, count, output, 0, flush: read == 0);
                    } catch (EncoderFallbackException) {
                        SetLastError(ERROR_NO_UNICODE_TRANSLATION);
                        return 0;
                    }
                } else {
                    length = 0;

                    for (int i = 0; i < count; i++) {
                        char c = chars[i];

                        // A surrogate pair is one character the code page lacks.
                        if (pendingHighSurrogate && char.IsLowSurrogate(c)) {
                            pendingHighSurrogate = false;
                            continue;
                        }

                        pendingHighSurrogate = char.IsHighSurrogate(c);

                        if (page.TryEncode(c, out byte b)) {
                            output[length++] = b;
                        } else {
                            output[length++] = defaultChar;
                            usedDefault = true;
                        }
                    }
                }

                if (!writer.TryWrite(output.AsSpan(0, length)))
                    return FailInsufficientBuffer();

                if (read == 0)
                    break;
            }

            if (lpUsedDefaultChar != 0 && !memory.TryWriteUInt32(lpUsedDefaultChar, usedDefault ? 1u : 0u))
                throw new VMAccessViolationException(lpUsedDefaultChar, MemoryAccessKind.Write);

            return FinishWriting(writer);
        }

        /// <summary>
        /// Maps a string with a locale's rules: to upper or lower case, to a sort key, or to
        /// a sort handle. Case mapping is the invariant one, which en-US shares; sort keys
        /// follow the VM's collation (see Collation.cs).
        /// </summary>
        /// <param name="lpLocaleName">en-US, en, "", "!x-sys-default-locale", or NULL for the user's locale.</param>
        /// <param name="dwMapFlags">
        /// LCMAP_UPPERCASE or LCMAP_LOWERCASE, optionally with LCMAP_LINGUISTIC_CASING;
        /// LCMAP_SORTKEY with comparison flags (NORM_IGNORECASE and the like); or
        /// LCMAP_SORTHANDLE. Other mappings aren't supported yet.
        /// </param>
        /// <param name="lpSrcStr">The string (for LCMAP_SORTHANDLE it's ignored).</param>
        /// <param name="cchSrc">Its length in characters, or -1 if it's NUL-terminated (the terminator is mapped too).</param>
        /// <param name="lpDestStr">Receives the mapped string, which may be <paramref name="lpSrcStr"/>; or the sort key's bytes; or the sort handle.</param>
        /// <param name="cchDest">Its size in characters (in bytes for a sort key or handle), or 0 to ask for the size needed.</param>
        /// <param name="lpVersionInformation">Reserved; must be NULL.</param>
        /// <param name="lpReserved">Reserved; must be NULL.</param>
        /// <param name="sortHandle">A sort handle from LCMAP_SORTHANDLE, or 0; there's one collation, so it changes nothing.</param>
        /// <returns>The characters (or bytes) written, or needed; 0 with ERROR_INSUFFICIENT_BUFFER, ERROR_INVALID_PARAMETER or ERROR_INVALID_FLAGS.</returns>
        /// <exception cref="VMAccessViolationException">A string isn't accessible; on Windows the program would crash too.</exception>
        public int LCMapStringEx(ulong lpLocaleName, uint dwMapFlags, ulong lpSrcStr, int cchSrc, ulong lpDestStr, int cchDest,
            ulong lpVersionInformation, ulong lpReserved, ulong sortHandle) {
            CallDetail = $"flags 0x{dwMapFlags:X}";

            if (!IsKnownLocale(lpLocaleName) || lpVersionInformation != 0 || lpReserved != 0 || cchDest < 0 || (cchDest > 0 && lpDestStr == 0)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            if (dwMapFlags == LCMAP_SORTHANDLE)
                return WriteSortHandle(lpDestStr, cchDest);

            if (lpSrcStr == 0 || cchSrc == 0 || cchSrc < -1) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            if ((dwMapFlags & LCMAP_SORTKEY) != 0) {
                if ((dwMapFlags & ~(LCMAP_SORTKEY | ComparisonFlags)) != 0) {
                    SetLastError(ERROR_INVALID_FLAGS);
                    return 0;
                }

                return WriteSortKey(lpSrcStr, cchSrc, dwMapFlags & ~LCMAP_SORTKEY, lpDestStr, cchDest);
            }

            uint mapping = dwMapFlags & ~LCMAP_LINGUISTIC_CASING;

            if (mapping != LCMAP_UPPERCASE && mapping != LCMAP_LOWERCASE) {
                SetLastError(ERROR_INVALID_FLAGS);
                return 0;
            }

            // The same length in and out, so mapping in place works chunk by chunk.
            GuestTextReader reader = new(memory, lpSrcStr, cchSrc, 2);
            GuestTextWriter writer = new(memory, lpDestStr, cchDest, 2);

            for (int read = reader.Read(out byte[] input); read > 0; read = reader.Read(out input)) {
                for (int i = 0; i < read; i += 2) {
                    char c = (char)BinaryPrimitives.ReadUInt16LittleEndian(input.AsSpan(i));
                    BinaryPrimitives.WriteUInt16LittleEndian(input.AsSpan(i), mapping == LCMAP_UPPERCASE ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c));
                }

                if (!writer.TryWrite(input.AsSpan(0, read)))
                    return FailInsufficientBuffer();
            }

            return FinishWriting(writer);
        }

        /// <summary>
        /// Whether a locale name the program passed is one the VM has.
        /// </summary>
        private bool IsKnownLocale(ulong lpLocaleName) {
            if (lpLocaleName == 0)
                return true;

            if (memory.TryReadWideString(lpLocaleName, LocaleNameMaxLength, out string? name) != GuestStringStatus.Ok)
                return false;

            return name == SystemDefaultLocaleAlias || Locales.ContainsKey(name!);
        }

        private int FailInsufficientBuffer() {
            SetLastError(ERROR_INSUFFICIENT_BUFFER);
            return 0;
        }

        private int FinishWriting(GuestTextWriter writer) {
            if (writer.Units > int.MaxValue) {
                SetLastError(ERROR_ARITHMETIC_OVERFLOW);
                return 0;
            }

            return (int)writer.Units;
        }

        /// <summary>
        /// Reads a string of the program's in chunks that never cross a page, so that a
        /// NUL-terminated string is never read past its terminator's page.
        /// </summary>
        private sealed class GuestTextReader {
            public const int ChunkSize = VirtualMemory.PageSize;

            private readonly GuestMemory memory;
            private readonly int unitSize;
            private readonly byte[] buffer = new byte[ChunkSize];
            private ulong address;
            private long remaining;
            private bool done;

            /// <param name="memory">The program's memory.</param>
            /// <param name="address">The string.</param>
            /// <param name="length">Its length in units, or -1 to read up to and including a NUL unit.</param>
            /// <param name="unitSize">1 for bytes, 2 for UTF-16.</param>
            public GuestTextReader(GuestMemory memory, ulong address, long length, int unitSize) {
                this.memory = memory;
                this.address = address;
                this.unitSize = unitSize;
                remaining = length;
            }

            /// <summary>
            /// Reads the next chunk.
            /// </summary>
            /// <param name="chunk">The buffer holding the chunk.</param>
            /// <returns>The chunk's length in bytes, a whole number of units; 0 once the string ends.</returns>
            /// <exception cref="VMAccessViolationException">The string isn't readable.</exception>
            public int Read(out byte[] chunk) {
                chunk = buffer;

                if (done)
                    return 0;

                long max = remaining < 0 ? buffer.Length : Math.Min(buffer.Length, remaining * unitSize);
                ulong toPageEnd = VirtualMemory.PageSize - (address & VirtualMemory.PageMask);
                int n = (int)Math.Min((ulong)max, toPageEnd);
                n -= n % unitSize;

                // A UTF-16 unit that starts at a page's last byte spans two pages.
                if (n == 0)
                    n = unitSize;

                if (!memory.TryRead(address, buffer.AsSpan(0, n)))
                    throw new VMAccessViolationException(address, MemoryAccessKind.Read);

                if (remaining < 0) {
                    for (int i = 0; i < n; i += unitSize) {
                        if (buffer[i] == 0 && (unitSize == 1 || buffer[i + 1] == 0)) {
                            n = i + unitSize;
                            done = true;
                            break;
                        }
                    }
                } else {
                    remaining -= n / unitSize;
                    done = remaining == 0;
                }

                address += (ulong)n;
                return n;
            }
        }

        /// <summary>
        /// Writes converted text to a buffer of the program's, or only counts it.
        /// </summary>
        private sealed class GuestTextWriter {
            private readonly GuestMemory memory;
            private readonly ulong address;
            private readonly long capacity;
            private readonly int unitSize;

            /// <param name="memory">The program's memory.</param>
            /// <param name="address">The buffer.</param>
            /// <param name="capacity">Its size in units, or 0 to only count.</param>
            /// <param name="unitSize">1 for bytes, 2 for UTF-16.</param>
            public GuestTextWriter(GuestMemory memory, ulong address, long capacity, int unitSize) {
                this.memory = memory;
                this.address = address;
                this.capacity = capacity;
                this.unitSize = unitSize;
            }

            /// <summary>
            /// Units written, or counted.
            /// </summary>
            public long Units { get; private set; }

            /// <summary>
            /// Writes the next piece.
            /// </summary>
            /// <returns>False if it doesn't fit in the buffer.</returns>
            /// <exception cref="VMAccessViolationException">The buffer isn't writable.</exception>
            public bool TryWrite(ReadOnlySpan<byte> data) {
                long units = data.Length / unitSize;

                if (capacity == 0) {
                    Units += units;
                    return true;
                }

                if (Units + units > capacity)
                    return false;

                ulong target = address + (ulong)(Units * unitSize);

                if (!memory.TryWrite(target, data))
                    throw new VMAccessViolationException(target, MemoryAccessKind.Write);

                Units += units;
                return true;
            }
        }
    }
}
