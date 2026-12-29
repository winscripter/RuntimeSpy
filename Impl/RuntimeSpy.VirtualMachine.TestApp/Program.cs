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
using RuntimeSpy.VirtualMachine;
using RuntimeSpy.VirtualMachine.Exceptions;
using RuntimeSpy.VirtualMachine.Memory;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Zio;

// The VM's physical memory: what programs can commit in total (image, stack and
// VirtualAlloc). The VirtualMemory test relies on it being 8 MiB.
const int Ram = 8 * 1024 * 1024;

// Each test runs its 32-bit exe (Name.exe) and its 64-bit exe (Name64.exe), skipping
// any that hasn't been built. The exe is copied to C:\Tests on the test's own VM disk
// and runs from there: the VM can't see the host's files.
(string Name, Func<string, bool> Run)[] tests = {
    ("DebugBreak", RunDebugBreakTest),
    ("HelloWorld", RunHelloWorldTest),

    // CreateFile, WriteFile, ReadFile, SetFilePointer, GetFileSize, FlushFileBuffers,
    // CloseHandle and DeleteFile, including their error codes.
    ("FileIO", name => RunCheckProgram(name, "All file I/O checks passed.")),

    // GetFullPathNameW, DuplicateHandle and GetCurrentProcess.
    ("PathsAndHandles", name => RunCheckProgram(name, "All path and handle checks passed.")),

    // VirtualAlloc, VirtualFree, VirtualProtect, VirtualQuery and GetSystemInfo,
    // including running code written at run time.
    ("VirtualMemory", name => RunCheckProgram(name, "All virtual memory checks passed.")),

    ("AccessViolation", RunAccessViolationTest),

    // Vectored handlers, RaiseException, nested exceptions, INT3, the fs:[0] chain
    // (32-bit only) and the unhandled exception filter.
    ("Exceptions", name => RunCheckProgram(name, "All exception checks passed.")),

    // GetProcessHeap, HeapCreate, HeapDestroy, HeapAlloc, HeapFree, HeapReAlloc and
    // HeapSize, including their flags.
    ("Heap", name => RunCheckProgram(name, "All heap checks passed.")),

    // 64-bit only: RtlLookupFunctionEntry, RtlVirtualUnwind, RtlCaptureContext,
    // RtlPcToFileHeader and language handlers found through unwind data.
    ("Unwind", name => RunCheckProgram(name, "All unwind checks passed.")),

    // LoadLibrary, FreeLibrary, GetProcAddress, GetModuleHandle(Ex), GetModuleFileName,
    // DllMain, relocation, PATH lookup and the environment APIs. TestDll.dll is imported
    // statically from the exe's folder; RelocDll.dll is only found through PATH.
    // First without its DLLs on the disk, where it must fail to start, naming TestDll.dll.
    ("DllHost", name => RunMissingDllTest(name) && RunCheckProgram(name, "All DLL checks passed.",
        GetDlls(name, ("TestDll.dll", @"C:\Tests"), ("RelocDll.dll", @"C:\Libs")), $"\"{GetInstallPath(name)}\" --pullet")),

    // TlsAlloc, TlsFree, TlsGetValue, TlsSetValue, the Fls* APIs and FLS callbacks, and
    // static TLS (TLS directories and callbacks) of the exe and of TlsDll.dll.
    ("ThreadLocal", name => RunCheckProgram(name, "All thread-local storage checks passed.", GetDlls(name, ("TlsDll.dll", @"C:\Tests")))),

    // GetCurrentThreadId and friends, critical sections, SRW locks and condition
    // variables, including deadlocks a single thread can't get out of.
    ("Synchronization", name => RunCheckProgram(name, "All synchronization checks passed.")),

    // Events, semaphores, named objects, WaitForSingleObject, WaitForMultipleObjects,
    // SignalObjectAndWait and Sleep.
    ("Waits", name => RunCheckProgram(name, "All wait checks passed.")),

    // The virtual clock (system time, tick counts, the performance counter, RDTSC and
    // thread cycles, with time passing in sleeps and waits) and the processor queries.
    // It relies on the VM starting at its default time.
    ("Clock", name => RunCheckProgram(name, "All clock and processor checks passed.")),

    // Processor topology, affinity, memory status, the Windows version and the locale.
    // It relies on the VM having 8 MiB of RAM.
    ("SystemQueries", name => RunCheckProgram(name, "All system query checks passed.")),

    // Code pages, MultiByteToWideChar, WideCharToMultiByte, LCMapStringEx, FormatMessageW
    // and LocalAlloc/LocalFree.
    ("Strings", name => RunCheckProgram(name, "All string checks passed.")),

    // EncodePointer, error modes, OutputDebugString (checked here), SLists, VirtualLock,
    // memory counters, thread priorities and other small things.
    ("Misc", name => RunCheckProgram(name, "All miscellaneous checks passed.", expectedDebugOutput: new[] { "Pullet says hi", "Chirp!" })),

    ("FailFast", RunFailFastTest),

    // File mappings (page file and files, shared and copy-on-write views, names,
    // writing back), memory resource notifications, UnhandledExceptionFilter and
    // QueryInformationJobObject.
    ("Mapping", name => RunCheckProgram(name, "All mapping checks passed.")),

    // GetThreadContext, SetThreadContext and RtlRestoreContext resuming at a captured
    // state, InitializeContext, CopyContext and the XState functions.
    ("Contexts", name => RunCheckProgram(name, "All context checks passed.")),

    // The C runtime's math functions through ucrtbase.dll, msvcrt.dll and the API sets,
    // __cdecl on 32-bit, and which emulated DLL exports what.
    ("CrtMath", name => RunCheckProgram(name, "All CRT math checks passed.")),

    // 64-bit only: unwind data for generated code, through RtlAddFunctionTable and
    // RtlInstallFunctionTableCallback, used by exception dispatching and RtlLookupFunctionEntry.
    ("FunctionTables", name => RunCheckProgram(name, "All function table checks passed.")),

    // The stack is reserved, committed at its top, and grows over its guard page; and
    // PAGE_GUARD on the program's own pages.
    ("StackGrowth", name => RunCheckProgram(name, "All stack growth checks passed.")),

    ("StackOverflow", RunStackOverflowTest),

    // CreateThread, ExitThread, GetExitCodeThread, GetThreadId and waiting on threads;
    // each thread's own TEB, stack and last error; preemption, SwitchToThread and
    // Sleep(0); and the process ending with its last thread, after the main thread.
    ("Threads", name => RunCheckProgram(name, "All thread checks passed.")),

    // DLL_THREAD_ATTACH/DETACH with TLS callbacks and DisableThreadLibraryCalls, per-thread
    // static TLS, FLS callbacks at thread exit, TlsFree/FlsFree across threads,
    // CREATE_SUSPENDED, SuspendThread/ResumeThread, other threads' contexts, OpenThread,
    // and ExitProcess sending DLL_PROCESS_DETACH, where ThreadDll.dll prints the result.
    ("ThreadControl", name => RunCheckProgram(name, "All thread control checks passed.", GetDlls(name, ("ThreadDll.dll", @"C:\Tests")))),

    // Locks between threads: critical sections, SRW locks and condition variables that
    // really wait, mutexes (with abandonment and names), and a deadlock between two threads.
    ("Locks", name => RunCheckProgram(name, "All lock checks passed.")),

    // QueueUserAPC with alertable and non-alertable waits, APCs before a new thread's
    // procedure, and thread-pool timers firing on the VM's clock.
    ("AsyncCallbacks", name => RunCheckProgram(name, "All async callback checks passed.")),

    // Anonymous and named pipes between threads, overlapped I/O (pending operations,
    // events, GetOverlappedResult, CancelIoEx, ReadFileEx) and overlapped file I/O.
    ("Pipes", name => RunCheckProgram(name, "All pipe checks passed.")),

    // CreateProcessW in a VirtualMachine (finding programs, exit codes, suspended
    // processes, redirected output, environments, TerminateProcess, OpenProcess, named
    // events and pipes between processes), and in a SingleApplicationExecutor, which refuses.
    ("Processes", RunProcessesTest),

    // ReadFile, ReadConsoleW, fgets, fgetc and fread on a console the host types in.
    ("ConsoleInput", RunConsoleInputTest),

    // Named pipes between a program and the host (VirtualMachine.Pipes), both ways round,
    // with timeouts that take real time (VMRunner).
    ("HostPipes", RunHostPipesTest),

    // A program the VM throws on ends alone: the other one goes on.
    ("DebugBreak", RunIsolationTest),
};

