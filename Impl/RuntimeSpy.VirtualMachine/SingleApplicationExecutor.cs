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
using RuntimeSpy.VirtualMachine.Exceptions;
using System.Diagnostics.CodeAnalysis;

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// A VM that runs just one application: a process whose threads share one virtual
    /// processor. It runs on the same implementation as <see cref="VirtualMachine"/>, but a
    /// program that tries to start another process (CreateProcess) makes <see cref="Step"/>
    /// throw <see cref="VMProcessCreationException"/>.
    /// </summary>
    public sealed class SingleApplicationExecutor : IDisposable {
        /// <summary>
        /// The process's ID. Windows IDs are multiples of 4; the value means nothing else.
        /// </summary>
        public const uint ProcessId = 0x1000;

        /// <summary>
        /// The main thread's ID.
        /// </summary>
        public const uint MainThreadId = 0x1004;

        /// <summary>
        /// The VM's date and time when the program starts, unless its host chooses one:
        /// fixed, so that nothing about the host's clock reaches the VM.
        /// </summary>
        public static readonly DateTime DefaultStartTime = VMKernel.DefaultStartTime;

        private readonly VMKernel kernel;

        /// <summary>
        /// Creates a VM, loads a program from the VM's disk into it, with the DLLs it imports
        /// from, and prepares the main thread to start.
        /// </summary>
        /// <param name="ram">
        /// Size of the VM's physical memory in bytes, a multiple of 4096. It limits how
        /// much the program can commit (images, stack, heaps and VirtualAlloc together),
        /// not which addresses it can use.
        /// </param>
        /// <param name="disk">The VM's disk. The program and every DLL it loads must be on it: nothing is loaded from the host.</param>
        /// <param name="imagePath">The program's path on the VM's disk, such as <c>C:\Tests\HelloWorld.exe</c>.</param>
        /// <param name="console">Where the program's standard output and error go.</param>
        /// <param name="environment">The program's environment variables; a <see cref="VMEnvironment"/> with the defaults if null.</param>
        /// <param name="safetyCheck">Decides whether files may be loaded; a <see cref="DllLoadSafetyCheck"/> with the default limit if null.</param>
        /// <param name="commandLine">The program's command line; its quoted path if null.</param>
        /// <param name="startTimeUtc">
        /// The VM's UTC date and time when the program starts; <see cref="DefaultStartTime"/>
        /// if null. From then on the VM's clock runs on its own (see <see cref="VMClock"/>).
        /// </param>
        /// <exception cref="ArgumentException"><paramref name="imagePath"/> isn't a valid path.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="startTimeUtc"/> is before 1601, or <paramref name="ram"/> isn't a positive multiple of 4096.</exception>
        /// <exception cref="FileNotFoundException">There is no such file on the VM's disk.</exception>
        /// <exception cref="InvalidOperationException">The safety check refused the file.</exception>
        /// <exception cref="BadImageFormatException">The file isn't a valid executable.</exception>
        /// <exception cref="OutOfMemoryException">The VM's memory is too small for the program, its stack or its thread environment.</exception>
        /// <remarks>
        /// See <see cref="VMProcess"/> for how the process starts, runs and ends.
        /// </remarks>
        public SingleApplicationExecutor(int ram, VMDisk disk, string imagePath, IVMConsole console,
            IVMEnvironment? environment = null, IVMDllLoadSafetyCheck? safetyCheck = null, string? commandLine = null, DateTime? startTimeUtc = null) {
            // Checked before anything else is done, so a bad argument fails fast.
            DateTime startTime = VMKernel.GetStartTime(startTimeUtc, nameof(startTimeUtc));
            string fullPath = VMKernel.GetFullImagePath(imagePath, nameof(imagePath));

            kernel = new VMKernel(ram, disk, console, safetyCheck ?? new DllLoadSafetyCheck(), startTime, allowProcessCreation: false);
            Process = kernel.StartProcess(fullPath, environment ?? new VMEnvironment(), commandLine, @"C:\", suspended: false, freeMemoryOnExit: false);
        }

        /// <summary>
        /// The program's process.
        /// </summary>
        public VMProcess Process { get; }

        /// <summary>
        /// Raised for each message the program sends to the debugger with
        /// OutputDebugString, as the program wrote it.
        /// </summary>
        public event Action<string>? DebugOutput {
            add => Process.DebugOutput += value;
            remove => Process.DebugOutput -= value;
        }

        /// <summary>
        /// Raised after each call the program makes to a Windows API function the VM
        /// implements, with what it returned (see <see cref="VMProcess.ApiCalled"/>).
        /// </summary>
        public event Action<VMApiCall>? ApiCalled {
            add => Process.ApiCalled += value;
            remove => Process.ApiCalled -= value;
        }

        /// <summary>
        /// Raised with the VM's own notes on why something failed (see <see cref="VMProcess.Diagnostic"/>).
        /// </summary>
        public event Action<string>? Diagnostic {
            add => Process.Diagnostic += value;
            remove => Process.Diagnostic -= value;
        }

        /// <summary>
        /// The exception that ended the program because nothing handled it, or null.
        /// The exit code is then the exception code, as on Windows.
        /// </summary>
        public VMExceptionInfo? UnhandledException => Process.UnhandledException;

        /// <summary>
        /// Whether the program has finished: by calling ExitProcess, by its last thread
        /// exiting, by returning from its entry point, by crashing, or by failing to start.
        /// </summary>
        public bool Halted => Process.HasExited;

        /// <summary>
        /// The program's exit code: what it passed to ExitProcess, the exception code of a
        /// crash, or the status it failed to start with. Null if it hasn't exited that way.
        /// </summary>
        public uint? ExitCode => Process.ExitCode;

        /// <summary>
        /// What the program couldn't start without, when a DLL it imports from is missing or
        /// doesn't export what it imports; otherwise null. The exit code is then
        /// STATUS_DLL_NOT_FOUND or STATUS_ENTRYPOINT_NOT_FOUND.
        /// </summary>
        public VMMissingImport? MissingImport => Process.MissingImport;

        /// <summary>
        /// Address of the next instruction to execute.
        /// </summary>
        public ulong InstructionPointer => Process.InstructionPointer;

        /// <inheritdoc cref="VMProcess.InstructionsRetired"/>
        public ulong InstructionsRetired => Process.InstructionsRetired;

        /// <inheritdoc cref="VMProcess.DecodeCacheMisses"/>
        public ulong DecodeCacheMisses => Process.DecodeCacheMisses;

        /// <inheritdoc cref="VMProcess.DecodeCacheStaleMisses"/>
        public ulong DecodeCacheStaleMisses => Process.DecodeCacheStaleMisses;

        /// <summary>
        /// Releases the VM. Its memory is managed, so there is nothing to free yet; this
        /// stays so that callers already dispose VMs once there is.
        /// </summary>
        public void Dispose() {
        }

        /// <summary>
        /// Executes one instruction, or one call into a managed API implementation.
        /// </summary>
        /// <exception cref="VMProcessCreationException">The program tried to start another process.</exception>
        /// <exception cref="VMBreakpointException">The program hit a breakpoint.</exception>
        public void Step() {
            kernel.Scheduler.Step();
        }

        /// <summary>
        /// Runs until the program halts or <paramref name="maxSteps"/> instructions
        /// have executed.
        /// </summary>
        /// <param name="maxSteps">The most instructions to execute.</param>
        /// <returns>The number of instructions executed.</returns>
        /// <exception cref="VMProcessCreationException">The program tried to start another process.</exception>
        /// <exception cref="VMBreakpointException">The program hit a breakpoint.</exception>
        public ulong Run(ulong maxSteps) {
            ulong steps = 0;

            while (steps < maxSteps && kernel.Scheduler.Run(maxSteps, ref steps)) {
            }

            return steps;
        }

        /// <inheritdoc cref="VMProcess.IsInImage"/>
        public bool IsInImage(ulong address) => Process.IsInImage(address);

        /// <inheritdoc cref="VMProcess.IsImportThunk"/>
        public bool IsImportThunk(ulong address, [NotNullWhen(true)] out string? name) => Process.IsImportThunk(address, out name);

        /// <inheritdoc cref="VMProcess.Disassemble"/>
        public string Disassemble(ulong address) => Process.Disassemble(address);
    }
}
