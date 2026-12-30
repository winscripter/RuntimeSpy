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
using RuntimeSpy.VirtualMachine.X86;

namespace RuntimeSpy.VirtualMachine.Scheduling {
    /// <summary>
    /// Where a thread is in its life.
    /// </summary>
    internal enum ThreadStatus {
        Ready,
        Running,
        Blocked,
        Terminated,
    }

    /// <summary>
    /// A thread the scheduler runs: its processor state while it's switched out, and what
    /// it waits for while it's blocked. Nothing in it is specific to Windows.
    /// </summary>
    internal sealed class ScheduledThread {
        public ScheduledThread(uint id, ScheduledProcess process) {
            Id = id;
            Process = process;
        }

        public uint Id { get; }

        /// <summary>
        /// The process it belongs to, whose processor it runs on.
        /// </summary>
        public ScheduledProcess Process { get; }

        public ThreadStatus Status { get; set; }

        /// <summary>
        /// The processor state, while the thread isn't running.
        /// </summary>
        public CpuState State { get; set; }

        /// <summary>
        /// What the thread waits for, while it's blocked.
        /// </summary>
        public Wait? Wait { get; set; }

        /// <summary>
        /// How its last wait ended, until the thread runs again and hears about it.
        /// </summary>
        public VMWaitOutcome? Outcome { get; set; }

        /// <summary>
        /// When it last blocked, in the scheduler's order of blocks: the latest blocker is
        /// the one a deadlock is reported to.
        /// </summary>
        public long BlockedOrder { get; set; }

        /// <summary>
        /// Instructions it retired in its earlier turns on the processor.
        /// </summary>
        public ulong Cycles { get; set; }

        /// <summary>
        /// How many times it's suspended: while above 0, it doesn't run, though its wait
        /// can still end.
        /// </summary>
        public int SuspendCount { get; set; }
    }

    /// <summary>
    /// A process the scheduler runs threads of: its own virtual processor, which sees its
    /// address space. Switching to a thread of another process switches processors, as
    /// loading CR3 switches address spaces. Nothing in it is specific to Windows.
    /// </summary>
    internal sealed class ScheduledProcess {
        /// <summary>
        /// Creates a process for the scheduler.
        /// </summary>
        /// <param name="processor">Its processor.</param>
        /// <param name="afterWake">
        /// Runs after one of its woken threads' wait completes, as after an API call: work
        /// the completion asked for, such as raising an exception, starts then.
        /// </param>
        /// <param name="halted">Runs when its processor halts while one of its threads runs (HLT, or returning from the entry point); its threads have left the scheduler then.</param>
        public ScheduledProcess(Cpu processor, Action afterWake, Action halted) {
            Processor = processor;
            AfterWake = afterWake;
            Halted = halted;
        }

        public Cpu Processor { get; }

        public Action AfterWake { get; }

        public Action Halted { get; }

        /// <summary>
        /// How many of its threads haven't ended yet.
        /// </summary>
        public int ThreadCount { get; set; }
    }

    /// <summary>
    /// A blocked thread's wait: what ends it, and what to do then.
    /// </summary>
    internal sealed class Wait {
        public Wait(Func<bool> trySatisfy, ulong? deadline, Func<VMWaitOutcome, ulong> completed, Func<bool>? timedOut, bool hostCanEnd = false) {
            HostCanEnd = hostCanEnd;
            TrySatisfy = trySatisfy;
            Deadline = deadline;
            Completed = completed;
            TimedOut = timedOut;
        }

        public Func<bool> TrySatisfy { get; }

        /// <summary>
        /// When it times out, on the processor's time-stamp counter, or null for never. A
        /// wait that goes on past its timeout has none any more.
        /// </summary>
        public ulong? Deadline { get; set; }

        public Func<VMWaitOutcome, ulong> Completed { get; }

