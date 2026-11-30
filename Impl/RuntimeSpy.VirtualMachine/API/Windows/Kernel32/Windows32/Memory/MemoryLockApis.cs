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
        private const uint ERROR_NOT_LOCKED = 158;

        /// <summary>
        /// NUMA_NO_PREFERRED_NODE.
        /// </summary>
        private const uint NumaNoPreferredNode = 0xFFFFFFFF;

        /// <summary>
        /// Locks committed pages in memory. All committed memory stays in the VM's RAM
        /// anyway; the lock only lets VirtualUnlock succeed. There's no working-set quota.
        /// </summary>
        /// <param name="lpAddress">Start of the range.</param>
        /// <param name="dwSize">Size in bytes.</param>
        /// <returns>Whether every page is committed; otherwise ERROR_INVALID_ADDRESS, and nothing is locked.</returns>
        public bool VirtualLock(ulong lpAddress, ulong dwSize) {
            if (memory.AddressSpace.Lock(lpAddress, dwSize) != MemoryResult.Success) {
                SetLastError(ERROR_INVALID_ADDRESS);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Unlocks pages VirtualLock locked.
        /// </summary>
        /// <param name="lpAddress">Start of the range.</param>
        /// <param name="dwSize">Size in bytes.</param>
        /// <returns>Whether it succeeded: ERROR_NOT_LOCKED if any page isn't locked, ERROR_INVALID_ADDRESS if any isn't committed.</returns>
        public bool VirtualUnlock(ulong lpAddress, ulong dwSize) {
            switch (memory.AddressSpace.Unlock(lpAddress, dwSize)) {
                case MemoryResult.Success:
                    return true;
                case MemoryResult.NotLocked:
                    SetLastError(ERROR_NOT_LOCKED);
                    return false;
                default:
                    SetLastError(ERROR_INVALID_ADDRESS);
                    return false;
            }
        }

        /// <summary>
        /// Allocates memory in a process, preferably on a NUMA node: VirtualAlloc, since
        /// there's one process and one node.
        /// </summary>
        /// <param name="hProcess">The process: its pseudo-handle or a real handle.</param>
        /// <param name="lpAddress">As for VirtualAlloc.</param>
        /// <param name="dwSize">As for VirtualAlloc.</param>
        /// <param name="flAllocationType">As for VirtualAlloc.</param>
        /// <param name="flProtect">As for VirtualAlloc.</param>
        /// <param name="nndPreferred">0 or NUMA_NO_PREFERRED_NODE.</param>
        /// <returns>As for VirtualAlloc; NULL with ERROR_INVALID_HANDLE or ERROR_INVALID_PARAMETER for another process or node.</returns>
        public ulong VirtualAllocExNuma(ulong hProcess, ulong lpAddress, ulong dwSize, uint flAllocationType, uint flProtect, uint nndPreferred) {
            if (!IsCurrentProcess(hProcess)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return 0;
            }

            if (nndPreferred != 0 && nndPreferred != NumaNoPreferredNode) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            return VirtualAlloc(lpAddress, dwSize, flAllocationType, flProtect);
        }

        /// <summary>
        /// Gets the highest NUMA node number.
        /// </summary>
        /// <param name="HighestNodeNumber">Receives 0: there's one node.</param>
        /// <returns>TRUE.</returns>
        /// <exception cref="VMAccessViolationException">It isn't writable; on Windows the program would crash too.</exception>
        public bool GetNumaHighestNodeNumber(ulong HighestNodeNumber) {
            WriteGuestUInt32(HighestNodeNumber, 0);
            return true;
        }

        /// <summary>
        /// Gets a process's memory use, as PROCESS_MEMORY_COUNTERS or _EX. All committed
        /// memory is in the working set and charged to the page file, which is the VM's RAM.
        /// </summary>
        /// <param name="Process">The process: its pseudo-handle or a real handle.</param>
        /// <param name="ppsmemCounters">Receives the counters.</param>
        /// <param name="cb">The structure's size: PROCESS_MEMORY_COUNTERS, or larger for _EX's PrivateUsage too.</param>
        /// <returns>Whether it succeeded: ERROR_INVALID_HANDLE, or ERROR_INSUFFICIENT_BUFFER for a smaller structure.</returns>
        /// <exception cref="VMAccessViolationException">The structure isn't writable; on Windows the program would crash too.</exception>
        public bool K32GetProcessMemoryInfo(ulong Process, ulong ppsmemCounters, uint cb) {
            if (!IsCurrentProcess(Process)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            // DWORD cb, DWORD PageFaultCount, then eight SIZE_T counters, and PrivateUsage in _EX.
            int baseSize = 8 + (8 * pointerSize);
            int extendedSize = baseSize + pointerSize;

            if (cb < baseSize) {
                SetLastError(ERROR_INSUFFICIENT_BUFFER);
                return false;
            }

            int size = cb >= extendedSize ? extendedSize : baseSize;
            VirtualMemory space = memory.AddressSpace;
            ulong committed = (ulong)space.CommittedPages * VirtualMemory.PageSize;
            ulong peak = (ulong)space.PeakCommittedPages * VirtualMemory.PageSize;

            byte[] counters = new byte[size];
            BinaryPrimitives.WriteUInt32LittleEndian(counters, (uint)size);
            WritePointerSized(counters.AsSpan(8 + (0 * pointerSize)), peak);       // PeakWorkingSetSize
            WritePointerSized(counters.AsSpan(8 + (1 * pointerSize)), committed);  // WorkingSetSize
            WritePointerSized(counters.AsSpan(8 + (6 * pointerSize)), committed);  // PagefileUsage
            WritePointerSized(counters.AsSpan(8 + (7 * pointerSize)), peak);       // PeakPagefileUsage

            if (size == extendedSize)
                WritePointerSized(counters.AsSpan(8 + (8 * pointerSize)), committed); // PrivateUsage

            if (!memory.TryWrite(ppsmemCounters, counters))
                throw new VMAccessViolationException(ppsmemCounters, MemoryAccessKind.Write);

            return true;
        }
    }
}
