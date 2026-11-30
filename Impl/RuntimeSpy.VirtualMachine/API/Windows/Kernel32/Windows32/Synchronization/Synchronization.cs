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

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // Shared by the critical section, SRW lock and condition variable APIs.
    //
    // Their state lives in the program's own structures (CRITICAL_SECTION, SRWLOCK,
    // CONDITION_VARIABLE), encoded as Windows encodes it. So structures that were
    // zero-initialized instead of initialized with an API work where Windows allows it,
    // and code that reads the fields (such as CRITICAL_SECTION.OwningThread) sees what it
    // would on Windows. Only who waits is kept by the VM.
    //
    // A thread that can't take a lock blocks until it can (IVMWaitService). Waits are
    // checked in the order threads blocked, whenever a lock is released, so a released
    // lock goes to the thread that has waited longest: it's taken for it right away,
    // before it even runs again. When nothing could ever wake any thread, the thread that
    // blocked last gets STATUS_POSSIBLE_DEADLOCK instead of hanging forever, as Windows
    // raises for critical sections once their (very long) timeout expires. It's
    // noncontinuable: the lock wasn't taken. If the lock's memory stops being accessible
    // while a thread waits for it, the thread gets STATUS_ACCESS_VIOLATION.
    public partial class WindowsMethods {
        private const uint ERROR_TIMEOUT = 1460;

        private const uint INFINITE = 0xFFFFFFFF;

        /// <summary>
        /// EXCEPTION_POSSIBLE_DEADLOCK: raised for a wait no thread could ever end. Its
        /// one parameter is what was waited on: the lock's or condition variable's
        /// address, the handle (the handle array's address for WaitForMultipleObjects),
        /// or 0 for Sleep(INFINITE).
        /// </summary>
        private const uint STATUS_POSSIBLE_DEADLOCK = 0xC0000194;

        /// <summary>
        /// Raised when releasing an SRW lock that isn't held, as Windows does.
        /// </summary>
        private const uint STATUS_RESOURCE_NOT_OWNED = 0xC0000264;

        private const uint STATUS_ACCESS_VIOLATION = 0xC0000005;

        private const uint EXCEPTION_NONCONTINUABLE = 0x1;

        /// <summary>
        /// Blocks the calling thread until <paramref name="tryTake"/> takes a lock for it.
        /// </summary>
        /// <param name="lockAddress">The lock, which STATUS_POSSIBLE_DEADLOCK and STATUS_ACCESS_VIOLATION name.</param>
        /// <param name="tryTake">Takes the lock for the waiting thread if it can; may throw if the lock isn't accessible.</param>
        /// <param name="gaveUp">Undoes what waiting did (such as counting the thread as a waiter) if the lock is never taken, or null.</param>
        private void BlockForLock(ulong lockAddress, Func<bool> tryTake, Action? gaveUp) {
            bool faulted = false;

            waits.Block(() => {
                try {
                    return tryTake();
                } catch (VMAccessViolationException) {
                    faulted = true;
                    return true;
                }
            }, null, outcome => {
                if (!faulted && outcome == VMWaitOutcome.Satisfied)
                    return 0;

                try {
                    gaveUp?.Invoke();
                } catch (VMAccessViolationException) {
                    faulted = true;
                }

                if (faulted)
                    RaiseAccessViolation(lockAddress);
                else
                    RaiseDeadlock(lockAddress);

                return 0;
            });
        }

        /// <summary>
        /// Raises STATUS_POSSIBLE_DEADLOCK, once the API call returns.
        /// </summary>
        /// <param name="waitedOn">The exception's parameter: what was waited on.</param>
        private void RaiseDeadlock(ulong waitedOn) {
            Span<ulong> arguments = stackalloc ulong[1];
            arguments[0] = waitedOn;
            exceptions.RaiseException(STATUS_POSSIBLE_DEADLOCK, EXCEPTION_NONCONTINUABLE, arguments);
        }

        /// <summary>
        /// Raises STATUS_ACCESS_VIOLATION for a read, once the API call returns: for a lock
        /// whose memory stopped being accessible while the thread waited for it.
        /// </summary>
        /// <param name="address">The inaccessible address.</param>
        private void RaiseAccessViolation(ulong address) {
            Span<ulong> arguments = stackalloc ulong[2];
            arguments[0] = 0;
            arguments[1] = address;
            exceptions.RaiseException(STATUS_ACCESS_VIOLATION, EXCEPTION_NONCONTINUABLE, arguments);
        }

        /// <summary>
        /// Raises STATUS_RESOURCE_NOT_OWNED, once the API call returns.
        /// </summary>
        private void RaiseNotOwned() {
            exceptions.RaiseException(STATUS_RESOURCE_NOT_OWNED, EXCEPTION_NONCONTINUABLE, ReadOnlySpan<ulong>.Empty);
        }

        /// <summary>
        /// Reads a pointer-sized field of a program's structure, with the program's access rights.
        /// </summary>
        /// <exception cref="VMAccessViolationException">It isn't readable; on Windows the program would crash too.</exception>
        private ulong ReadGuestPointer(ulong address) {
            ulong value;
            bool read;

            if (pointerSize == 4) {
                read = memory.TryReadUInt32(address, out uint narrow);
                value = narrow;
            } else {
                read = memory.TryReadUInt64(address, out value);
            }

            if (!read)
                throw new VMAccessViolationException(address, MemoryAccessKind.Read);

            return value;
        }

        /// <summary>
        /// Writes a pointer-sized field of a program's structure, with the program's access rights.
        /// </summary>
        /// <exception cref="VMAccessViolationException">It isn't writable; on Windows the program would crash too.</exception>
        private void WriteGuestPointer(ulong address, ulong value) {
            if (!memory.TryWritePointer(address, value, pointerSize))
                throw new VMAccessViolationException(address, MemoryAccessKind.Write);
        }

        /// <summary>
        /// Reads a 32-bit field of a program's structure, with the program's access rights.
        /// </summary>
        /// <exception cref="VMAccessViolationException">It isn't readable; on Windows the program would crash too.</exception>
        private uint ReadGuestUInt32(ulong address) {
            if (!memory.TryReadUInt32(address, out uint value))
                throw new VMAccessViolationException(address, MemoryAccessKind.Read);

            return value;
        }

        /// <summary>
        /// Writes a 32-bit field of a program's structure, with the program's access rights.
        /// </summary>
        /// <exception cref="VMAccessViolationException">It isn't writable; on Windows the program would crash too.</exception>
        private void WriteGuestUInt32(ulong address, uint value) {
            if (!memory.TryWriteUInt32(address, value))
                throw new VMAccessViolationException(address, MemoryAccessKind.Write);
        }
    }
}