        /// <summary>
        /// Decides whether the wait ends when it times out, or null if it always does.
        /// </summary>
        public Func<bool>? TimedOut { get; }

        /// <summary>
        /// Whether something outside the VM can end the wait, so that it's never a deadlock.
        /// </summary>
        public bool HostCanEnd { get; }
    }

    /// <summary>
    /// Why <see cref="Scheduler.Step"/> had nothing to run.
    /// </summary>
    internal enum SchedulerStop {
        /// <summary>
        /// Every process has ended, or only suspended threads are left.
        /// </summary>
        Finished,

        /// <summary>
        /// Every thread waits, and the first timeout is <see cref="Scheduler.IdleCycles"/>
        /// away. Only while <see cref="Scheduler.Paced"/>.
        /// </summary>
        Idle,

        /// <summary>
        /// Every thread waits, with no timeout, and only something outside the VM can wake one.
        /// </summary>
        WaitingForHost,
    }

    /// <summary>
    /// Runs the threads of the VM's processes, one at a time, switching them by saving and
    /// loading their state on their process's processor. Every processor shares one clock
    /// (<see cref="MachineTime"/>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Threads are switched only between instructions (a call into a managed API counts
    /// as one), when the running thread blocks, yields, ends, or uses up its quantum. Every
    /// decision depends only on what the threads do, so every run of a program schedules
    /// the same way.
    /// </para>
    /// <para>
    /// When no thread can run, time moves straight on to the earliest timeout of a blocked
    /// thread, so waiting costs no host time. When no blocked thread has a timeout either,
    /// nothing could ever wake them: the thread that blocked last gets
    /// <see cref="VMWaitOutcome.Deadlocked"/>.
    /// </para>
    /// <para>
    /// Both change when something outside the VM takes part. While <see cref="Paced"/>, time
    /// doesn't move on by itself: <see cref="Step"/> returns false, and the host lets the
    /// time pass (<see cref="PassTime"/>). And while something outside could end a wait, such
    /// as the user typing, there's no deadlock: <see cref="Step"/> returns false as well.
    /// <see cref="Stop"/> tells which.
    /// </para>
    /// <para>
    /// A thread that ends leaves the scheduler: what it owned is for its creator to free.
    /// A suspended thread doesn't run until it's resumed; when only suspended threads are
    /// left that could run, nothing ever will, and <see cref="Step"/> returns false.
    /// </para>
    /// <para>
    /// All threads, of every process, share one run queue, and only one runs at a time.
    /// Not done yet: priorities.
    /// </para>
    /// </remarks>
    internal sealed class Scheduler : IVMWaitService {
        /// <summary>
        /// How many instructions a thread runs before others get a turn, by default: a
        /// tenth of a millisecond of virtual time, short enough to interleave threads often.
        /// </summary>
        public const ulong DefaultQuantum = 100_000;

        /// <summary>
        /// Most times a thread can be suspended: MAXIMUM_SUSPEND_COUNT.
        /// </summary>
        public const int MaxSuspendCount = 127;

        private const ulong CyclesPerMillisecond = Cpu.CyclesPerSecond / 1000;

        private readonly MachineTime time;
        private readonly List<ScheduledThread> threads = new();
        private readonly Queue<ScheduledThread> ready = new();
        private ScheduledThread? running;
        private Wait? pendingBlock;
        private Action? pendingExit;
        private bool pendingYield;
        private ulong quantumLeft;
        private long blockCount;

        /// <summary>
        /// The running thread's processor's retired instruction count when it was switched in.
        /// </summary>
        private ulong switchedInAt;

        /// <summary>
        /// Creates the scheduler for a VM.
        /// </summary>
        /// <param name="time">The VM's time, which waits' timeouts follow.</param>
        /// <param name="quantum">How many instructions a thread runs before others get a turn.</param>
        public Scheduler(MachineTime time, ulong quantum = DefaultQuantum) {
            this.time = time;
            Quantum = Math.Max(1, quantum);
        }

