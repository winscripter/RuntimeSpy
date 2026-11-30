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
//  Implementation of api-ms-win-crt-heap-l1-1-0.dll
//

// Almost all CRT methods aren't PascalCase, but casing must match with
// the generated ABI code.
#pragma warning disable IDE1006 // Naming rule violation

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // The C runtime's heap is the process heap, as the UCRT's is: what malloc returns,
    // HeapFree(GetProcessHeap()) frees, and the other way round. A request of 0 bytes still
    // gets a block of its own, as on Windows. A failure returns NULL and sets errno to
    // ENOMEM. There's no new handler (_set_new_handler isn't supported), so _callnewh never
    // retries.
    public partial class WindowsMethods {
        /// <summary>
        /// Allocates memory.
        /// </summary>
        /// <param name="size">How many bytes; 0 still gets a block.</param>
        /// <returns>The block, or NULL with errno ENOMEM.</returns>
        public ulong malloc(ulong size) {
            return CrtAllocate(size, zero: false);
        }

        /// <summary>
        /// Allocates zeroed memory for an array.
        /// </summary>
        /// <param name="count">How many elements.</param>
        /// <param name="size">Each one's size in bytes.</param>
        /// <returns>The block, or NULL with errno ENOMEM, also if the total overflows.</returns>
        public ulong calloc(ulong count, ulong size) {
            if (size != 0 && count > ulong.MaxValue / size) {
                SetErrno(ENOMEM);
                return 0;
            }

            return CrtAllocate(count * size, zero: true);
        }

        /// <summary>
        /// Changes a block's size, moving it if need be; what fits stays.
        /// </summary>
        /// <param name="block">The block, or NULL to allocate a new one.</param>
        /// <param name="size">Its new size; 0 frees it.</param>
        /// <returns>The block, perhaps moved; NULL after freeing it, or with errno ENOMEM (the old block stays then).</returns>
        public ulong realloc(ulong block, ulong size) {
            if (block == 0)
                return malloc(size);

            if (size == 0) {
                free(block);
                return 0;
            }

            if (heaps.TryReallocate(processHeap, block, size, zero: false, inPlaceOnly: false, out ulong moved) != Memory.HeapReallocationResult.Success) {
                SetErrno(ENOMEM);
                return 0;
            }

            return moved;
        }

        /// <summary>
        /// Frees a block. NULL does nothing; a pointer that isn't a block is ignored.
        /// </summary>
        /// <param name="block">The block.</param>
        public void free(ulong block) {
            if (block != 0)
                heaps.TryFree(processHeap, block);
        }

        /// <summary>
        /// Calls the new handler, for operator new after malloc fails. There's none.
        /// </summary>
        /// <param name="size">The size that failed.</param>
        /// <returns>0: no handler freed memory, so new throws (or returns NULL).</returns>
        public int _callnewh(ulong size) {
            return 0;
        }

        private ulong CrtAllocate(ulong size, bool zero) {
            if (!heaps.TryAllocate(processHeap, Math.Max(size, 1), zero, out ulong block)) {
                SetErrno(ENOMEM);
                return 0;
            }

            return block;
        }

        /// <summary>
        /// Sets the calling thread's errno, if it can have one.
        /// </summary>
        private void SetErrno(int value) {
            ulong address = _errno();

            if (address != 0)
                memory.TryWriteUInt32(address, (uint)value);
        }
    }
}
