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
//  Implementation of api-ms-win-crt-runtime-l1-1-0.dll: what a program's start-up and exit
//  code (MSVC's vcstartup) calls, and the few start-up settings of other groups.
//

// Almost all CRT methods aren't PascalCase, but casing must match with
// the generated ABI code.
#pragma warning disable IDE1006 // Naming rule violation

using RuntimeSpy.VirtualMachine.Memory;
using System.Text;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // The C runtime's start-up and exit. Its globals (__argc, __wargv, _wenviron, _commode)
    // live in guest memory, in a block from the process heap made on first use, so code
    // that reads them through their pointers sees what it would on Windows. errno is a
    // block per thread.
    //
    // Calls into the program (initializers, atexit functions) happen once the API call
    // returns, on the calling thread, as guest calls; the call's result is filled in when
    // they're done.
    //
    // abort, terminate and _invalid_parameter_noinfo_noreturn fail fast, as the UCRT does
    // with no debugger attached: STATUS_STACK_BUFFER_OVERRUN with FAST_FAIL_FATAL_APP_EXIT (7)
    // or FAST_FAIL_INVALID_ARG (5). There are no signals: _seh_filter_exe never handles an
    // exception.
    public partial class WindowsMethods {
        private const int EINVAL = 22;
        private const int ENOMEM = 12;

        // _configure_wide_argv's modes.
        private const int _crt_argv_no_arguments = 0;
        private const int _crt_argv_unexpanded_arguments = 1;
        private const int _crt_argv_expanded_arguments = 2;

        // _configthreadlocale's types.
        private const int _ENABLE_PER_THREAD_LOCALE = 1;
        private const int _DISABLE_PER_THREAD_LOCALE = 2;

        // _set_fmode's modes.
        private const int _O_TEXT = 0x4000;
        private const int _O_BINARY = 0x8000;

        private const uint EXCEPTION_CONTINUE_SEARCH_FILTER = 0;
        private const uint FAST_FAIL_INVALID_ARG = 5;
        private const uint FAST_FAIL_FATAL_APP_EXIT = 7;
        private const uint STATUS_STACK_BUFFER_OVERRUN = 0xC0000409;

        /// <summary>
        /// Most functions an initializer table or atexit list holds, so a program can't
        /// make the host allocate without bound.
        /// </summary>
        private const int MaxCrtFunctions = 65536;

        /// <summary>
        /// The globals block: __argc at 0, _commode at 4, __wargv at 8, then _wenviron,
        /// __argv and _environ.
        /// </summary>
        private const ulong CrtArgcOffset = 0;
        private const ulong CrtCommodeOffset = 4;
        private const ulong CrtWideArgvOffset = 8;
        private const ulong CrtGlobalsSize = 48;

        /// <summary>
        /// The functions _crt_atexit registered, in order; exit calls them in reverse.
        /// </summary>
        private readonly List<ulong> atexitFunctions = new();

        /// <summary>
        /// Each thread's errno, by thread ID: a block of the process heap.
        /// </summary>
        private readonly Dictionary<uint, ulong> errnoBlocks = new();

        private ulong crtGlobals;
        private ulong threadLocalExitCallback;
        private int appType;
        private int newMode;
        private int fileMode = _O_TEXT;
        private int threadLocaleType = _DISABLE_PER_THREAD_LOCALE;
        private ulong userMathErrorHandler;

        /// <summary>
        /// Queues guest calls to make once the API call returns, then runs a completion:
        /// the loader's pending calls. Set by the VM when it creates the process.
        /// </summary>
        internal Action<List<GuestCall>, Action>? QueueGuestCalls { get; set; }

        /// <summary>
        /// Sets the calling thread's return value register (EAX or RAX), for a call whose
        /// result comes once the guest calls it queued are done. Set by the VM when it
        /// creates the process.
        /// </summary>
        internal Action<ulong>? SetReturnRegister { get; set; }

        private void SetReturnValue(ulong value) => SetReturnRegister?.Invoke(value);

        /// <summary>
        /// Calls every function in a table of int (*)(void), skipping NULLs, until one
        /// returns nonzero.
        /// </summary>
        /// <param name="first">The table's first entry.</param>
        /// <param name="last">One past its last entry.</param>
        /// <returns>0 if every function returned 0; otherwise the first nonzero value, which stops the rest. It comes once they've run.</returns>
        /// <exception cref="VMAccessViolationException">The table isn't readable; on Windows the program would crash too.</exception>
        public int _initterm_e(ulong first, ulong last) {
            int result = 0;
            List<GuestCall> table = ReadFunctionTable(first, last, value => {
                if ((uint)value != 0 && result == 0)
                    result = (int)(uint)value;
            }, stopsOnNonzero: true);

            QueueGuestCalls?.Invoke(table, () => SetReturnValue((uint)result));
            return 0;
        }

        /// <summary>
        /// Calls every function in a table of void (*)(void), skipping NULLs.
        /// </summary>
        /// <param name="first">The table's first entry.</param>
        /// <param name="last">One past its last entry.</param>
        /// <exception cref="VMAccessViolationException">The table isn't readable; on Windows the program would crash too.</exception>
        public void _initterm(ulong first, ulong last) {
            QueueGuestCalls?.Invoke(ReadFunctionTable(first, last, null, stopsOnNonzero: false), () => { });
        }

        /// <summary>
        /// Records whether the program is a console or a GUI application. Nothing depends on it.
        /// </summary>
        /// <param name="type">_crt_console_app (1) or _crt_gui_app (2).</param>
        public void _set_app_type(int type) {
            appType = type;
        }

        /// <summary>
        /// Splits the command line into __argc and __wargv, as the C runtime does: words
        /// separated by spaces and tabs; double quotes group words, and backslashes escape a
        /// double quote that follows them (2n backslashes and a quote: n backslashes, and
        /// the quote groups; 2n + 1: n backslashes and a literal quote). The program's name,
        /// the first word, ends at its closing quote, with no escapes.
        /// </summary>
        /// <param name="mode">_crt_argv_no_arguments (nothing is set), _crt_argv_unexpanded_arguments, or _crt_argv_expanded_arguments (wildcards aren't expanded either).</param>
        /// <returns>0, EINVAL for another mode, or ENOMEM.</returns>
        public int _configure_wide_argv(int mode) {
            if (mode == _crt_argv_no_arguments)
                return 0;

            if (mode != _crt_argv_unexpanded_arguments && mode != _crt_argv_expanded_arguments)
                return EINVAL;

            List<string> arguments = SplitCommandLine(commandLine);

            if (!TryGetCrtGlobals(out ulong globals) || !TryWriteWideStringArray(arguments, out ulong argv))
                return ENOMEM;

            memory.TryWriteUInt32(globals + CrtArgcOffset, (uint)arguments.Count);
            memory.TryWritePointer(globals + CrtWideArgvOffset, argv, pointerSize);
            return 0;
        }

        /// <summary>
        /// Makes _wenviron: the environment's variables as "name=value" strings.
        /// </summary>
        /// <returns>0, or -1 without memory for it.</returns>
        public int _initialize_wide_environment() {
            List<string> variables = new();

            foreach (KeyValuePair<string, string> variable in environment.GetVariables())
                variables.Add(variable.Key + "=" + variable.Value);

            if (!TryGetCrtGlobals(out ulong globals) || !TryWriteWideStringArray(variables, out ulong environ))
                return -1;

            memory.TryWritePointer(globals + CrtWideEnvironOffset, environ, pointerSize);
            return 0;
        }

        /// <summary>
        /// Gets _wenviron as it was at start-up, making it if needed.
        /// </summary>
        /// <returns>The wchar_t** array, or NULL without memory for it.</returns>
        public ulong _get_initial_wide_environment() {
            if (!TryGetCrtGlobals(out ulong globals))
                return 0;

            ulong environ = ReadGuestPointer(globals + CrtWideEnvironOffset);

            if (environ == 0 && _initialize_wide_environment() == 0)
                environ = ReadGuestPointer(globals + CrtWideEnvironOffset);

            return environ;
        }

        /// <summary>
        /// Splits the command line into __argc and __argv, as _configure_wide_argv does, in
        /// the ANSI code page (characters it lacks become '?'). DLLs call it as they start.
        /// </summary>
        /// <param name="mode">_crt_argv_no_arguments, _crt_argv_unexpanded_arguments or _crt_argv_expanded_arguments.</param>
        /// <returns>0, EINVAL for another mode, or ENOMEM.</returns>
        public int _configure_narrow_argv(int mode) {
            if (mode == _crt_argv_no_arguments)
                return 0;

            if (mode != _crt_argv_unexpanded_arguments && mode != _crt_argv_expanded_arguments)
                return EINVAL;

            List<string> arguments = SplitCommandLine(commandLine);

            if (!TryGetCrtGlobals(out ulong globals) || !TryWriteAnsiStringArray(arguments, out ulong argv))
                return ENOMEM;

            memory.TryWriteUInt32(globals + CrtArgcOffset, (uint)arguments.Count);
            memory.TryWritePointer(globals + CrtNarrowArgvOffset, argv, pointerSize);
            return 0;
        }

        /// <summary>
        /// Makes _environ: the environment's variables as "name=value" strings in the ANSI
        /// code page. DLLs call it as they start.
        /// </summary>
        /// <returns>0, or -1 without memory for it.</returns>
        public int _initialize_narrow_environment() {
            List<string> variables = new();

            foreach (KeyValuePair<string, string> variable in environment.GetVariables())
                variables.Add(variable.Key + "=" + variable.Value);

            if (!TryGetCrtGlobals(out ulong globals) || !TryWriteAnsiStringArray(variables, out ulong environ))
                return -1;

            memory.TryWritePointer(globals + CrtNarrowEnvironOffset, environ, pointerSize);
            return 0;
        }

        /// <summary>
        /// Calls an _onexit_table_t's functions, last registered first, as a DLL does when
        /// it's unloaded. The table is emptied before they run, so one registered while they
        /// run isn't called.
        /// </summary>
        /// <param name="table">The table.</param>
        /// <returns>0 once they've run, or -1 for NULL or a damaged table.</returns>
        /// <exception cref="VMAccessViolationException">The table isn't accessible; on Windows the program would crash too.</exception>
        public int _execute_onexit_table(ulong table) {
            if (table == 0)
                return -1;

            ulong size = (ulong)pointerSize;
            ulong first = ReadGuestPointer(table);
            ulong last = ReadGuestPointer(table + size);

            if (first > last)
                return -1;

            List<GuestCall> calls = ReadFunctionTable(first, last, null, stopsOnNonzero: false);
            calls.Reverse();

            if (first != 0)
                heaps.TryFree(processHeap, first);

            _initialize_onexit_table(table);
            QueueGuestCalls?.Invoke(calls, () => SetReturnValue(0));
            return 0;
        }

        /// <summary>
        /// The filter around a DLL's entry point: it would map exceptions to signals. There
        /// are no signal handlers, so it never handles one.
        /// </summary>
        /// <param name="exceptionNum">The exception code.</param>
        /// <param name="exceptionPointers">The EXCEPTION_POINTERS.</param>
        /// <returns>EXCEPTION_CONTINUE_SEARCH.</returns>
        public int _seh_filter_dll(uint exceptionNum, ulong exceptionPointers) {
            return (int)EXCEPTION_CONTINUE_SEARCH_FILTER;
        }

        /// <summary>
        /// Creates a thread, as CreateThread does: the C runtime's per-thread state (errno)
        /// is made when the thread first needs it.
        /// </summary>
        /// <param name="security">Security attributes; ignored.</param>
        /// <param name="stackSize">The stack size, or 0 for the default.</param>
        /// <param name="startAddress">The thread procedure: unsigned __stdcall Start(void*).</param>
        /// <param name="argList">Its argument.</param>
        /// <param name="initFlag">0, CREATE_SUSPENDED and STACK_SIZE_PARAM_IS_A_RESERVATION.</param>
        /// <param name="thrdAddr">Receives the thread's ID, or NULL.</param>
        /// <returns>The thread's handle, for CloseHandle; or 0 with errno set. A NULL procedure or another flag fails fast.</returns>
        public ulong _beginthreadex(ulong security, uint stackSize, ulong startAddress, ulong argList, uint initFlag, ulong thrdAddr) {
            if (startAddress == 0 || (initFlag & ~(CREATE_SUSPENDED | STACK_SIZE_PARAM_IS_A_RESERVATION)) != 0) {
                PrintfInvalidParameter();
                return 0;
            }

            ulong handle = CreateThread(security, stackSize, startAddress, argList, initFlag, thrdAddr);

            if (handle == 0)
                SetErrno(MapWin32ErrorToErrno(GetLastError()));

            return handle;
        }

        /// <summary>
        /// Gets an errno value's message, in a buffer of the calling thread that the next call overwrites.
        /// </summary>
        /// <param name="errnum">The errno value.</param>
        /// <returns>The message, such as "No such file or directory"; "Unknown error" for a value without one. NULL without memory for the buffer.</returns>
        public ulong _wcserror(int errnum) {
            string message = errnum >= 0 && errnum < CrtErrorMessages.Length ? CrtErrorMessages[errnum] : "Unknown error";
            uint thread = processService.CurrentThreadId;

            if (!errorMessageBuffers.TryGetValue(thread, out ulong buffer)) {
                if (!heaps.TryAllocate(processHeap, CrtErrorMessageBufferChars * 2, zero: true, out buffer))
                    return 0;

                errorMessageBuffers.Add(thread, buffer);
            }

            for (int i = 0; i < message.Length; i++)
                WriteWideChar(buffer + ((ulong)i * 2), message[i]);

            WriteWideChar(buffer + ((ulong)message.Length * 2), 0);
            return buffer;
        }

        /// <summary>
        /// The size of each thread's _wcserror buffer, in characters: more than the longest message.
        /// </summary>
        private const int CrtErrorMessageBufferChars = 96;

        /// <summary>
        /// The C runtime's error messages, by errno value (its _sys_errlist).
        /// </summary>
        private static readonly string[] CrtErrorMessages = {
            "No error", "Operation not permitted", "No such file or directory", "No such process",
            "Interrupted function call", "Input/output error", "No such device or address", "Arg list too long",
            "Exec format error", "Bad file descriptor", "No child processes", "Resource temporarily unavailable",
            "Not enough space", "Permission denied", "Bad address", "Unknown error",
            "Resource device", "File exists", "Improper link", "No such device",
            "Not a directory", "Is a directory", "Invalid argument", "Too many open files in system",
            "Too many open files", "Inappropriate I/O control operation", "Unknown error", "File too large",
            "No space left on device", "Invalid seek", "Read-only file system", "Too many links",
            "Broken pipe", "Domain error", "Result too large", "Unknown error",
            "Resource deadlock avoided", "Unknown error", "Filename too long", "No locks available",
            "Function not implemented", "Directory not empty", "Illegal byte sequence", "Unknown error",
        };

        /// <summary>
        /// Each thread's _wcserror buffer, by thread ID: a block of the process heap.
        /// </summary>
        private readonly Dictionary<uint, ulong> errorMessageBuffers = new();

        /// <summary>
        /// Gets the address of __argc.
        /// </summary>
        /// <returns>The int*, or NULL without memory for the C runtime's globals.</returns>
        public ulong __p___argc() {
            return TryGetCrtGlobals(out ulong globals) ? globals + CrtArgcOffset : 0;
        }

        /// <summary>
        /// Gets the address of __wargv.
        /// </summary>
        /// <returns>The wchar_t***, or NULL without memory for the C runtime's globals.</returns>
        public ulong __p___wargv() {
            return TryGetCrtGlobals(out ulong globals) ? globals + CrtWideArgvOffset : 0;
        }

        /// <summary>
        /// Gets the address of _commode, the default commit mode for files.
        /// </summary>
        /// <returns>The int*, or NULL without memory for the C runtime's globals.</returns>
        public ulong __p__commode() {
            return TryGetCrtGlobals(out ulong globals) ? globals + CrtCommodeOffset : 0;
        }

        /// <summary>
        /// Sets the default file translation mode.
        /// </summary>
        /// <param name="mode">_O_TEXT or _O_BINARY.</param>
        /// <returns>0, or EINVAL for another mode.</returns>
        public int _set_fmode(int mode) {
            if (mode != _O_TEXT && mode != _O_BINARY)
                return EINVAL;

            fileMode = mode;
            return 0;
        }

        /// <summary>
        /// Sets whether malloc calls the new handler when it fails. Nothing depends on it.
        /// </summary>
        /// <param name="newMode">The new mode.</param>
        /// <returns>The previous mode.</returns>
        public int _set_new_mode(int newMode) {
            int previous = this.newMode;
            this.newMode = newMode;
            return previous;
        }

        /// <summary>
        /// Sets or asks whether the calling thread has its own locale. There's one locale,
        /// so it changes nothing else.
        /// </summary>
        /// <param name="perThreadLocaleType">_ENABLE_PER_THREAD_LOCALE, _DISABLE_PER_THREAD_LOCALE, 0 to ask, or -1 for the default.</param>
        /// <returns>The previous setting, or -1 for another value.</returns>
        public int _configthreadlocale(int perThreadLocaleType) {
            int previous = threadLocaleType;

            switch (perThreadLocaleType) {
                case 0:
                    break;
                case _ENABLE_PER_THREAD_LOCALE:
                case _DISABLE_PER_THREAD_LOCALE:
                    threadLocaleType = perThreadLocaleType;
                    break;
                case -1:
                    threadLocaleType = _DISABLE_PER_THREAD_LOCALE;
                    break;
                default:
                    return -1;
            }

            return previous;
        }

        /// <summary>
        /// Sets the handler for math errors. The math functions don't report errors through
        /// it, so it's never called.
        /// </summary>
        /// <param name="handler">The handler.</param>
        public void __setusermatherr(ulong handler) {
            userMathErrorHandler = handler;
        }

        /// <summary>
        /// Empties an _onexit_table_t: its three pointers become NULL.
        /// </summary>
        /// <param name="table">The table.</param>
        /// <returns>0, or -1 for NULL.</returns>
        /// <exception cref="VMAccessViolationException">The table isn't writable; on Windows the program would crash too.</exception>
        public int _initialize_onexit_table(ulong table) {
            if (table == 0)
                return -1;

            for (int i = 0; i < 3; i++)
                WriteGuestPointer(table + ((ulong)i * (ulong)pointerSize), 0);

            return 0;
        }

        /// <summary>
        /// Adds a function to an _onexit_table_t, growing its array (in the process heap)
        /// when it's full. The module calls the table's functions itself.
        /// </summary>
        /// <param name="table">The table.</param>
        /// <param name="function">The function.</param>
        /// <returns>0, or -1 for NULL, a full table (65536 functions), or no memory.</returns>
        /// <exception cref="VMAccessViolationException">The table isn't accessible; on Windows the program would crash too.</exception>
        public int _register_onexit_function(ulong table, ulong function) {
            if (table == 0)
                return -1;

            ulong size = (ulong)pointerSize;
            ulong first = ReadGuestPointer(table);
            ulong last = ReadGuestPointer(table + size);
            ulong end = ReadGuestPointer(table + (2 * size));

            if (first > last || last > end)
                return -1;

            if (last == end) {
                ulong count = (end - first) / size;
                ulong capacity = Math.Max(4, count * 2);

                if (capacity > MaxCrtFunctions || !heaps.TryAllocate(processHeap, capacity * size, zero: true, out ulong grown))
                    return -1;

                for (ulong i = 0; i < count; i++)
                    WriteGuestPointer(grown + (i * size), ReadGuestPointer(first + (i * size)));

                if (first != 0)
                    heaps.TryFree(processHeap, first);

                first = grown;
                last = grown + (count * size);
                end = grown + (capacity * size);
                WriteGuestPointer(table, first);
                WriteGuestPointer(table + (2 * size), end);
            }

            WriteGuestPointer(last, function);
            WriteGuestPointer(table + size, last + size);
            return 0;
        }

        /// <summary>
        /// Registers a function for exit to call: they're called in the reverse order they
        /// were registered.
        /// </summary>
        /// <param name="function">The function: void (*)(void).</param>
        /// <returns>0, or -1 once 65536 are registered.</returns>
        public int _crt_atexit(ulong function) {
            if (atexitFunctions.Count >= MaxCrtFunctions)
                return -1;

            atexitFunctions.Add(function);
            return 0;
        }

        /// <summary>
        /// Registers the callback exit calls first, to destroy the main thread's
        /// thread_local objects: it gets (NULL, DLL_PROCESS_DETACH, NULL).
        /// </summary>
        /// <param name="callback">The callback, a PIMAGE_TLS_CALLBACK.</param>
        public void _register_thread_local_exe_atexit_callback(ulong callback) {
            threadLocalExitCallback = callback;
        }

        /// <summary>
        /// The filter around main: it would map exceptions to signals. There are no signal
        /// handlers, so it never handles one.
        /// </summary>
        /// <param name="exceptionNum">The exception code.</param>
        /// <param name="exceptionPointers">The EXCEPTION_POINTERS.</param>
        /// <returns>EXCEPTION_CONTINUE_SEARCH.</returns>
        public int _seh_filter_exe(uint exceptionNum, ulong exceptionPointers) {
            return (int)EXCEPTION_CONTINUE_SEARCH_FILTER;
        }

        /// <summary>
        /// Gets the address of the calling thread's errno, made (as 0) the first time.
        /// </summary>
        /// <returns>The int*, or NULL without memory for it.</returns>
        public ulong _errno() {
            uint thread = processService.CurrentThreadId;

            if (errnoBlocks.TryGetValue(thread, out ulong block))
                return block;

            if (!heaps.TryAllocate(processHeap, 4, zero: true, out block))
                return 0;

            errnoBlocks.Add(thread, block);
            return block;
        }

        /// <summary>
        /// Ends the program: the thread_local destructors' callback, then the atexit
        /// functions in reverse order, then ExitProcess (which notifies the DLLs).
        /// </summary>
        /// <param name="status">The exit code.</param>
        public void exit(int status) {
            QueueGuestCalls?.Invoke(TakeExitCalls(), () => ExitProcess((uint)status));
        }

        /// <summary>
        /// Ends the program without calling the atexit functions: ExitProcess.
        /// </summary>
        /// <param name="status">The exit code.</param>
        public void _exit(int status) {
            ExitProcess((uint)status);
        }

        /// <summary>
        /// Calls what exit calls (the thread_local destructors' callback and the atexit
        /// functions), but returns instead of ending the program.
        /// </summary>
        public void _cexit() {
            QueueGuestCalls?.Invoke(TakeExitCalls(), () => { });
        }

        /// <summary>
        /// Does what _cexit would without calling anything: nothing.
        /// </summary>
        public void _c_exit() {
        }

        /// <summary>
        /// Ends the program at once: a fail-fast with FAST_FAIL_FATAL_APP_EXIT, as the UCRT
        /// does with no debugger attached.
        /// </summary>
        public void abort() {
            CrtFailFast(FAST_FAIL_FATAL_APP_EXIT);
        }

        /// <summary>
        /// Ends the program for an exception C++ couldn't handle, as abort does.
        /// </summary>
        public void terminate() {
            CrtFailFast(FAST_FAIL_FATAL_APP_EXIT);
        }

        /// <summary>
        /// Ends the program for an invalid argument to a C runtime function: a fail-fast with
        /// FAST_FAIL_INVALID_ARG.
        /// </summary>
        public void _invalid_parameter_noinfo_noreturn() {
            CrtFailFast(FAST_FAIL_INVALID_ARG);
        }

        /// <summary>
        /// A thread has ended: its errno and _wcserror buffer go.
        /// </summary>
        /// <param name="threadId">The thread's ID.</param>
        private void ReleaseCrtThread(uint threadId) {
            if (errnoBlocks.Remove(threadId, out ulong block))
                heaps.TryFree(processHeap, block);

            if (errorMessageBuffers.Remove(threadId, out ulong buffer))
                heaps.TryFree(processHeap, buffer);
        }

        /// <summary>
        /// Where the globals block keeps _wenviron: after __wargv.
        /// </summary>
        private ulong CrtWideEnvironOffset => CrtWideArgvOffset + (ulong)pointerSize;

        /// <summary>
        /// Where the globals block keeps __argv: after _wenviron.
        /// </summary>
        private ulong CrtNarrowArgvOffset => CrtWideArgvOffset + (2 * (ulong)pointerSize);

        /// <summary>
        /// Where the globals block keeps _environ: after __argv.
        /// </summary>
        private ulong CrtNarrowEnvironOffset => CrtWideArgvOffset + (3 * (ulong)pointerSize);

        /// <summary>
        /// The C runtime's globals block, made the first time.
        /// </summary>
        private bool TryGetCrtGlobals(out ulong globals) {
            if (crtGlobals == 0 && !heaps.TryAllocate(processHeap, CrtGlobalsSize, zero: true, out crtGlobals))
                crtGlobals = 0;

            globals = crtGlobals;
            return globals != 0;
        }

        /// <summary>
        /// Reads a table of function pointers into guest calls without arguments, skipping
        /// NULLs. At most 65536 entries are read.
        /// </summary>
        /// <exception cref="VMAccessViolationException">The table isn't readable.</exception>
        private List<GuestCall> ReadFunctionTable(ulong first, ulong last, Action<ulong>? returned, bool stopsOnNonzero) {
            List<GuestCall> table = new();

            if (last <= first)
                return table;

            ulong count = Math.Min((last - first) / (ulong)pointerSize, MaxCrtFunctions);

            for (ulong i = 0; i < count; i++) {
                ulong function = ReadGuestPointer(first + (i * (ulong)pointerSize));

                if (function != 0)
                    table.Add(new GuestCall(function, Array.Empty<ulong>(), mustSucceed: false, returned, stopsOnNonzero));
            }

            return table;
        }

        /// <summary>
        /// What exit and _cexit call, taken so they're called only once: the thread_local
        /// destructors' callback, then the atexit functions, last registered first.
        /// </summary>
        private List<GuestCall> TakeExitCalls() {
            List<GuestCall> exitCalls = new();

            if (threadLocalExitCallback != 0)
                exitCalls.Add(new GuestCall(threadLocalExitCallback, new ulong[] { 0, 0, 0 }, mustSucceed: false));

            threadLocalExitCallback = 0;

            for (int i = atexitFunctions.Count - 1; i >= 0; i--)
                exitCalls.Add(new GuestCall(atexitFunctions[i], Array.Empty<ulong>(), mustSucceed: false));

            atexitFunctions.Clear();
            return exitCalls;
        }

        private void CrtFailFast(uint code) {
            Span<ulong> arguments = stackalloc ulong[1];
            arguments[0] = code;
            exceptions.FailFast(STATUS_STACK_BUFFER_OVERRUN, 0, arguments);
        }

        /// <summary>
        /// Writes strings and a NULL-terminated array of pointers to them in one block of the
        /// process heap, as argv and environ are laid out.
        /// </summary>
        private bool TryWriteWideStringArray(List<string> strings, out ulong array) {
            ulong pointers = (ulong)(strings.Count + 1) * (ulong)pointerSize;
            ulong total = pointers;

            foreach (string text in strings)
                total += (ulong)(text.Length + 1) * 2;

            if (!heaps.TryAllocate(processHeap, total, zero: true, out array))
                return false;

            ulong next = array + pointers;

            for (int i = 0; i < strings.Count; i++) {
                byte[] encoded = Encoding.Unicode.GetBytes(strings[i] + "\0");
                memory.TryWrite(next, encoded);
                memory.TryWritePointer(array + ((ulong)i * (ulong)pointerSize), next, pointerSize);
                next += (ulong)encoded.Length;
            }

            return true;
        }

        /// <summary>
        /// Writes strings in the ANSI code page (1252; a character it lacks becomes '?') and
        /// a NULL-terminated array of pointers to them in one block of the process heap, as
        /// the narrow argv and environ are laid out.
        /// </summary>
        private bool TryWriteAnsiStringArray(List<string> strings, out ulong array) {
            ulong pointers = (ulong)(strings.Count + 1) * (ulong)pointerSize;
            ulong total = pointers;

            foreach (string text in strings)
                total += (ulong)text.Length + 1;

            if (!heaps.TryAllocate(processHeap, total, zero: true, out array) || !CodePage.TryGet(CodePage.Ansi, out CodePage? ansi))
                return false;

            ulong next = array + pointers;

            for (int i = 0; i < strings.Count; i++) {
                byte[] encoded = new byte[strings[i].Length + 1];

                for (int c = 0; c < strings[i].Length; c++)
                    encoded[c] = ansi.TryEncode(strings[i][c], out byte b) ? b : (byte)'?';

                memory.TryWrite(next, encoded);
                memory.TryWritePointer(array + ((ulong)i * (ulong)pointerSize), next, pointerSize);
                next += (ulong)encoded.Length;
            }

            return true;
        }

        /// <summary>
        /// Splits a command line into arguments as the C runtime does.
        /// </summary>
        private static List<string> SplitCommandLine(string line) {
            List<string> arguments = new();
            StringBuilder current = new();
            int i = 0;

            // The program's name: up to the closing quote, or to the first space or tab.
            if (i < line.Length && line[i] == '"') {
                i++;

                while (i < line.Length && line[i] != '"')
                    current.Append(line[i++]);

                if (i < line.Length)
                    i++;
            } else {
                while (i < line.Length && line[i] != ' ' && line[i] != '\t')
                    current.Append(line[i++]);
            }

            arguments.Add(current.ToString());

            while (true) {
                while (i < line.Length && (line[i] == ' ' || line[i] == '\t'))
                    i++;

                if (i >= line.Length)
                    break;

                current.Clear();
                bool quoted = false;

                while (i < line.Length && (quoted || (line[i] != ' ' && line[i] != '\t'))) {
                    int backslashes = 0;

                    while (i < line.Length && line[i] == '\\') {
                        backslashes++;
                        i++;
                    }

                    if (i < line.Length && line[i] == '"') {
                        current.Append('\\', backslashes / 2);

                        if (backslashes % 2 == 1) {
                            current.Append('"');
                        } else if (quoted && i + 1 < line.Length && line[i + 1] == '"') {
                            // "" inside quotes is a literal quote, and the quotes go on.
                            current.Append('"');
                            i++;
                        } else {
                            quoted = !quoted;
                        }

                        i++;
                    } else {
                        current.Append('\\', backslashes);

                        if (i < line.Length && (quoted || (line[i] != ' ' && line[i] != '\t')))
                            current.Append(line[i++]);
                    }
                }

                arguments.Add(current.ToString());
            }

            return arguments;
        }
    }
}
