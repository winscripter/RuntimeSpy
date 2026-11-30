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
using RuntimeSpy.VirtualMachine.Scheduling;
using RuntimeSpy.VirtualMachine.X86;

namespace RuntimeSpy.VirtualMachine.Threading {
    /// <summary>
    /// The process's thread pool: timers, whose callbacks run one at a time on a worker
    /// thread.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The worker is an ordinary thread of the process (the DLLs hear of it), started when
    /// a timer is set and none is running. It sits at the thread-pool thunk: each time it
    /// gets there, it calls the callback of the timer due earliest, or waits until one is
    /// due or the timers change, or exits once no timer is set and no callback runs.
    /// </para>
    /// <para>
    /// A periodic timer that's late (its callback ran long, or others did) fires once and
    /// then keeps to its period from its original due time, skipping the times it missed.
    /// </para>
    /// <para>
    /// Timers (PTP_TIMER) are addresses in a region the pool reserves and never commits:
    /// they're unique, and no other memory can be at them. The callback instance
    /// (PTP_CALLBACK_INSTANCE) is the timer's address plus 8.
    /// </para>
    /// </remarks>
    internal sealed class ThreadPool : IVMThreadPool {
        /// <summary>
        /// Most timers the process can have at once: the slots in one reserved region.
        /// </summary>
        public const int MaxTimers = (int)(VirtualMemory.AllocationGranularity / TimerSize);

        private const uint ERROR_SUCCESS = 0;
        private const uint ERROR_NOT_ENOUGH_MEMORY = 8;

        private const ulong TimerSize = 16;
        private const ulong CyclesPerMillisecond = Cpu.CyclesPerSecond / 1000;

        private readonly VirtualMemory space;
        private readonly Cpu cpu;
        private readonly Scheduler scheduler;
        private readonly GuestCallQueue calls;
        private readonly Func<uint> startWorker;
        private readonly Action<uint> exitWorker;

        private readonly Dictionary<ulong, PoolTimer> timers = new();
        private readonly Stack<ulong> freeSlots = new();
        private ulong region;
        private ulong nextSlot;

        /// <summary>
        /// How many timers were ever created, which orders timers due at the same time.
        /// </summary>
        private long created;

        /// <summary>
        /// Counts changes to the timers, so the waiting worker knows to look again.
        /// </summary>
        private long version;

        /// <summary>
        /// The worker thread's ID, or 0 while there's none.
        /// </summary>
        private uint worker;

        /// <summary>
        /// Creates the thread pool for a process.
        /// </summary>
        /// <param name="space">The address space, where timers' addresses are reserved.</param>
        /// <param name="cpu">The processor, whose time-stamp counter timers follow.</param>
        /// <param name="scheduler">Blocks the worker and the threads waiting for callbacks.</param>
        /// <param name="calls">Calls the callbacks on the worker.</param>
        /// <param name="startWorker">Creates the worker thread, which starts at the thread-pool thunk; returns its ID, or 0 if it couldn't be created.</param>
        /// <param name="exitWorker">Ends the worker (the running thread) once its API call returns, with an exit code.</param>
        public ThreadPool(VirtualMemory space, Cpu cpu, Scheduler scheduler, GuestCallQueue calls, Func<uint> startWorker, Action<uint> exitWorker) {
            this.space = space;
            this.cpu = cpu;
            this.scheduler = scheduler;
            this.calls = calls;
            this.startWorker = startWorker;
            this.exitWorker = exitWorker;
        }

        /// <summary>
        /// The worker thread's ID, or 0 while there's none.
        /// </summary>
        public uint Worker => worker;

        /// <inheritdoc/>
        public uint TryCreateTimer(ulong callback, ulong context, out ulong timer) {
            timer = 0;

            if (region == 0) {
                if (space.Reserve(0, VirtualMemory.AllocationGranularity, PageProtection.None, RegionType.Private, out region) != MemoryResult.Success) {
                    region = 0;
                    return ERROR_NOT_ENOUGH_MEMORY;
                }
            }

            if (freeSlots.Count > 0) {
                timer = freeSlots.Pop();
            } else if (nextSlot < (ulong)MaxTimers) {
                timer = region + (nextSlot++ * TimerSize);
            } else {
                return ERROR_NOT_ENOUGH_MEMORY;
            }

            timers.Add(timer, new PoolTimer(timer, callback, context, ++created));
            return ERROR_SUCCESS;
        }

        /// <inheritdoc/>
        public bool SetTimer(ulong timer, ulong? dueInNanoseconds, uint periodMilliseconds) {
            if (!timers.TryGetValue(timer, out PoolTimer? found) || found.Closed)
                return false;

            if (dueInNanoseconds is ulong due) {
                ulong now = cpu.TimeStampCounter;
                found.Due = ulong.MaxValue - now < due ? ulong.MaxValue : now + due;
                found.Period = periodMilliseconds * CyclesPerMillisecond;
                found.Set = true;
            } else {
                found.Set = false;
            }

            Changed();
            return true;
        }

