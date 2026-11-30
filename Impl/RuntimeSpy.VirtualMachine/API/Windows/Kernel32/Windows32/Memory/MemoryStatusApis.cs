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
    public partial class WindowsMethods {
        /// <summary>
        /// sizeof(MEMORYSTATUSEX).
        /// </summary>
        private const uint MemoryStatusExSize = 64;

        /// <summary>
        /// Gets the VM's memory use. Physical memory is the VM's RAM; there's no page file,
        /// so the commit limit is the RAM too, and committed memory uses it up.
        /// </summary>
        /// <param name="lpBuffer">The MEMORYSTATUSEX, whose dwLength must be 64.</param>
        /// <returns>Whether it succeeded; ERROR_INVALID_PARAMETER for another dwLength.</returns>
        /// <exception cref="VMAccessViolationException">The structure isn't accessible; on Windows the program would crash too.</exception>
        public bool GlobalMemoryStatusEx(ulong lpBuffer) {
            if (ReadGuestUInt32(lpBuffer) != MemoryStatusExSize) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            VirtualMemory space = memory.AddressSpace;
            ulong total = (ulong)space.CommitLimitPages * VirtualMemory.PageSize;
            ulong available = (ulong)(space.CommitLimitPages - space.SystemCommittedPages) * VirtualMemory.PageSize;
            ulong totalVirtual = space.MaxAddress - VirtualMemory.MinAddress;
            ulong reserved = space.ReservedBytes;

            Span<byte> status = stackalloc byte[(int)MemoryStatusExSize];
            BinaryPrimitives.WriteUInt32LittleEndian(status, MemoryStatusExSize);                                   // dwLength
            BinaryPrimitives.WriteUInt32LittleEndian(status.Slice(4), (uint)((total - available) * 100 / total));   // dwMemoryLoad
            BinaryPrimitives.WriteUInt64LittleEndian(status.Slice(8), total);                                       // ullTotalPhys
            BinaryPrimitives.WriteUInt64LittleEndian(status.Slice(16), available);                                  // ullAvailPhys
            BinaryPrimitives.WriteUInt64LittleEndian(status.Slice(24), total);                                      // ullTotalPageFile
            BinaryPrimitives.WriteUInt64LittleEndian(status.Slice(32), available);                                  // ullAvailPageFile
            BinaryPrimitives.WriteUInt64LittleEndian(status.Slice(40), totalVirtual);                               // ullTotalVirtual
            BinaryPrimitives.WriteUInt64LittleEndian(status.Slice(48), reserved < totalVirtual ? totalVirtual - reserved : 0); // ullAvailVirtual
            BinaryPrimitives.WriteUInt64LittleEndian(status.Slice(56), 0);                                          // ullAvailExtendedVirtual

            if (!memory.TryWrite(lpBuffer, status))
                throw new VMAccessViolationException(lpBuffer, MemoryAccessKind.Write);

            return true;
        }

        /// <summary>
        /// Gets the size of a large page.
        /// </summary>
        /// <returns>0: the VM doesn't support large pages.</returns>
        public ulong GetLargePageMinimum() {
            return 0;
        }
    }
}