// Tests of features that only exist for 64-bit programs; they have no 32-bit exe.
string[] only64Bit = { "Unwind", "FunctionTables" };

int failures = 0;
int skipped = 0;

foreach (string suffix in new[] { "", "64" }) {
    foreach ((string Name, Func<string, bool> Run) test in tests) {
        if (suffix.Length == 0 && Array.IndexOf(only64Bit, test.Name) >= 0)
            continue;

        string name = test.Name + suffix;

        if (!File.Exists(name + ".exe")) {
            Console.WriteLine($"SKIP {name}: {name}.exe hasn't been built.");
            skipped++;
            continue;
        }

        if (!test.Run(name))
            failures++;
    }
}

string skippedNote = skipped == 0 ? string.Empty : $" ({skipped} skipped)";
Console.WriteLine(failures == 0 ? $"All tests passed{skippedNote}." : $"{failures} test(s) failed{skippedNote}.");
return failures == 0 ? 0 : 1;

// Processes.exe starts Child.exe (installed as C:\Tests\Child.exe, of the same bitness)
// many times. In a VirtualMachine it must pass its checks; in a SingleApplicationExecutor
// its first CreateProcessW must make Step throw VMProcessCreationException.
static bool RunProcessesTest(string name) {
    string child = name.EndsWith("64", StringComparison.Ordinal) ? "Child64.exe" : "Child.exe";

    if (!File.Exists(child)) {
        Console.WriteLine($"FAIL {name}: {child} hasn't been built.");
        return false;
    }

    // A SingleApplicationExecutor refuses.
    VMDisk singleDisk = new();
    Install(singleDisk, child, @"C:\Tests\Child.exe");

    using (SingleApplicationExecutor single = CreateApp(name, new CapturingConsole(4096), singleDisk)) {
        try {
            ulong ran = single.Run(1_000_000);
            Console.WriteLine($"FAIL {name}: a SingleApplicationExecutor ran {ran} instructions without refusing to start a process.");
            return false;
        } catch (VMProcessCreationException e) when (e.ImagePath == @"C:\Tests\Child.exe") {
            // As expected.
        }
    }

    // A VirtualMachine runs them all.
    byte[] expected = Encoding.ASCII.GetBytes("All process checks passed.\r\n");
    CapturingConsole console = new(4096);
    VMDisk disk = new();
    Install(disk, name + ".exe", GetInstallPath(name));
    Install(disk, child, @"C:\Tests\Child.exe");
    long installedBytes = disk.UsedBytes;

    using VirtualMachine vm = new(Ram, disk, console);
    VMProcess parent = vm.StartProcess(GetInstallPath(name));
    int started = 0;
    vm.ProcessStarted += _ => started++;

    ulong steps = vm.Run(20_000_000);

    if (!vm.Halted) {
        Console.WriteLine($"FAIL {name}: the processes did not all exit within {steps} instructions.");
        return false;
    }

    if (parent.UnhandledException is VMExceptionInfo crash) {
        Console.WriteLine($"FAIL {name}: the program crashed with an unhandled {crash}.");
        return false;
    }

    if (parent.ExitCode != 0) {
        Console.WriteLine($"FAIL {name}: {parent.ExitCode?.ToString() ?? "unknown number of"} check(s) failed inside the VM (see above).");
        return false;
    }

    if (!console.Output.AsSpan().SequenceEqual(expected)) {
        Console.WriteLine($"FAIL {name}: unexpected output: {BitConverter.ToString(console.Output)}");
        return false;
    }

    disk.RecalculateUsage();

    if (disk.UsedBytes != installedBytes) {
        Console.WriteLine($"FAIL {name}: the disk doesn't hold just the installed files afterwards.");
        return false;
    }

    // A process the host starts gets a copy of the VM's environment, unless it's given its own.
    vm.Environment = new VMEnvironment(new KeyValuePair<string, string>[] { new("PULLET", "chirp") });

    foreach ((IVMEnvironment? own, string value) in new (IVMEnvironment?, string)[] { (null, "chirp"), (new VMEnvironment(), "(none)") }) {
        ulong before = vm.InstructionsRetired;
        CapturingConsole output = new(64);
        VMProcess process = vm.StartProcess(new VMProcessStartInfo(@"C:\Tests\Child.exe") { CommandLine = "Child.exe env", Console = output, Environment = own });

        if (process.ThreadCount != 1 || process.CommittedBytes <= 0 || process.Bitness != (name.EndsWith("64", StringComparison.Ordinal) ? 64 : 32)) {
            Console.WriteLine($"FAIL {name}: wrong figures: {process.ThreadCount} threads, {process.CommittedBytes} bytes, {process.Bitness}-bit.");
            return false;
        }

        vm.Run(1_000_000);

        if (!process.HasExited || Encoding.ASCII.GetString(output.Output) != value) {
            Console.WriteLine($"FAIL {name}: PULLET should have been {value}, not {Encoding.ASCII.GetString(output.Output)}.");
            return false;
        }

        if (vm.InstructionsRetired - before != process.InstructionsRetired) {
            Console.WriteLine($"FAIL {name}: the VM counted {vm.InstructionsRetired - before} instructions, the process {process.InstructionsRetired}.");
            return false;
        }
    }

    Console.WriteLine($"PASS {name}: all checks passed after {steps} instructions in {started} child processes, and a SingleApplicationExecutor refused to start one.");
    return true;
}