        public ulong Quantum { get; }

        /// <summary>
        /// Whether the host lets time pass while every thread waits, rather than it moving
        /// straight on to the next timeout.
        /// </summary>
        public bool Paced { get; set; }

        /// <summary>
        /// Whether the host could end a wait that isn't marked so itself
        /// (<see cref="Wait.HostCanEnd"/>), such as one for data from the host's end of a pipe.
        /// </summary>
        public Func<bool>? HostCanEndWait { get; set; }

        /// <summary>
        /// Why the last <see cref="Step"/> that returned false had nothing to run.
        /// </summary>
        public SchedulerStop Stop { get; private set; }

        /// <summary>
        /// How long until the first timeout, in cycles, after a <see cref="SchedulerStop.Idle"/>.
        /// </summary>
        public ulong IdleCycles { get; private set; }

        /// <summary>
        /// The thread on the processor, or null while none is.
        /// </summary>
        public ScheduledThread? Running => running;

        /// <summary>
        /// How many threads, of all processes, haven't ended yet.
        /// </summary>
        public int ThreadCount => threads.Count;

        /// <summary>
        /// The cycles the running thread has spent running (not waiting), for
        /// QueryThreadCycleTime: one per instruction it retired.
        /// </summary>
        public ulong RunningThreadCycles => running is null ? 0 : running.Cycles + (running.Process.Processor.InstructionsRetired - switchedInAt);

        /// <summary>
        /// Adds a thread that's ready to run, after the threads already ready, or suspended
        /// once.
        /// </summary>
        /// <param name="process">The process it belongs to.</param>
        /// <param name="id">The thread's ID.</param>
        /// <param name="state">The processor state it starts with.</param>
        /// <param name="suspended">Whether it starts suspended, until it's resumed.</param>
        /// <returns>The thread.</returns>
        public ScheduledThread AddThread(ScheduledProcess process, uint id, in CpuState state, bool suspended) {
            ScheduledThread thread = new(id, process) { State = state, SuspendCount = suspended ? 1 : 0 };
            threads.Add(thread);
            process.ThreadCount++;
            MakeReady(thread);
            return thread;
        }

        /// <summary>
        /// Ends every thread of a process at once, wherever they are, the running one
        /// included: for a process that's terminated.
        /// </summary>
        /// <param name="process">The process.</param>
        public void RemoveProcess(ScheduledProcess process) {
            if (running?.Process == process) {
                running.Status = ThreadStatus.Terminated;
                threads.Remove(running);
                process.ThreadCount--;
                running = null;
                pendingBlock = null;
                pendingExit = null;
                pendingYield = false;
            }

            foreach (ScheduledThread thread in threads.FindAll(t => t.Process == process))
                Remove(thread);
        }

        /// <summary>
        /// Finds a thread that hasn't ended.
        /// </summary>
        /// <param name="id">Its ID.</param>
        /// <returns>The thread, or null.</returns>
        public ScheduledThread? FindThread(uint id) {
            foreach (ScheduledThread thread in threads) {
                if (thread.Id == id)
                    return thread;
            }

            return null;
        }

        /// <summary>
        /// Suspends a thread once more. The running thread stops once the current
        /// instruction (an API call) is done.
        /// </summary>
        /// <param name="thread">The thread.</param>
        /// <param name="previousCount">Its suspend count before.</param>
        /// <returns>False if it's already suspended <see cref="MaxSuspendCount"/> times.</returns>
        public bool TrySuspend(ScheduledThread thread, out int previousCount) {
            previousCount = thread.SuspendCount;

            if (previousCount >= MaxSuspendCount)
                return false;

            thread.SuspendCount++;

            // A thread that was waiting for its turn waits until it's resumed instead.
            if (previousCount == 0 && thread.Status == ThreadStatus.Ready)
                RemoveFromReady(thread);

            return true;
        }

