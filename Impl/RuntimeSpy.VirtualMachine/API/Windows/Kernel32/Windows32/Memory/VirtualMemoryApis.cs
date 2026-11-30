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
        // flAllocationType, dwFreeType and MEMORY_BASIC_INFORMATION values (winnt.h).
        private const uint MEM_COMMIT = 0x1000;
        private const uint MEM_RESERVE = 0x2000;
        private const uint MEM_DECOMMIT = 0x4000;
        private const uint MEM_RELEASE = 0x8000;
        private const uint MEM_FREE = 0x10000;
        private const uint MEM_PRIVATE = 0x20000;
        private const uint MEM_MAPPED = 0x40000;
        private const uint MEM_RESET = 0x80000;
        private const uint MEM_TOP_DOWN = 0x100000;
        private const uint MEM_IMAGE = 0x1000000;

        // Page protections (winnt.h).
        private const uint PAGE_NOACCESS = 0x01;
        private const uint PAGE_READONLY = 0x02;
        private const uint PAGE_READWRITE = 0x04;
        private const uint PAGE_WRITECOPY = 0x08;
        private const uint PAGE_EXECUTE = 0x10;
        private const uint PAGE_EXECUTE_READ = 0x20;
        private const uint PAGE_EXECUTE_READWRITE = 0x40;
        private const uint PAGE_EXECUTE_WRITECOPY = 0x80;
        private const uint PAGE_GUARD = 0x100;
        private const uint PAGE_NOCACHE = 0x200;
        private const uint PAGE_WRITECOMBINE = 0x400;

        // SYSTEM_INFO values.
        private const ushort PROCESSOR_ARCHITECTURE_INTEL = 0;
        private const ushort PROCESSOR_ARCHITECTURE_AMD64 = 9;
        private const uint PROCESSOR_INTEL_PENTIUM = 586;
        private const uint PROCESSOR_AMD_X8664 = 8664;

        /// <summary>
        /// Reserves and/or commits pages in the program's address space.
        /// </summary>
        /// <param name="lpAddress">Where to allocate, or 0 to let the VM choose.</param>
        /// <param name="dwSize">Size in bytes.</param>
        /// <param name="flAllocationType">MEM_RESERVE, MEM_COMMIT or both, optionally with MEM_TOP_DOWN; or MEM_RESET.</param>
        /// <param name="flProtect">Protection for committed pages, such as PAGE_READWRITE.</param>
        /// <returns>The base of the allocated pages, or 0 on failure.</returns>
        /// <remarks>
        /// <para>
        /// Committing without an address also reserves, as on Windows. Reserving and
        /// committing together commits the whole new reservation, and fails as a whole.
        /// </para>
        /// <para>
        /// MEM_TOP_DOWN is accepted and ignored, and MEM_RESET keeps the contents (which
        /// Windows allows). PAGE_GUARD makes the first access to each page raise
        /// STATUS_GUARD_PAGE_VIOLATION, which also removes it.
        /// </para>
        /// </remarks>
        public ulong VirtualAlloc(ulong lpAddress, ulong dwSize, uint flAllocationType, uint flProtect) {
            VirtualMemory space = memory.AddressSpace;
            uint type = flAllocationType & ~MEM_TOP_DOWN;

            if (dwSize == 0 || !TryGetPageProtection(flProtect, out PageProtection protection)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            if (type == MEM_RESET) {
                if (!space.Query(lpAddress, out MemoryRegionInfo info) || info.State != RegionState.Committed) {
                    SetLastError(ERROR_INVALID_ADDRESS);
                    return 0;
                }

                return lpAddress & ~VirtualMemory.PageMask;
            }

            bool reserve = (type & MEM_RESERVE) != 0;
            bool commit = (type & MEM_COMMIT) != 0;

            if ((type & ~(MEM_RESERVE | MEM_COMMIT)) != 0 || !(reserve || commit)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            if (commit && lpAddress == 0)
                reserve = true;

            MemoryResult result;

            if (reserve) {
                result = space.Reserve(lpAddress, dwSize, protection, RegionType.Private, out ulong reservation);

                if (result != MemoryResult.Success) {
                    SetLastError(GetMemoryError(result));
                    return 0;
                }

                if (!commit)
                    return reservation;

                result = space.Commit(lpAddress != 0 ? lpAddress : reservation, dwSize, protection, out _);

                if (result != MemoryResult.Success) {
                    space.Release(reservation);
                    SetLastError(GetMemoryError(result));
                    return 0;
                }

                return reservation;
            }

            result = space.Commit(lpAddress, dwSize, protection, out ulong first);

            if (result != MemoryResult.Success) {
                SetLastError(GetMemoryError(result));
                return 0;
            }

            return first;
        }

        /// <summary>
        /// Decommits pages or releases a whole reservation.
        /// </summary>
        /// <param name="lpAddress">Start of the pages; for MEM_RELEASE, the reservation's base.</param>
        /// <param name="dwSize">Size in bytes; must be 0 for MEM_RELEASE. For MEM_DECOMMIT, 0 means the whole reservation.</param>
        /// <param name="dwFreeType">MEM_DECOMMIT or MEM_RELEASE.</param>
        /// <returns>Whether it succeeded.</returns>
        /// <remarks>
        /// The program's image and the import thunks can't be freed this way.
        /// </remarks>
        public bool VirtualFree(ulong lpAddress, ulong dwSize, uint dwFreeType) {
            VirtualMemory space = memory.AddressSpace;
            MemoryResult result;

            if (dwFreeType == MEM_RELEASE) {
                if (dwSize != 0) {
                    SetLastError(ERROR_INVALID_PARAMETER);
                    return false;
                }

                result = space.Release(lpAddress);
            } else if (dwFreeType == MEM_DECOMMIT) {
                result = space.Decommit(lpAddress, dwSize);
            } else {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            if (result != MemoryResult.Success) {
                SetLastError(GetMemoryError(result));
                return false;
            }

            return true;
        }

        /// <summary>
        /// Changes the protection of committed pages.
        /// </summary>
        /// <param name="lpAddress">Start of the pages.</param>
        /// <param name="dwSize">Size in bytes.</param>
        /// <param name="flNewProtect">The new protection, such as PAGE_EXECUTE_READ.</param>
        /// <param name="lpflOldProtect">Receives the previous protection of the first page. Required.</param>
        /// <returns>Whether it succeeded. Fails with ERROR_INVALID_ADDRESS if any page isn't committed.</returns>
        public bool VirtualProtect(ulong lpAddress, ulong dwSize, uint flNewProtect, ulong lpflOldProtect) {
            if (!TryGetPageProtection(flNewProtect, out PageProtection protection)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            // Windows requires a valid lpflOldProtect and changes nothing without one.
            if (!memory.TryGetRange(lpflOldProtect, 4, MemoryAccessKind.Write, out _)) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            MemoryResult result = memory.AddressSpace.Protect(lpAddress, dwSize, protection, out PageProtection oldProtection);

            if (result != MemoryResult.Success) {
                SetLastError(GetMemoryError(result));
                return false;
            }

            memory.TryWriteUInt32(lpflOldProtect, GetWin32Protection(oldProtection));
            return true;
        }

        /// <summary>
        /// Describes the run of pages an address lies in (MEMORY_BASIC_INFORMATION).
        /// </summary>
        /// <param name="lpAddress">Any address in user space.</param>
        /// <param name="lpBuffer">Receives the MEMORY_BASIC_INFORMATION.</param>
        /// <param name="dwLength">Size of the buffer in bytes.</param>
        /// <returns>The number of bytes written (28 for 32-bit programs, 48 for 64-bit), or 0 on failure.</returns>
        public ulong VirtualQuery(ulong lpAddress, ulong lpBuffer, ulong dwLength) {
            int size = pointerSize == 4 ? 28 : 48;

            if (dwLength < (ulong)size) {
                SetLastError(ERROR_BAD_LENGTH);
                return 0;
            }

            if (!memory.AddressSpace.Query(lpAddress, out MemoryRegionInfo info)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            uint state = info.State switch {
                RegionState.Free => MEM_FREE,
                RegionState.Reserved => MEM_RESERVE,
                _ => MEM_COMMIT,
            };

            uint protect = info.State switch {
                RegionState.Free => PAGE_NOACCESS,
                RegionState.Reserved => 0,
                _ => GetWin32Protection(info.Protection),
            };

            uint allocationProtect = info.State == RegionState.Free ? 0 : GetWin32Protection(info.AllocationProtection);

            uint type = info.Type switch {
                RegionType.Private => MEM_PRIVATE,
                RegionType.Image => MEM_IMAGE,
                RegionType.Mapped => MEM_MAPPED,
                _ => 0,
            };

            Span<byte> buffer = stackalloc byte[48];
            buffer = buffer.Slice(0, size);
            buffer.Clear();

            if (pointerSize == 4) {
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(0), (uint)info.BaseAddress);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(4), (uint)info.AllocationBase);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(8), allocationProtect);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(12), (uint)info.RegionSize);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(16), state);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(20), protect);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(24), type);
            } else {
                // PartitionId (2 bytes) and padding stay zero.
                BinaryPrimitives.WriteUInt64LittleEndian(buffer.Slice(0), info.BaseAddress);
                BinaryPrimitives.WriteUInt64LittleEndian(buffer.Slice(8), info.AllocationBase);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(16), allocationProtect);
                BinaryPrimitives.WriteUInt64LittleEndian(buffer.Slice(24), info.RegionSize);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(32), state);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(36), protect);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(40), type);
            }

            if (!memory.TryWrite(lpBuffer, buffer)) {
                SetLastError(ERROR_NOACCESS);
                return 0;
            }

            return (ulong)size;
        }

        /// <summary>
        /// Describes the VM's processor and memory layout (SYSTEM_INFO): one processor,
        /// 4 KiB pages, 64 KiB allocation granularity and the user address range.
        /// </summary>
        /// <param name="lpSystemInfo">Receives the SYSTEM_INFO.</param>
        /// <exception cref="VMAccessViolationException"><paramref name="lpSystemInfo"/> isn't writable; on Windows the program would crash too.</exception>
        public void GetSystemInfo(ulong lpSystemInfo) {
            VirtualMemory space = memory.AddressSpace;
            bool is32Bit = pointerSize == 4;

            // Family 6, model 0x3A, stepping 9, matching what CPUID reports.
            const ushort processorLevel = 6;
            const ushort processorRevision = 0x3A09;

            Span<byte> buffer = stackalloc byte[48];
            buffer = buffer.Slice(0, is32Bit ? 36 : 48);
            buffer.Clear();

            BinaryPrimitives.WriteUInt16LittleEndian(buffer.Slice(0), is32Bit ? PROCESSOR_ARCHITECTURE_INTEL : PROCESSOR_ARCHITECTURE_AMD64);
            BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(4), VirtualMemory.PageSize);

            if (is32Bit) {
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(8), (uint)VirtualMemory.MinAddress);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(12), (uint)(space.MaxAddress - 1));
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(16), 1); // dwActiveProcessorMask
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(20), 1); // dwNumberOfProcessors
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(24), PROCESSOR_INTEL_PENTIUM);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(28), (uint)VirtualMemory.AllocationGranularity);
                BinaryPrimitives.WriteUInt16LittleEndian(buffer.Slice(32), processorLevel);
                BinaryPrimitives.WriteUInt16LittleEndian(buffer.Slice(34), processorRevision);
            } else {
                BinaryPrimitives.WriteUInt64LittleEndian(buffer.Slice(8), VirtualMemory.MinAddress);
                BinaryPrimitives.WriteUInt64LittleEndian(buffer.Slice(16), space.MaxAddress - 1);
                BinaryPrimitives.WriteUInt64LittleEndian(buffer.Slice(24), 1); // dwActiveProcessorMask
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(32), 1); // dwNumberOfProcessors
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(36), PROCESSOR_AMD_X8664);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(40), (uint)VirtualMemory.AllocationGranularity);
                BinaryPrimitives.WriteUInt16LittleEndian(buffer.Slice(44), processorLevel);
                BinaryPrimitives.WriteUInt16LittleEndian(buffer.Slice(46), processorRevision);
            }

            if (!memory.TryWrite(lpSystemInfo, buffer))
                throw new VMAccessViolationException(lpSystemInfo, MemoryAccessKind.Write);
        }

        /// <summary>
        /// Maps a Win32 page protection to the VM's.
        /// </summary>
        /// <param name="flProtect">A PAGE_* value, optionally with PAGE_GUARD, or PAGE_NOCACHE or PAGE_WRITECOMBINE (which are ignored).</param>
        /// <param name="protection">The VM's protection.</param>
        /// <returns>False for unknown values, and for PAGE_GUARD with PAGE_NOACCESS, as on Windows.</returns>
        private static bool TryGetPageProtection(uint flProtect, out PageProtection protection) {
            if ((flProtect & PAGE_GUARD) != 0) {
                bool valid = TryGetPageProtection(flProtect & ~PAGE_GUARD, out protection) && protection != PageProtection.None;
                protection |= PageProtection.Guard;
                return valid;
            }

            switch (flProtect & ~(PAGE_NOCACHE | PAGE_WRITECOMBINE)) {
                case PAGE_NOACCESS:
                    protection = PageProtection.None;
                    return true;
                case PAGE_READONLY:
                    protection = PageProtection.Read;
                    return true;
                case PAGE_READWRITE:
                case PAGE_WRITECOPY:
                    protection = PageProtection.ReadWrite;
                    return true;
                case PAGE_EXECUTE:
                    protection = PageProtection.Execute;
                    return true;
                case PAGE_EXECUTE_READ:
                    protection = PageProtection.ReadExecute;
                    return true;
                case PAGE_EXECUTE_READWRITE:
                case PAGE_EXECUTE_WRITECOPY:
                    protection = PageProtection.All;
                    return true;
                default:
                    protection = PageProtection.None;
                    return false;
            }
        }

        /// <summary>
        /// Maps the VM's page protection to the Win32 value reported to programs.
        /// </summary>
        /// <param name="protection">The VM's protection.</param>
        /// <returns>The matching PAGE_* value.</returns>
        private static uint GetWin32Protection(PageProtection protection) {
            if ((protection & PageProtection.Guard) != 0)
                return GetWin32Protection(protection & ~PageProtection.Guard) | PAGE_GUARD;

            return protection switch {
                PageProtection.None => PAGE_NOACCESS,
                PageProtection.Read => PAGE_READONLY,
                PageProtection.Write or PageProtection.ReadWrite => PAGE_READWRITE,
                PageProtection.Execute => PAGE_EXECUTE,
                PageProtection.ReadExecute => PAGE_EXECUTE_READ,
                _ => PAGE_EXECUTE_READWRITE,
            };
        }

        /// <summary>
        /// Maps an address space failure to the Win32 error code reported to programs.
        /// </summary>
        /// <param name="result">The failure.</param>
        /// <returns>The error code.</returns>
        private static uint GetMemoryError(MemoryResult result) {
            return result switch {
                MemoryResult.InvalidAddress => ERROR_INVALID_ADDRESS,
                MemoryResult.NoAddressSpace => ERROR_NOT_ENOUGH_MEMORY,
                MemoryResult.CommitLimit => ERROR_COMMITMENT_LIMIT,
                _ => ERROR_INVALID_PARAMETER,
            };
        }
    }
}
