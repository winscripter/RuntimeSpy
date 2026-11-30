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
    // One-time initialization (INIT_ONCE).
    //
    // An INIT_ONCE is one pointer-sized field: 0 before initialization, 1 while a thread
    // runs the initialization callback, and the callback's context with bit 1 set once it
    // succeeded. The context's low two bits (INIT_ONCE_CTX_RESERVED_BITS) are dropped, as
    // on Windows.
    //
    // A thread that finds initialization in progress blocks until it ends. If the callback
    // fails, the INIT_ONCE goes back to 0, and the next thread to get it, a waiting one
    // first, runs its own callback. A thread that calls InitOnceExecuteOnce on the same
    // INIT_ONCE from inside its callback would wait forever; once no thread can run, it
    // gets STATUS_POSSIBLE_DEADLOCK instead.
    public partial class WindowsMethods {
        private const ulong InitOnceInProgress = 1;
        private const ulong InitOnceDone = 2;
        private const ulong INIT_ONCE_CTX_RESERVED_MASK = 3;

        /// <summary>
        /// Runs a one-time initialization callback, unless it already succeeded.
        /// </summary>
        /// <param name="InitOnce">The INIT_ONCE.</param>
        /// <param name="InitFn">The callback: BOOL CALLBACK InitOnceCallback(PINIT_ONCE InitOnce, PVOID Parameter, PVOID *Context).</param>
        /// <param name="Parameter">The callback's Parameter.</param>
        /// <param name="Context">Receives the context the callback stored (its low two bits clear), or NULL.</param>
        /// <returns>
        /// TRUE once initialization has succeeded; FALSE if the callback failed this time,
        /// with the last error it set, or ERROR_NOT_ENOUGH_MEMORY.
        /// </returns>
        /// <exception cref="VMAccessViolationException">The INIT_ONCE isn't accessible; on Windows the program would crash too.</exception>
        public bool InitOnceExecuteOnce(ulong InitOnce, ulong InitFn, ulong Parameter, ulong Context) {
            ulong state = ReadGuestPointer(InitOnce);

            if ((state & INIT_ONCE_CTX_RESERVED_MASK) == InitOnceDone) {
                if (Context != 0)
                    WriteGuestPointer(Context, state & ~INIT_ONCE_CTX_RESERVED_MASK);

                return true;
            }

            if (state != InitOnceInProgress) {
                WriteGuestPointer(InitOnce, InitOnceInProgress);
                return StartInitOnce(InitOnce, InitFn, Parameter, Context);
            }

            // Another thread is initializing: wait until it's done or has failed. In the
            // second case this thread claims it, right away, so no other thread does.
            bool claimed = false;
            bool faulted = false;

            waits.Block(() => {
                try {
                    ulong current = ReadGuestPointer(InitOnce);

                    if (current == InitOnceInProgress)
                        return false;

                    if ((current & INIT_ONCE_CTX_RESERVED_MASK) != InitOnceDone) {
                        WriteGuestPointer(InitOnce, InitOnceInProgress);
                        claimed = true;
                    }

                    return true;
                } catch (VMAccessViolationException) {
                    faulted = true;
                    return true;
                }
            }, null, outcome => {
                if (faulted) {
                    RaiseAccessViolation(InitOnce);
                    return 0;
                }

                if (outcome != VMWaitOutcome.Satisfied) {
                    SetLastError(ERROR_POSSIBLE_DEADLOCK);
                    RaiseDeadlock(InitOnce);
                    return 0;
                }

                if (claimed)
                    return StartInitOnce(InitOnce, InitFn, Parameter, Context) ? 1UL : 0UL;

                if (Context != 0 && !memory.TryWritePointer(Context, ReadGuestPointer(InitOnce) & ~INIT_ONCE_CTX_RESERVED_MASK, pointerSize))
                    RaiseAccessViolation(Context);

                return 1;
            });

            return false; // Replaced by the wait's result.
        }

        /// <summary>
        /// Calls the initialization callback once the API call returns, for the INIT_ONCE
        /// this thread marked in progress, and finishes it with the callback's result.
        /// </summary>
        /// <returns>FALSE: what the call returns is set when the callback is done.</returns>
        private bool StartInitOnce(ulong initOnce, ulong function, ulong parameter, ulong context) {
            // The callback stores its context here, and InitOnceExecuteOnce reads it back.
            // 8 bytes even for a 32-bit program, so it can always be read as 64 bits.
            if (!heaps.TryAllocate(processHeap, 8, zero: true, out ulong slot)) {
                WriteGuestPointer(initOnce, 0);
                waits.Notify();
                SetLastError(ERROR_NOT_ENOUGH_MEMORY);
                return false;
            }

            bool succeeded = false;
            GuestCall call = new(function, new[] { initOnce, parameter, slot }, mustSucceed: false, returned: value => succeeded = (uint)value != 0);

            QueueGuestCalls?.Invoke(new List<GuestCall> { call }, () => {
                ulong stored = memory.TryReadUInt64(slot, out ulong wide) ? (pointerSize == 4 ? (uint)wide : wide) : 0;
                stored &= ~INIT_ONCE_CTX_RESERVED_MASK;
                heaps.TryFree(processHeap, slot);

                // If the INIT_ONCE or Context stopped being writable, there's no one to tell.
                memory.TryWritePointer(initOnce, succeeded ? stored | InitOnceDone : 0, pointerSize);

                if (succeeded && context != 0)
                    memory.TryWritePointer(context, stored, pointerSize);

                waits.Notify();
                SetReturnValue(succeeded ? 1UL : 0UL);
            });

            return false;
        }
    }
}
