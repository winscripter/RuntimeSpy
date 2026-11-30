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

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // Interlocked singly linked lists (SLIST_HEADER), kept in the program's memory as
    // Windows lays them out:
    //
    //   32-bit, 8 bytes:   pointer Next, WORD Depth, WORD Sequence.
    //   64-bit, 16 bytes:  ULONGLONG Depth:16 | Sequence:48, then ULONGLONG
    //                      Reserved:4 | NextEntry:60, which is the first entry's address
    //                      since entries are 16-byte aligned.
    //
    // Each entry starts with its Next pointer. With one thread, every operation is atomic.
    public partial class WindowsMethods {
        /// <summary>
        /// Raised by InitializeSListHead for a 64-bit header that isn't 16-byte aligned.
        /// </summary>
        private const uint STATUS_DATATYPE_MISALIGNMENT = 0x80000002;

        /// <summary>
        /// Initializes an empty list.
        /// </summary>
        /// <param name="ListHead">The SLIST_HEADER.</param>
        /// <exception cref="VMAccessViolationException">It isn't writable; on Windows the program would crash too.</exception>
        public void InitializeSListHead(ulong ListHead) {
            if (pointerSize == 8 && (ListHead & 0xF) != 0) {
                exceptions.RaiseException(STATUS_DATATYPE_MISALIGNMENT, EXCEPTION_NONCONTINUABLE, ReadOnlySpan<ulong>.Empty);
                return;
            }

            WriteSListHeader(ListHead, 0, 0, 0);
        }

        /// <summary>
        /// Adds an entry to the front of a list.
        /// </summary>
        /// <param name="ListHead">The SLIST_HEADER.</param>
        /// <param name="ListEntry">The entry.</param>
        /// <returns>The previous first entry, or NULL.</returns>
        /// <exception cref="VMAccessViolationException">The header or entry isn't accessible; on Windows the program would crash too.</exception>
        public ulong InterlockedPushEntrySList(ulong ListHead, ulong ListEntry) {
            ReadSListHeader(ListHead, out ulong first, out ushort depth, out ulong sequence);
            WriteGuestPointer(ListEntry, first);
            WriteSListHeader(ListHead, ListEntry, (ushort)(depth + 1), sequence + 1);
            return first;
        }

        /// <summary>
        /// Removes the first entry of a list.
        /// </summary>
        /// <param name="ListHead">The SLIST_HEADER.</param>
        /// <returns>The entry, or NULL if the list is empty.</returns>
        /// <exception cref="VMAccessViolationException">The header or entry isn't accessible; on Windows the program would crash too.</exception>
        public ulong InterlockedPopEntrySList(ulong ListHead) {
            ReadSListHeader(ListHead, out ulong first, out ushort depth, out ulong sequence);

            if (first == 0)
                return 0;

            WriteSListHeader(ListHead, ReadGuestPointer(first), (ushort)(depth - 1), sequence + 1);
            return first;
        }

        /// <summary>
        /// Removes every entry of a list at once.
        /// </summary>
        /// <param name="ListHead">The SLIST_HEADER.</param>
        /// <returns>The first entry, whose Next pointers still link the others, or NULL.</returns>
        /// <exception cref="VMAccessViolationException">The header isn't accessible; on Windows the program would crash too.</exception>
        public ulong InterlockedFlushSList(ulong ListHead) {
            ReadSListHeader(ListHead, out ulong first, out _, out ulong sequence);

            if (first != 0)
                WriteSListHeader(ListHead, 0, 0, sequence);

            return first;
        }

        /// <summary>
        /// Gets how many entries a list has.
        /// </summary>
        /// <param name="ListHead">The SLIST_HEADER.</param>
        /// <returns>The depth.</returns>
        /// <exception cref="VMAccessViolationException">The header isn't readable; on Windows the program would crash too.</exception>
        public ushort QueryDepthSList(ulong ListHead) {
            ReadSListHeader(ListHead, out _, out ushort depth, out _);
            return depth;
        }

        private void ReadSListHeader(ulong header, out ulong first, out ushort depth, out ulong sequence) {
            Span<byte> bytes = stackalloc byte[16];
            bytes = bytes.Slice(0, pointerSize * 2);

            if (!memory.TryRead(header, bytes))
                throw new VMAccessViolationException(header, MemoryAccessKind.Read);

            if (pointerSize == 4) {
                first = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
                depth = BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(4));
                sequence = BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(6));
            } else {
                ulong low = BinaryPrimitives.ReadUInt64LittleEndian(bytes);
                depth = (ushort)low;
                sequence = low >> 16;
                first = BinaryPrimitives.ReadUInt64LittleEndian(bytes.Slice(8)) & ~0xFUL;
            }
        }

        private void WriteSListHeader(ulong header, ulong first, ushort depth, ulong sequence) {
            Span<byte> bytes = stackalloc byte[16];
            bytes = bytes.Slice(0, pointerSize * 2);

            if (pointerSize == 4) {
                BinaryPrimitives.WriteUInt32LittleEndian(bytes, (uint)first);
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.Slice(4), depth);
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.Slice(6), (ushort)sequence);
            } else {
                BinaryPrimitives.WriteUInt64LittleEndian(bytes, depth | ((sequence & 0xFFFFFFFFFFFF) << 16));
                BinaryPrimitives.WriteUInt64LittleEndian(bytes.Slice(8), first & ~0xFUL);
            }

            if (!memory.TryWrite(header, bytes))
                throw new VMAccessViolationException(header, MemoryAccessKind.Write);
        }
    }
}
