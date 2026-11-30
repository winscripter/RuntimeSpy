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
    // SRWLOCK is one pointer-sized value, encoded as on Windows:
    //
    //   0              Free (SRWLOCK_INIT).
    //   1              Held exclusively.
    //   (n << 4) | 1   Held shared by n acquisitions.
    //
    // Windows also sets bits 1-3 (waiting, waking, multiple shared) while threads wait;
    // the VM keeps its waiters itself, so it never does. An SRW lock has no owner and
    // isn't recursive: acquiring it exclusively while it's held waits, whoever holds it.
    // Waiting threads queue: a writer takes the lock only when it's first in the queue, a
    // reader only when no writer is ahead of it. While threads wait, Acquire* queues
    // behind them rather than taking the lock (so a waiting writer isn't starved by new
    // readers); TryAcquire* doesn't.
    //
    // CONDITION_VARIABLE is one pointer-sized value too. Windows keeps its sleepers there;
    // the VM keeps them itself, so it stays 0. Sleeping on one releases the lock, waits
    // until woken or timed out, and takes the lock again, waiting for it if need be,
    // even after a timeout. Woken sleepers are woken in the order they went to sleep.
    public partial class WindowsMethods {
        private const ulong SrwLocked = 0x1;
        private const int SrwShareCountShift = 4;

        private const uint CONDITION_VARIABLE_LOCKMODE_SHARED = 0x1;

        /// <summary>
        /// The threads waiting for each SRW lock, by its address, in the order they started
        /// waiting. At most one entry per blocked thread.
        /// </summary>
        private readonly Dictionary<ulong, List<SrwWaiter>> srwQueues = new();

        /// <summary>
        /// The threads sleeping on each condition variable, by its address, in the order
        /// they went to sleep. At most one entry per blocked thread.
        /// </summary>
        private readonly Dictionary<ulong, List<ConditionSleeper>> conditionSleepers = new();

        /// <summary>
        /// Initializes an SRW lock: free. Zero-filling it does the same.
        /// </summary>
        /// <param name="SRWLock">The SRWLOCK.</param>
        /// <exception cref="VMAccessViolationException">It isn't writable; on Windows the program would crash too.</exception>
        public void InitializeSRWLock(ulong SRWLock) {
            WriteGuestPointer(SRWLock, 0);
        }

        /// <summary>
        /// Acquires an SRW lock exclusively, waiting while it's held at all.
        /// </summary>
        /// <param name="SRWLock">The SRWLOCK.</param>
        /// <exception cref="VMAccessViolationException">It isn't accessible; on Windows the program would crash too.</exception>
        public void AcquireSRWLockExclusive(ulong SRWLock) {
            if (!srwQueues.ContainsKey(SRWLock) && TryAcquireSRWLockExclusive(SRWLock))
                return;

            BlockForSrwLock(SRWLock, shared: false);
        }

        /// <summary>
        /// Acquires an SRW lock exclusively if it's free.
        /// </summary>
        /// <param name="SRWLock">The SRWLOCK.</param>
        /// <returns>Whether it was acquired.</returns>
        /// <exception cref="VMAccessViolationException">It isn't accessible; on Windows the program would crash too.</exception>
        public bool TryAcquireSRWLockExclusive(ulong SRWLock) {
            if (ReadGuestPointer(SRWLock) != 0)
                return false;

            WriteGuestPointer(SRWLock, SrwLocked);
            return true;
        }

        /// <summary>
        /// Acquires an SRW lock shared, waiting while it's held exclusively.
        /// </summary>
        /// <param name="SRWLock">The SRWLOCK.</param>
        /// <exception cref="VMAccessViolationException">It isn't accessible; on Windows the program would crash too.</exception>
        public void AcquireSRWLockShared(ulong SRWLock) {
            if (!srwQueues.ContainsKey(SRWLock) && TryAcquireSRWLockShared(SRWLock))
                return;

            BlockForSrwLock(SRWLock, shared: true);
        }

        /// <summary>
        /// Acquires an SRW lock shared if it's free or already held shared.
        /// </summary>
        /// <param name="SRWLock">The SRWLOCK.</param>
        /// <returns>Whether it was acquired.</returns>
        /// <exception cref="VMAccessViolationException">It isn't accessible; on Windows the program would crash too.</exception>
        public bool TryAcquireSRWLockShared(ulong SRWLock) {
            ulong value = ReadGuestPointer(SRWLock);
            ulong shares = GetSrwShareCount(value);

            if (value != 0 && shares == 0)
                return false;

            WriteGuestPointer(SRWLock, ((shares + 1) << SrwShareCountShift) | SrwLocked);
            return true;
        }

        /// <summary>
        /// Releases an SRW lock held exclusively. If it isn't, STATUS_RESOURCE_NOT_OWNED is
        /// raised, as on Windows.
        /// </summary>
        /// <param name="SRWLock">The SRWLOCK.</param>
        /// <exception cref="VMAccessViolationException">It isn't accessible; on Windows the program would crash too.</exception>
        public void ReleaseSRWLockExclusive(ulong SRWLock) {
            if (!TryReleaseSrwLock(SRWLock, shared: false)) {
                RaiseNotOwned();
                return;
            }

            waits.Notify();
        }

        /// <summary>
        /// Releases one shared acquisition of an SRW lock. If it isn't held shared,
        /// STATUS_RESOURCE_NOT_OWNED is raised, as on Windows.
        /// </summary>
        /// <param name="SRWLock">The SRWLOCK.</param>
        /// <exception cref="VMAccessViolationException">It isn't accessible; on Windows the program would crash too.</exception>
        public void ReleaseSRWLockShared(ulong SRWLock) {
            if (!TryReleaseSrwLock(SRWLock, shared: true)) {
                RaiseNotOwned();
                return;
            }

            waits.Notify();
        }

        /// <summary>
        /// Initializes a condition variable. Zero-filling it does the same.
        /// </summary>
        /// <param name="ConditionVariable">The CONDITION_VARIABLE.</param>
        /// <exception cref="VMAccessViolationException">It isn't writable; on Windows the program would crash too.</exception>
        public void InitializeConditionVariable(ulong ConditionVariable) {
            WriteGuestPointer(ConditionVariable, 0);
        }

        /// <summary>
        /// Wakes the thread that has slept longest on a condition variable, if any.
        /// </summary>
        /// <param name="ConditionVariable">The CONDITION_VARIABLE.</param>
        /// <exception cref="VMAccessViolationException">It isn't readable; on Windows the program would crash too.</exception>
        public void WakeConditionVariable(ulong ConditionVariable) {
            WakeConditionSleepers(ConditionVariable, all: false);
        }

        /// <summary>
        /// Wakes every thread sleeping on a condition variable.
        /// </summary>
        /// <param name="ConditionVariable">The CONDITION_VARIABLE.</param>
        /// <exception cref="VMAccessViolationException">It isn't readable; on Windows the program would crash too.</exception>
        public void WakeAllConditionVariable(ulong ConditionVariable) {
            WakeConditionSleepers(ConditionVariable, all: true);
        }

        /// <summary>
        /// Releases an SRW lock, sleeps on a condition variable, and acquires the lock again.
        /// </summary>
        /// <param name="ConditionVariable">The CONDITION_VARIABLE.</param>
        /// <param name="SRWLock">The SRWLOCK, held in the mode <paramref name="Flags"/> says.</param>
        /// <param name="dwMilliseconds">The timeout, or INFINITE.</param>
        /// <param name="Flags">CONDITION_VARIABLE_LOCKMODE_SHARED if the lock is held shared, otherwise 0.</param>
        /// <returns>
        /// TRUE once woken (WakeConditionVariable or WakeAllConditionVariable) and holding
        /// the lock again; FALSE with ERROR_TIMEOUT once the timeout elapses (at once for 0,
        /// without releasing the lock) and it holds the lock again; FALSE with
        /// ERROR_INVALID_PARAMETER for unknown flags. If the lock isn't held that way,
        /// releasing it raises STATUS_RESOURCE_NOT_OWNED, as on Windows. Sleeping when no
        /// thread could ever wake it raises STATUS_POSSIBLE_DEADLOCK.
        /// </returns>
        /// <exception cref="VMAccessViolationException">An argument isn't accessible; on Windows the program would crash too.</exception>
        public bool SleepConditionVariableSRW(ulong ConditionVariable, ulong SRWLock, uint dwMilliseconds, uint Flags) {
            if ((Flags & ~CONDITION_VARIABLE_LOCKMODE_SHARED) != 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            ReadGuestPointer(ConditionVariable);
            bool shared = (Flags & CONDITION_VARIABLE_LOCKMODE_SHARED) != 0;
            ulong value = ReadGuestPointer(SRWLock);
            bool held = shared ? GetSrwShareCount(value) > 0 : value == SrwLocked;

            if (!held) {
                RaiseNotOwned();
                return false;
            }

            if (dwMilliseconds == 0) {
                SetLastError(ERROR_TIMEOUT);
                return false;
            }

            TryReleaseSrwLock(SRWLock, shared);
            waits.Notify();

            return SleepOnCondition(ConditionVariable, SRWLock, dwMilliseconds,
                () => shared ? TryAcquireSRWLockShared(SRWLock) : TryAcquireSRWLockExclusive(SRWLock));
        }

        /// <summary>
        /// Leaves a critical section once, sleeps on a condition variable, and enters the
        /// critical section again.
        /// </summary>
        /// <param name="ConditionVariable">The CONDITION_VARIABLE.</param>
        /// <param name="CriticalSection">The CRITICAL_SECTION, which the calling thread should own; if it doesn't, it's left alone.</param>
        /// <param name="dwMilliseconds">The timeout, or INFINITE.</param>
        /// <returns>
        /// TRUE once woken and owning the critical section again; FALSE with ERROR_TIMEOUT
        /// once the timeout elapses (at once for 0, without leaving it) and it owns the
        /// critical section again. Sleeping when no thread could ever wake it raises
        /// STATUS_POSSIBLE_DEADLOCK.
        /// </returns>
        /// <exception cref="VMAccessViolationException">An argument isn't accessible; on Windows the program would crash too.</exception>
        public bool SleepConditionVariableCS(ulong ConditionVariable, ulong CriticalSection, uint dwMilliseconds) {
            ReadGuestPointer(ConditionVariable);
            uint thread = processService.CurrentThreadId;
            bool owns = ReadGuestPointer(CriticalSectionOwningThread(CriticalSection)) == thread &&
                (int)ReadGuestUInt32(CriticalSectionRecursionCount(CriticalSection)) > 0;

            if (dwMilliseconds == 0) {
                SetLastError(ERROR_TIMEOUT);
                return false;
            }

            if (owns)
                LeaveCriticalSection(CriticalSection);

            return SleepOnCondition(ConditionVariable, CriticalSection, dwMilliseconds,
                () => !owns || TryEnterCriticalSectionCore(CriticalSection, thread, waiting: false));
        }

        /// <summary>
        /// Sleeps on a condition variable, its lock released already: blocks the thread
        /// until it's woken or times out, and then until <paramref name="takeLockAgain"/>
        /// succeeds.
        /// </summary>
        /// <param name="conditionVariable">The CONDITION_VARIABLE.</param>
        /// <param name="lockAddress">The lock, which STATUS_POSSIBLE_DEADLOCK names while the thread waits for it.</param>
        /// <param name="milliseconds">The timeout, or INFINITE.</param>
        /// <param name="takeLockAgain">Takes the lock again for the sleeping thread if it can.</param>
        /// <returns>FALSE: the result comes when the wait ends.</returns>
        private bool SleepOnCondition(ulong conditionVariable, ulong lockAddress, uint milliseconds, Func<bool> takeLockAgain) {
            ConditionSleeper sleeper = new();

            if (!conditionSleepers.TryGetValue(conditionVariable, out List<ConditionSleeper>? sleepers)) {
                sleepers = new List<ConditionSleeper>();
                conditionSleepers.Add(conditionVariable, sleepers);
            }

            sleepers.Add(sleeper);

            // Woken (or timed out): it waits for the lock from then on.
            bool waitingForLock = false;
            bool timedOut = false;
            bool faulted = false;

            bool TryTakeLock() {
                try {
                    return takeLockAgain();
                } catch (VMAccessViolationException) {
                    faulted = true;
                    return true;
                }
            }

            waits.Block(() => {
                if (!waitingForLock) {
                    if (!sleeper.Woken)
                        return false;

                    waitingForLock = true;
                }

                return TryTakeLock();
            }, milliseconds == INFINITE ? null : milliseconds, outcome => {
                RemoveConditionSleeper(conditionVariable, sleeper);

                if (faulted) {
                    RaiseAccessViolation(lockAddress);
                    return 0;
                }

                if (outcome == VMWaitOutcome.Deadlocked) {
                    if (waitingForLock) {
                        RaiseDeadlock(lockAddress);
                    } else {
                        // It's taken again, if it can be, as after a wake.
                        TryTakeLock();
                        RaiseDeadlock(conditionVariable);
                    }

                    return 0;
                }

                if (timedOut || outcome == VMWaitOutcome.TimedOut) {
                    SetLastError(ERROR_TIMEOUT);
                    return 0;
                }

                return 1;
            }, () => {
                // Timed out: no wake can come any more, but the lock must still be taken.
                RemoveConditionSleeper(conditionVariable, sleeper);
                timedOut = true;
                waitingForLock = true;
                return TryTakeLock();
            });

            return false;
        }

        private void WakeConditionSleepers(ulong conditionVariable, bool all) {
            ReadGuestPointer(conditionVariable);

            if (!conditionSleepers.TryGetValue(conditionVariable, out List<ConditionSleeper>? sleepers))
                return;

            int count = all ? sleepers.Count : 1;

            for (int i = 0; i < count; i++)
                sleepers[i].Woken = true;

            sleepers.RemoveRange(0, count);

            if (sleepers.Count == 0)
                conditionSleepers.Remove(conditionVariable);

            waits.Notify();
        }

        private void RemoveConditionSleeper(ulong conditionVariable, ConditionSleeper sleeper) {
            if (conditionSleepers.TryGetValue(conditionVariable, out List<ConditionSleeper>? sleepers) && sleepers.Remove(sleeper) && sleepers.Count == 0)
                conditionSleepers.Remove(conditionVariable);
        }

        /// <summary>
        /// Blocks the calling thread until it acquires an SRW lock, queued behind the
        /// threads already waiting for it.
        /// </summary>
        /// <param name="srwLock">The SRWLOCK.</param>
        /// <param name="shared">Whether to acquire it shared rather than exclusively.</param>
        /// <exception cref="VMAccessViolationException">It isn't accessible.</exception>
        private void BlockForSrwLock(ulong srwLock, bool shared) {
            ReadGuestPointer(srwLock);
            SrwWaiter waiter = new(shared);

            if (!srwQueues.TryGetValue(srwLock, out List<SrwWaiter>? queue)) {
                queue = new List<SrwWaiter>();
                srwQueues.Add(srwLock, queue);
            }

            queue.Add(waiter);

            BlockForLock(srwLock, () => {
                if (!IsSrwWaiterNext(srwLock, waiter) || !(shared ? TryAcquireSRWLockShared(srwLock) : TryAcquireSRWLockExclusive(srwLock)))
                    return false;

                RemoveSrwWaiter(srwLock, waiter);
                return true;
            }, () => RemoveSrwWaiter(srwLock, waiter));
        }

        /// <summary>
        /// Whether a waiter may take the lock now that the waiters ahead of it are taken
        /// care of: a writer must be first in the queue, a reader must have no writer ahead.
        /// </summary>
        private bool IsSrwWaiterNext(ulong srwLock, SrwWaiter waiter) {
            if (!srwQueues.TryGetValue(srwLock, out List<SrwWaiter>? queue))
                return false;

            foreach (SrwWaiter ahead in queue) {
                if (ahead == waiter)
                    return true;

                if (!waiter.Shared || !ahead.Shared)
                    return false;
            }

            return false;
        }

        private void RemoveSrwWaiter(ulong srwLock, SrwWaiter waiter) {
            if (srwQueues.TryGetValue(srwLock, out List<SrwWaiter>? queue) && queue.Remove(waiter) && queue.Count == 0)
                srwQueues.Remove(srwLock);
        }

        /// <summary>
        /// Releases an SRW lock held exclusively, or one shared acquisition of it.
        /// </summary>
        /// <returns>False if it isn't held that way; it's left alone then.</returns>
        /// <exception cref="VMAccessViolationException">It isn't accessible.</exception>
        private bool TryReleaseSrwLock(ulong srwLock, bool shared) {
            ulong value = ReadGuestPointer(srwLock);

            if (!shared) {
                if (value != SrwLocked)
                    return false;

                WriteGuestPointer(srwLock, 0);
                return true;
            }

            ulong shares = GetSrwShareCount(value);

            if (shares == 0)
                return false;

            WriteGuestPointer(srwLock, shares == 1 ? 0 : ((shares - 1) << SrwShareCountShift) | SrwLocked);
            return true;
        }

        /// <summary>
        /// How many shared acquisitions an SRW lock value holds; 0 if it's free or held exclusively.
        /// </summary>
        private static ulong GetSrwShareCount(ulong value) {
            return (value & SrwLocked) != 0 ? value >> SrwShareCountShift : 0;
        }

        /// <summary>
        /// A thread waiting for an SRW lock.
        /// </summary>
        private sealed class SrwWaiter {
            public SrwWaiter(bool shared) {
                Shared = shared;
            }

            /// <summary>
            /// Whether it waits to acquire the lock shared rather than exclusively.
            /// </summary>
            public bool Shared { get; }
        }

        /// <summary>
        /// A thread sleeping on a condition variable.
        /// </summary>
        private sealed class ConditionSleeper {
            /// <summary>
            /// Whether a wake picked it.
            /// </summary>
            public bool Woken { get; set; }
        }
    }
}
