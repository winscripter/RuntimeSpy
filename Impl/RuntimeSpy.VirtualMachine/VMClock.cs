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

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// The VM's clock, driven by the CPU's time-stamp counter: the virtual CPU runs at
    /// 1 GHz, so each instruction takes a nanosecond, and sleeps add idle time.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The program starts at <see cref="SingleApplicationExecutor.DefaultStartTime"/>
    /// (or the time its host chose), with the system <see cref="UptimeAtStart"/> into its
    /// uptime, so GetTickCount isn't 0 and doesn't look unset.
    /// </para>
    /// <para>
    /// The VM's time zone is UTC.
    /// </para>
    /// </remarks>
    internal sealed class VMClock : IVMClock {
        /// <summary>
        /// How long the VM's system has been up when the program starts.
        /// </summary>
        public static readonly TimeSpan UptimeAtStart = TimeSpan.FromMinutes(5);

        private const ulong NanosecondsPerMillisecond = 1_000_000;
        private const ulong NanosecondsPerFileTimeTick = 100;

        private readonly Cpu cpu;
        private readonly Func<ulong> threadCycles;
        private readonly ulong startFileTime;
        private readonly ulong uptimeAtStartNanoseconds;

        /// <summary>
        /// Creates the clock.
        /// </summary>
        /// <param name="cpu">The CPU, whose time-stamp counter drives the clock.</param>
        /// <param name="startTimeUtc">The date and time when the program starts.</param>
        /// <param name="threadCycles">The cycles the running thread has spent running, which the scheduler counts.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="startTimeUtc"/> is before 1601, which a FILETIME can't hold.</exception>
        public VMClock(Cpu cpu, DateTime startTimeUtc, Func<ulong> threadCycles) {
            this.cpu = cpu;
            this.threadCycles = threadCycles;
            startFileTime = (ulong)startTimeUtc.ToFileTimeUtc();
            uptimeAtStartNanoseconds = (ulong)UptimeAtStart.Ticks * NanosecondsPerFileTimeTick;
        }

        /// <inheritdoc/>
        public ulong UptimeNanoseconds => uptimeAtStartNanoseconds + ElapsedNanoseconds;

        /// <inheritdoc/>
        public ulong SystemTimeAsFileTime => startFileTime + (ElapsedNanoseconds / NanosecondsPerFileTimeTick);

        /// <inheritdoc/>
        public ulong ThreadCycles => threadCycles();

        /// <inheritdoc/>
        public void Sleep(ulong milliseconds) {
            ulong cycles = milliseconds > ulong.MaxValue / NanosecondsPerMillisecond ? ulong.MaxValue : milliseconds * NanosecondsPerMillisecond;
            cpu.Idle(cycles);
        }

        /// <summary>
        /// Time since the program started: one nanosecond per cycle of the 1 GHz CPU.
        /// </summary>
        private ulong ElapsedNanoseconds => cpu.TimeStampCounter * (1_000_000_000 / Cpu.CyclesPerSecond);
    }
}
