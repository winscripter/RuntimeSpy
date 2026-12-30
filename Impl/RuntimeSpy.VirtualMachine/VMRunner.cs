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

using System.Diagnostics;

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// Keeps a VM running in the background, in real time, without holding up the thread it
    /// runs on: it runs programs for a slice of time, then lets the host do its own work, and
    /// while all programs wait, it waits too.
    /// </summary>
    /// <remarks>
    /// In the browser, everything shares one thread; elsewhere, slices run on the thread pool
    /// unless there's a synchronization context. While the runner runs, the VM must not be run
    /// in another way.
    /// </remarks>
    public sealed class VMRunner {
        /// <summary>
        /// How many instructions run between looks at the host's clock.
        /// </summary>
        private const ulong StepsPerCheck = 1000;

        /// <summary>
        /// The longest single wait, since timers have a limit; a longer sleep takes several.
        /// </summary>
        private static readonly TimeSpan MaxWait = TimeSpan.FromHours(1);

        /// <summary>
        /// The most that waiting too long makes the next waits shorter.
        /// </summary>
        private static readonly TimeSpan MaxOvershoot = TimeSpan.FromMilliseconds(50);

        private readonly VirtualMachine vm;
        private readonly object gate = new();

        /// <summary>
        /// Signaled when the programs may be able to go on before their timeouts.
        /// </summary>
        private readonly SemaphoreSlim activity = new(0, 1);

        private Task? loop;

        /// <summary>
        /// <see cref="BusyTime"/> in ticks; read from other threads than the one that runs slices.
        /// </summary>
        private long busyTicks;

        /// <summary>
        /// How much longer than asked for the last waits took. Timers are coarse (a browser's
        /// wait 4 ms or more), so without it a program that sleeps 1 ms at a time would run
        /// several times too slow.
        /// </summary>
        private TimeSpan overshoot;

        /// <summary>
        /// Creates a runner that isn't running yet.
        /// </summary>
        /// <param name="vm">The VM to run.</param>
        public VMRunner(VirtualMachine vm) {
            this.vm = vm;
            vm.HostActivity += Wake;
        }

        /// <summary>
        /// How long programs run before the host gets a turn: one frame at 60 Hz by default,
        /// so the browser stays responsive.
        /// </summary>
        public TimeSpan SliceDuration { get; set; } = TimeSpan.FromMilliseconds(16);

        /// <summary>
        /// Called after each slice, and awaited before the next one: such as to show what the
        /// programs wrote, so they can't write faster than it can be shown.
        /// </summary>
        public Func<Task>? SliceCompleted { get; set; }

        /// <summary>
        /// Whether it runs, or waits for programs that wait.
        /// </summary>
        public bool IsRunning {
            get {
                lock (gate)
                    return loop is not null;
            }
        }

        /// <summary>
        /// How much of the host's time programs have run for so far. How fast it grows is how
        /// busy the VM is.
        /// </summary>
        public TimeSpan BusyTime => TimeSpan.FromTicks(Interlocked.Read(ref busyTicks));

        /// <summary>
        /// Starts running the VM, if it isn't already. It stops by itself when no program is
        /// left to run; call this again after starting another.
        /// </summary>
        /// <returns>A task that completes when it stops.</returns>
        public Task Start() {
            lock (gate)
                return loop ??= RunAsync();
        }

        /// <summary>
        /// Looks whether waiting programs can go on, such as after the user typed something.
        /// The VM's own <see cref="VirtualMachine.HostActivity"/> does this by itself.
        /// </summary>
        public void Wake() {
            lock (gate) {
                if (activity.CurrentCount == 0)
                    activity.Release();
            }
        }

        private async Task RunAsync() {
            // Not on the caller's time, who may only want to start a program.
            await Task.Yield();

            try {
                while (true) {
                    VMRunState state = RunSlice();

                    if (SliceCompleted is not null)
                        await SliceCompleted();

                    switch (state) {
                        case VMRunState.Running:
                            await LetHostRunAsync();
                            break;
                        case VMRunState.Sleeping:
                            await SleepAsync(vm.IdleTime);
                            break;
                        case VMRunState.WaitingForHost:
                            await activity.WaitAsync();
                            break;
                        default:
                            lock (gate) {
                                // Something may have been started since the slice.
                                if (activity.CurrentCount == 0) {
                                    loop = null;
                                    return;
                                }
                            }

                            await activity.WaitAsync();
                            break;
                    }
                }
            } catch {
                lock (gate)
                    loop = null;

                throw;
            }
        }

        private VMRunState RunSlice() {
            long start = Stopwatch.GetTimestamp();
            VMRunState state;

            do {
                state = vm.RunSlice(StepsPerCheck);
            } while (state == VMRunState.Running && Stopwatch.GetElapsedTime(start) < SliceDuration);

            Interlocked.Add(ref busyTicks, Stopwatch.GetElapsedTime(start).Ticks);

            return state;
        }

        /// <summary>
        /// Waits until programs' first timeout or until something else may let one go on, and
        /// moves the VM's clock on by as much.
        /// </summary>
        private async Task SleepAsync(TimeSpan idle) {
            // Earlier waits took this long already.
            if (overshoot >= idle) {
                overshoot -= idle;
                vm.PassTime(idle);
                return;
            }

            TimeSpan credit = overshoot;
            TimeSpan wait = idle - credit;
            bool whole = wait <= MaxWait;
            overshoot = TimeSpan.Zero;

            if (!whole)
                wait = MaxWait;

            long start = Stopwatch.GetTimestamp();
            bool woken = await activity.WaitAsync(wait);
            TimeSpan elapsed = Stopwatch.GetElapsedTime(start);

            if (whole && (!woken || elapsed >= wait)) {
                vm.PassTime(idle);

                if (elapsed > wait)
                    overshoot = TimeSpan.FromTicks(Math.Min((elapsed - wait).Ticks, MaxOvershoot.Ticks));
            } else {
                vm.PassTime(elapsed + credit);
            }
        }

        /// <summary>
        /// Gives the host's thread a chance to do its own work. In the browser that takes a
        /// timer: anything shorter would keep it from handling input and painting.
        /// </summary>
        private static async Task LetHostRunAsync() {
            if (OperatingSystem.IsBrowser())
                await Task.Delay(1);
            else
                await Task.Yield();
        }
    }
}