        /// <inheritdoc/>
        public bool IsTimerSet(ulong timer) {
            return timers.TryGetValue(timer, out PoolTimer? found) && !found.Closed && found.Set;
        }

        /// <inheritdoc/>
        public bool WaitForTimerCallbacks(ulong timer, bool cancelPending) {
            if (!timers.TryGetValue(timer, out PoolTimer? found))
                return false;

            if (cancelPending) {
                found.Set = false;
                Changed();
            }

            if (found.Running > 0)
                scheduler.Block(() => found.Running == 0, null, _ => 0);

            return true;
        }

        /// <inheritdoc/>
        public bool CloseTimer(ulong timer) {
            if (!timers.TryGetValue(timer, out PoolTimer? found) || found.Closed)
                return false;

            found.Set = false;
            found.Closed = true;

            if (found.Running == 0)
                Free(found);

            Changed();
            return true;
        }

        /// <summary>
        /// Runs at the thread-pool thunk, on the worker: calls the callback of the timer due
        /// earliest, or waits for one, or exits when there's nothing left to do.
        /// </summary>
        /// <returns>False if the running thread isn't the worker: a program jumped to the thunk.</returns>
        public bool RunWorker() {
            if (scheduler.Running?.Id is not uint id || id != worker)
                return false;

            ulong now = cpu.TimeStampCounter;
            PoolTimer? next = FindEarliest();

            if (next is not null && next.Due <= now) {
                if (next.Period == 0) {
                    next.Set = false;
                } else {
                    // Keeps to its period, skipping the times it missed.
                    ulong missed = (now - next.Due) / next.Period;
                    next.Due += (missed + 1) * next.Period;
                }

                next.Running++;
                GuestCall call = new(next.Callback, new[] { next.Address + 8, next.Context, next.Address }, mustSucceed: false);
                calls.Start(new[] { call }, _ => CallbackReturned(next));
                return true;
            }

            if (next is null) {
                // Nothing is set, and no callback runs (they run on this thread): the worker's
                // done. Setting a timer starts a new one.
                worker = 0;
                exitWorker(0);
                return true;
            }

            long seen = version;
            scheduler.BlockUntil(() => version != seen, next.Due, _ => 0);
            return true;
        }

        /// <summary>
        /// The worker has ended, however it did: setting a timer starts a new one.
        /// </summary>
        /// <param name="threadId">The ended thread's ID.</param>
        public void OnThreadEnded(uint threadId) {
            if (threadId == worker)
                worker = 0;
        }

        private void CallbackReturned(PoolTimer timer) {
            timer.Running--;

            if (timer.Closed && timer.Running == 0)
                Free(timer);

            // Threads waiting for the callback to finish can go on.
            scheduler.Notify();
        }

        /// <summary>
        /// The timers changed: the waiting worker looks again, and there's a worker if a
        /// timer is set.
        /// </summary>
        private void Changed() {
            version++;

            if (worker == 0 && FindEarliest() is not null)
                worker = startWorker();

            scheduler.Notify();
        }

        /// <summary>
        /// The set timer due earliest, the one created first among equals; or null.
        /// </summary>
        private PoolTimer? FindEarliest() {
            PoolTimer? earliest = null;

            foreach (PoolTimer timer in timers.Values) {
                if (timer.Set && !timer.Closed && (earliest is null || timer.Due < earliest.Due || (timer.Due == earliest.Due && timer.Order < earliest.Order)))
                    earliest = timer;
            }

            return earliest;
        }

        private void Free(PoolTimer timer) {
            if (timers.Remove(timer.Address))
                freeSlots.Push(timer.Address);
        }

        /// <summary>
        /// A thread-pool timer.
        /// </summary>
        private sealed class PoolTimer {
            public PoolTimer(ulong address, ulong callback, ulong context, long order) {
                Address = address;
                Callback = callback;
                Context = context;
                Order = order;
            }

            /// <summary>
            /// Its PTP_TIMER.
            /// </summary>
            public ulong Address { get; }

            public ulong Callback { get; }

            public ulong Context { get; }

            /// <summary>
            /// Breaks ties between timers due at the same time: the one created first fires first.
            /// </summary>
            public long Order { get; }

            /// <summary>
            /// Whether it will fire.
            /// </summary>
            public bool Set { get; set; }

            /// <summary>
            /// When it fires next, on the time-stamp counter.
            /// </summary>
            public ulong Due { get; set; }

            /// <summary>
            /// Its period in cycles, or 0 for once.
            /// </summary>
            public ulong Period { get; set; }

            /// <summary>
            /// How many of its callbacks are running.
            /// </summary>
            public int Running { get; set; }

            /// <summary>
            /// Whether CloseThreadpoolTimer was called; it's freed once no callback runs.
            /// </summary>
            public bool Closed { get; set; }
        }
    }
}