// ConsoleInput.exe reads the lines typed here. The first is typed only once it waits, by
// key, with a mistake that Backspace corrects; the rest are typed ahead.
static bool RunConsoleInputTest(string name) {
    const string Success = "All console input checks passed.\r\n";
    VMDisk disk = new();
    Install(disk, name + ".exe", GetInstallPath(name));
    using VirtualMachine vm = new(Ram, disk, new CapturingConsole(4096));
    TypingConsole console = new();
    VMRunner runner = new(vm);
    console.Input.InputAvailable += runner.Wake;
    VMProcess process = vm.StartProcess(new VMProcessStartInfo(GetInstallPath(name)) { Console = console });
    Task running = runner.Start();

    if (!SpinWait.SpinUntil(() => console.Text.Contains("Ready"), 10_000)) {
        Console.WriteLine($"FAIL {name}: the program didn't get ready.");
        return false;
    }

    // It must wait now: neither read nothing, nor be told it's a deadlock.
    Thread.Sleep(100);

    if (process.HasExited) {
        Console.WriteLine($"FAIL {name}: the program didn't wait for input: {console.Text}");
        return false;
    }

    foreach (char key in "firzt\u007F\u007Fst\u001B[A\r")
        console.Input.Type(key.ToString());

    console.Input.Type("second\rthird\r\u00E9\U0001F424\rok\r\u001A\rfgets\rx\rab\rcd\r\u001A\r");

    if (!WaitForExit(name, running, process))
        return false;

    if (!console.Text.Contains("firzt\b \b\b \bst\r\n") || !console.Text.EndsWith(Success, StringComparison.Ordinal)) {
        Console.WriteLine($"FAIL {name}: unexpected output: {console.Text}");
        return false;
    }

    Console.WriteLine($"PASS {name}: the program read what was typed.");
    return true;
}