        /// <summary>
        /// Resumes a thread once: at 0, it can run again.
        /// </summary>
        /// <param name="thread">The thread.</param>
        /// <returns>Its suspend count before.</returns>
        public int Resume(ScheduledThread thread) {
            int previousCount = thread.SuspendCount;

            if (previousCount == 0)
                return 0;

            if (--thread.SuspendCount == 0 && thread.Status == ThreadStatus.Ready)
                ready.Enqueue(thread);

            return previousCount;
        }

        /// <summary>
        /// Ends a thread that isn't running, at once, wherever it is: for a process that's
        /// exiting.
        /// </summary>
        /// <param name="thread">The thread.</param>
        public void Remove(ScheduledThread thread) {
            if (thread == running)
                return;

            if (thread.Status == ThreadStatus.Ready)
                RemoveFromReady(thread);

            thread.Status = ThreadStatus.Terminated;
            thread.Wait = null;

            if (threads.Remove(thread))
                thread.Process.ThreadCount--;
        }

        /// <summary>
        /// Ends the running thread once the current instruction (an API call) is done.
        /// </summary>
        /// <param name="ended">Runs once the thread is off the processor and has left the scheduler.</param>
        public void ExitRunning(Action ended) {
            pendingExit = ended;
        }

        /// <summary>
        /// Lets another thread run once the current instruction (an API call) is done, if
        /// one is ready; threads whose waits have ended by now count as ready.
        /// </summary>
        /// <returns>Whether another thread was ready.</returns>
        public bool YieldRunning() {
            WakeFinishedWaits();

            if (ready.Count == 0)
                return false;

            pendingYield = true;
            return true;
        }

        /// <inheritdoc/>
        public void Block(Func<bool> trySatisfy, ulong? timeoutMilliseconds, Func<VMWaitOutcome, ulong> completed, Func<bool>? timedOut = null, bool hostCanEnd = false) {
            ulong? deadline = null;

            if (timeoutMilliseconds is ulong milliseconds) {
                ulong now = time.Cycles;
                ulong cycles = milliseconds > ulong.MaxValue / CyclesPerMillisecond ? ulong.MaxValue : milliseconds * CyclesPerMillisecond;
                deadline = ulong.MaxValue - now < cycles ? ulong.MaxValue : now + cycles;
            }

            pendingBlock = new Wait(trySatisfy, deadline, completed, timedOut, hostCanEnd);
        }

        /// <summary>
        /// Blocks the running thread once the current instruction is done, until a point on
        /// the processor's time-stamp counter rather than for a number of milliseconds.
        /// </summary>
        /// <param name="trySatisfy">Whether the wait can end now; see <see cref="Block"/>.</param>
        /// <param name="deadline">When it times out, on the time-stamp counter, or null for never.</param>
        /// <param name="completed">Called when the thread runs again; see <see cref="Block"/>.</param>
        public void BlockUntil(Func<bool> trySatisfy, ulong? deadline, Func<VMWaitOutcome, ulong> completed) {
            pendingBlock = new Wait(trySatisfy, deadline, completed, null);
        }

        /// <inheritdoc/>
        public void Notify() {
            WakeFinishedWaits();
        }

        /// <summary>
        /// Lets time pass while every thread waits.
        /// </summary>
        /// <param name="cycles">How long, in cycles (nanoseconds).</param>
        public void PassTime(ulong cycles) {
            time.Idle(cycles);
        }

