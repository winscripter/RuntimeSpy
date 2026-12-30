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

using PeNet;
using RuntimeSpy.Contracts.VirtualMachine;
using RuntimeSpy.VirtualMachine.Scheduling;
using RuntimeSpy.VirtualMachine.X86;

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// A VM that runs processes: the ones its host starts, and the ones they start with
    /// CreateProcess. They share its physical memory, clock, disk, console and the
    /// namespaces of named objects and pipes, so they can talk through named events,
    /// mutexes, file mappings and pipes; each has its own address space, processor, handles
    /// and environment. Their threads all take turns on one scheduler.
    /// </summary>
    /// <remarks>
    /// There are two ways to run it. <see cref="Step"/> and <see cref="Run"/> are for programs
    /// that keep to themselves: nothing the host does changes how they run, sleeping takes no
    /// time, and every run is the same. <see cref="RunSlice"/>, which <see cref="VMRunner"/>
    /// calls over and over, is for programs someone uses: sleeping takes as long as it should,
    /// so the user can type and the host can answer on a pipe (<see cref="Pipes"/>) meanwhile,
    /// and a program the VM can't run ends alone.
    /// </remarks>
    public sealed class VirtualMachine : IDisposable {
        /// <summary>
        /// The VM's date and time when it starts, unless its host chooses one: fixed, so that
        /// nothing about the host's clock reaches the VM.
        /// </summary>
        public static readonly DateTime DefaultStartTime = VMKernel.DefaultStartTime;

        /// <summary>
        /// Cycles of the VM's clock in 100 nanoseconds.
        /// </summary>
        private const ulong CyclesPerTick = Cpu.CyclesPerSecond / TimeSpan.TicksPerSecond;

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
            Pipes = new VMPipes(kernel);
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
        /// Raised for each process that ends after it started, however it did. It's raised
        /// while the VM runs, so handlers shouldn't do much.
        /// </summary>
        public event Action<VMProcess>? ProcessExited {
            add => kernel.ProcessExited += value;
            remove => kernel.ProcessExited -= value;
        }

        /// <summary>
        /// Raised when the host did something that may let a waiting program go on: it
        /// started or ended a process, or used a pipe. <see cref="VMRunner"/> listens to it.
        /// </summary>
        public event Action? HostActivity {
            add => kernel.HostActivity += value;
            remove => kernel.HostActivity -= value;
        }

        /// <summary>
        /// The environment variables a process the host starts gets a copy of, unless it's given
        /// its own; a <see cref="VMEnvironment"/> with the defaults at first. Processes that
        /// already run keep theirs, and the ones they start get theirs from them.
        /// </summary>
        public IVMEnvironment Environment { get; set; } = new VMEnvironment();

        /// <summary>
        /// How many instructions all processes have executed so far, including those that have ended.
        /// </summary>
        public ulong InstructionsRetired => kernel.InstructionsRetired;

        /// <summary>
        /// The VM's named pipes, for the host to talk to the programs in it.
        /// </summary>
        public VMPipes Pipes { get; }

        /// <summary>
        /// How long until a program's first timeout, after <see cref="RunSlice"/> returned
        /// <see cref="VMRunState.Sleeping"/>.
        /// </summary>
        public TimeSpan IdleTime => TimeSpan.FromTicks((long)(Math.Min(kernel.Scheduler.IdleCycles, long.MaxValue) / CyclesPerTick) + 1); // Rounded up.

        /// <summary>
        /// Whether no process is left running.
        /// </summary>
        public bool Halted => kernel.Processes.Count == 0;

        /// <summary>
        /// Starts a process: loads a program from the VM's disk, with the DLLs it imports
        /// from, and makes its main thread ready to run.
        /// </summary>
        /// <param name="imagePath">The program's path on the VM's disk, such as <c>C:\Tests\HelloWorld.exe</c>.</param>
        /// <param name="environment">Its environment variables; a copy of <see cref="Environment"/> if null.</param>
        /// <param name="commandLine">Its command line; its quoted path if null.</param>
        /// <returns>The process. It may have exited already, if a DLL it needs is missing.</returns>
        /// <exception cref="ArgumentException"><paramref name="imagePath"/> isn't a valid path.</exception>
        /// <exception cref="FileNotFoundException">There is no such file on the VM's disk.</exception>
        /// <exception cref="InvalidOperationException">The safety check refused the file.</exception>
        /// <exception cref="BadImageFormatException">The file isn't a valid executable.</exception>
        /// <exception cref="OutOfMemoryException">The VM's memory is too small for the program, or it runs too many processes.</exception>
        public VMProcess StartProcess(string imagePath, IVMEnvironment? environment = null, string? commandLine = null) {
            string fullPath = VMKernel.GetFullImagePath(imagePath, nameof(imagePath));
            return kernel.StartProcess(fullPath, environment ?? CopyEnvironment(), commandLine, @"C:\", suspended: false, freeMemoryOnExit: false);
        }

        /// <summary>
        /// Starts a process, with its own console if it's given one.
        /// </summary>
        /// <param name="startInfo">What to start, and how.</param>
        /// <returns>The process. It may have exited already, if a DLL it needs is missing.</returns>
        /// <exception cref="ArgumentException">The program's path or the current directory isn't a valid path.</exception>
        /// <exception cref="FileNotFoundException">There is no such file on the VM's disk.</exception>
        /// <exception cref="InvalidOperationException">The safety check refused the file.</exception>
        /// <exception cref="BadImageFormatException">The file isn't a valid executable.</exception>
        /// <exception cref="OutOfMemoryException">The VM's memory is too small for the program, or it runs too many processes.</exception>
        public VMProcess StartProcess(VMProcessStartInfo startInfo) {
            string imagePath = VMKernel.GetFullImagePath(startInfo.ImagePath, nameof(startInfo));
            string directory = VMKernel.GetFullImagePath(startInfo.CurrentDirectory, nameof(startInfo));
            VMProcess process;

            lock (kernel.SyncRoot) {
                process = kernel.StartProcess(imagePath, startInfo.Environment ?? CopyEnvironment(), startInfo.CommandLine, directory, suspended: false,
                    startInfo.FreeMemoryOnExit, startInfo.Console);
            }

            kernel.NotifyHostActivity();
            return process;
        }

        /// <summary>
        /// Ends a process at once, wherever its threads are, as TerminateProcess does. Does
        /// nothing if it has ended.
        /// </summary>
        /// <param name="process">The process.</param>
        /// <param name="exitCode">Its exit code.</param>
        public void TerminateProcess(VMProcess process, uint exitCode) {
            lock (kernel.SyncRoot)
                process.Terminate(exitCode);

            kernel.NotifyHostActivity();
        }

        /// <summary>
        /// Reads what kind of program a file on the VM's disk is, without starting it.
        /// </summary>
        /// <param name="imagePath">The program's path on the VM's disk.</param>
        /// <returns>What it is.</returns>
        /// <exception cref="ArgumentException"><paramref name="imagePath"/> isn't a valid path.</exception>
        /// <exception cref="FileNotFoundException">There is no such file on the VM's disk.</exception>
        /// <exception cref="InvalidOperationException">The safety check refused the file.</exception>
        /// <exception cref="BadImageFormatException">The file isn't an executable the VM can run, such as one for another processor.</exception>
        public VMImageInfo GetImageInfo(string imagePath) {
            string fullPath = VMKernel.GetFullImagePath(imagePath, nameof(imagePath));

            PeFile pe = ModuleManager.TryReadImage(kernel.Disk, kernel.SafetyCheck, fullPath, out PeFile? parsed) switch {
                ModuleManager.ERROR_SUCCESS => parsed!,
                ModuleManager.ERROR_MOD_NOT_FOUND => throw new FileNotFoundException($"{fullPath} doesn't exist on the VM's disk."),
                ModuleManager.ERROR_NOT_ENOUGH_MEMORY => throw new InvalidOperationException($"The safety check refused to load {fullPath}."),
                _ => throw new BadImageFormatException($"{fullPath} isn't a valid executable."),
            };

            return new VMImageInfo((VMSubsystem)(ushort)pe.ImageNtHeaders!.OptionalHeader.Subsystem, PeImageLoader.GetBitness(pe), pe.IsDll);
        }

        /// <summary>
        /// Executes one instruction of whichever thread's turn it is, or one call into a
        /// managed API implementation.
        /// </summary>
        /// <returns>
        /// False if there's nothing to run: every process has exited, only suspended threads
        /// could run, or every thread waits for something outside the VM (the user typing in
        /// an <see cref="IVMInteractiveConsole"/>, or the host's end of a pipe).
        /// </returns>
        /// <exception cref="VMBreakpointException">A program hit a breakpoint.</exception>
        public bool Step() {
            return kernel.Scheduler.Step();
        }

        /// <summary>
        /// Runs until there's nothing to run (see <see cref="Step"/>) or <paramref name="maxSteps"/> instructions have
        /// executed.
        /// </summary>
        /// <param name="maxSteps">The most instructions to execute.</param>
        /// <returns>The number of instructions executed.</returns>
        /// <exception cref="VMBreakpointException">A program hit a breakpoint.</exception>
        public ulong Run(ulong maxSteps) {
            ulong steps = 0;

            while (steps < maxSteps && kernel.Scheduler.Run(maxSteps, ref steps)) {
            }

            return steps;
        }

        /// <summary>
        /// Runs programs for a while in real time: when all of them wait, it returns, so the
        /// host can do something else until <see cref="IdleTime"/> has passed or something
        /// they wait for happened. An exception the VM throws while running a program ends
        /// that program only (<see cref="VMProcess.Failure"/>).
        /// </summary>
        /// <param name="maxSteps">The most instructions to execute.</param>
        /// <returns>Whether there's more to run, and if not, what the programs wait for.</returns>
        public VMRunState RunSlice(ulong maxSteps) {
            lock (kernel.SyncRoot) {
                Scheduler scheduler = kernel.Scheduler;
                ulong steps = 0;
                scheduler.Paced = true;

                try {
                    while (steps < maxSteps) {
                        try {
                            while (steps < maxSteps) {
                                if (!scheduler.Run(maxSteps, ref steps)) {
                                    return scheduler.Stop switch {
                                        SchedulerStop.Idle => VMRunState.Sleeping,
                                        SchedulerStop.WaitingForHost => VMRunState.WaitingForHost,
                                        _ => VMRunState.Finished,
                                    };
                                }
                            }
                        } catch (Exception e) {
                            steps++;
                            kernel.FailRunningProcess(e);
                        }
                    }
                } finally {
                    scheduler.Paced = false;
                }

                return VMRunState.Running;
            }
        }

        /// <summary>
        /// Moves the VM's clock on while every program waits: after <see cref="RunSlice"/>
        /// returned <see cref="VMRunState.Sleeping"/>, by the time the host waited.
        /// </summary>
        /// <param name="time">How long; not more than <see cref="IdleTime"/> has an effect.</param>
        public void PassTime(TimeSpan time) {
            if (time <= TimeSpan.Zero)
                return;

            lock (kernel.SyncRoot)
                kernel.Scheduler.PassTime(Math.Min((ulong)time.Ticks * CyclesPerTick, IdleTimeCycles));
        }

        /// <summary>
        /// A process changes its environment, so each needs one of its own.
        /// </summary>
        private VMEnvironment CopyEnvironment() => new(Environment.GetVariables());

        private ulong IdleTimeCycles => (ulong)IdleTime.Ticks * CyclesPerTick;

        /// <summary>
        /// Releases the VM. Its memory is managed, so there is nothing to free yet; this
        /// stays so that callers already dispose VMs once there is.
        /// </summary>
        public void Dispose() {
        }
    }
}