// HostPipes.exe is a pipe's server first, which the host connects to before it even
// starts, then a client of a server the host created.
static bool RunHostPipesTest(string name) {
    const string Success = "All host pipe checks passed.\r\n";
    VMDisk disk = new();
    Install(disk, name + ".exe", GetInstallPath(name));
    using VirtualMachine vm = new(Ram, disk, new CapturingConsole(4096));
    TypingConsole console = new();
    VMRunner runner = new(vm);

    // Ends the host's side if the program fails before it does its part.
    using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(20));
    Task host = TalkAsync(vm, timeout.Token);
    VMProcess process = vm.StartProcess(new VMProcessStartInfo(GetInstallPath(name)) { Console = console });
    Task running = runner.Start();

    if (!WaitForExit(name, running, process))
        return false;

    try {
        host.GetAwaiter().GetResult();
    } catch (Exception e) {
        Console.WriteLine($"FAIL {name}: the host's side failed: {e}");
        return false;
    }

    if (console.Text != Success) {
        Console.WriteLine($"FAIL {name}: unexpected output: {console.Text}");
        return false;
    }

    if (vm.Pipes.Names.Count != 0) {
        Console.WriteLine($"FAIL {name}: pipes are left: {string.Join(", ", vm.Pipes.Names)}");
        return false;
    }

    Console.WriteLine($"PASS {name}: the program and the host talked both ways.");
    return true;

    static async Task TalkAsync(VirtualMachine vm, CancellationToken token) {
        byte[] buffer = new byte[8192];

        await using VMPipeStream server = vm.Pipes.CreateServer(@"\\.\pipe\host-server");

        await using (VMPipeStream client = await vm.Pipes.ConnectAsync("PULLET-HOST", cancellationToken: token)) {
            await client.WriteAsync(Encoding.ASCII.GetBytes("ping"), token);
            await client.WriteAsync(Encoding.ASCII.GetBytes("ping2"), token);

            // A message at a time, and in two parts if the buffer is too small.
            int count = await client.ReadAsync(buffer.AsMemory(0, 3), token);
            Expect(count == 3 && !client.IsMessageComplete, "the first part of a message");
            count = await client.ReadAsync(buffer, token);
            Expect(count == 1 && buffer[0] == (byte)'g' && client.IsMessageComplete, "the rest of a message");

            for (int i = 0; i < 16; i++) {
                count = await client.ReadAsync(buffer, token);
                Expect(count == 4096 && buffer.AsSpan(0, count).IndexOfAnyExcept((byte)i) < 0, $"block {i}");
            }

            // Nothing more comes: cancelling must leave the pipe usable.
            using CancellationTokenSource soon = new(20);

            try {
                _ = await client.ReadAsync(buffer, soon.Token);
                Expect(false, "cancelling a read");
            } catch (OperationCanceledException) {
                Expect(client.IsConnected, "still being connected after cancelling");
            }
        }

        await server.WaitForConnectionAsync(token);
        int read = await server.ReadAsync(buffer, token);
        Expect(Encoding.ASCII.GetString(buffer, 0, read) == "hello", "the program's hello");
        await Task.Delay(100, token);
        await server.WriteAsync(Encoding.ASCII.GetBytes("world"), token);

        // The program closes its end.
        Expect(await server.ReadAsync(buffer, token) == 0, "the end of the pipe");

        try {
            await server.WriteAsync(buffer, token);
            Expect(false, "a write failing after the program closed its end");
        } catch (IOException) {
            // As expected.
        }
    }

    static void Expect(bool ok, string what) {
        if (!ok)
            throw new InvalidOperationException($"Failed: {what}.");
    }
}

