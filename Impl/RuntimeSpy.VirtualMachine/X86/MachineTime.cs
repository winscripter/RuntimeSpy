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

namespace RuntimeSpy.VirtualMachine.X86 {
    /// <summary>
    /// The VM's time, which every virtual CPU (one per process) shares: one cycle per
    /// instruction any of them retires, plus the cycles spent idle. It depends only on what
    /// the programs did, so every run sees the same times.
    /// </summary>
    internal sealed class MachineTime {
        /// <summary>
        /// Instructions all CPUs have retired.
        /// </summary>
        public ulong Instructions { get; private set; }

        /// <summary>
        /// Cycles spent idle: while every thread sleeps or waits until a timeout. Only grows.
        /// </summary>
        public ulong IdleCycles { get; private set; }

        /// <summary>
        /// The time-stamp counter: the cycles since the VM started, one per nanosecond.
        /// </summary>
        public ulong Cycles => Instructions + IdleCycles;

        /// <summary>
        /// Counts an instruction retired.
        /// </summary>
        public void Retire() => Instructions++;

        /// <summary>
        /// Counts instructions retired.
        /// </summary>
        /// <param name="count">How many.</param>
        public void Retire(ulong count) => Instructions += count;

        /// <summary>
        /// Lets time pass while no CPU does anything.
        /// </summary>
        /// <param name="cycles">How long, in cycles (nanoseconds).</param>
        public void Idle(ulong cycles) {
            IdleCycles = ulong.MaxValue - IdleCycles < cycles ? ulong.MaxValue : IdleCycles + cycles;
        }
    }
}
