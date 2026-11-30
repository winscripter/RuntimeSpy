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

using RuntimeSpy.Contracts.VirtualMachine;
using RuntimeSpy.VirtualMachine.Memory;
using System.Buffers.Binary;

namespace RuntimeSpy.VirtualMachine.Threading {
    /// <summary>
    /// Thread stacks that grow as Windows' do: the whole stack is reserved, only its top
    /// is committed, and guard pages below the committed part move down as the thread
    /// touches them.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The TEB keeps the stack's state, in the fields Windows uses: StackBase (its top),
    /// StackLimit (the lowest committed address), DeallocationStack (the reservation's
    /// base) and GuaranteedStackBytes (from SetThreadStackGuarantee).
    /// </para>
    /// <para>
    /// The guard region is a page plus the thread's guarantee. Touching it commits it, and
    /// a new guard region goes below. When there's no room left for one, the rest of the
    /// stack (but its lowest page, which is never committed) is committed for handlers to
    /// use, and the access raises STATUS_STACK_OVERFLOW. Running past that is an access
    /// violation, as on Windows. A larger guarantee takes effect the next time the stack
    /// grows.
    /// </para>
    /// </remarks>
    internal sealed class ThreadStacks {
        private readonly VirtualMemory space;
        private readonly IVMProcessService process;
        private readonly int pointerSize;

        // TEB field offsets, which differ between the 32-bit and the 64-bit TEB.
        private readonly ulong stackBaseOffset;
        private readonly ulong stackLimitOffset;
        private readonly ulong deallocationStackOffset;
        private readonly ulong guaranteedStackBytesOffset;

        /// <summary>
        /// Creates the manager for a process's thread stacks.
        /// </summary>
        /// <param name="space">The process's address space.</param>
        /// <param name="process">The process, for the running thread's TEB.</param>
        /// <param name="bitness">The program's bitness: 32 or 64.</param>
        public ThreadStacks(VirtualMemory space, IVMProcessService process, int bitness) {
            this.space = space;
            this.process = process;
            pointerSize = bitness / 8;

            (stackBaseOffset, stackLimitOffset, deallocationStackOffset, guaranteedStackBytesOffset) = GetTebOffsets(bitness);
        }

        /// <summary>
        /// Where the TEB keeps the stack's state: StackBase, StackLimit, DeallocationStack
        /// and GuaranteedStackBytes.
        /// </summary>
        /// <param name="bitness">The program's bitness: 32 or 64.</param>
        /// <returns>The offsets.</returns>
        public static (ulong StackBase, ulong StackLimit, ulong DeallocationStack, ulong GuaranteedStackBytes) GetTebOffsets(int bitness) {
            return bitness == 32 ? (0x04UL, 0x08UL, 0xE0CUL, 0xF78UL) : (0x08UL, 0x10UL, 0x1478UL, 0x1748UL);
        }

        /// <summary>
        /// Allocates a stack: reserves all of it, commits its top, and puts a guard page below.
        /// </summary>
        /// <param name="space">The address space.</param>
        /// <param name="reserve">How much to reserve; rounded up to 64 KiB, and at least that.</param>
        /// <param name="commit">How much to commit at first; rounded up to a page, at least one.</param>
        /// <param name="deallocationStack">The reservation's base.</param>
        /// <param name="stackBase">The stack's top: the first address above it.</param>
        /// <param name="stackLimit">The lowest committed address.</param>
        /// <returns>False if there isn't enough address space or memory.</returns>
        public static bool TryAllocate(VirtualMemory space, ulong reserve, ulong commit, out ulong deallocationStack, out ulong stackBase, out ulong stackLimit) {
            stackBase = 0;
            stackLimit = 0;

            ulong granularity = VirtualMemory.AllocationGranularity;
            reserve = Math.Max(granularity, (reserve + granularity - 1) & ~(granularity - 1));

            // At least one page for the guard and one that's never committed stay below.
            commit = Math.Clamp((commit + VirtualMemory.PageMask) & ~VirtualMemory.PageMask, VirtualMemory.PageSize, reserve - (2 * (ulong)VirtualMemory.PageSize));

            if (space.Reserve(0, reserve, PageProtection.ReadWrite, RegionType.Private, out deallocationStack) != MemoryResult.Success)
                return false;

            stackBase = deallocationStack + reserve;
            stackLimit = stackBase - commit;

            if (space.Commit(stackLimit, commit, PageProtection.ReadWrite, out _) != MemoryResult.Success ||
                space.Commit(stackLimit - VirtualMemory.PageSize, VirtualMemory.PageSize, PageProtection.ReadWrite | PageProtection.Guard, out _) != MemoryResult.Success) {
                space.Release(deallocationStack);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Handles a guard page the running thread touched: grows the thread's stack if
        /// the page is its stack guard.
        /// </summary>
        /// <param name="address">The address touched.</param>
        /// <returns>What was done: nothing for a guard page that isn't the stack's.</returns>
        public GuardPageResult OnGuardPage(ulong address) {
            ulong teb = process.CurrentThreadEnvironmentBlock;
            ulong limit = ReadPointer(teb + stackLimitOffset);
            ulong bottom = ReadPointer(teb + deallocationStackOffset);
            ulong page = address & ~VirtualMemory.PageMask;

            if (page < bottom || page >= limit)
                return GuardPageResult.Unhandled;

            uint guarantee = ReadUInt32(teb + guaranteedStackBytesOffset);
            ulong guardSize = VirtualMemory.PageSize + (((ulong)guarantee + VirtualMemory.PageMask) & ~VirtualMemory.PageMask);

            // Everything from the touched page up to the old limit becomes ordinary stack.
            if (space.Commit(page, limit - page, PageProtection.ReadWrite, out _) != MemoryResult.Success)
                return GuardPageResult.Overflow;

            ulong lowest = bottom + VirtualMemory.PageSize;

            if (page < lowest + guardSize) {
                // No room for another guard region: what's left is for the handlers.
                if (page > lowest && space.Commit(lowest, page - lowest, PageProtection.ReadWrite, out _) != MemoryResult.Success)
                    lowest = page;

                WritePointer(teb + stackLimitOffset, Math.Min(page, lowest));
                return GuardPageResult.Overflow;
            }

            if (space.Commit(page - guardSize, guardSize, PageProtection.ReadWrite | PageProtection.Guard, out _) != MemoryResult.Success) {
                WritePointer(teb + stackLimitOffset, page);
                return GuardPageResult.Overflow;
            }

            WritePointer(teb + stackLimitOffset, page);
            return GuardPageResult.Grown;
        }

        private ulong ReadPointer(ulong address) {
            Span<byte> bytes = stackalloc byte[8];
            bytes = bytes.Slice(0, pointerSize);

            if (!space.TryReadPrivileged(address, bytes))
                return 0;

            return pointerSize == 4 ? BinaryPrimitives.ReadUInt32LittleEndian(bytes) : BinaryPrimitives.ReadUInt64LittleEndian(bytes);
        }

        private uint ReadUInt32(ulong address) {
            Span<byte> bytes = stackalloc byte[4];
            return space.TryReadPrivileged(address, bytes) ? BinaryPrimitives.ReadUInt32LittleEndian(bytes) : 0;
        }

        private void WritePointer(ulong address, ulong value) {
            Span<byte> bytes = stackalloc byte[8];

            if (pointerSize == 4)
                BinaryPrimitives.WriteUInt32LittleEndian(bytes, (uint)value);
            else
                BinaryPrimitives.WriteUInt64LittleEndian(bytes, value);

            space.WritePrivileged(address, bytes.Slice(0, pointerSize));
        }
    }
}
