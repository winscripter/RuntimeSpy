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
using System.Buffers.Binary;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // All times come from the VM's clock (IVMClock), never the host's: the program
    // can't learn the host's time, and every run sees the same times. The VM's time
    // zone is UTC, so local time is UTC time.
    public partial class WindowsMethods {
        /// <summary>
        /// QueryPerformanceFrequency: 10 MHz, as on Windows 10 and later, so a count is
        /// 100 nanoseconds.
        /// </summary>
        private const ulong PerformanceCounterFrequency = 10_000_000;

        /// <summary>
        /// Gets the current UTC date and time as a FILETIME.
        /// </summary>
        /// <param name="lpSystemTimeAsFileTime">Receives the FILETIME: 100-nanosecond intervals since January 1, 1601.</param>
        /// <exception cref="VMAccessViolationException">The FILETIME isn't writable; on Windows the program would crash too.</exception>
        public void GetSystemTimeAsFileTime(ulong lpSystemTimeAsFileTime) {
            WriteGuestUInt64(lpSystemTimeAsFileTime, clock.SystemTimeAsFileTime);
        }

        /// <summary>
        /// Gets the current UTC date and time as a FILETIME, as precisely as possible:
        /// to the nanosecond-per-instruction resolution of the VM's clock, like
        /// <see cref="GetSystemTimeAsFileTime"/>.
        /// </summary>
        /// <param name="lpSystemTimeAsFileTime">Receives the FILETIME.</param>
        /// <exception cref="VMAccessViolationException">The FILETIME isn't writable; on Windows the program would crash too.</exception>
        public void GetSystemTimePreciseAsFileTime(ulong lpSystemTimeAsFileTime) {
            WriteGuestUInt64(lpSystemTimeAsFileTime, clock.SystemTimeAsFileTime);
        }

        /// <summary>
        /// Gets the current UTC date and time as a SYSTEMTIME.
        /// </summary>
        /// <param name="lpSystemTime">Receives the SYSTEMTIME.</param>
        /// <exception cref="VMAccessViolationException">The SYSTEMTIME isn't writable; on Windows the program would crash too.</exception>
        public void GetSystemTime(ulong lpSystemTime) {
            WriteSystemTime(lpSystemTime, clock.SystemTimeAsFileTime);
        }

        /// <summary>
        /// Gets the current local date and time as a SYSTEMTIME. The VM's time zone is UTC.
        /// </summary>
        /// <param name="lpSystemTime">Receives the SYSTEMTIME.</param>
        /// <exception cref="VMAccessViolationException">The SYSTEMTIME isn't writable; on Windows the program would crash too.</exception>
        public void GetLocalTime(ulong lpSystemTime) {
            WriteSystemTime(lpSystemTime, clock.SystemTimeAsFileTime);
        }

        /// <summary>
        /// Gets the milliseconds since the system started. Wraps around after 49.7 days.
        /// </summary>
        /// <returns>The milliseconds, modulo 2^32.</returns>
        public uint GetTickCount() {
            return (uint)GetTickCount64();
        }

        /// <summary>
        /// Gets the milliseconds since the system started.
        /// </summary>
        /// <returns>The milliseconds.</returns>
        public ulong GetTickCount64() {
            return clock.UptimeNanoseconds / 1_000_000;
        }

        /// <summary>
        /// Reads the performance counter: counts of 1/<see cref="PerformanceCounterFrequency"/>
        /// seconds since the system started.
        /// </summary>
        /// <param name="lpPerformanceCount">Receives the count, a LARGE_INTEGER.</param>
        /// <returns>TRUE.</returns>
        /// <exception cref="VMAccessViolationException">The LARGE_INTEGER isn't writable; on Windows the program would crash too.</exception>
        public bool QueryPerformanceCounter(ulong lpPerformanceCount) {
            WriteGuestUInt64(lpPerformanceCount, clock.UptimeNanoseconds / (1_000_000_000 / PerformanceCounterFrequency));
            return true;
        }

        /// <summary>
        /// Gets the performance counter's frequency: 10 MHz.
        /// </summary>
        /// <param name="lpFrequency">Receives the counts per second, a LARGE_INTEGER.</param>
        /// <returns>TRUE.</returns>
        /// <exception cref="VMAccessViolationException">The LARGE_INTEGER isn't writable; on Windows the program would crash too.</exception>
        public bool QueryPerformanceFrequency(ulong lpFrequency) {
            WriteGuestUInt64(lpFrequency, PerformanceCounterFrequency);
            return true;
        }

        /// <summary>
        /// Gets the CPU cycles a thread has spent running, not sleeping.
        /// </summary>
        /// <param name="ThreadHandle">The thread: its pseudo-handle or a real handle.</param>
        /// <param name="CycleTime">Receives the cycles.</param>
        /// <returns>Whether it's a thread handle; otherwise ERROR_INVALID_HANDLE.</returns>
        /// <exception cref="VMAccessViolationException"><paramref name="CycleTime"/> isn't writable; on Windows the program would crash too.</exception>
        public bool QueryThreadCycleTime(ulong ThreadHandle, ulong CycleTime) {
            if (!TryGetThread(ThreadHandle, out ThreadObject? thread)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            // A thread that has exited keeps the cycles it ended with.
            ulong cycles = thread.Exited ? thread.Cycles
                : thread.Id == processService.CurrentThreadId ? clock.ThreadCycles
                : threads.GetThreadCycles(thread.Id);

            WriteGuestUInt64(CycleTime, cycles);
            return true;
        }

        /// <summary>
        /// Whether a handle refers to the thread: its pseudo-handle or a real handle.
        /// </summary>
        private bool IsThread(ulong handle) {
            return TryGetThread(handle, out _);
        }

        private void WriteSystemTime(ulong address, ulong fileTime) {
            DateTime time = DateTime.FromFileTimeUtc((long)fileTime);
            Span<byte> systemTime = stackalloc byte[16];

            BinaryPrimitives.WriteUInt16LittleEndian(systemTime.Slice(0), (ushort)time.Year);
            BinaryPrimitives.WriteUInt16LittleEndian(systemTime.Slice(2), (ushort)time.Month);
            BinaryPrimitives.WriteUInt16LittleEndian(systemTime.Slice(4), (ushort)time.DayOfWeek);
            BinaryPrimitives.WriteUInt16LittleEndian(systemTime.Slice(6), (ushort)time.Day);
            BinaryPrimitives.WriteUInt16LittleEndian(systemTime.Slice(8), (ushort)time.Hour);
            BinaryPrimitives.WriteUInt16LittleEndian(systemTime.Slice(10), (ushort)time.Minute);
            BinaryPrimitives.WriteUInt16LittleEndian(systemTime.Slice(12), (ushort)time.Second);
            BinaryPrimitives.WriteUInt16LittleEndian(systemTime.Slice(14), (ushort)time.Millisecond);

            if (!memory.TryWrite(address, systemTime))
                throw new VMAccessViolationException(address, MemoryAccessKind.Write);
        }

        /// <summary>
        /// Writes a 64-bit field of a program's structure, with the program's access rights.
        /// </summary>
        /// <exception cref="VMAccessViolationException">It isn't writable; on Windows the program would crash too.</exception>
        private void WriteGuestUInt64(ulong address, ulong value) {
            Span<byte> bytes = stackalloc byte[8];
            BinaryPrimitives.WriteUInt64LittleEndian(bytes, value);

            if (!memory.TryWrite(address, bytes))
                throw new VMAccessViolationException(address, MemoryAccessKind.Write);
        }
    }
}
