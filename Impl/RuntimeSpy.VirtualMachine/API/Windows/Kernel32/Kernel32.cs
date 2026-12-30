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
using RuntimeSpy.VirtualMachine.Memory;
using System.Diagnostics.CodeAnalysis;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    public partial class WindowsMethods {
        // Win32 error codes (winerror.h).
        private const uint ERROR_SUCCESS = 0;
        private const uint ERROR_FILE_NOT_FOUND = 2;
        private const uint ERROR_PATH_NOT_FOUND = 3;
        private const uint ERROR_TOO_MANY_OPEN_FILES = 4;
        private const uint ERROR_ACCESS_DENIED = 5;
        private const uint ERROR_INVALID_HANDLE = 6;
        private const uint ERROR_NOT_ENOUGH_MEMORY = 8;
        private const uint ERROR_BAD_LENGTH = 24;
        private const uint ERROR_WRITE_FAULT = 29;
        private const uint ERROR_READ_FAULT = 30;
        private const uint ERROR_SHARING_VIOLATION = 32;
        private const uint ERROR_NOT_SUPPORTED = 50;
        private const uint ERROR_BAD_NETPATH = 53;
        private const uint ERROR_FILE_EXISTS = 80;
        private const uint ERROR_INVALID_PARAMETER = 87;
        private const uint ERROR_DISK_FULL = 112;
        private const uint ERROR_INVALID_NAME = 123;
        private const uint ERROR_NEGATIVE_SEEK = 131;
        private const uint ERROR_ALREADY_EXISTS = 183;
        private const uint ERROR_FILENAME_EXCED_RANGE = 206;
        private const uint ERROR_INVALID_ADDRESS = 487;
        private const uint ERROR_NOACCESS = 998;
        private const uint ERROR_COMMITMENT_LIMIT = 1455;

        /// <summary>
        /// INVALID_HANDLE_VALUE, (HANDLE)-1
        /// </summary>
        private const ulong INVALID_HANDLE_VALUE = ulong.MaxValue;

        private readonly IVMDebugService debugService;
        private readonly IVMProcessService processService;
        private readonly IVMConsole console;

        /// <summary>
        /// The console if programs can read from it; otherwise null, and standard input is at its end.
        /// </summary>
        private readonly IVMInteractiveConsole? consoleInput;
        private readonly GuestMemory memory;
        private readonly VMDisk disk;
        private readonly IVMExceptionService exceptions;
        private readonly IVMModuleService modules;
        private readonly IVMEnvironment environment;
        private readonly IVMThreadLocalStorage tls;
        private readonly IVMClock clock;
        private readonly IVMWaitService waits;
        private readonly IVMThreadService threads;
        private readonly IVMThreadPool threadPool;

        /// <summary>
        /// The command line the process was started with, for GetCommandLineW.
        /// </summary>
        private readonly string commandLine;

        private readonly HandleTable handles = new();
        private readonly ProcessObject currentProcess;

        /// <summary>
        /// Each thread's object, by thread ID, created when the thread first needs one.
        /// </summary>
        private readonly Dictionary<uint, ThreadObject> threadObjects = new();

        /// <summary>
        /// Size of a pointer or handle in the program: 4 for 32-bit, 8 for 64-bit.
        /// </summary>
        private readonly int pointerSize;

        // Handles returned by GetStdHandle. They live in the handle table like any
        // other object, so a program can close them.
        private ulong stdInputHandle;
        private ulong stdOutputHandle;
        private ulong stdErrorHandle;

        /// <summary>
        /// The process's current directory, which relative paths resolve against.
        /// Always a normalized full path ending in a backslash.
        /// </summary>
        private string currentDirectory = @"C:\";

        /// <summary>
        /// The FILETIME every file and directory reports for its times: when the process
        /// started (see FileAttributes.cs).
        /// </summary>
        private readonly ulong diskFileTime;

        /// <summary>
        /// Creates the Windows API implementations for one process.
        /// </summary>
        /// <param name="debugService">The debugger, for DebugBreak.</param>
        /// <param name="processService">Process lifetime, for ExitProcess.</param>
        /// <param name="console">The console the standard handles refer to.</param>
        /// <param name="memory">The program's memory.</param>
        /// <param name="disk">The VM's hard disk, for the file APIs.</param>
        /// <param name="exceptions">Structured exception handling, for the exception APIs.</param>
        /// <param name="modules">The loader, for LoadLibrary and friends.</param>
        /// <param name="environment">The VM's environment variables.</param>
        /// <param name="tls">Thread-local and fiber-local storage, for the Tls* and Fls* APIs.</param>
        /// <param name="clock">The VM's clock, for the time APIs.</param>
        /// <param name="waits">Blocks the calling thread, for sleeps and waits.</param>
        /// <param name="threads">Creates and ends threads, for CreateThread and ExitThread.</param>
        /// <param name="threadPool">The thread pool, for its timers.</param>
        /// <param name="commandLine">The command line the process was started with.</param>
        /// <param name="bitness">The program's bitness, 32 or 64, which decides the size of pointers and handles.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="bitness"/> is neither 32 nor 64.</exception>
        /// <exception cref="InvalidOperationException">The standard handles or the process heap couldn't be created.</exception>
        public WindowsMethods(IVMDebugService debugService, IVMProcessService processService, IVMConsole console, GuestMemory memory, VMDisk disk,
            IVMExceptionService exceptions, IVMModuleService modules, IVMEnvironment environment, IVMThreadLocalStorage tls, IVMClock clock,
            IVMWaitService waits, IVMThreadService threads, IVMThreadPool threadPool, string commandLine, int bitness) {
            if (bitness is not 32 and not 64)
                throw new ArgumentOutOfRangeException(nameof(bitness));

            this.debugService = debugService;
            this.processService = processService;
            this.console = console;
            consoleInput = console as IVMInteractiveConsole;
            this.memory = memory;
            this.disk = disk;
            this.exceptions = exceptions;
            this.modules = modules;
            this.environment = environment;
            this.tls = tls;
            this.clock = clock;
            this.waits = waits;
            this.threads = threads;
            this.threadPool = threadPool;
            this.commandLine = commandLine;
            pointerSize = bitness / 8;
            diskFileTime = clock.SystemTimeAsFileTime;
            currentProcess = new ProcessObject(processService.ProcessId);

            if (!handles.TryAdd(new ConsoleObject(VMStandardStream.Input), HandleAccess.Read, out stdInputHandle) ||
                !handles.TryAdd(new ConsoleObject(VMStandardStream.Output), HandleAccess.Write, out stdOutputHandle) ||
                !handles.TryAdd(new ConsoleObject(VMStandardStream.Error), HandleAccess.Write, out stdErrorHandle))
                throw new InvalidOperationException("Could not create the standard handles.");

            heaps = new HeapManager(memory, bitness);

            if (!heaps.TryCreateHeap(0, executable: false, generatesExceptions: false, out processHeap))
                throw new InvalidOperationException("Could not create the process heap.");
        }

        /// <summary>
        /// What the process shares with the VM's other processes: named objects and pipes,
        /// mutex ownership, I/O in progress, and the process launcher. Its own until the VM
        /// gives it the shared one, right after creating it.
        /// </summary>
        internal KernelNamespace Namespace { get; set; } = new();

        /// <summary>
        /// What the call being made is about, for tracing (VMApiCall.Detail): set by
        /// implementations where it helps, such as to the file name LoadLibrary or CreateFile
        /// got, and cleared once the call returns. Programs never see it.
        /// </summary>
        internal string? CallDetail { get; set; }

        /// <summary>
        /// The process's own object, which other processes' handles to it refer to.
        /// </summary>
        internal ProcessObject ProcessObject => currentProcess;

        /// <summary>
        /// Gives the process a handle as one of its standard handles, as CreateProcess does
        /// with STARTUPINFO's hStdInput, hStdOutput and hStdError. The console handle it had
        /// is closed.
        /// </summary>
        /// <param name="stream">Which standard handle.</param>
        /// <param name="obj">The object, which gets a reference for the handle; or null for no handle.</param>
        /// <param name="access">What the handle allows.</param>
        internal void SetStandardHandle(VMStandardStream stream, KernelObject? obj, HandleAccess access) {
            ulong handle = 0;

            if (obj is not null) {
                obj.AddReference();

                if (!handles.TryAdd(obj, access, out handle)) {
                    obj.Release();
                    handle = 0;
                }
            }

            switch (stream) {
                case VMStandardStream.Input:
                    handles.TryClose(stdInputHandle);
                    stdInputHandle = handle;
                    break;
                case VMStandardStream.Output:
                    handles.TryClose(stdOutputHandle);
                    stdOutputHandle = handle;
                    break;
                default:
                    handles.TryClose(stdErrorHandle);
                    stdErrorHandle = handle;
                    break;
            }
        }

        /// <summary>
        /// Sets the process's current directory before it starts, as CreateProcess does.
        /// </summary>
        /// <param name="directory">A full path; a backslash is added if it doesn't end with one.</param>
        internal void SetInitialCurrentDirectory(string directory) {
            currentDirectory = directory.EndsWith('\\') ? directory : directory + "\\";
        }

        /// <summary>
        /// The process has ended: every handle it had is closed, as Windows does, so the
        /// objects only it used go away, and pipes it had see their ends close.
        /// </summary>
        internal void CloseAllHandles() {
            handles.CloseAll();
        }

        /// <summary>
        /// A thread of the process has ended, however it did: its mutexes are abandoned, its
        /// overlapped I/O is cancelled, and its object is signaled with its exit code.
        /// </summary>
        /// <param name="threadId">The thread's ID.</param>
        /// <param name="exitCode">Its exit code.</param>
        /// <param name="cycles">The cycles it spent running.</param>
        internal void OnThreadEnded(uint threadId, uint exitCode, ulong cycles) {
            MarkThreadExited(threadId, exitCode, cycles);
        }

        /// <summary>
        /// The calling thread's last-error code, as set by SetLastError and read by GetLastError.
        /// </summary>
        /// <remarks>
        /// It lives where Windows keeps it, in the thread's TEB (LastErrorValue), so each
        /// thread has its own, and code that reads the TEB directly sees it too.
        /// </remarks>
        public uint LastError {
            get => memory.TryReadUInt32(LastErrorAddress, out uint value) ? value : 0;
            private set => memory.TryWriteUInt32(LastErrorAddress, value);
        }

        /// <summary>
        /// Where the running thread's TEB keeps its last error: TEB.LastErrorValue.
        /// </summary>
        private ulong LastErrorAddress => processService.CurrentThreadEnvironmentBlock + (pointerSize == 4 ? 0x34UL : 0x68UL);

        /// <summary>
        /// Whether <paramref name="handle"/> is the pseudo-handle GetCurrentProcess returns,
        /// (HANDLE)-1. A 32-bit program passes it as 0xFFFFFFFF. It has the same value as
        /// INVALID_HANDLE_VALUE, as on Windows.
        /// </summary>
        private bool IsCurrentProcessPseudoHandle(ulong handle) {
            return pointerSize == 4 ? (uint)handle == uint.MaxValue : handle == ulong.MaxValue;
        }

        /// <summary>
        /// The running thread's object.
        /// </summary>
        private ThreadObject CurrentThreadObject => GetThreadObject(processService.CurrentThreadId);

        /// <summary>
        /// Finds the thread a handle refers to: the pseudo-handle GetCurrentThread returns,
        /// or a real handle.
        /// </summary>
        /// <param name="handle">The handle.</param>
        /// <param name="thread">The thread, or null.</param>
        /// <returns>Whether it's a thread handle.</returns>
        private bool TryGetThread(ulong handle, [NotNullWhen(true)] out ThreadObject? thread) {
            if (IsCurrentThreadPseudoHandle(handle)) {
                thread = CurrentThreadObject;
                return true;
            }

            return handles.TryGet(handle, out thread);
        }

        /// <summary>
        /// Whether <paramref name="handle"/> is the pseudo-handle GetCurrentThread returns,
        /// (HANDLE)-2. A 32-bit program passes it as 0xFFFFFFFE.
        /// </summary>
        private bool IsCurrentThreadPseudoHandle(ulong handle) {
            return pointerSize == 4 ? (uint)handle == 0xFFFFFFFE : handle == 0xFFFFFFFFFFFFFFFE;
        }

        /// <summary>
        /// Whether <paramref name="handle"/> refers to the current process: its pseudo-handle,
        /// or a real handle to its own object.
        /// </summary>
        private bool IsCurrentProcess(ulong handle) {
            return IsCurrentProcessPseudoHandle(handle) || (handles.TryGet(handle, out ProcessObject? process) && process == currentProcess);
        }

        /// <summary>
        /// Finds the process a handle refers to: the pseudo-handle GetCurrentProcess returns,
        /// or a real handle to this process or another.
        /// </summary>
        /// <param name="handle">The handle.</param>
        /// <param name="process">The process's object, or null.</param>
        /// <returns>Whether it's a process handle.</returns>
        private bool TryGetProcess(ulong handle, [NotNullWhen(true)] out ProcessObject? process) {
            if (IsCurrentProcessPseudoHandle(handle)) {
                process = currentProcess;
                return true;
            }

            return handles.TryGet(handle, out process);
        }
    }
}
