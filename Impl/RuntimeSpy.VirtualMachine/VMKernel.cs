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
using RuntimeSpy.VirtualMachine.API.Windows;
using RuntimeSpy.VirtualMachine.Memory;
using RuntimeSpy.VirtualMachine.Scheduling;
using RuntimeSpy.VirtualMachine.X86;

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// What the VM's processes share: physical memory, the clock, the scheduler, the disk
    /// and console, the namespaces of named objects and pipes, and the process and thread
    /// IDs. <see cref="SingleApplicationExecutor"/> and <see cref="VirtualMachine"/> are its
    /// two faces: one runs one program only, the other lets programs start others.
    /// </summary>
    internal sealed class VMKernel : IProcessLauncher {
        /// <summary>
        /// Most processes the VM runs at once. Each also needs VM memory, which limits them
        /// sooner with little RAM.
        /// </summary>
        public const int MaxProcesses = 64;

        /// <summary>
        /// The first ID handed out. Windows IDs are multiples of 4; processes and threads
        /// share them, and the value means nothing else.
        /// </summary>
        private const uint FirstId = 0x1000;

        /// <summary>
        /// The VM's date and time when it starts, unless its host chooses one: fixed, so that
        /// nothing about the host's clock reaches the VM.
        /// </summary>
        public static readonly DateTime DefaultStartTime = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        private const uint ERROR_SUCCESS = 0;
        private const uint ERROR_FILE_NOT_FOUND = 2;
        private const uint ERROR_ACCESS_DENIED = 5;
        private const uint ERROR_NOT_ENOUGH_MEMORY = 8;
        private const uint ERROR_BAD_EXE_FORMAT = 193;

        private readonly HashSet<uint> ids = new();
        private readonly List<VMProcess> processes = new();
        private readonly bool allowProcessCreation;
        private uint nextId = FirstId;

        /// <summary>
        /// How many instructions the processes that have ended executed.
        /// </summary>
        private ulong endedInstructions;

        /// <summary>
        /// Creates an empty VM.
        /// </summary>
        /// <param name="ram">Size of the VM's physical memory in bytes, a positive multiple of 4096.</param>
        /// <param name="disk">The VM's disk.</param>
        /// <param name="console">The console the processes' standard handles use.</param>
        /// <param name="safetyCheck">Decides whether files may be loaded.</param>
        /// <param name="startTime">The VM's UTC date and time when it starts.</param>
        /// <param name="allowProcessCreation">Whether programs may start processes; if not, CreateProcess throws <see cref="VMProcessCreationException"/>.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="ram"/> isn't a positive multiple of 4096.</exception>
        public VMKernel(int ram, VMDisk disk, IVMConsole console, IVMDllLoadSafetyCheck safetyCheck, DateTime startTime, bool allowProcessCreation) {
            Physical = new PhysicalMemory(ram);
            Time = new MachineTime();
            Scheduler = new Scheduler(Time);
            Disk = disk;
            Console = console;
            SafetyCheck = safetyCheck;
            StartTime = startTime;
            Namespace = new KernelNamespace { Launcher = this, Notify = Scheduler.Notify };
            Scheduler.HostCanEndWait = HostCanEndPipeIo;
            this.allowProcessCreation = allowProcessCreation;
        }

        public PhysicalMemory Physical { get; }

        public MachineTime Time { get; }

        public Scheduler Scheduler { get; }

        public VMDisk Disk { get; }

        public IVMConsole Console { get; }

        public IVMDllLoadSafetyCheck SafetyCheck { get; }

        public DateTime StartTime { get; }

        public KernelNamespace Namespace { get; }

        /// <summary>
        /// Held while the VM runs a slice, and while the host changes something in it: so the
        /// host can use pipes and start processes from other threads than the one that runs
        /// the VM, where it has threads.
        /// </summary>
        public object SyncRoot { get; } = new();

        /// <summary>
        /// The processes that haven't exited, in the order they started.
        /// </summary>
        public IReadOnlyList<VMProcess> Processes => processes;

        /// <summary>
        /// How many instructions all processes have executed so far, including those that have ended.
        /// </summary>
        public ulong InstructionsRetired {
            get {
                ulong total = endedInstructions;

                foreach (VMProcess process in processes)
                    total += process.InstructionsRetired;

                return total;
            }
        }

        /// <summary>
        /// Raised when the host did something that may let the VM go on, such as writing to a pipe.
        /// </summary>
        public event Action? HostActivity;

        /// <summary>
        /// Raised for each process that starts, by the host or by another process, before
        /// any of its code runs.
        /// </summary>
        public event Action<VMProcess>? ProcessStarted;

        /// <summary>
        /// Raised for each process that ends after it started.
        /// </summary>
        public event Action<VMProcess>? ProcessExited;

        /// <summary>
        /// Checks the VM's start time, taking one that isn't marked as UTC as UTC: converting
        /// it would use the host's time zone.
        /// </summary>
        /// <param name="startTimeUtc">The time asked for, or null for <see cref="DefaultStartTime"/>.</param>
        /// <param name="parameterName">The argument's name, for the exception.</param>
        /// <returns>The time.</returns>
        /// <exception cref="ArgumentOutOfRangeException">It's before 1601.</exception>
        public static DateTime GetStartTime(DateTime? startTimeUtc, string parameterName) {
            DateTime startTime = startTimeUtc ?? DefaultStartTime;

            if (startTime.Kind != DateTimeKind.Utc)
                startTime = DateTime.SpecifyKind(startTime, DateTimeKind.Utc);

            if (startTime < DateTime.FromFileTimeUtc(0))
                throw new ArgumentOutOfRangeException(parameterName, "The start time must be in 1601 or later.");

            return startTime;
        }

        /// <summary>
        /// Makes an executable's path, as the host gives it, a full path inside the VM.
        /// </summary>
        /// <param name="imagePath">The path, relative to C:\ if it isn't full.</param>
        /// <param name="parameterName">The argument's name, for the exception.</param>
        /// <returns>The full path.</returns>
        /// <exception cref="ArgumentException">It isn't a valid path.</exception>
        public static string GetFullImagePath(string imagePath, string parameterName) {
            if (Win32Path.TryGetFullPath(imagePath, @"C:\", out string fullPath) != Win32Path.ERROR_SUCCESS)
                throw new ArgumentException($"'{imagePath}' isn't a valid path inside the VM.", parameterName);

            return fullPath;
        }

        /// <summary>
        /// Picks an ID for a process or thread: a multiple of 4, as on Windows, that no live
        /// process or thread has.
        /// </summary>
        /// <returns>The ID.</returns>
        public uint AllocateId() {
            while (true) {
                uint id = nextId;
                nextId += 4;

                if (nextId == 0)
                    nextId = FirstId;

                if (id != 0 && ids.Add(id))
                    return id;
            }
        }

        /// <summary>
        /// A process or thread has ended: its ID can be handed out again.
        /// </summary>
        /// <param name="id">The ID.</param>
        public void ReleaseId(uint id) {
            ids.Remove(id);
        }

        /// <summary>
        /// Raises <see cref="HostActivity"/>.
        /// </summary>
        public void NotifyHostActivity() => HostActivity?.Invoke();

        /// <summary>
        /// Ends the process whose code made the VM throw, so that the others can go on: the
        /// one whose thread runs. If none does, there's no telling, and all of them end.
        /// </summary>
        /// <param name="error">What was thrown.</param>
        public void FailRunningProcess(Exception error) {
            ScheduledProcess? running = Scheduler.Running?.Process;

            foreach (VMProcess process in processes.ToArray()) {
                if (running is null || process.IsScheduledAs(running))
                    process.Fail(error);
            }
        }

        /// <summary>
        /// Whether a pipe operation in progress could be completed from outside the VM: the
        /// host holds the pipe's other end or, while the host runs the VM in real time, could
        /// still connect to it.
        /// </summary>
        private bool HostCanEndPipeIo() {
            return Namespace.PendingIo.Exists(o => o.Target is PipeEndObject end && (end.Instance.HasHostEnd || (Scheduler.Paced && o.Kind == IoKind.Connect)));
        }

        /// <summary>
        /// Starts a process: loads its executable and DLLs, and makes its main thread ready
        /// (or suspended).
        /// </summary>
        /// <param name="fullPath">The executable's full path on the VM's disk.</param>
        /// <param name="environment">Its environment variables.</param>
        /// <param name="commandLine">Its command line; its quoted path if null.</param>
        /// <param name="currentDirectory">Its current directory, a full path.</param>
        /// <param name="suspended">Whether its main thread starts suspended.</param>
        /// <param name="freeMemoryOnExit">Whether its memory is given back when it ends.</param>
        /// <param name="console">Its console; the VM's if null.</param>
        /// <returns>The process. It may have exited already, if a DLL it needs was missing.</returns>
        /// <exception cref="FileNotFoundException">There is no such file on the VM's disk.</exception>
        /// <exception cref="InvalidOperationException">The safety check refused the file.</exception>
        /// <exception cref="BadImageFormatException">The file isn't a valid executable.</exception>
        /// <exception cref="OutOfMemoryException">The VM's memory is too small for it, or it runs <see cref="MaxProcesses"/> already.</exception>
        public VMProcess StartProcess(string fullPath, IVMEnvironment environment, string? commandLine, string currentDirectory, bool suspended, bool freeMemoryOnExit,
            IVMConsole? console = null) {
            if (processes.Count >= MaxProcesses)
                throw new OutOfMemoryException($"The VM runs {MaxProcesses} processes already.");

            uint id = AllocateId();
            VMProcess process;

            try {
                process = new VMProcess(this, id, fullPath, environment, commandLine, currentDirectory, suspended, freeMemoryOnExit, console ?? Console);
            } catch {
                ReleaseId(id);
                throw;
            }

            // One whose DLLs failed has ended already, and been forgotten.
            if (!process.HasExited)
                processes.Add(process);

            ProcessStarted?.Invoke(process);
            return process;
        }

        /// <summary>
        /// A process has ended: the VM forgets it, and its ID can be handed out again.
        /// </summary>
        /// <param name="process">The process.</param>
        public void OnProcessEnded(VMProcess process) {
            bool started = processes.Remove(process);
            ReleaseId(process.Id);

            // Threads waiting for it can go on.
            Scheduler.Notify();

            if (started) {
                endedInstructions += process.InstructionsRetired;
                ProcessExited?.Invoke(process);
            }
        }

        /// <inheritdoc/>
        public uint TryStartProcess(ProcessLaunch launch, out ProcessObject? process, out ThreadObject? mainThread) {
            process = null;
            mainThread = null;

            if (!allowProcessCreation)
                throw new VMProcessCreationException(launch.ImagePath, launch.CommandLine);

            if (processes.Count >= MaxProcesses)
                return ERROR_NOT_ENOUGH_MEMORY;

            VMProcess child;

            try {
                child = StartProcess(launch.ImagePath, new VMEnvironment(launch.Environment), launch.CommandLine, launch.CurrentDirectory, launch.Suspended,
                    freeMemoryOnExit: true, launch.Console);
            } catch (FileNotFoundException) {
                return ERROR_FILE_NOT_FOUND;
            } catch (InvalidOperationException) {
                return ERROR_ACCESS_DENIED;
            } catch (BadImageFormatException) {
                return ERROR_BAD_EXE_FORMAT;
            } catch (OutOfMemoryException) {
                return ERROR_NOT_ENOUGH_MEMORY;
            }

            if (launch.UseStandardHandles && !child.HasExited)
                child.SetStandardHandles(launch.StandardInput, launch.StandardOutput, launch.StandardError);

            process = child.ProcessObject;
            mainThread = child.MainThreadObject;
            return ERROR_SUCCESS;
        }

        /// <inheritdoc/>
        public ProcessObject? FindProcess(uint processId) {
            return processes.Find(p => p.Id == processId)?.ProcessObject;
        }
    }
}