        /// <summary>
        /// Runs one instruction of the running thread, switching threads before or after it
        /// as needed.
        /// </summary>
        /// <returns>False if there's nothing to run (now): see <see cref="Stop"/>.</returns>
        public bool Step() {
            if (running is null && !TrySwitchIn())
                return false;

            // Completing a woken thread's wait may have ended its process.
            if (running is null)
                return true;

            ScheduledProcess process = running.Process;
            Cpu cpu = process.Processor;

            if (cpu.Halted) {
                RemoveProcess(process);
                return true;
            }

            cpu.Step();

            // The process was terminated during the instruction (an API call).
            if (running is null)
                return true;

            // It halted by itself: HLT, or returning from its entry point.
            if (cpu.Halted) {
                RemoveProcess(process);
                process.Halted();
                return true;
            }

            if (pendingExit is not null) {
                Action ended = pendingExit;
                pendingExit = null;
                pendingBlock = null;
                pendingYield = false;
                EndRunning();
                ended();
            } else if (pendingBlock is not null) {
                BlockRunning(pendingBlock);
                pendingBlock = null;
                pendingYield = false;
            } else if (pendingYield) {
                pendingYield = false;
                SwitchOut(ThreadStatus.Ready);
            } else if (--quantumLeft == 0) {
                quantumLeft = Quantum;

                // Waits that have ended by now (a sleep whose time is up) make their
                // threads ready too. With no other thread ready, the running one just
                // goes on.
                WakeFinishedWaits();

                if (ready.Count > 0)
                    SwitchOut(ThreadStatus.Ready);
            }

            // A thread that suspended itself stops now.
            if (running is { SuspendCount: > 0 })
                SwitchOut(ThreadStatus.Ready);

            return true;
        }

        /// <summary>
        /// Runs instructions of the running thread, at least one, with the same effect as
        /// calling <see cref="Step"/> that many times, only faster.
        /// </summary>
        /// <param name="maxSteps">How many <paramref name="steps"/> there can be, more than there are so far.</param>
        /// <param name="steps">
        /// How many there are so far. If an instruction throws, it isn't counted, but the
        /// ones before are.
        /// </param>
        /// <returns>What the last <see cref="Step"/> returned.</returns>
        public bool Run(ulong maxSteps, ref ulong steps) {
            // Step does what there is to do between two instructions. The common ones that run
            // here can't cause anything, but the last one before the thread's turn ends is Step's.
            if (running is { SuspendCount: 0 } && pendingExit is null && pendingBlock is null && !pendingYield) {
                Cpu cpu = running.Process.Processor;
                ulong limit = Math.Min(maxSteps - steps, quantumLeft);

                if (limit > 1 && !cpu.Halted) {
                    ulong done = cpu.RunFast(limit - 1);
                    quantumLeft -= done;
                    steps += done;
                }
            }

            if (!Step())
                return false;

            steps++;
            return true;
        }

        /// <summary>
        /// A thread is ready: it waits for its turn, unless it's suspended.
        /// </summary>
        private void MakeReady(ScheduledThread thread) {
            thread.Status = ThreadStatus.Ready;

            if (thread.SuspendCount == 0)
                ready.Enqueue(thread);
        }

        private void RemoveFromReady(ScheduledThread thread) {
            int count = ready.Count;

            for (int i = 0; i < count; i++) {
                ScheduledThread next = ready.Dequeue();

                if (next != thread)
                    ready.Enqueue(next);
            }
        }

        private void EndRunning() {
            ScheduledThread thread = running!;
            thread.Cycles += thread.Process.Processor.InstructionsRetired - switchedInAt;
            thread.Status = ThreadStatus.Terminated;
            threads.Remove(thread);
            thread.Process.ThreadCount--;
            running = null;
        }

        private void BlockRunning(Wait wait) {
            ScheduledThread thread = running!;
            thread.Wait = wait;
            thread.BlockedOrder = ++blockCount;
            SwitchOut(ThreadStatus.Blocked);
        }

        private void SwitchOut(ThreadStatus status) {
            ScheduledThread thread = running!;
            Cpu cpu = thread.Process.Processor;
            thread.State = cpu.SaveState();
            thread.Cycles += cpu.InstructionsRetired - switchedInAt;
            running = null;

            if (status == ThreadStatus.Ready)
                MakeReady(thread);
            else
                thread.Status = status;
        }

