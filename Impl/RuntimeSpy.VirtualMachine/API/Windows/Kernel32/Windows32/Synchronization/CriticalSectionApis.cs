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
    // CRITICAL_SECTION (RTL_CRITICAL_SECTION) fields, as on Windows Vista and later:
    //
    //   DebugInfo       pointer   (PVOID)-1: no debug info, the default since Windows 8.
    //   LockCount       LONG      Bit 0 set means free: -1 when free, -2 when held. Each
    //                             waiting thread subtracts 4: -6 is held with one waiter.
    //   RecursionCount  LONG      How many times the owner has entered it.
    //   OwningThread    HANDLE    The owner's thread ID, or 0.
    //   LockSemaphore   HANDLE    The event waiters sleep on; the VM keeps waiters itself,
    //                             so always 0.
    //   SpinCount       ULONG_PTR The spin count, and flags in the high byte.
    //
    // Being zeroed (never initialized, or deleted) reads as held by thread 0, which
    // makes entering it wait forever: a deadlock, as on Windows.
    public partial class WindowsMethods {
        // RTL_CRITICAL_SECTION_FLAG_* bits allowed in InitializeCriticalSectionEx's flags.
        private const uint CRITICAL_SECTION_FLAG_BITS = 0xFF000000;

        /// <summary>
        /// The VM has one processor, and on single-processor systems Windows ignores spin
        /// counts and stores 0.
        /// </summary>
        private const uint SingleProcessorSpinCount = 0;

        private const uint LockCountFree = 0xFFFFFFFF;
        private const uint LockCountFreeBit = 0x1;

        /// <summary>
        /// What each waiting thread takes off LockCount.
        /// </summary>
        private const uint LockCountWaiter = 4;

        private ulong CriticalSectionLockCount(ulong cs) => cs + (ulong)pointerSize;
        private ulong CriticalSectionRecursionCount(ulong cs) => cs + (ulong)pointerSize + 4;
        private ulong CriticalSectionOwningThread(ulong cs) => cs + (ulong)pointerSize + 8;
        private ulong CriticalSectionLockSemaphore(ulong cs) => cs + (2 * (ulong)pointerSize) + 8;
        private ulong CriticalSectionSpinCount(ulong cs) => cs + (3 * (ulong)pointerSize) + 8;

        /// <summary>
        /// Initializes a critical section: free, with no owner.
        /// </summary>
        /// <param name="lpCriticalSection">The CRITICAL_SECTION.</param>
        /// <exception cref="VMAccessViolationException">It isn't writable; on Windows the program would crash too.</exception>
        public void InitializeCriticalSection(ulong lpCriticalSection) {
            InitializeCriticalSectionCore(lpCriticalSection, 0);
        }

        /// <summary>
        /// Initializes a critical section with a spin count, which the VM ignores like
        /// Windows does on single-processor systems.
        /// </summary>
        /// <param name="lpCriticalSection">The CRITICAL_SECTION.</param>
        /// <param name="dwSpinCount">The spin count.</param>
        /// <returns>TRUE.</returns>
        /// <exception cref="VMAccessViolationException">It isn't writable; on Windows the program would crash too.</exception>
        public bool InitializeCriticalSectionAndSpinCount(ulong lpCriticalSection, uint dwSpinCount) {
            InitializeCriticalSectionCore(lpCriticalSection, 0);
            return true;
        }

        /// <summary>
        /// Initializes a critical section with a spin count and flags.
        /// </summary>
        /// <param name="lpCriticalSection">The CRITICAL_SECTION.</param>
        /// <param name="dwSpinCount">The spin count, at most 0x00FFFFFF; ignored, as on single-processor systems.</param>
        /// <param name="Flags">CRITICAL_SECTION_NO_DEBUG_INFO and other RTL_CRITICAL_SECTION_FLAG_* bits.</param>
        /// <returns>Whether the spin count and flags are valid; otherwise ERROR_INVALID_PARAMETER.</returns>
        /// <exception cref="VMAccessViolationException">It isn't writable; on Windows the program would crash too.</exception>
        public bool InitializeCriticalSectionEx(ulong lpCriticalSection, uint dwSpinCount, uint Flags) {
            if ((dwSpinCount & CRITICAL_SECTION_FLAG_BITS) != 0 || (Flags & ~CRITICAL_SECTION_FLAG_BITS) != 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            InitializeCriticalSectionCore(lpCriticalSection, Flags);
            return true;
        }

        /// <summary>
        /// Deletes a critical section. Like Windows, it zeroes the structure, so using it
        /// afterwards deadlocks instead of quietly working.
        /// </summary>
        /// <param name="lpCriticalSection">The CRITICAL_SECTION.</param>
        /// <exception cref="VMAccessViolationException">It isn't writable; on Windows the program would crash too.</exception>
        public void DeleteCriticalSection(ulong lpCriticalSection) {
            WriteGuestPointer(lpCriticalSection, 0);
            WriteGuestUInt32(CriticalSectionLockCount(lpCriticalSection), 0);
            WriteGuestUInt32(CriticalSectionRecursionCount(lpCriticalSection), 0);
            WriteGuestPointer(CriticalSectionOwningThread(lpCriticalSection), 0);
            WriteGuestPointer(CriticalSectionLockSemaphore(lpCriticalSection), 0);
            WriteGuestPointer(CriticalSectionSpinCount(lpCriticalSection), 0);
        }

        /// <summary>
        /// Enters a critical section: takes it if it's free, or enters it again if the
        /// calling thread owns it. If another thread owns it, the calling thread waits for
        /// it, counted in LockCount, until it's released (see Synchronization.cs).
        /// </summary>
        /// <param name="lpCriticalSection">The CRITICAL_SECTION.</param>
        /// <exception cref="VMAccessViolationException">It isn't accessible; on Windows the program would crash too.</exception>
        public void EnterCriticalSection(ulong lpCriticalSection) {
            uint thread = processService.CurrentThreadId;

            if (TryEnterCriticalSectionCore(lpCriticalSection, thread, waiting: false))
                return;

            AddCriticalSectionWaiter(lpCriticalSection, unchecked(0u - LockCountWaiter));
            BlockForLock(lpCriticalSection, () => TryEnterCriticalSectionCore(lpCriticalSection, thread, waiting: true),
                () => AddCriticalSectionWaiter(lpCriticalSection, LockCountWaiter));
        }

        /// <summary>
        /// Enters a critical section if that doesn't need waiting: if it's free, or if the
        /// calling thread owns it.
        /// </summary>
        /// <param name="lpCriticalSection">The CRITICAL_SECTION.</param>
        /// <returns>Whether the calling thread now owns it.</returns>
        /// <exception cref="VMAccessViolationException">It isn't accessible; on Windows the program would crash too.</exception>
        public bool TryEnterCriticalSection(ulong lpCriticalSection) {
            return TryEnterCriticalSectionCore(lpCriticalSection, processService.CurrentThreadId, waiting: false);
        }

        /// <summary>
        /// Leaves a critical section once; the last leave frees it, and it goes to the
        /// thread that has waited for it longest. Leaving one the calling thread doesn't own
        /// is undefined on Windows and corrupts it; the VM leaves it alone.
        /// </summary>
        /// <param name="lpCriticalSection">The CRITICAL_SECTION.</param>
        /// <exception cref="VMAccessViolationException">It isn't accessible; on Windows the program would crash too.</exception>
        public void LeaveCriticalSection(ulong lpCriticalSection) {
            ulong owner = ReadGuestPointer(CriticalSectionOwningThread(lpCriticalSection));
            int recursion = (int)ReadGuestUInt32(CriticalSectionRecursionCount(lpCriticalSection));

            if (owner != processService.CurrentThreadId || recursion <= 0)
                return;

            WriteGuestUInt32(CriticalSectionRecursionCount(lpCriticalSection), (uint)(recursion - 1));

            if (recursion == 1) {
                WriteGuestPointer(CriticalSectionOwningThread(lpCriticalSection), 0);
                uint lockCount = ReadGuestUInt32(CriticalSectionLockCount(lpCriticalSection));
                WriteGuestUInt32(CriticalSectionLockCount(lpCriticalSection), lockCount | LockCountFreeBit);
                waits.Notify();
            }
        }

        /// <summary>
        /// Sets a critical section's spin count, which the VM ignores like Windows does on
        /// single-processor systems.
        /// </summary>
        /// <param name="lpCriticalSection">The CRITICAL_SECTION.</param>
        /// <param name="dwSpinCount">The new spin count.</param>
        /// <returns>The previous spin count: always 0.</returns>
        /// <exception cref="VMAccessViolationException">It isn't accessible; on Windows the program would crash too.</exception>
        public uint SetCriticalSectionSpinCount(ulong lpCriticalSection, uint dwSpinCount) {
            ulong field = CriticalSectionSpinCount(lpCriticalSection);
            ulong old = ReadGuestPointer(field);
            WriteGuestPointer(field, (old & CRITICAL_SECTION_FLAG_BITS) | SingleProcessorSpinCount);
            return (uint)old & ~CRITICAL_SECTION_FLAG_BITS;
        }

        private void InitializeCriticalSectionCore(ulong cs, uint flags) {
            WriteGuestPointer(cs, pointerSize == 4 ? uint.MaxValue : ulong.MaxValue);
            WriteGuestUInt32(CriticalSectionLockCount(cs), LockCountFree);
            WriteGuestUInt32(CriticalSectionRecursionCount(cs), 0);
            WriteGuestPointer(CriticalSectionOwningThread(cs), 0);
            WriteGuestPointer(CriticalSectionLockSemaphore(cs), 0);
            WriteGuestPointer(CriticalSectionSpinCount(cs), (flags & CRITICAL_SECTION_FLAG_BITS) | SingleProcessorSpinCount);
        }

        /// <summary>
        /// Enters a critical section for a thread if it's free or the thread owns it.
        /// </summary>
        /// <param name="cs">The CRITICAL_SECTION.</param>
        /// <param name="thread">The thread's ID.</param>
        /// <param name="waiting">Whether the thread is counted as a waiter, which it stops being once it enters.</param>
        /// <returns>Whether the thread now owns it.</returns>
        /// <exception cref="VMAccessViolationException">It isn't accessible.</exception>
        private bool TryEnterCriticalSectionCore(ulong cs, uint thread, bool waiting) {
            uint lockCount = ReadGuestUInt32(CriticalSectionLockCount(cs));
            uint stopWaiting = waiting ? LockCountWaiter : 0;

            if ((lockCount & LockCountFreeBit) != 0) {
                WriteGuestUInt32(CriticalSectionLockCount(cs), unchecked((lockCount & ~LockCountFreeBit) + stopWaiting));
                WriteGuestUInt32(CriticalSectionRecursionCount(cs), 1);
                WriteGuestPointer(CriticalSectionOwningThread(cs), thread);
                return true;
            }

            if (ReadGuestPointer(CriticalSectionOwningThread(cs)) == thread) {
                uint recursion = ReadGuestUInt32(CriticalSectionRecursionCount(cs));
                WriteGuestUInt32(CriticalSectionRecursionCount(cs), recursion + 1);

                if (waiting)
                    WriteGuestUInt32(CriticalSectionLockCount(cs), unchecked(lockCount + stopWaiting));

                return true;
            }

            return false;
        }

        /// <summary>
        /// Counts a waiter in, or out of, a critical section's LockCount.
        /// </summary>
        /// <exception cref="VMAccessViolationException">It isn't accessible.</exception>
        private void AddCriticalSectionWaiter(ulong cs, uint delta) {
            uint lockCount = ReadGuestUInt32(CriticalSectionLockCount(cs));
            WriteGuestUInt32(CriticalSectionLockCount(cs), unchecked(lockCount + delta));
        }
    }
}