// DebugBreak.exe makes the VM throw. Run by a VMRunner, that must end it alone, while
// ConsoleInput.exe next to it goes on waiting for input until it's terminated.
static bool RunIsolationTest(string name) {
    string other = name.EndsWith("64", StringComparison.Ordinal) ? "ConsoleInput64" : "ConsoleInput";

    if (!File.Exists(other + ".exe")) {
        Console.WriteLine($"FAIL {name}: {other}.exe hasn't been built.");
        return false;
    }

    VMDisk disk = new();
    Install(disk, name + ".exe", GetInstallPath(name));
    Install(disk, other + ".exe", GetInstallPath(other));
    using VirtualMachine vm = new(Ram, disk, new CapturingConsole(4096));
    VMRunner runner = new(vm);
    long pagesBefore = vm.CommittedPages;
    VMProcess waiting = vm.StartProcess(new VMProcessStartInfo(GetInstallPath(other)) { Console = new TypingConsole() });
    VMProcess breaking = vm.StartProcess(new VMProcessStartInfo(GetInstallPath(name)));
    Task running = runner.Start();

    if (!SpinWait.SpinUntil(() => breaking.HasExited, 10_000) || breaking.Failure is not VMBreakpointException || breaking.ExitCode != 0x80000003) {
        Console.WriteLine($"FAIL {name}: it should have ended with a breakpoint, but: {breaking.Failure?.ToString() ?? "no failure"}, exit code {breaking.ExitCode:X}.");
        return false;
    }

    Thread.Sleep(50);

    if (waiting.HasExited) {
        Console.WriteLine($"FAIL {name}: the program next to it ended too.");
        return false;
    }

    vm.TerminateProcess(waiting, 0xC000013A);

    if (!running.Wait(10_000) || waiting.ExitCode != 0xC000013A || !vm.Halted) {
        Console.WriteLine($"FAIL {name}: terminating the program next to it didn't stop the runner.");
        return false;
    }

    if (vm.CommittedPages != pagesBefore) {
        Console.WriteLine($"FAIL {name}: the programs left {vm.CommittedPages - pagesBefore} pages committed.");
        return false;
    }

    VMImageInfo info = vm.GetImageInfo(GetInstallPath(name));

    if (info.Subsystem != VMSubsystem.WindowsConsole || info.IsDll || info.Bitness != (name.EndsWith("64", StringComparison.Ordinal) ? 64 : 32)) {
        Console.WriteLine($"FAIL {name}: wrong image info: {info}.");
        return false;
    }

    Console.WriteLine($"PASS {name} in a VMRunner: it ended alone.");
    return true;
}

// Waits until the runner stops, and checks the program exited with 0.
static bool WaitForExit(string name, Task running, VMProcess process) {
    try {
        if (!running.Wait(30_000)) {
            Console.WriteLine($"FAIL {name}: it's still running after 30 seconds.");
            return false;
        }
    } catch (AggregateException e) {
        Console.WriteLine($"FAIL {name}: the runner failed: {e.InnerException}");
        return false;
    }

    if (process.Failure is not null || process.UnhandledException is not null || process.ExitCode != 0) {
        Console.WriteLine($"FAIL {name}: exit code {process.ExitCode:X}; {process.Failure?.ToString() ?? process.UnhandledException?.ToString()} " +
            $"{(process.Console as TypingConsole)?.Text}");
        return false;
    }

    return true;
}

// DllHost.exe imports from TestDll.dll. Without it on the VM's disk, it must not start:
// STATUS_DLL_NOT_FOUND, with the missing DLL named.
static bool RunMissingDllTest(string name) {
    using SingleApplicationExecutor app = CreateApp(name, new CapturingConsole(1024), new VMDisk());
    app.Run(10_000);

    if (!app.Halted || app.ExitCode != 0xC0000135 || app.MissingImport is not VMMissingImport missing || !missing.IsDllMissing ||
        !missing.Dll.Equals("TestDll.dll", StringComparison.OrdinalIgnoreCase) || !missing.ImportedBy.Equals(name + ".exe", StringComparison.OrdinalIgnoreCase)) {
        Console.WriteLine($"FAIL {name}: without TestDll.dll, it should fail with STATUS_DLL_NOT_FOUND naming it, but exited with " +
            $"{app.ExitCode?.ToString("X") ?? "nothing"} ({app.MissingImport?.ToString() ?? "no missing import"}).");
        return false;
    }

    Console.WriteLine($"PASS {name} without its DLL: {missing}");
    return true;
}