        /// <summary>
        /// Puts the next thread on the processor: wakes blocked threads whose waits ended,
        /// lets time pass if all are blocked, and resolves a deadlock if nothing could ever
        /// wake them.
        /// </summary>
        /// <returns>False if no thread can run (now): see <see cref="Stop"/>.</returns>
        private bool TrySwitchIn() {
            while (true) {
                WakeFinishedWaits();

                if (ready.TryDequeue(out ScheduledThread? next)) {
                    SwitchIn(next);
                    return true;
                }

                ScheduledThread? earliest = null;
                ScheduledThread? latest = null;
                bool hostCanEnd = false;

                // A suspended thread couldn't run even if its wait ended, so only the
                // others are worth letting time pass for, or giving up a wait.
                foreach (ScheduledThread thread in threads) {
                    if (thread.Status != ThreadStatus.Blocked || thread.SuspendCount > 0)
                        continue;

                    if (thread.Wait!.Deadline is not null && (earliest is null || thread.Wait.Deadline < earliest.Wait!.Deadline))
                        earliest = thread;

                    if (latest is null || thread.BlockedOrder > latest.BlockedOrder)
                        latest = thread;

                    hostCanEnd |= thread.Wait.HostCanEnd;
                }

                if (earliest is not null) {
                    // Nothing can run until the earliest timeout: time moves on to it.
                    ulong now = time.Cycles;
                    ulong deadline = earliest.Wait!.Deadline!.Value;

                    if (deadline > now) {
                        if (Paced) {
                            IdleCycles = deadline - now;
                            Stop = SchedulerStop.Idle;
                            return false;
                        }

                        time.Idle(deadline - now);
                    }

                    continue;
                }

                if (latest is null) {
                    Stop = SchedulerStop.Finished;
                    return false;
                }

                if (hostCanEnd || HostCanEndWait?.Invoke() == true) {
                    Stop = SchedulerStop.WaitingForHost;
                    return false;
                }

                Wake(latest, VMWaitOutcome.Deadlocked);
            }
        }

        /// <summary>
        /// Ends the waits that can end, in the order their threads blocked: those satisfied
        /// now, and those timed out (unless they go on waiting past their timeout).
        /// </summary>
        private void WakeFinishedWaits() {
            ulong now = time.Cycles;
            List<ScheduledThread> blocked = new();

            foreach (ScheduledThread thread in threads) {
                if (thread.Status == ThreadStatus.Blocked)
                    blocked.Add(thread);
            }

            blocked.Sort((a, b) => a.BlockedOrder.CompareTo(b.BlockedOrder));

            foreach (ScheduledThread thread in blocked) {
                Wait wait = thread.Wait!;

                if (wait.TrySatisfy()) {
                    Wake(thread, VMWaitOutcome.Satisfied);
                } else if (wait.Deadline is ulong deadline && deadline <= now) {
                    if (wait.TimedOut is null || wait.TimedOut())
                        Wake(thread, VMWaitOutcome.TimedOut);
                    else
                        wait.Deadline = null;
                }
            }
        }

        private void Wake(ScheduledThread thread, VMWaitOutcome outcome) {
            thread.Outcome = outcome;
            MakeReady(thread);
        }

        private void SwitchIn(ScheduledThread thread) {
            Cpu cpu = thread.Process.Processor;
            cpu.LoadState(thread.State);
            thread.Status = ThreadStatus.Running;
            running = thread;
            quantumLeft = Quantum;
            switchedInAt = cpu.InstructionsRetired;

            // A woken thread first hears how its wait ended: that's its API call's result.
            if (thread.Outcome is VMWaitOutcome outcome) {
                Wait wait = thread.Wait!;
                thread.Wait = null;
                thread.Outcome = null;
                cpu.Regs.Rax = wait.Completed(outcome);

                // Unless that ended its process.
                if (running == thread)
                    thread.Process.AfterWake();
            }
        }
    }
}
