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

namespace RuntimeSpy.Contracts.VirtualMachine {
    /// <summary>
    /// The VM's clock. It's virtual: time passes as the program runs and sleeps, never by
    /// reading the host's clock, so a program can't learn the host's time and every run
    /// sees the same times.
    /// </summary>
    public interface IVMClock {
        /// <summary>
        /// Time since the VM's system started, in nanoseconds, as GetTickCount64 and
        /// QueryPerformanceCounter see it. It never goes backwards.
        /// </summary>
        ulong UptimeNanoseconds { get; }

        /// <summary>
        /// The current UTC date and time, as a FILETIME: 100-nanosecond intervals since
        /// January 1, 1601.
        /// </summary>
        ulong SystemTimeAsFileTime { get; }

        /// <summary>
        /// CPU cycles the program's thread has spent running (not sleeping), for
        /// QueryThreadCycleTime.
        /// </summary>
        ulong ThreadCycles { get; }

        /// <summary>
        /// Lets time pass while the thread does nothing: a sleep, or a wait until its timeout.
        /// </summary>
        /// <param name="milliseconds">How long.</param>
        void Sleep(ulong milliseconds);
    }
}