// The program calls kernel32!DebugBreak within its first few instructions. Its
// managed implementation throws VMBreakpointException.
static bool RunDebugBreakTest(string name) {
    using SingleApplicationExecutor app = CreateApp(name, new CapturingConsole(1024), new VMDisk());

    try {
        ulong steps = app.Run(1000);

        Console.WriteLine(app.Halted
            ? $"FAIL {name}: the program exited after {steps} instructions without calling DebugBreak."
            : $"FAIL {name}: DebugBreak was not reached within {steps} instructions.");
        return false;
    } catch (VMBreakpointException e) {
        Console.WriteLine($"PASS {name}: {e.Message}");
        return true;
    }
}

// The program writes "Hello, world!\r\n" to standard output with WriteFile, then
// calls ExitProcess(0).
static bool RunHelloWorldTest(string name) {
    byte[] expected = Encoding.ASCII.GetBytes("Hello, world!\r\n");
    CapturingConsole console = new(4096);
    using SingleApplicationExecutor app = CreateApp(name, console, new VMDisk());

    ulong steps = app.Run(10_000);

    if (!app.Halted) {
        Console.WriteLine($"FAIL {name}: the program did not exit within {steps} instructions.");
        return false;
    }

    if (app.ExitCode != 0) {
        Console.WriteLine($"FAIL {name}: expected exit code 0, got {app.ExitCode?.ToString() ?? "none (returned from its entry point)"}.");
        return false;
    }

    if (!console.Output.AsSpan().SequenceEqual(expected)) {
        Console.WriteLine($"FAIL {name}: unexpected output: {BitConverter.ToString(console.Output)}");
        return false;
    }

    Console.WriteLine($"PASS {name}: correct output and exit code after {steps} instructions.");
    return true;
}

// The program makes a page read-only with VirtualProtect, then writes to it, with no
// exception handler. Like on Windows, that must crash the process: exit code
// 0xC0000005, a write (1) to exactly that address, from an instruction in the image.
static bool RunAccessViolationTest(string name) {
    using SingleApplicationExecutor app = CreateApp(name, new CapturingConsole(1024), new VMDisk());

    ulong steps = app.Run(10_000);
    VMExceptionInfo? exception = app.UnhandledException;

    if (exception is null) {
        Console.WriteLine(app.Halted
            ? $"FAIL {name}: the program exited with code {app.ExitCode?.ToString() ?? "none"} instead of crashing."
            : $"FAIL {name}: no crash within {steps} instructions.");
        return false;
    }

    bool expected = exception.Code == 0xC0000005
        && app.ExitCode == 0xC0000005
        && exception.Parameters.SequenceEqual(new ulong[] { 1, 0x00500010 })
        && app.IsInImage(exception.Address);

    Console.WriteLine(expected ? $"PASS {name}: crashed with {exception}." : $"FAIL {name}: unexpected crash: {exception}.");
    return expected;
}

// The program recurses without end. Its stack grows until it can't, which must crash
// the process with STATUS_STACK_OVERFLOW (0xC00000FD), a write fault, as on Windows.
static bool RunStackOverflowTest(string name) {
    using SingleApplicationExecutor app = CreateApp(name, new CapturingConsole(1024), new VMDisk());

    ulong steps = app.Run(20_000_000);
    VMExceptionInfo? exception = app.UnhandledException;

    if (exception is null) {
        Console.WriteLine(app.Halted
            ? $"FAIL {name}: the program exited with code {app.ExitCode?.ToString() ?? "none"} instead of overflowing its stack."
            : $"FAIL {name}: no stack overflow within {steps} instructions.");
        return false;
    }

    bool expected = exception.Code == 0xC00000FD
        && app.ExitCode == 0xC00000FD
        && exception.Parameters.Count == 2 && exception.Parameters[0] == 1
        && app.IsInImage(exception.Address);

    Console.WriteLine(expected ? $"PASS {name}: crashed with {exception} after {steps} instructions." : $"FAIL {name}: unexpected crash: {exception}.");
    return expected;
}

