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

using Iced.Intel;
using PeNet;
using RuntimeSpy.Contracts.VirtualMachine;
using RuntimeSpy.VirtualMachine.ABI;
using RuntimeSpy.VirtualMachine.API.Windows;
using RuntimeSpy.VirtualMachine.Exceptions;
using RuntimeSpy.VirtualMachine.Memory;
using RuntimeSpy.VirtualMachine.Scheduling;
using RuntimeSpy.VirtualMachine.Threading;
using RuntimeSpy.VirtualMachine.X86;
using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.Intrinsics;
using RSVMT = RuntimeSpy.VirtualMachine.Threading;

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// A process of the VM: its address space and virtual processor, the executable and
    /// DLLs loaded into it, its threads, and its Windows API state (handles, heaps and the
    /// like). Its threads run on the VM's scheduler, with the other processes' threads.
    /// </summary>
    /// <remarks>
    /// <para>
    /// If a DLL the program imports from can't be found, loaded or initialized, the process
    /// exits right away with the NTSTATUS Windows uses for that, such as
    /// STATUS_DLL_NOT_FOUND (0xC0000135).
    /// </para>
    /// <para>
    /// The stack reserves SizeOfStackReserve from the image's header and commits
    /// SizeOfStackCommit, with a guard page below that it grows over as on Windows (see
    /// <see cref="ThreadStacks"/>). Each thread gets a TEB, reachable through FS (32-bit) or
    /// GS (64-bit), and the process a PEB. Only the fields the VM uses are filled in.
    /// </para>
    /// <para>
    /// The main thread starts at the process-start thunk, which runs the DLLs'
    /// DLL_PROCESS_ATTACH on it, then calls the entry point. The process ends when its last
    /// thread exits, with that thread's exit code; or, unlike on Windows, as soon as the main
    /// thread returns from the entry point.
    /// </para>
    /// </remarks>
    public sealed class VMProcess {
        /// <summary>
        /// Smallest stack the main thread gets, whatever the image asks for.
        /// </summary>
        private const ulong MinStackSize = 64 * 1024;

        /// <summary>
        /// Largest stack a thread can ask for. Stacks are only reserved, but a size this
        /// large is surely a mistake, and it keeps the arithmetic far from overflowing.
        /// </summary>
        private const ulong MaxStackSize = 1024 * 1024 * 1024;

        /// <summary>
        /// What a reservation is rounded up to when a thread asks to commit at least its
        /// default reservation, as on Windows.
        /// </summary>
        private const ulong StackReserveRounding = 1024 * 1024;

        /// <summary>
        /// Most threads the process can have at once. Each also needs VM memory for its TEB
        /// and stack, which limits them sooner with little RAM.
        /// </summary>
        private const int MaxThreads = 4096;

        /// <summary>
        /// Most APCs queued to one thread at once, so a program can't fill host memory by
        /// queuing them to a thread that never waits alertably.
        /// </summary>
        private const int MaxQueuedApcs = 4096;

        private const uint ERROR_SUCCESS = 0;
        private const uint ERROR_ACCESS_DENIED = 5;
        private const uint ERROR_NOT_ENOUGH_MEMORY = 8;
        private const uint ERROR_INVALID_PARAMETER = 87;
        private const uint ERROR_SIGNAL_REFUSED = 156;

        private const uint STATUS_ACCESS_VIOLATION = 0xC0000005;
        private const uint STATUS_BREAKPOINT = 0x80000003;
        private const uint STATUS_UNSUCCESSFUL = 0xC0000001;
        private const uint STATUS_ILLEGAL_INSTRUCTION = 0xC000001D;

        /// <summary>
        /// STATUS_NO_MEMORY: a thread that can't get its static TLS exits with it.
        /// </summary>
        private const uint STATUS_NO_MEMORY = 0xC0000017;

        /// <summary>
        /// The process's PEB.
        /// </summary>
        private ulong peb;

        private readonly VirtualMemory memory;
        private readonly Cpu x86;
        private readonly ThunkTable thunks;
        private readonly ModuleManager modules;
        private readonly ExceptionDispatcher exceptions;
        private readonly GuestCallQueue calls;
        private readonly ThreadLocalStorage tls;

        /// <summary>
        /// The memory as the program sees it, with its protections.
        /// </summary>
        private readonly GuestMemory guestMemory;
        private readonly Scheduler scheduler;
        private readonly int bitness;

        /// <summary>
        /// The VM, which the process shares with the others.
        /// </summary>
        private readonly VMKernel kernel;

        /// <summary>
        /// The process as the scheduler knows it: its processor.
        /// </summary>
        private readonly ScheduledProcess scheduledProcess;

        /// <summary>
        /// The main thread's ID.
        /// </summary>
        private readonly uint mainThreadId;

        /// <summary>
        /// Where the main thread starts: the DLLs' DLL_PROCESS_ATTACH, then the entry point.
        /// </summary>
        private readonly ulong entryPoint;

        /// <summary>
        /// Whether the main thread has been to the process-start thunk: once to start the
        /// DLLs' initialization, once more (when that's done) to go on to the entry point.
        /// </summary>
        private bool initializationStarted;

        /// <summary>
        /// Whether the process's memory is given back when it ends. Not for a process the
        /// host started, whose memory diagnostics may still look at.
        /// </summary>
        private readonly bool freeMemoryOnExit;

        /// <summary>
        /// Whether the process has ended, and been cleaned up after.
        /// </summary>
        private bool finished;

        /// <summary>
        /// What the main thread returned from the entry point with, for the process's exit
        /// code then, or null.
        /// </summary>
        private uint? entryReturnCode;

        /// <summary>
        /// Where thread procedures return to: the thread exits with their return value.
        /// </summary>
        private readonly ulong threadExitThunk;

        /// <summary>
        /// Where a new thread starts: it notifies the DLLs, then calls its procedure.
        /// </summary>
        private readonly ulong threadStartThunk;

        /// <summary>
        /// The threads running their FLS callbacks and DLL_THREAD_DETACH, by ID.
        /// </summary>
        private readonly HashSet<uint> exitingThreads = new();

        /// <summary>
        /// Whether ExitProcess is running the DLLs' DLL_PROCESS_DETACH.
        /// </summary>
        private bool processExiting;

        /// <summary>
        /// The APCs queued to each thread, by ID, in order.
        /// </summary>
        private readonly Dictionary<uint, Queue<GuestCall>> apcQueues = new();

        /// <summary>
        /// Where the thread pool's worker thread runs (see <see cref="ThreadPool"/>).
        /// </summary>
        private readonly ulong threadPoolThunk;

        private readonly RSVMT.ThreadPool threadPool;

        /// <summary>
        /// The processor's state at reset, which new threads start from.
        /// </summary>
        private readonly CpuState initialState;

        // The executable's stack sizes, which threads get unless they ask for others.
        private readonly ulong defaultStackReserve;
        private readonly ulong defaultStackCommit;

        /// <summary>
        /// Each thread's TEB, by thread ID.
        /// </summary>
        private readonly Dictionary<uint, ulong> threadEnvironmentBlocks = new();
        private readonly WindowsMethods wm;
        private readonly IWindowsNamedFunctionExecutor executor;
        private readonly IX86CallInterceptor interceptor;

        /// <summary>
        /// Creates a process: its own address space, with the executable and the DLLs it
        /// imports from loaded into it, and its main thread ready to start (or suspended).
        /// </summary>
        /// <param name="kernel">The VM.</param>
        /// <param name="id">The process's ID.</param>
        /// <param name="fullPath">The executable's full path on the VM's disk.</param>
        /// <param name="environment">The process's environment variables.</param>
        /// <param name="commandLine">Its command line; its quoted path if null.</param>
        /// <param name="currentDirectory">Its current directory, a full path.</param>
        /// <param name="suspended">Whether the main thread starts suspended.</param>
        /// <param name="freeMemoryOnExit">Whether its memory is given back when it ends.</param>
        /// <param name="console">Its console.</param>
        /// <exception cref="FileNotFoundException">There is no such file on the VM's disk.</exception>
        /// <exception cref="InvalidOperationException">The safety check refused the file.</exception>
        /// <exception cref="BadImageFormatException">The file isn't a valid executable.</exception>
        /// <exception cref="OutOfMemoryException">The VM's memory is too small for the program, its stack or its thread environment.</exception>
        internal VMProcess(VMKernel kernel, uint id, string fullPath, IVMEnvironment environment, string? commandLine, string currentDirectory,
            bool suspended, bool freeMemoryOnExit, IVMConsole console) {
            this.kernel = kernel;
            Console = console;
            this.freeMemoryOnExit = freeMemoryOnExit;
            Id = id;
            ImagePath = fullPath;
            CommandLine = commandLine ?? $"\"{fullPath}\"";
            scheduler = kernel.Scheduler;

            PeFile pe = ModuleManager.TryReadImage(kernel.Disk, kernel.SafetyCheck, fullPath, out PeFile? parsed) switch {
                ModuleManager.ERROR_SUCCESS => parsed!,
                ModuleManager.ERROR_MOD_NOT_FOUND => throw new FileNotFoundException($"{fullPath} doesn't exist on the VM's disk."),
                ModuleManager.ERROR_NOT_ENOUGH_MEMORY => throw new InvalidOperationException($"The safety check refused to load {fullPath}."),
                _ => throw new BadImageFormatException($"{fullPath} isn't a valid executable."),
            };

            bitness = PeImageLoader.GetBitness(pe);

            // Its own address space and processor, in the VM's physical memory and time.
            memory = new VirtualMemory(kernel.Physical, bitness);
            x86 = new(memory, bitness, kernel.Time);
            initialState = x86.SaveState();
            thunks = new ThunkTable(memory);

            ulong exitThunk = thunks.GetOrCreate(ThunkTable.RuntimeDll, ThunkTable.ProcessExitSymbol);
            ulong processStartThunk = thunks.GetOrCreate(ThunkTable.RuntimeDll, ThunkTable.ProcessStartSymbol);
            ulong exceptionReturnThunk = thunks.GetOrCreate(ThunkTable.RuntimeDll, ThunkTable.ExceptionReturnSymbol);
            ulong guestCallReturnThunk = thunks.GetOrCreate(ThunkTable.RuntimeDll, ThunkTable.GuestCallReturnSymbol);
            threadExitThunk = thunks.GetOrCreate(ThunkTable.RuntimeDll, ThunkTable.ThreadExitSymbol);
            threadStartThunk = thunks.GetOrCreate(ThunkTable.RuntimeDll, ThunkTable.ThreadStartSymbol);
            threadPoolThunk = thunks.GetOrCreate(ThunkTable.RuntimeDll, ThunkTable.ThreadPoolWorkerSymbol);

            MappedImage image = PeImageLoader.Map(pe, memory);
            entryPoint = image.EntryPoint;
            defaultStackReserve = Math.Max(image.StackReserve, MinStackSize);
            defaultStackCommit = image.StackCommit;

            // The whole stack is reserved; only its top is committed, and it grows over its
            // guard page as the thread uses it.
            if (!ThreadStacks.TryAllocate(memory, defaultStackReserve, defaultStackCommit, out ulong stackReservation, out ulong stackTop, out ulong stackLimit))
                throw new OutOfMemoryException("Not enough VM memory for the stack.");

            CreateProcessEnvironment(image.ImageBase);
            mainThreadId = kernel.AllocateId();

            if (!TryCreateThreadEnvironment(mainThreadId, stackReservation, stackTop, stackLimit, out ulong teb)) {
                kernel.ReleaseId(mainThreadId);
                throw new OutOfMemoryException("Not enough VM memory for the thread environment.");
            }

            threadEnvironmentBlocks.Add(mainThreadId, teb);

            if (bitness == 32)
                x86.FsBase = teb;
            else
                x86.GsBase = teb;

            guestMemory = new(memory);
            ProcessService processService = new(this);

            ThreadStacks stacks = new(memory, processService, bitness);
            memory.GuardPageTouched = stacks.OnGuardPage;
            calls = new(x86, guestMemory, bitness, guestCallReturnThunk, Terminate, () => processService.CurrentThreadId);

            exceptions = new ExceptionDispatcher(x86, guestMemory, processService, bitness, exceptionReturnThunk, OnUnhandledException, calls);
            exceptions.Diagnostic = message => Diagnostic?.Invoke(message);
            tls = new(memory, calls, processService, threadEnvironmentBlocks, bitness);
            modules = new ModuleManager(memory, x86, kernel.Disk, environment, kernel.SafetyCheck, thunks, calls, tls, bitness,
                (dll, name) => EmulatedLibraries.Exports(dll, name, bitness),
                error => wm!.SetLastError(error), Terminate);
            modules.AdoptMainImage(fullPath, image);

            // A woken thread's wait completes like an API call returning, so the work the
            // completion asked for (such as raising an exception) starts the same way.
            ExceptionDispatcher dispatcher = exceptions;
            ModuleManager loader = modules;
            ThreadLocalStorage storage = tls;
            scheduledProcess = new ScheduledProcess(x86, () => {
                dispatcher.StartPendingOperation();
                loader.StartPendingCalls();
                storage.StartPendingCalls();
            }, OnHalted);

            threadPool = new RSVMT.ThreadPool(memory, x86, scheduler, calls,
                () => TryCreateThread(threadPoolThunk, 0, 0, 0, suspended: false, out uint worker) == ERROR_SUCCESS ? worker : 0,
                exitCode => ExitCurrentThread(exitCode, _ => { }));

            wm = new(new DebugService(this), processService, console, guestMemory, kernel.Disk, exceptions, modules, environment, tls,
                new VMClock(x86, kernel.StartTime, () => scheduler.RunningThreadCycles), scheduler, new ThreadService(this), threadPool, CommandLine, bitness);
            wm.Namespace = kernel.Namespace;
            wm.QueueGuestCalls = modules.QueueCalls;
            wm.SetReturnRegister = value => x86.Regs.Rax = value;
            wm.SetInitialCurrentDirectory(currentDirectory);
            wm.ProcessObject.Terminate = Terminate;

            // Made now, so that it's signaled even if the process ends before anyone asks.
            MainThreadObject = wm.GetThreadObject(mainThreadId);
            NamedFunctionsExecutor namedFunctions = new(wm, new CpuWin32Registers(x86), new CpuWin64Registers(x86), guestMemory, exceptions, modules, tls, calls,
                StartThread, RunThreadPoolWorker, StartProcess, ReturnFromEntryPoint);
            executor = namedFunctions;

            // Only made into a VMApiCall when someone listens.
            namedFunctions.Called = (dll, name) => {
                Action<VMApiCall>? listeners = ApiCalled;
                string? detail = wm.CallDetail;
                wm.CallDetail = null;

                if (listeners is not null)
                    listeners(new VMApiCall(dll, name, CurrentThreadId, bitness == 32 ? x86.Regs.Eax : x86.Regs.Rax, wm.LastError, detail));
            };

            interceptor = new X86ImportThunkInterceptor(thunks, executor, x86);

            x86.CallInterceptor = interceptor;
            x86.FaultSink = exceptions;

            // The stack grows down from the top of its region, which is page-aligned. The
            // main thread starts at the process-start thunk; returning from the entry point
            // lands on the exit thunk, which ends the process.
            x86.Regs.Rsp = stackTop;
            x86.PushNative(exitThunk);
            x86.Rip = processStartThunk;
            scheduler.AddThread(scheduledProcess, mainThreadId, x86.SaveState(), suspended);

            // Load and bind the DLLs the program imports from. Their DllMains run on the main
            // thread, at the process-start thunk.
            uint status = modules.BindMainImage(image.Imports, currentDirectory);

            if (status != 0) {
                MissingImport = modules.LastMissingImport;
                Terminate(status);
            }
        }

        /// <summary>
        /// Raised for each message the program sends to the debugger with
        /// OutputDebugString, as the program wrote it.
        /// </summary>
        public event Action<string>? DebugOutput;

        /// <summary>
        /// Raised after each call the program makes to a Windows API function the VM
        /// implements, with what it returned. For tracing what a program does, such as why it
        /// fails; it slows the VM down only while something listens.
        /// </summary>
        public event Action<VMApiCall>? ApiCalled;

        /// <summary>
        /// Raised with the VM's own notes on why something failed, for the host: such as
        /// which check an exception unwind failed. The program never sees them.
        /// </summary>
        public event Action<string>? Diagnostic;

        /// <summary>
        /// The exception that ended the program because nothing handled it, or null.
        /// The exit code is then the exception code, as on Windows.
        /// </summary>
        public VMExceptionInfo? UnhandledException { get; private set; }

        /// <summary>
        /// What the VM itself threw while running the program, which ended it; or null. It's
        /// something the VM doesn't implement, such as an instruction, or a
        /// <see cref="VMBreakpointException"/>. Only set by <see cref="VirtualMachine.RunSlice"/>:
        /// the other ways to run the VM let the exception through.
        /// </summary>
        public Exception? Failure { get; private set; }

        /// <summary>
        /// The process's ID.
        /// </summary>
        public uint Id { get; }

        /// <summary>
        /// The console it writes to and reads from, unless its standard handles are redirected.
        /// </summary>
        public IVMConsole Console { get; }

        /// <summary>
        /// The executable's full path on the VM's disk.
        /// </summary>
        public string ImagePath { get; }

        /// <summary>
        /// The process's command line.
        /// </summary>
        public string CommandLine { get; }

        /// <summary>
        /// Whether the process has ended: by calling ExitProcess, by its last thread
        /// exiting, by returning from its entry point, by crashing, by being terminated, or
        /// by failing to start.
        /// </summary>
        public bool HasExited => x86.Halted;

        /// <summary>
        /// What the process couldn't start without, when it failed to start because a DLL it
        /// imports from is missing (STATUS_DLL_NOT_FOUND) or doesn't export what it imports
        /// (STATUS_ENTRYPOINT_NOT_FOUND); otherwise null.
        /// </summary>
        public VMMissingImport? MissingImport { get; private set; }

        /// <summary>
        /// The process's exit code: what it passed to ExitProcess, the exception code of a
        /// crash, or the status it failed to start with. Null if it hasn't exited that way
        /// (it returned from its entry point, or hasn't exited).
        /// </summary>
        public uint? ExitCode { get; private set; }

        /// <summary>
        /// Address of the next instruction its processor executes: of the thread running,
        /// or of the one that ran last.
        /// </summary>
        public ulong InstructionPointer => x86.Rip;

        /// <summary>
        /// Instructions its processor has executed, by all its threads; a call into an API counts as one.
        /// </summary>
        public ulong InstructionsRetired => x86.InstructionsRetired;

        /// <summary>
        /// Whether it's a 32-bit or a 64-bit program: 32 or 64.
        /// </summary>
        public int Bitness => bitness;

        /// <summary>
        /// How many of its threads haven't ended yet.
        /// </summary>
        public int ThreadCount => scheduledProcess.ThreadCount;

        /// <summary>
        /// How much memory it has committed, in bytes: the programs' and DLLs' images, stacks,
        /// heaps and whatever else it allocated.
        /// </summary>
        public long CommittedBytes => memory.CommittedPages * VirtualMemory.PageSize;

        /// <summary>
        /// The most memory it has had committed at once, in bytes.
        /// </summary>
        public long PeakCommittedBytes => memory.PeakCommittedPages * VirtualMemory.PageSize;

        /// <summary>
        /// Instructions its processor had to decode, because its cache of decoded instructions didn't have them.
        /// </summary>
        public ulong DecodeCacheMisses => x86.DecodeCacheMisses;

        /// <summary>
        /// Of <see cref="DecodeCacheMisses"/>, those where the cached instruction was stale (its page written to, or remapped).
        /// </summary>
        public ulong DecodeCacheStaleMisses => x86.DecodeCacheStaleMisses;

        /// <summary>
        /// The process's own object, which handles to it refer to.
        /// </summary>
        internal ProcessObject ProcessObject => wm.ProcessObject;

        /// <summary>
        /// Its main thread's object, for the handle CreateProcess gives.
        /// </summary>
        internal ThreadObject MainThreadObject { get; }

        /// <summary>
        /// Gives the process standard handles (of its creator's objects) instead of the
        /// console's, before it starts.
        /// </summary>
        /// <param name="input">The standard input's object and access, or no object for none.</param>
        /// <param name="output">The standard output's.</param>
        /// <param name="error">The standard error's.</param>
        internal void SetStandardHandles((KernelObject? Object, HandleAccess Access) input, (KernelObject? Object, HandleAccess Access) output,
            (KernelObject? Object, HandleAccess Access) error) {
            wm.SetStandardHandle(VMStandardStream.Input, input.Object, input.Access);
            wm.SetStandardHandle(VMStandardStream.Output, output.Object, output.Access);
            wm.SetStandardHandle(VMStandardStream.Error, error.Object, error.Access);
        }

        /// <summary>
        /// Ends the process at once, as TerminateProcess does: its threads stop wherever they
        /// are, without notifying the DLLs.
        /// </summary>
        /// <param name="exitCode">Its exit code.</param>
        internal void Terminate(uint exitCode) {
            if (finished)
                return;

            ExitCode = exitCode;
            Finish(exitCode);
        }

        /// <summary>
        /// Whether the scheduler knows the process as <paramref name="process"/>.
        /// </summary>
        /// <param name="process">A process of the scheduler.</param>
        /// <returns>Whether it's this one.</returns>
        internal bool IsScheduledAs(ScheduledProcess process) => scheduledProcess == process;

        /// <summary>
        /// Ends the process because running it made the VM throw.
        /// </summary>
        /// <param name="error">What was thrown.</param>
        internal void Fail(Exception error) {
            if (finished)
                return;

            Failure = error;
            Terminate(error switch {
                VMBreakpointException => STATUS_BREAKPOINT,
                NotSupportedException => STATUS_ILLEGAL_INSTRUCTION,
                _ => STATUS_UNSUCCESSFUL,
            });
        }

        /// <summary>
        /// Whether <paramref name="address"/> lies inside the program's executable image.
        /// </summary>
        /// <param name="address">Any guest address.</param>
        /// <returns>Whether it's inside the executable.</returns>
        public bool IsInImage(ulong address) {
            LoadedModule? main = modules.MainModule;
            return main is not null && address >= main.Base && address - main.Base < main.Size;
        }

        /// <summary>
        /// Whether <paramref name="address"/> is a thunk, i.e. reaching it calls a managed
        /// function. Returns the function's name if so.
        /// </summary>
        /// <param name="address">Any guest address.</param>
        /// <param name="name">For example <c>kernel32.dll!WriteFile</c>, or null.</param>
        /// <returns>Whether it's a thunk.</returns>
        public bool IsImportThunk(ulong address, [NotNullWhen(true)] out string? name) {
            if (thunks.TryGet(address, out ImportedSymbol? symbol)) {
                name = $"{symbol.Dll}!{symbol.Name}";
                return true;
            }

            name = null;
            return false;
        }

        /// <summary>
        /// Disassembles the instruction at <paramref name="address"/> (NASM syntax), for
        /// diagnostics and debugger views.
        /// </summary>
        /// <param name="address">The instruction's address.</param>
        /// <returns>The instruction, or "&lt;not mapped&gt;".</returns>
        public string Disassemble(ulong address) {
            // An instruction is at most 15 bytes. Read what's committed, ignoring
            // protection, since this is the debugger looking, not the program.
            byte[] bytes = new byte[15];
            int length = bytes.Length;

            while (length > 0 && !memory.TryReadPrivileged(address, bytes.AsSpan(0, length)))
                length--;

            if (length == 0)
                return "<not mapped>";

            Decoder decoder = Decoder.Create(x86.Bitness, new ByteArrayCodeReader(bytes, 0, length));
            decoder.IP = address;
            decoder.Decode(out Instruction instruction);

            StringOutput output = new();
            new NasmFormatter().Format(instruction, output);
            return output.ToStringAndReset();
        }

        /// <summary>
        /// Creates the process's PEB, in a page of its own.
        /// </summary>
        /// <param name="imageBase">The executable's base address.</param>
        /// <exception cref="OutOfMemoryException">The VM's memory is too small for it.</exception>
        private void CreateProcessEnvironment(ulong imageBase) {
            if (!TryAllocateZeroed(VirtualMemory.PageSize, out peb))
                throw new OutOfMemoryException("Not enough VM memory for the process environment.");

            if (bitness == 32) {
                WriteGuest(peb + 0x08, imageBase, 4);                    // PEB.ImageBaseAddress
                WriteGuest(peb + 0x64, 1, 4);                            // PEB.NumberOfProcessors
                WriteGuest(peb + 0xA4, SystemVersion.MajorVersion, 4);   // PEB.OSMajorVersion
                WriteGuest(peb + 0xA8, SystemVersion.MinorVersion, 4);   // PEB.OSMinorVersion
                WriteGuest(peb + 0xAC, SystemVersion.BuildNumber, 2);    // PEB.OSBuildNumber
                WriteGuest(peb + 0xB0, SystemVersion.PlatformId, 4);     // PEB.OSPlatformId
            } else {
                WriteGuest(peb + 0x10, imageBase, 8);                    // PEB.ImageBaseAddress
                WriteGuest(peb + 0xB8, 1, 4);                            // PEB.NumberOfProcessors
                WriteGuest(peb + 0x118, SystemVersion.MajorVersion, 4);  // PEB.OSMajorVersion
                WriteGuest(peb + 0x11C, SystemVersion.MinorVersion, 4);  // PEB.OSMinorVersion
                WriteGuest(peb + 0x120, SystemVersion.BuildNumber, 2);   // PEB.OSBuildNumber
                WriteGuest(peb + 0x124, SystemVersion.PlatformId, 4);    // PEB.OSPlatformId
            }
        }

        /// <summary>
        /// Creates a thread's TEB. Only the fields the VM uses are filled in.
        /// </summary>
        /// <param name="threadId">The thread's ID: ClientId.UniqueThread.</param>
        /// <param name="stackReservation">The stack's reservation base: TEB.DeallocationStack.</param>
        /// <param name="stackTop">The first address above the stack: NtTib.StackBase.</param>
        /// <param name="stackLimit">The lowest committed address of the stack: NtTib.StackLimit.</param>
        /// <param name="teb">The TEB's address, or 0.</param>
        /// <returns>False if the VM's memory is too small for it.</returns>
        private bool TryCreateThreadEnvironment(uint threadId, ulong stackReservation, ulong stackTop, ulong stackLimit, out ulong teb) {
            // The TEB gets whole pages, up to its TLS slots (0x1838 bytes on 64-bit).
            ulong tebSize = (ThreadLocalStorage.GetMinimumTebSize(bitness) + VirtualMemory.PageMask) & ~VirtualMemory.PageMask;

            if (!TryAllocateZeroed(tebSize, out teb))
                return false;

            ulong deallocationStack = ThreadStacks.GetTebOffsets(bitness).DeallocationStack;

            if (bitness == 32) {
                WriteGuest(teb + 0x00, 0xFFFFFFFF, 4);                   // NtTib.ExceptionList: the end of the chain.
                WriteGuest(teb + 0x04, stackTop, 4);                     // NtTib.StackBase
                WriteGuest(teb + 0x08, stackLimit, 4);                   // NtTib.StackLimit
                WriteGuest(teb + deallocationStack, stackReservation, 4); // DeallocationStack
                WriteGuest(teb + 0x18, teb, 4);                          // NtTib.Self
                WriteGuest(teb + 0x20, Id, 4);                           // ClientId.UniqueProcess
                WriteGuest(teb + 0x24, threadId, 4);                     // ClientId.UniqueThread
                WriteGuest(teb + 0x30, peb, 4);                          // ProcessEnvironmentBlock
            } else {
                WriteGuest(teb + 0x08, stackTop, 8);                     // NtTib.StackBase
                WriteGuest(teb + 0x10, stackLimit, 8);                   // NtTib.StackLimit
                WriteGuest(teb + deallocationStack, stackReservation, 8); // DeallocationStack
                WriteGuest(teb + 0x30, teb, 8);                          // NtTib.Self
                WriteGuest(teb + 0x40, Id, 8);                           // ClientId.UniqueProcess
                WriteGuest(teb + 0x48, threadId, 8);                     // ClientId.UniqueThread
                WriteGuest(teb + 0x60, peb, 8);                          // ProcessEnvironmentBlock
            }

            return true;
        }

        /// <summary>
        /// Creates a thread that starts at the thread-start thunk, which notifies the DLLs
        /// and then calls the thread procedure as if the thread-exit thunk had called it.
        /// </summary>
        /// <param name="startAddress">The thread procedure.</param>
        /// <param name="parameter">Its argument.</param>
        /// <param name="stackReserve">How much stack to reserve, or 0 for the executable's default.</param>
        /// <param name="stackCommit">How much stack to commit at first, or 0 for the executable's default.</param>
        /// <param name="suspended">Whether it starts suspended.</param>
        /// <param name="threadId">The new thread's ID, or 0.</param>
        /// <returns>ERROR_SUCCESS, or ERROR_NOT_ENOUGH_MEMORY.</returns>
        private uint TryCreateThread(ulong startAddress, ulong parameter, ulong stackReserve, ulong stackCommit, bool suspended, out uint threadId) {
            threadId = 0;

            if (threadEnvironmentBlocks.Count >= MaxThreads || stackReserve > MaxStackSize || stackCommit > MaxStackSize)
                return ERROR_NOT_ENOUGH_MEMORY;

            ulong reserve = stackReserve == 0 ? defaultStackReserve : Math.Max(stackReserve, MinStackSize);
            ulong commit = stackCommit == 0 ? defaultStackCommit : stackCommit;

            // As on Windows, committing at least the reservation makes the reservation
            // that much, rounded up to a megabyte.
            if (commit >= reserve)
                reserve = (commit + StackReserveRounding - 1) & ~(StackReserveRounding - 1);

            if (!ThreadStacks.TryAllocate(memory, reserve, commit, out ulong deallocationStack, out ulong stackBase, out ulong stackLimit))
                return ERROR_NOT_ENOUGH_MEMORY;

            uint id = kernel.AllocateId();

            if (!TryCreateThreadEnvironment(id, deallocationStack, stackBase, stackLimit, out ulong teb)) {
                kernel.ReleaseId(id);
                memory.Release(deallocationStack);
                return ERROR_NOT_ENOUGH_MEMORY;
            }

            // The thread procedure and its argument are where RtlUserThreadStart has them on
            // Windows: EAX and EBX on 32-bit, RCX and RDX on 64-bit. So its context shows
            // them while it's suspended at the start, and SetThreadContext can change them.
            CpuState state = initialState;
            state.Rip = threadStartThunk;

            if (bitness == 32) {
                // The procedure's stdcall frame: the return address, then the argument.
                ulong sp = stackBase - 8;
                WriteGuest(sp, threadExitThunk, 4);
                WriteGuest(sp + 4, parameter, 4);
                state.Regs.Rsp = sp;
                state.Regs.Rax = startAddress;
                state.Regs.Rbx = parameter;
                state.FsBase = teb;
            } else {
                // The procedure's Win64 frame: the return address with the 32 bytes of home
                // space above it, and RSP + 8 aligned to 16 bytes, as after a call.
                ulong sp = stackBase - 0x28;
                WriteGuest(sp, threadExitThunk, 8);
                state.Regs.Rsp = sp;
                state.Regs.Rcx = startAddress;
                state.Regs.Rdx = parameter;
                state.GsBase = teb;
            }

            threadEnvironmentBlocks.Add(id, teb);
            scheduler.AddThread(scheduledProcess, id, state, suspended);
            threadId = id;
            return ERROR_SUCCESS;
        }

        /// <summary>
        /// Runs at the thread-start thunk, on a new thread's first turn: gives it its static
        /// TLS blocks, runs the DLLs' DLL_THREAD_ATTACH and the APCs queued to it so far,
        /// then calls its procedure. A thread
        /// without VM memory for its TLS exits with STATUS_NO_MEMORY instead, and the DLLs
        /// hear nothing of it.
        /// </summary>
        private void StartThread() {
            uint id = scheduler.Running!.Id;

            if (tls.InitializeThread(threadEnvironmentBlocks[id]) != ERROR_SUCCESS) {
                exitingThreads.Add(id);
                wm.ExitThread(STATUS_NO_MEMORY);
                return;
            }

            // As on Windows, APCs queued to the thread before it started run once the DLLs
            // know of it, before its procedure.
            List<GuestCall> startup = modules.CollectThreadNotifications(attach: true);

            if (apcQueues.Remove(id, out Queue<GuestCall>? early))
                startup.AddRange(early);

            calls.Start(startup, _ => {
                // The state is the thread's at the thunk again, with the procedure and its
                // argument where they were put (or where SetThreadContext moved them).
                if (bitness == 32) {
                    // As RtlUserThreadStart pushes EBX: the argument is EBX now, not what
                    // was put on the stack at creation. If the stack can't take it, the
                    // procedure faults when it uses its stack anyway.
                    guestMemory.TryWriteUInt32(x86.Regs.Rsp + 4, (uint)x86.Regs.Rbx);
                    x86.Rip = x86.Regs.Rax & 0xFFFFFFFF;
                } else {
                    x86.Rip = x86.Regs.Rcx;
                    x86.Regs.Rcx = x86.Regs.Rdx;
                }
            });
        }

        /// <summary>
        /// Ends the running thread once its API call returns: its FLS callbacks and the
        /// DLLs' DLL_THREAD_DETACH run first, then it ends and what it had is freed. The
        /// process's last thread exits the process instead.
        /// </summary>
        /// <param name="exitCode">The thread's exit code.</param>
        /// <param name="exited">Runs once the thread has ended, with the cycles it spent running.</param>
        private void ExitCurrentThread(uint exitCode, Action<ulong> exited) {
            uint id = CurrentThreadId;

            // A thread exiting while it notifies the DLLs, or that never got to notify them,
            // ends at once.
            if (!exitingThreads.Add(id) || processExiting) {
                EndRunningThread(id, exitCode, exited);
                return;
            }

            // As on Windows, the last thread's exit is the process's.
            if (scheduledProcess.ThreadCount == 1) {
                exitingThreads.Remove(id);
                ExitProcess(exitCode, _ => { });
                return;
            }

            List<GuestCall> detach = tls.CollectExitCallbacks(id);
            detach.AddRange(modules.CollectThreadNotifications(attach: false));
            modules.QueueCalls(detach, () => EndRunningThread(id, exitCode, exited));
        }

        /// <summary>
        /// Ends the running thread once the current instruction is done, and frees what it had.
        /// </summary>
        private void EndRunningThread(uint id, uint exitCode, Action<ulong> exited) {
            ScheduledThread? thread = scheduler.Running;

            scheduler.ExitRunning(() => {
                FreeThread(id);
                exited(thread?.Cycles ?? 0);

                if (scheduledProcess.ThreadCount == 0)
                    Terminate(exitCode);
            });
        }

        /// <summary>
        /// Ends the process as ExitProcess does: the other threads end at once, then the DLLs
        /// get DLL_PROCESS_DETACH on the calling thread once its API call returns, then the
        /// process exits.
        /// </summary>
        /// <param name="exitCode">The process's exit code.</param>
        /// <param name="threadEnded">Runs for each other thread, with its ID, right before it ends.</param>
        private void ExitProcess(uint exitCode, Action<uint> threadEnded) {
            if (processExiting) {
                Terminate(exitCode);
                return;
            }

            processExiting = true;
            uint current = CurrentThreadId;

            foreach (uint id in threadEnvironmentBlocks.Keys.ToArray()) {
                if (id == current || FindOwnThread(id) is not ScheduledThread thread)
                    continue;

                threadEnded(id);
                scheduler.Remove(thread);
                FreeThread(id);
            }

            modules.QueueProcessDetach(() => Terminate(exitCode));
        }

        /// <summary>
        /// Frees what an ended thread had: its TLS, its in-flight dispatches and guest calls,
        /// its stack and its TEB.
        /// </summary>
        private void FreeThread(uint id) {
            ulong teb = threadEnvironmentBlocks[id];
            threadEnvironmentBlocks.Remove(id);
            exitingThreads.Remove(id);
            apcQueues.Remove(id);
            threadPool.OnThreadEnded(id);

            exceptions.ReleaseThread(id);
            calls.ReleaseThread(id);
            tls.ReleaseThread(id, teb);
            kernel.ReleaseId(id);

            ulong stack = ReadGuestPointer(teb + ThreadStacks.GetTebOffsets(bitness).DeallocationStack);

            if (stack != 0)
                memory.Release(stack);

            memory.Release(teb);
        }

        /// <summary>
        /// Runs at the thread-pool thunk, on the worker. A program that jumps there from
        /// another thread crashes, as with any bad jump.
        /// </summary>
        private void RunThreadPoolWorker() {
            if (!threadPool.RunWorker())
                Terminate(STATUS_ACCESS_VIOLATION);
        }

        private uint TryQueueApc(uint threadId, ulong function, ulong[] arguments) {
            if (FindOwnThread(threadId) is null)
                return ERROR_ACCESS_DENIED;

            if (!apcQueues.TryGetValue(threadId, out Queue<GuestCall>? queue)) {
                queue = new Queue<GuestCall>();
                apcQueues.Add(threadId, queue);
            }

            if (queue.Count >= MaxQueuedApcs)
                return ERROR_NOT_ENOUGH_MEMORY;

            queue.Enqueue(new GuestCall(function, arguments, mustSucceed: false));
            return ERROR_SUCCESS;
        }

        /// <summary>
        /// Runs the APCs queued to the running thread once its API call returns (or its
        /// wait ends), through the loader's pending calls.
        /// </summary>
        private void DeliverApcs() {
            uint id = CurrentThreadId;

            if (apcQueues.Remove(id, out Queue<GuestCall>? queue))
                modules.QueueCalls(queue.ToList(), () => { });
        }

        private uint TrySuspendThread(uint threadId, out uint previousCount) {
            previousCount = 0;

            if (scheduler.FindThread(threadId) is not ScheduledThread thread)
                return ERROR_ACCESS_DENIED;

            if (!scheduler.TrySuspend(thread, out int previous)) {
                previousCount = (uint)previous;
                return ERROR_SIGNAL_REFUSED;
            }

            previousCount = (uint)previous;
            return ERROR_SUCCESS;
        }

        private uint TryResumeThread(uint threadId, out uint previousCount) {
            previousCount = scheduler.FindThread(threadId) is ScheduledThread thread ? (uint)scheduler.Resume(thread) : 0;
            return ERROR_SUCCESS;
        }

        /// <summary>
        /// Writes a thread that isn't running to a CONTEXT, by loading its state into the
        /// processor for a moment.
        /// </summary>
        private uint TryGetThreadContext(uint threadId, Span<byte> context) {
            uint error = TryFindOtherThread(threadId, out ScheduledThread? thread);

            if (error != ERROR_SUCCESS)
                return error;

            CpuState own = x86.SaveState();
            x86.LoadState(thread!.State);
            ExceptionLayouts.WriteContext(context, x86, bitness / 8);
            x86.LoadState(own);
            return ERROR_SUCCESS;
        }

        /// <summary>
        /// Loads sections of a CONTEXT into a thread that isn't running, by loading its
        /// state into the processor for a moment.
        /// </summary>
        private uint TrySetThreadContext(uint threadId, ReadOnlySpan<byte> context, uint sections) {
            uint error = TryFindOtherThread(threadId, out ScheduledThread? thread);

            if (error != ERROR_SUCCESS)
                return error;

            int pointerSize = bitness / 8;
            byte[] state = new byte[ExceptionLayouts.GetContextSize(pointerSize)];
            CpuState own = x86.SaveState();

            x86.LoadState(thread!.State);
            ExceptionLayouts.WriteContext(state, x86, pointerSize);
            ExceptionLayouts.CopySections(context, state, sections, pointerSize);
            ExceptionLayouts.ReadContext(state, x86, pointerSize);
            thread.State = x86.SaveState();
            x86.LoadState(own);
            return ERROR_SUCCESS;
        }

        private uint TryFindOtherThread(uint threadId, out ScheduledThread? thread) {
            thread = FindOwnThread(threadId);

            if (thread is null)
                return ERROR_ACCESS_DENIED;

            return thread == scheduler.Running ? ERROR_INVALID_PARAMETER : ERROR_SUCCESS;
        }

        /// <summary>
        /// The running thread's ID if it's one of the process's, otherwise the main thread's:
        /// while the process is being created, its creator's thread runs.
        /// </summary>
        private uint CurrentThreadId => scheduler.Running is ScheduledThread running && running.Process == scheduledProcess ? running.Id : mainThreadId;

        /// <summary>
        /// Finds one of the process's threads that hasn't ended.
        /// </summary>
        private ScheduledThread? FindOwnThread(uint threadId) {
            ScheduledThread? thread = scheduler.FindThread(threadId);
            return thread?.Process == scheduledProcess ? thread : null;
        }

        /// <summary>
        /// Runs at the process-start thunk, on the main thread: the first time, it starts the
        /// DLLs' DLL_PROCESS_ATTACH (and the executable's TLS callbacks), which come back to
        /// the thunk when they're done; then it goes on to the entry point.
        /// </summary>
        private void StartProcess() {
            if (!initializationStarted) {
                initializationStarted = true;
                modules.StartPendingCalls();
                return;
            }

            x86.Rip = entryPoint;
        }

        /// <summary>
        /// The main thread returned from the entry point: the process ends.
        /// </summary>
        /// <param name="returnValue">What it returned.</param>
        private void ReturnFromEntryPoint(uint returnValue) {
            entryReturnCode = returnValue;
            x86.Halted = true;
        }

        /// <summary>
        /// The processor halted while one of the process's threads ran: the main thread
        /// returned from the entry point, or a thread executed HLT.
        /// </summary>
        private void OnHalted() {
            Finish(entryReturnCode ?? 0);
        }

        /// <summary>
        /// Cleans up after the process has ended: its threads end, its handles close, its
        /// object is signaled with its exit code, and the VM forgets it.
        /// </summary>
        /// <param name="exitCode">The exit code its object gets, and the threads still running.</param>
        private void Finish(uint exitCode) {
            if (finished)
                return;

            finished = true;
            x86.Halted = true;
            scheduler.RemoveProcess(scheduledProcess);

            foreach (uint id in threadEnvironmentBlocks.Keys.ToArray()) {
                wm.OnThreadEnded(id, exitCode, 0);
                kernel.ReleaseId(id);
            }

            threadEnvironmentBlocks.Clear();

            // As on Windows: its views are unmapped and its handles closed, so pipes it had
            // break and objects only it used go away.
            wm.UnmapAllViews();
            wm.CloseAllHandles();

            if (freeMemoryOnExit)
                memory.Clear();

            ProcessObject process = wm.ProcessObject;
            process.Terminate = null;
            process.ExitCode = exitCode;
            process.Exited = true;
            process.Release();

            kernel.OnProcessEnded(this);
        }

        /// <summary>
        /// Reserves and commits zeroed, read-write memory for the VM's own structures.
        /// </summary>
        /// <param name="size">The size in bytes, a multiple of the page size.</param>
        /// <param name="address">The memory, or 0.</param>
        /// <returns>False if the VM's memory is too small.</returns>
        private bool TryAllocateZeroed(ulong size, out ulong address) {
            if (memory.Reserve(0, size, PageProtection.ReadWrite, RegionType.Private, out address) != MemoryResult.Success)
                return false;

            if (memory.Commit(address, size, PageProtection.ReadWrite, out _) != MemoryResult.Success) {
                memory.Release(address);
                address = 0;
                return false;
            }

            return true;
        }

        private void WriteGuest(ulong address, ulong value, int width) {
            Span<byte> field = stackalloc byte[8];

            if (width == 2)
                BinaryPrimitives.WriteUInt16LittleEndian(field, (ushort)value);
            else if (width == 4)
                BinaryPrimitives.WriteUInt32LittleEndian(field, (uint)value);
            else
                BinaryPrimitives.WriteUInt64LittleEndian(field, value);

            memory.WritePrivileged(address, field.Slice(0, width));
        }

        private ulong ReadGuestPointer(ulong address) {
            Span<byte> field = stackalloc byte[8];
            int width = bitness / 8;

            if (!memory.TryReadPrivileged(address, field.Slice(0, width)))
                return 0;

            return width == 4 ? BinaryPrimitives.ReadUInt32LittleEndian(field) : BinaryPrimitives.ReadUInt64LittleEndian(field);
        }

        /// <summary>
        /// Ends the program for an exception nothing handled, like Windows' default
        /// unhandled exception handling.
        /// </summary>
        /// <param name="exception">The exception.</param>
        private void OnUnhandledException(VMExceptionInfo exception) {
            UnhandledException = exception;
            Terminate(exception.Code);
        }

        private sealed class NamedFunctionsExecutor : IWindowsNamedFunctionExecutor {
            private readonly WindowsMethods methods;
            private readonly IVMABIWin32Registers win32;
            private readonly IVMABIWin64Registers win64;
            private readonly GuestMemory memory;
            private readonly ExceptionDispatcher exceptions;
            private readonly ModuleManager modules;
            private readonly ThreadLocalStorage tls;
            private readonly GuestCallQueue calls;
            private readonly Action startThread;
            private readonly Action runThreadPoolWorker;
            private readonly Action startProcess;
            private readonly Action<uint> returnFromEntryPoint;

            public NamedFunctionsExecutor(WindowsMethods methods, IVMABIWin32Registers win32, IVMABIWin64Registers win64, GuestMemory memory,
                ExceptionDispatcher exceptions, ModuleManager modules, ThreadLocalStorage tls, GuestCallQueue calls, Action startThread,
                Action runThreadPoolWorker, Action startProcess, Action<uint> returnFromEntryPoint) {
                this.methods = methods;
                this.win32 = win32;
                this.win64 = win64;
                this.memory = memory;
                this.exceptions = exceptions;
                this.modules = modules;
                this.tls = tls;
                this.calls = calls;
                this.startThread = startThread;
                this.runThreadPoolWorker = runThreadPoolWorker;
                this.startProcess = startProcess;
                this.returnFromEntryPoint = returnFromEntryPoint;
            }

            /// <summary>
            /// Called after each implemented function returns, with its DLL and name; null for none.
            /// </summary>
            public Action<string, string>? Called { get; set; }

            public void DLLExecute(string dll, string name, Cpu vm) {
                if (dll == ThunkTable.RuntimeDll) {
                    switch (name) {
                        case ThunkTable.ExceptionReturnSymbol:
                            exceptions.OnHandlerReturned();
                            break;
                        case ThunkTable.GuestCallReturnSymbol:
                            // A batch that completes may queue guest calls of its own (the
                            // C runtime's exit runs the atexit functions, then ExitProcess).
                            calls.OnReturned();

                            if (!vm.Halted) {
                                modules.StartPendingCalls();
                                tls.StartPendingCalls();
                            }

                            break;
                        case ThunkTable.ThreadStartSymbol:
                            startThread();
                            break;
                        case ThunkTable.ProcessStartSymbol:
                            startProcess();
                            break;
                        case ThunkTable.ProcessExitSymbol:
                            returnFromEntryPoint((uint)vm.Regs.Rax);
                            break;
                        case ThunkTable.ThreadPoolWorkerSymbol:
                            // The worker may exit, which runs guest code first.
                            runThreadPoolWorker();
                            modules.StartPendingCalls();
                            tls.StartPendingCalls();
                            break;
                        case ThunkTable.ThreadExitSymbol:
                            // The thread procedure returned its exit code. Exiting runs
                            // guest code first, as after an API call.
                            methods.ExitThread((uint)vm.Regs.Rax);
                            modules.StartPendingCalls();
                            tls.StartPendingCalls();
                            break;
                        default:
                            vm.Halted = true;
                            break;
                    }

                    return;
                }

                // Imports always bind to an emulated DLL's thunks; calling a function it
                // doesn't export (or the VM doesn't implement) is what reports it.
                if (!EmulatedLibraries.Exports(dll, name, vm.Bitness))
                    throw new InvalidOperationException($"Entry not found: {dll}!{name}");

                // The stdcall bindings perform the callee-side return themselves; Win64
                // bindings leave it to us. A process that exited doesn't return at all.
                bool found;

                if (vm.Bitness == 32) {
                    found = GeneratedWin32Bindings.TryInvoke(name, methods, win32, memory);
                } else {
                    found = GeneratedWin64Bindings.TryInvoke(name, methods, win64, memory);

                    if (found && !vm.Halted)
                        vm.Ret();
                }

                if (!found)
                    throw new InvalidOperationException($"Entry not found: {dll}!{name}");

                Called?.Invoke(dll, name);

                // RaiseException, RtlUnwind(Ex), LoadLibrary, FreeLibrary and FlsFree only
                // record what they need; it starts now that the call has returned, from the
                // caller's state.
                if (!vm.Halted) {
                    exceptions.StartPendingOperation();
                    modules.StartPendingCalls();
                    tls.StartPendingCalls();
                }
            }
        }

        /// <summary>
        /// Exposes the CPU's registers to the generated stdcall bindings.
        /// </summary>
        private sealed class CpuWin32Registers : IVMABIWin32Registers {
            private readonly Cpu cpu;

            public CpuWin32Registers(Cpu cpu) {
                this.cpu = cpu;
            }

            public uint Eax { get => cpu.Regs.Eax; set => cpu.Regs.Eax = value; }
            public uint Edx { get => cpu.Regs.Edx; set => cpu.Regs.Edx = value; }
            public uint Esp { get => cpu.Regs.Esp; set => cpu.Regs.Esp = value; }
            public uint Eip { get => (uint)cpu.Rip; set => cpu.Rip = value; }

            public void FpuPush(double value) => cpu.FpuPush(value);
        }

        /// <summary>
        /// Exposes the CPU's registers to the generated Win64 bindings.
        /// </summary>
        private sealed class CpuWin64Registers : IVMABIWin64Registers {
            private readonly Cpu cpu;

            public CpuWin64Registers(Cpu cpu) {
                this.cpu = cpu;
            }

            // Win64Gpr is declared in encoding order, which is also the order of Regs.
            public ulong GetGpr(Win64Gpr register) => cpu.Regs[(int)register];
            public void SetGpr(Win64Gpr register, ulong value) => cpu.Regs[(int)register] = value;

            public ulong GetXmmLow(int index) => cpu.Xmm[index].GetElement(0);
            public void SetXmmLow(int index, ulong value) => cpu.Xmm[index] = cpu.Xmm[index].WithElement(0, value);

            public ulong Rsp => cpu.Regs.Rsp;
        }

        private sealed class DebugService : IVMDebugService {
            private readonly VMProcess owner;

            public DebugService(VMProcess owner) {
                this.owner = owner;
            }

            public void Break() => throw new VMBreakpointException();

            public void Output(string message) => owner.DebugOutput?.Invoke(message);
        }

        private sealed class ThreadService : IVMThreadService {
            private readonly VMProcess owner;

            public ThreadService(VMProcess owner) {
                this.owner = owner;
            }

            public uint TryCreateThread(ulong startAddress, ulong parameter, ulong stackReserve, ulong stackCommit, bool suspended, out uint threadId) {
                return owner.TryCreateThread(startAddress, parameter, stackReserve, stackCommit, suspended, out threadId);
            }

            public void ExitCurrentThread(uint exitCode, Action<ulong> exited) => owner.ExitCurrentThread(exitCode, exited);

            public void ExitProcess(uint exitCode, Action<uint> threadEnded) => owner.ExitProcess(exitCode, threadEnded);

            public bool YieldCurrentThread() => owner.scheduler.YieldRunning();

            public bool ThreadExists(uint threadId) => owner.FindOwnThread(threadId) is not null;

            public ulong GetThreadCycles(uint threadId) {
                if (owner.scheduler.Running?.Id == threadId)
                    return owner.scheduler.RunningThreadCycles;

                return owner.scheduler.FindThread(threadId)?.Cycles ?? 0;
            }

            public uint TrySuspendThread(uint threadId, out uint previousCount) => owner.TrySuspendThread(threadId, out previousCount);

            public uint TryResumeThread(uint threadId, out uint previousCount) => owner.TryResumeThread(threadId, out previousCount);

            public uint TryGetThreadContext(uint threadId, Span<byte> context) => owner.TryGetThreadContext(threadId, context);

            public uint TrySetThreadContext(uint threadId, ReadOnlySpan<byte> context, uint sections) => owner.TrySetThreadContext(threadId, context, sections);

            public uint TryQueueApc(uint threadId, ulong function, ulong[] arguments) => owner.TryQueueApc(threadId, function, arguments);

            public bool HasPendingApcs(uint threadId) => owner.apcQueues.ContainsKey(threadId);

            public void DeliverApcs() => owner.DeliverApcs();
        }

        private sealed class ProcessService : IVMProcessService {
            private readonly VMProcess owner;

            public ProcessService(VMProcess owner) {
                this.owner = owner;
            }

            public uint ProcessId => owner.Id;

            public uint CurrentThreadId => owner.CurrentThreadId;

            // 0 while no thread runs and the main thread has exited: waits are checked then,
            // and what they touch must not find a TEB.
            public ulong CurrentThreadEnvironmentBlock => owner.threadEnvironmentBlocks.TryGetValue(CurrentThreadId, out ulong teb) ? teb : 0;

            // PEB.BeingDebugged is the byte at offset 2 on both bitnesses.
            public bool IsBeingDebugged {
                get {
                    Span<byte> value = stackalloc byte[1];
                    return owner.memory.TryReadPrivileged(owner.peb + 2, value) && value[0] != 0;
                }
            }

            public void Exit(uint exitCode) {
                owner.Terminate(exitCode);
            }

            public bool TryFindImage(ulong address, out ulong imageBase, out ulong imageSize) {
                LoadedModule? module = owner.modules.FindModule(address);
                imageBase = module?.Base ?? 0;
                imageSize = module?.Size ?? 0;
                return module is not null;
            }
        }
    }
}
