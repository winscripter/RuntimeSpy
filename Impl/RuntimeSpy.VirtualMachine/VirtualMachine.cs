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

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// A VM that runs processes: the ones its host starts, and the ones they start with
    /// CreateProcess. They share its physical memory, clock, disk, console and the
    /// namespaces of named objects and pipes, so they can talk through named events,
    /// mutexes, file mappings and pipes; each has its own address space, processor, handles
    /// and environment. Their threads all take turns on one scheduler.
    /// </summary>
    public sealed class VirtualMachine : IDisposable {
        /// <summary>
        /// The VM's date and time when it starts, unless its host chooses one: fixed, so that
        /// nothing about the host's clock reaches the VM.
        /// </summary>
        public static readonly DateTime DefaultStartTime = VMKernel.DefaultStartTime;

        private readonly VMKernel kernel;

        /// <summary>
        /// Creates a VM with no processes yet.
        /// </summary>
        /// <param name="ram">
        /// Size of the VM's physical memory in bytes, a multiple of 4096. It limits how much
        /// all processes together can commit, not which addresses they can use.
        /// </param>
        /// <param name="disk">The VM's disk. Every program and DLL must be on it: nothing is loaded from the host.</param>
        /// <param name="console">Where the processes' standard output and error go, unless they're redirected.</param>
        /// <param name="safetyCheck">Decides whether files may be loaded; a <see cref="DllLoadSafetyCheck"/> with the default limit if null.</param>
        /// <param name="startTimeUtc">
        /// The VM's UTC date and time when it starts; <see cref="DefaultStartTime"/> if null.
        /// From then on the VM's clock runs on its own (see <see cref="VMClock"/>).
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="startTimeUtc"/> is before 1601, or <paramref name="ram"/> isn't a positive multiple of 4096.</exception>
        public VirtualMachine(int ram, VMDisk disk, IVMConsole console, IVMDllLoadSafetyCheck? safetyCheck = null, DateTime? startTimeUtc = null) {
            DateTime startTime = VMKernel.GetStartTime(startTimeUtc, nameof(startTimeUtc));
            kernel = new VMKernel(ram, disk, console, safetyCheck ?? new DllLoadSafetyCheck(), startTime, allowProcessCreation: true);
        }

        /// <summary>
        /// Gets the size of RAM in bytes.
        /// </summary>
        public long RAM => kernel.Physical.Ram.LongLength;

        /// <summary>
        /// Gets the number of total pages in memory.
        /// </summary>
        public long TotalPages => kernel.Physical.TotalPages;

        /// <summary>
        /// Gets the number of committed pages in memory.
        /// </summary>
        public long CommittedPages => kernel.Physical.CommittedPages;

        /// <summary>
        /// Size of the VM disk.
        /// </summary>
        public long StorageSize => kernel.Disk.QuotaBytes;

        /// <summary>
        /// Number of used bytes in VM disk.
        /// </summary>
        public long StorageUsedBytes => kernel.Disk.UsedBytes;

        /// <summary>
        /// Gets the percentage of used storage.
        /// </summary>
        public float StorageUsagePercentage => (float)StorageUsedBytes / StorageSize * 100;

        /// <summary>
        /// Gets the disk of this virtual machine.
        /// </summary>
        public VMDisk Disk => this.kernel.Disk;

        /// <summary>
        /// The processes that haven't exited, in the order they started.
        /// </summary>
        public IReadOnlyList<VMProcess> Processes => kernel.Processes;

        /// <summary>
        /// Raised for each process that starts, by the host or by another process, before any
        /// of its code runs: the time to subscribe to its <see cref="VMProcess.DebugOutput"/>.
        /// </summary>
        public event Action<VMProcess>? ProcessStarted {
            add => kernel.ProcessStarted += value;
            remove => kernel.ProcessStarted -= value;
        }

        /// <summary>
        /// Whether no process is left running.
        /// </summary>
        public bool Halted => kernel.Processes.Count == 0;

        /// <summary>
        /// Starts a process: loads a program from the VM's disk, with the DLLs it imports
        /// from, and makes its main thread ready to run.
        /// </summary>
        /// <param name="imagePath">The program's path on the VM's disk, such as <c>C:\Tests\HelloWorld.exe</c>.</param>
        /// <param name="environment">Its environment variables; a <see cref="VMEnvironment"/> with the defaults if null.</param>
        /// <param name="commandLine">Its command line; its quoted path if null.</param>
        /// <returns>The process. It may have exited already, if a DLL it needs is missing.</returns>
        /// <exception cref="ArgumentException"><paramref name="imagePath"/> isn't a valid path.</exception>
        /// <exception cref="FileNotFoundException">There is no such file on the VM's disk.</exception>
        /// <exception cref="InvalidOperationException">The safety check refused the file.</exception>
        /// <exception cref="BadImageFormatException">The file isn't a valid executable.</exception>
        /// <exception cref="OutOfMemoryException">The VM's memory is too small for the program, or it runs too many processes.</exception>
        public VMProcess StartProcess(string imagePath, IVMEnvironment? environment = null, string? commandLine = null) {
            string fullPath = VMKernel.GetFullImagePath(imagePath, nameof(imagePath));
            return kernel.StartProcess(fullPath, environment ?? new VMEnvironment(), commandLine, @"C:\", suspended: false, freeMemoryOnExit: false);
        }

        /// <summary>
        /// Executes one instruction of whichever thread's turn it is, or one call into a
        /// managed API implementation.
        /// </summary>
        /// <returns>False if nothing is left to run: every process has exited, or only suspended threads could run.</returns>
        /// <exception cref="VMBreakpointException">A program hit a breakpoint.</exception>
        public bool Step() {
            return kernel.Scheduler.Step();
        }

        /// <summary>
        /// Runs until nothing is left to run or <paramref name="maxSteps"/> instructions have
        /// executed.
        /// </summary>
        /// <param name="maxSteps">The most instructions to execute.</param>
        /// <returns>The number of instructions executed.</returns>
        /// <exception cref="VMBreakpointException">A program hit a breakpoint.</exception>
        public ulong Run(ulong maxSteps) {
            ulong steps = 0;

            while (steps < maxSteps && kernel.Scheduler.Step())
                steps++;

            return steps;
        }

        /// <summary>
        /// Releases the VM. Its memory is managed, so there is nothing to free yet; this
        /// stays so that callers already dispose VMs once there is.
        /// </summary>
        public void Dispose() {
        }
    }
}