// The program installs a vectored handler and an unhandled exception filter, both of
// which print a FAIL line, then calls RaiseFailFastException. That must end the process
// at once with the exception it passed (0xC0000409 at 0x12345678, parameters 1 and 2),
// calling neither, and without returning.
static bool RunFailFastTest(string name) {
    CapturingConsole console = new(1024);
    using SingleApplicationExecutor app = CreateApp(name, console, new VMDisk());

    ulong steps = app.Run(100_000);
    VMExceptionInfo? exception = app.UnhandledException;

    if (exception is null) {
        Console.WriteLine(app.Halted
            ? $"FAIL {name}: the program exited with code {app.ExitCode?.ToString() ?? "none"} instead of failing fast."
            : $"FAIL {name}: no fail-fast within {steps} instructions.");
        return false;
    }

    bool expected = exception.Code == 0xC0000409
        && app.ExitCode == 0xC0000409
        && exception.Address == 0x12345678
        && exception.Parameters.SequenceEqual(new ulong[] { 1, 2 })
        && console.Output.Length == 0;

    Console.WriteLine(expected ? $"PASS {name}: failed fast with {exception}, calling no handler." : $"FAIL {name}: unexpected end: {exception}.");
    return expected;
}

// Runs a "check program": a test exe that prints "FAIL <check>" for each failed
// check, prints successLine if all passed, and exits with the number of failures.
// Afterwards the disk must hold just the files installed for it, and the quota
// accounting must agree. If expectedDebugOutput is given, the program must have sent
// exactly those messages to the debugger.
static bool RunCheckProgram(string name, string successLine, (string HostPath, string VMPath)[]? files = null, string? commandLine = null,
    string[]? expectedDebugOutput = null) {
    byte[] expected = Encoding.ASCII.GetBytes(successLine + "\r\n");
    CapturingConsole console = new(4096);
    VMDisk disk = new();

    foreach ((string HostPath, string VMPath) file in files ?? Array.Empty<(string, string)>()) {
        if (!File.Exists(file.HostPath)) {
            Console.WriteLine($"FAIL {name}: {file.HostPath} hasn't been built.");
            return false;
        }

        Install(disk, file.HostPath, file.VMPath);
    }

    using SingleApplicationExecutor app = CreateApp(name, console, disk, commandLine);
    UPath[] installed = disk.FileSystem.EnumerateFiles(UPath.Root, "*", SearchOption.AllDirectories).OrderBy(path => path.FullName).ToArray();
    long installedBytes = disk.UsedBytes;

    // At most a few hundred, however much the program sends.
    List<string> debugOutput = new();
    app.DebugOutput += message => {
        if (debugOutput.Count < 256)
            debugOutput.Add(message);
    };

    ulong steps;

    try {
        // Generous: unoptimized test code checks large buffers one byte at a time.
        steps = RunTraced(app, 20_000_000, name);
    } catch (VMAccessViolationException e) {
        Console.WriteLine($"FAIL {name}: {e.Message}");
        return false;
    }

    if (!app.Halted) {
        Console.WriteLine($"FAIL {name}: the program did not exit within {steps} instructions.");
        return false;
    }

    if (app.UnhandledException is VMExceptionInfo crash) {
        Console.WriteLine($"FAIL {name}: the program crashed with an unhandled {crash}.");
        return false;
    }

    if (app.ExitCode != 0) {
        Console.WriteLine($"FAIL {name}: {app.ExitCode?.ToString() ?? "unknown number of"} check(s) failed inside the VM (see above).");
        return false;
    }

    if (!console.Output.AsSpan().SequenceEqual(expected)) {
        Console.WriteLine($"FAIL {name}: unexpected output: {BitConverter.ToString(console.Output)}");
        return false;
    }

    if (expectedDebugOutput is not null && !debugOutput.SequenceEqual(expectedDebugOutput)) {
        Console.WriteLine($"FAIL {name}: unexpected debugger output: [{string.Join(", ", debugOutput.Select(m => $"\"{m}\""))}].");
        return false;
    }

    UPath[] remaining = disk.FileSystem.EnumerateFiles(UPath.Root, "*", SearchOption.AllDirectories).OrderBy(path => path.FullName).ToArray();
    long usedBefore = disk.UsedBytes;
    disk.RecalculateUsage();

    if (!remaining.SequenceEqual(installed) || usedBefore != installedBytes || disk.UsedBytes != installedBytes) {
        Console.WriteLine($"FAIL {name}: the disk doesn't hold just the installed files afterwards (files: {string.Join(", ", remaining)}; " +
            $"tracked usage: {usedBefore} bytes, actual: {disk.UsedBytes} bytes, installed: {installedBytes} bytes).");
        return false;
    }

    Console.WriteLine($"PASS {name}: all checks passed after {steps} instructions, and the disk holds just the installed files again.");
    return true;
}

// Where a test's exe is installed on its VM disk.
static string GetInstallPath(string name) => $@"C:\Tests\{name}.exe";

// Copies the test's exe from the host to C:\Tests on the VM disk, and creates the VM
// to run it from there.
static SingleApplicationExecutor CreateApp(string name, IVMConsole console, VMDisk disk, string? commandLine = null) {
    Install(disk, name + ".exe", GetInstallPath(name));
    return new SingleApplicationExecutor(Ram, disk, GetInstallPath(name), console, commandLine: commandLine);
}

