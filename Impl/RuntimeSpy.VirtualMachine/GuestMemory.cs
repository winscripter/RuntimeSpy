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

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// The outcome of reading a zero-terminated string from guest memory.
    /// </summary>
    public enum GuestStringStatus {
        Ok,

        /// <summary>
        /// Part of the string isn't readable.
        /// </summary>
        Inaccessible,

        /// <summary>
        /// No terminator within the allowed length.
        /// </summary>
        TooLong
    }

    /// <summary>
    /// Access to guest memory for managed API implementations, with the same page
    /// protections the program itself is subject to.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every address and length comes from the guest and must be treated as hostile.
    /// Methods here never throw for bad guest input; they return false, and the API
    /// reports the failure to the program the way Windows would (for example
    /// ERROR_NOACCESS).
    /// </para>
    /// <para>
    /// A guest range can span pages that aren't adjacent in physical memory, so ranges
    /// are handed out as a <see cref="GuestRange"/> of per-page spans. These are views
    /// into RAM: nothing is copied or allocated, however large the range is.
    /// </para>
    /// </remarks>
    public sealed class GuestMemory {
        private readonly VirtualMemory memory;

        /// <summary>
        /// Creates guest memory access for an address space.
        /// </summary>
        /// <param name="memory">The program's address space.</param>
        internal GuestMemory(VirtualMemory memory) {
            this.memory = memory;
        }

        /// <summary>
        /// The address space itself, for the memory management APIs (VirtualAlloc and friends).
        /// </summary>
        internal VirtualMemory AddressSpace => memory;

        /// <summary>
        /// Gets a range of guest memory for an access, after checking that every page of
        /// it is committed and allows the access.
        /// </summary>
        /// <param name="address">Start of the range.</param>
        /// <param name="length">Length in bytes.</param>
        /// <param name="access">What will be done with the range: <see cref="MemoryAccessKind.Read"/> or <see cref="MemoryAccessKind.Write"/>.</param>
        /// <param name="range">The range, to enumerate as per-page spans.</param>
        /// <returns>False if any part of the range isn't accessible.</returns>
        public bool TryGetRange(ulong address, ulong length, MemoryAccessKind access, out GuestRange range) {
            // A range reaching into the running thread's stack guard grows the stack first,
            // as when the Windows kernel touches a user stack.
            memory.TouchGuardPages(address, length);

            if (!memory.CanAccess(address, length, access)) {
                range = default;
                return false;
            }

            range = new GuestRange(memory, address, length, access);
            return true;
        }

        /// <summary>
        /// Copies bytes out of guest memory.
        /// </summary>
        /// <param name="address">Where to read.</param>
        /// <param name="destination">Where to put the bytes; its length is the number of bytes to read.</param>
        /// <returns>False if any part isn't readable; nothing is read then.</returns>
        public bool TryRead(ulong address, Span<byte> destination) {
            if (!TryGetRange(address, (ulong)destination.Length, MemoryAccessKind.Read, out GuestRange range))
                return false;

            foreach (Span<byte> chunk in range) {
                chunk.CopyTo(destination);
                destination = destination.Slice(chunk.Length);
            }

            return true;
        }

        /// <summary>
        /// Copies bytes into guest memory.
        /// </summary>
        /// <param name="address">Where to write.</param>
        /// <param name="source">The bytes to write.</param>
        /// <returns>False if any part isn't writable; nothing is written then.</returns>
        public bool TryWrite(ulong address, ReadOnlySpan<byte> source) {
            if (!TryGetRange(address, (ulong)source.Length, MemoryAccessKind.Write, out GuestRange range))
                return false;

            foreach (Span<byte> chunk in range) {
                source.Slice(0, chunk.Length).CopyTo(chunk);
                source = source.Slice(chunk.Length);
            }

            return true;
        }

        /// <summary>
        /// Writes a 32-bit value.
        /// </summary>
        /// <param name="address">Where to write.</param>
        /// <param name="value">The value.</param>
        /// <returns>False if the location isn't writable.</returns>
        public bool TryWriteUInt32(ulong address, uint value) {
            Span<byte> bytes = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
            return TryWrite(address, bytes);
        }

        /// <summary>
        /// Writes a pointer or handle.
        /// </summary>
        /// <param name="address">Where to write.</param>
        /// <param name="value">The value.</param>
        /// <param name="pointerSize">The program's pointer size: 4 or 8.</param>
        /// <returns>False if the location isn't writable.</returns>
        /// <exception cref="OverflowException">A 4-byte pointer was given a value that doesn't fit.</exception>
        public bool TryWritePointer(ulong address, ulong value, int pointerSize) {
            Span<byte> bytes = stackalloc byte[8];

            if (pointerSize == 4)
                BinaryPrimitives.WriteUInt32LittleEndian(bytes, checked((uint)value));
            else
                BinaryPrimitives.WriteUInt64LittleEndian(bytes, value);

            return TryWrite(address, bytes.Slice(0, pointerSize));
        }

        /// <summary>
        /// Reads a 32-bit value.
        /// </summary>
        /// <param name="address">Where to read.</param>
        /// <param name="value">The value, or 0 on failure.</param>
        /// <returns>False if the location isn't readable.</returns>
        public bool TryReadUInt32(ulong address, out uint value) {
            Span<byte> bytes = stackalloc byte[4];

            if (!TryRead(address, bytes)) {
                value = 0;
                return false;
            }

            value = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
            return true;
        }

        /// <summary>
        /// Reads a 64-bit value.
        /// </summary>
        /// <param name="address">Where to read.</param>
        /// <param name="value">The value, or 0 on failure.</param>
        /// <returns>False if the location isn't readable.</returns>
        public bool TryReadUInt64(ulong address, out ulong value) {
            Span<byte> bytes = stackalloc byte[8];

            if (!TryRead(address, bytes)) {
                value = 0;
                return false;
            }

            value = BinaryPrimitives.ReadUInt64LittleEndian(bytes);
            return true;
        }

        /// <summary>
        /// Reads a zero-terminated UTF-16 string (LPCWSTR) of at most
        /// <paramref name="maxChars"/> characters.
        /// </summary>
        /// <param name="address">Where the string starts.</param>
        /// <param name="maxChars">Maximum length in characters, without the terminator.</param>
        /// <param name="value">The string, or null on failure.</param>
        /// <returns>The outcome.</returns>
        /// <remarks>
        /// The scan for the terminator stops after <paramref name="maxChars"/> characters,
        /// so the host never allocates more than that, however the guest memory looks.
        /// </remarks>
        public GuestStringStatus TryReadWideString(ulong address, int maxChars, out string? value) {
            return TryReadString(address, maxChars, 2, out value);
        }

        /// <summary>
        /// Reads a zero-terminated 8-bit string (LPCSTR) of at most
        /// <paramref name="maxChars"/> characters. Bytes are decoded as Latin-1, an
        /// approximation of the ANSI code page.
        /// </summary>
        /// <param name="address">Where the string starts.</param>
        /// <param name="maxChars">Maximum length in characters, without the terminator.</param>
        /// <param name="value">The string, or null on failure.</param>
        /// <returns>The outcome.</returns>
        /// <remarks>
        /// The scan for the terminator stops after <paramref name="maxChars"/> characters,
        /// so the host never allocates more than that, however the guest memory looks.
        /// </remarks>
        public GuestStringStatus TryReadAnsiString(ulong address, int maxChars, out string? value) {
            return TryReadString(address, maxChars, 1, out value);
        }

        private GuestStringStatus TryReadString(ulong address, int maxChars, int charSize, out string? value) {
            value = null;

            // First find the terminator, looking at no more than maxChars characters.
            int length = -1;
            ulong current = address;

            for (int i = 0; i <= maxChars; i++) {
                if (!TryReadChar(current, charSize, out char c))
                    return GuestStringStatus.Inaccessible;

                if (c == '\0') {
                    length = i;
                    break;
                }

                current += (ulong)charSize;
            }

            if (length < 0)
                return GuestStringStatus.TooLong;

            // Then copy exactly that many characters into the string.
            value = string.Create(length, (Memory: this, Address: address, CharSize: charSize), static (chars, state) => {
                ulong at = state.Address;

                for (int i = 0; i < chars.Length; i++) {
                    state.Memory.TryReadChar(at, state.CharSize, out chars[i]);
                    at += (ulong)state.CharSize;
                }
            });

            return GuestStringStatus.Ok;
        }

        internal bool TryReadChar(ulong address, int charSize, out char c) {
            Span<byte> bytes = stackalloc byte[2];

            if (!TryRead(address, bytes.Slice(0, charSize))) {
                c = '\0';
                return false;
            }

            // Latin-1 bytes are their own code points.
            c = charSize == 1 ? (char)bytes[0] : (char)(bytes[0] | (bytes[1] << 8));
            return true;
        }
    }

    /// <summary>
    /// A range of guest memory that was checked for an access, enumerated as one span
    /// per page. The spans are views into RAM and stay valid until the program's
    /// memory mappings change.
    /// </summary>
    public readonly struct GuestRange {
        private readonly VirtualMemory memory;
        private readonly ulong address;
        private readonly MemoryAccessKind access;

        /// <summary>
        /// Creates a range that was already checked for <paramref name="access"/>.
        /// </summary>
        /// <param name="memory">The address space.</param>
        /// <param name="address">Start of the range.</param>
        /// <param name="length">Length in bytes.</param>
        /// <param name="access">The access the range was checked for.</param>
        internal GuestRange(VirtualMemory memory, ulong address, ulong length, MemoryAccessKind access) {
            this.memory = memory;
            this.address = address;
            this.access = access;
            Length = length;
        }

        /// <summary>
        /// Length of the range in bytes.
        /// </summary>
        public ulong Length { get; }

        /// <summary>
        /// Gets an enumerator over the range's per-page spans.
        /// </summary>
        /// <returns>The enumerator.</returns>
        public Enumerator GetEnumerator() => new(memory, address, Length, access);

        /// <summary>
        /// Enumerates a <see cref="GuestRange"/> one page at a time.
        /// </summary>
        public ref struct Enumerator {
            private readonly VirtualMemory memory;
            private readonly MemoryAccessKind access;
            private ulong address;
            private ulong remaining;

            /// <summary>
            /// Creates an enumerator positioned before the first span.
            /// </summary>
            /// <param name="memory">The address space.</param>
            /// <param name="address">Start of the range.</param>
            /// <param name="length">Length in bytes.</param>
            /// <param name="access">The access the range was checked for.</param>
            internal Enumerator(VirtualMemory memory, ulong address, ulong length, MemoryAccessKind access) {
                this.memory = memory;
                this.access = access;
                this.address = address;
                remaining = length;
                Current = default;
            }

            /// <summary>
            /// The current span.
            /// </summary>
            public Span<byte> Current { get; private set; }

            /// <summary>
            /// Moves to the next span.
            /// </summary>
            /// <returns>False at the end of the range.</returns>
            /// <exception cref="InvalidOperationException">The range is no longer accessible, because mappings changed during enumeration.</exception>
            public bool MoveNext() {
                if (remaining == 0)
                    return false;

                if (!memory.TryGetSpanInPage(address, remaining, access, out Span<byte> span))
                    throw new InvalidOperationException("Guest memory mappings changed while a range was in use.");

                Current = span;
                address += (ulong)span.Length;
                remaining -= (ulong)span.Length;
                return true;
            }
        }
    }
}
