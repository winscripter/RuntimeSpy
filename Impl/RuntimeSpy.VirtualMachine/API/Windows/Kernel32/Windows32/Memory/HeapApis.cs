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

namespace RuntimeSpy.VirtualMachine.API.Windows {
    public partial class WindowsMethods {
        // Heap flags (winnt.h). HEAP_NO_SERIALIZE (0x1) needs no handling: there is one thread.
        private const uint HEAP_GENERATE_EXCEPTIONS = 0x4;
        private const uint HEAP_ZERO_MEMORY = 0x8;
        private const uint HEAP_REALLOC_IN_PLACE_ONLY = 0x10;
        private const uint HEAP_CREATE_ENABLE_EXECUTE = 0x40000;

        /// <summary>
        /// Raised for failed heap allocations under HEAP_GENERATE_EXCEPTIONS.
        /// </summary>
        private const uint STATUS_NO_MEMORY = 0xC0000017;

        private readonly HeapManager heaps;

        /// <summary>
        /// The process heap, created with the process.
        /// </summary>
        private readonly ulong processHeap;

        /// <summary>
        /// Gets the process heap.
        /// </summary>
        /// <returns>The process heap's handle.</returns>
        public ulong GetProcessHeap() {
            return processHeap;
        }

        /// <summary>
        /// Creates a private heap.
        /// </summary>
        /// <param name="flOptions">HEAP_GENERATE_EXCEPTIONS and HEAP_CREATE_ENABLE_EXECUTE are honored; HEAP_NO_SERIALIZE needs no handling.</param>
        /// <param name="dwInitialSize">Ignored; segments are committed as they're created.</param>
        /// <param name="dwMaximumSize">0 for a growable heap, otherwise the heap's fixed size.</param>
        /// <returns>The heap's handle, or NULL with ERROR_NOT_ENOUGH_MEMORY.</returns>
        public ulong HeapCreate(uint flOptions, ulong dwInitialSize, ulong dwMaximumSize) {
            bool executable = (flOptions & HEAP_CREATE_ENABLE_EXECUTE) != 0;
            bool generatesExceptions = (flOptions & HEAP_GENERATE_EXCEPTIONS) != 0;

            if (!heaps.TryCreateHeap(dwMaximumSize, executable, generatesExceptions, out ulong handle)) {
                SetLastError(ERROR_NOT_ENOUGH_MEMORY);
                return 0;
            }

            return handle;
        }

        /// <summary>
        /// Destroys a private heap and all its blocks.
        /// </summary>
        /// <param name="hHeap">The heap's handle.</param>
        /// <returns>Whether it succeeded. The process heap can't be destroyed.</returns>
        public bool HeapDestroy(ulong hHeap) {
            if (hHeap == processHeap || !heaps.TryDestroyHeap(hHeap)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Allocates a block from a heap.
        /// </summary>
        /// <param name="hHeap">The heap's handle.</param>
        /// <param name="dwFlags">HEAP_ZERO_MEMORY and HEAP_GENERATE_EXCEPTIONS are honored.</param>
        /// <param name="dwBytes">Size in bytes.</param>
        /// <returns>
        /// The block, aligned to 8 bytes (32-bit) or 16 bytes (64-bit), or NULL. Like
        /// Windows, a failure doesn't set the last error; with HEAP_GENERATE_EXCEPTIONS
        /// it raises STATUS_NO_MEMORY instead.
        /// </returns>
        public ulong HeapAlloc(ulong hHeap, uint dwFlags, ulong dwBytes) {
            if (heaps.TryAllocate(hHeap, dwBytes, (dwFlags & HEAP_ZERO_MEMORY) != 0, out ulong address))
                return address;

            RaiseNoMemoryIfRequested(hHeap, dwFlags);
            return 0;
        }

        /// <summary>
        /// Frees a block.
        /// </summary>
        /// <param name="hHeap">The heap's handle.</param>
        /// <param name="dwFlags">Ignored.</param>
        /// <param name="lpMem">The block, or NULL (which succeeds and does nothing).</param>
        /// <returns>Whether it succeeded; ERROR_INVALID_PARAMETER if the block isn't one of the heap's.</returns>
        public bool HeapFree(ulong hHeap, uint dwFlags, ulong lpMem) {
            if (lpMem == 0)
                return true;

            if (!heaps.TryFree(hHeap, lpMem)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Resizes a block, moving it if needed, keeping its contents.
        /// </summary>
        /// <param name="hHeap">The heap's handle.</param>
        /// <param name="dwFlags">HEAP_ZERO_MEMORY, HEAP_REALLOC_IN_PLACE_ONLY and HEAP_GENERATE_EXCEPTIONS are honored.</param>
        /// <param name="lpMem">The block.</param>
        /// <param name="dwBytes">The new size in bytes.</param>
        /// <returns>The block's address afterwards, or NULL; the block is then unchanged.</returns>
        public ulong HeapReAlloc(ulong hHeap, uint dwFlags, ulong lpMem, ulong dwBytes) {
            HeapReallocationResult result = heaps.TryReallocate(hHeap, lpMem, dwBytes,
                (dwFlags & HEAP_ZERO_MEMORY) != 0, (dwFlags & HEAP_REALLOC_IN_PLACE_ONLY) != 0, out ulong address);

            if (result == HeapReallocationResult.Success)
                return address;

            if (result == HeapReallocationResult.InvalidPointer)
                SetLastError(ERROR_INVALID_PARAMETER);
            else
                RaiseNoMemoryIfRequested(hHeap, dwFlags);

            return 0;
        }

        /// <summary>
        /// Gets the size of a block.
        /// </summary>
        /// <param name="hHeap">The heap's handle.</param>
        /// <param name="dwFlags">Ignored.</param>
        /// <param name="lpMem">The block.</param>
        /// <returns>The size it was allocated or last resized with, or (SIZE_T)-1 if it isn't one of the heap's blocks.</returns>
        public ulong HeapSize(ulong hHeap, uint dwFlags, ulong lpMem) {
            return heaps.TryGetSize(hHeap, lpMem, out ulong size) ? size : ulong.MaxValue;
        }

        /// <summary>
        /// Raises STATUS_NO_MEMORY for a failed allocation if the call or the heap asks for
        /// it (HEAP_GENERATE_EXCEPTIONS). Continuing the exception makes the call return NULL.
        /// </summary>
        /// <param name="heap">The heap's handle.</param>
        /// <param name="flags">The call's flags.</param>
        private void RaiseNoMemoryIfRequested(ulong heap, uint flags) {
            if (heaps.IsHeap(heap) && ((flags & HEAP_GENERATE_EXCEPTIONS) != 0 || heaps.GeneratesExceptions(heap)))
                exceptions.RaiseException(STATUS_NO_MEMORY, 0, ReadOnlySpan<ulong>.Empty);
        }
    }
}