// Copies a file from the host to a VM disk, creating its folders. This is the test
// harness preparing the disk; programs in the VM only ever see the copy.
static void Install(VMDisk disk, string hostPath, string vmPath) {
    // C:\Tests\HelloWorld.exe is stored as /C/Tests/HelloWorld.exe.
    UPath target = "/" + vmPath.Replace(":", string.Empty).Replace('\\', '/');
    disk.FileSystem.CreateDirectory(target.GetDirectory());
    disk.FileSystem.WriteAllBytes(target, File.ReadAllBytes(hostPath));
    disk.RecalculateUsage();
}

// The DLLs a test uses, and the VM folders they go into. The 64-bit ones are built
// into the x64 folder, since they have the same names as the 32-bit ones.
static (string HostPath, string VMPath)[] GetDlls(string name, params (string File, string VMFolder)[] dlls) {
    string folder = name.EndsWith("64", StringComparison.Ordinal) ? "x64" : ".";
    return dlls.Select(dll => (Path.Combine(folder, dll.File), dll.VMFolder + @"\" + dll.File)).ToArray();
}

// Runs like SingleApplicationExecutor.Run, but remembers the last instructions. If the
// program faults, or halts without calling ExitProcess, it prints how execution got
// there. A wild jump shows up as one of these: with NX enforced, jumping into memory
// that isn't executable faults right away.
static ulong RunTraced(SingleApplicationExecutor app, ulong maxSteps, string testName) {
    const int HistorySize = 32;
    ulong[] history = new ulong[HistorySize];
    ulong steps = 0;

    while (!app.Halted && steps < maxSteps) {
        history[steps % HistorySize] = app.InstructionPointer;

        try {
            app.Step();
        } catch (VMAccessViolationException e) {
            steps++; // Include the faulting instruction in the history.
            Console.WriteLine($"TRACE {testName}: {e.Message} Last instructions:");
            PrintHistory();
            throw;
        }

        steps++;
    }

    if (app.UnhandledException is VMExceptionInfo crash) {
        Console.WriteLine($"TRACE {testName}: unhandled {crash} after {steps} instructions. Last instructions:");
        PrintHistory();
    }

    // Halting without ExitProcess means the program returned from its entry point
    // or executed HLT; either way the last instructions show how it got there.
    if (app.Halted && app.ExitCode is null) {
        Console.WriteLine($"TRACE {testName}: halted without calling ExitProcess after {steps} instructions. Last instructions:");
        PrintHistory();
    }

    return steps;

    void PrintHistory() {
        for (ulong k = steps > HistorySize ? steps - HistorySize : 0; k < steps; k++) {
            ulong address = history[k % HistorySize];
            string text = app.IsImportThunk(address, out string? name) ? $"<call into {name}>" : app.Disassemble(address);
            Console.WriteLine($"  0x{address:X8}  {text}");
        }
    }
}

/// <summary>
/// Echoes guest output to the host console and records the first bytes of
/// standard output so a test can check them.
/// </summary>
internal sealed class CapturingConsole : IVMConsole {
    private readonly MemoryStream captured = new();
    private readonly int maxCapturedBytes;

    public CapturingConsole(int maxCapturedBytes) {
        this.maxCapturedBytes = maxCapturedBytes;
    }

    public byte[] Output => captured.ToArray();

    public void Write(VMStandardStream stream, ReadOnlySpan<byte> data) {
        using (Stream host = stream == VMStandardStream.Error ? Console.OpenStandardError() : Console.OpenStandardOutput())
            host.Write(data);

        // Keep at most maxCapturedBytes, however much the program writes.
        int room = maxCapturedBytes - (int)captured.Length;

        if (stream == VMStandardStream.Output && room > 0)
            captured.Write(data.Slice(0, Math.Min(room, data.Length)));
    }
}

/// <summary>
/// A console a test types in: records what the program writes, with the echo of what's typed.
/// </summary>
internal sealed class TypingConsole : IVMInteractiveConsole {
    private readonly MemoryStream shown = new();

    public TypingConsole() {
        Input = new VMConsoleInput(echo => Show(Encoding.UTF8.GetBytes(echo)));
    }

    public VMConsoleInput Input { get; }

    /// <summary>
    /// What a terminal would have been sent so far.
    /// </summary>
    public string Text {
        get {
            lock (shown)
                return Encoding.UTF8.GetString(shown.ToArray());
        }
    }

    public bool HasInput => Input.HasInput;

    public int Read(Span<byte> destination) => Input.Read(destination);

    public void Write(VMStandardStream stream, ReadOnlySpan<byte> data) => Show(data);

    private void Show(ReadOnlySpan<byte> data) {
        lock (shown)
            shown.Write(data);
    }
}
