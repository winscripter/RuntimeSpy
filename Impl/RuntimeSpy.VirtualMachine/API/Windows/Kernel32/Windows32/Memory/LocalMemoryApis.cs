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

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // The local heap is the process heap, as on 32-bit and 64-bit Windows. Only fixed
    // blocks exist: a local handle is the block's address.
    public partial class WindowsMethods {
        private const uint LMEM_MOVEABLE = 0x2;
        private const uint LMEM_ZEROINIT = 0x40;

        /// <summary>
        /// Allocates a block from the local heap.
        /// </summary>
        /// <param name="uFlags">LMEM_FIXED (0) or LMEM_ZEROINIT; other flags are ignored, but LMEM_MOVEABLE isn't supported yet.</param>
        /// <param name="uBytes">The block's size.</param>
        /// <returns>The block, or NULL: ERROR_NOT_ENOUGH_MEMORY, or ERROR_INVALID_PARAMETER for LMEM_MOVEABLE.</returns>
        public ulong LocalAlloc(uint uFlags, ulong uBytes) {
            if ((uFlags & LMEM_MOVEABLE) != 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            if (!heaps.TryAllocate(processHeap, uBytes, (uFlags & LMEM_ZEROINIT) != 0, out ulong block)) {
                SetLastError(ERROR_NOT_ENOUGH_MEMORY);
                return 0;
            }

            return block;
        }

        /// <summary>
        /// Frees a block from the local heap, such as one FormatMessage allocated.
        /// </summary>
        /// <param name="hMem">The block, or NULL.</param>
        /// <returns>NULL on success; <paramref name="hMem"/> with ERROR_INVALID_HANDLE if it isn't a block.</returns>
        public ulong LocalFree(ulong hMem) {
            if (hMem == 0 || heaps.TryFree(processHeap, hMem))
                return 0;

            SetLastError(ERROR_INVALID_HANDLE);
            return hMem;
        }
    }
}
