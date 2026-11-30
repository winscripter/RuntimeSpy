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
using RuntimeSpy.VirtualMachine.Memory;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Zio;

int ram = 8 * 1024 * 1024;
string? exec = null;
string? vmExec = null;

// Everything in this folder is copied to the VM's C: drive, keeping its directory tree:
// ToCopy\Goobert\Goobert.exe becomes C:\Goobert\Goobert.exe.
string copyFolder = "ToCopy";
bool copyFolderGiven = false;

// --trace[=N]: keep the last N (300) API calls, and print them if the program fails.
// --trace-all: print every API call as it returns, to stderr.
int traceCount = 0;
bool traceAll = false;

// --stats: print how many instructions ran, how fast, and how well the decode cache did.
bool stats = false;

// --env=NAME=VALUE (any number): environment variables for the program, such as
// COREHOST_TRACE=1 for the .NET host's own log.
List<KeyValuePair<string, string>> extraVariables = new();

for (int i = 0; i < args.Length; i++) {
    string param = args[i];
    if (param.StartsWith("--ram=", StringComparison.InvariantCulture)) {
        if (!int.TryParse(param.Substring("--ram=".Length), out ram)) {
            Oops("The --ram= parameter must be an integer specifying number of bytes. (Limit: 2GB)");
        }
    } else if (param.StartsWith("--exec=", StringComparison.InvariantCulture)) {
        exec = param.Substring("--exec=".Length);
    } else if (param.StartsWith("--vmexec=", StringComparison.InvariantCulture)) {
        vmExec = param.Substring("--vmexec=".Length);
    } else if (param.StartsWith("--copy=", StringComparison.InvariantCulture)) {
        copyFolder = param.Substring("--copy=".Length);
        copyFolderGiven = true;
    } else if (param.StartsWith("--env=", StringComparison.InvariantCulture)) {
        string variable = param.Substring("--env=".Length);
        int equals = variable.IndexOf('=', 1);

        if (equals < 0) {
            Oops("The --env= parameter must be NAME=VALUE.");
        }

        extraVariables.Add(new KeyValuePair<string, string>(variable.Substring(0, equals), variable.Substring(equals + 1)));
    } else if (param == "--stats") {
        stats = true;
    } else if (param == "--trace-all") {
        traceAll = true;
    } else if (param == "--trace") {
        traceCount = 300;
    } else if (param.StartsWith("--trace=", StringComparison.InvariantCulture)) {
        if (!int.TryParse(param.Substring("--trace=".Length), out traceCount) || traceCount <= 0) {
            Oops("The --trace= parameter must be a positive number of API calls to keep.");
        }
    }
}

if (exec == null && vmExec == null) {
    Oops("Specify --exec=<pathToExeFile> to provide the exe you'd like to launch, or --vmexec=<C:\\path\\in\\the\\VM.exe> to launch one copied from the ToCopy folder.");
    return;
}

if (exec != null && vmExec != null) {
    Oops("Specify either --exec= or --vmexec=, not both.");
}

if (copyFolderGiven && !Directory.Exists(copyFolder)) {
    Oops("The folder to copy (--copy=) does not exist.");
}

if (exec != null) {
    if (!File.Exists(exec)) {
        Oops("The executable you provided does not exist.");
    }

    FileInfo fi = new(exec);
    if (fi.Length > 1_048_576) {
        Console.WriteLine("Do you want to launch this program?");
        Console.WriteLine($"It's over {(float)fi.Length / 1_024_576}MB in size, and");
        Console.WriteLine("the program will use just as much physical RAM as the exe file size.");
        Console.WriteLine();
        char cho;
        while (true) {
            Console.Write("Press Y for Yes, N for No: ");
            cho = Console.ReadKey().KeyChar;
            cho = char.ToLower(cho);
            if (cho == 'n') {
                Environment.Exit(0);
            }
            if (cho == 'y') {
                break;
            }
        }
    }
}

// The disk fits what's copied, with the default quota's room on top for the program's own files.
bool copying = Directory.Exists(copyFolder);
long copyBytes = copying
    ? Directory.EnumerateFiles(copyFolder, "*", SearchOption.AllDirectories).Sum(f => VMDisk.GetChargedBytes(new FileInfo(f).Length))
    : 0;
long execBytes = exec != null ? VMDisk.GetChargedBytes(new FileInfo(exec).Length) : 0;

VMDisk vmd = new(copyBytes + execBytes + VMDisk.DefaultQuotaBytes);
vmd.FileSystem.CreateDirectory("/C");

if (copying) {
    CopyIntoVM(vmd.FileSystem, copyFolder);
}

string exePath;

if (exec != null) {
    string name = Path.GetFileName(exec);
    vmd.FileSystem.WriteAllBytes("/C/" + name, File.ReadAllBytes(exec));
    exePath = "C:\\" + name;
} else {
    exePath = vmExec!;

    if (!exePath.StartsWith("C:\\", StringComparison.OrdinalIgnoreCase) ||
        !vmd.FileSystem.FileExists("/C/" + exePath.Substring(3).Replace('\\', '/'))) {
        Oops($"{exePath} isn't on the VM's disk. Give its full path on the VM's C: drive, with the same casing as in the {copyFolder} folder.");
    }
}

vmd.RecalculateUsage();

VMEnvironment environment = new();
environment.TrySetVariable("ProgramFiles", @"C:\Program Files");

// Where the .NET host looks for hostfxr, before the registry (which the VM doesn't have yet).
if (vmd.FileSystem.DirectoryExists("/C/Program Files/dotnet")) {
    environment.TrySetVariable("DOTNET_ROOT", @"C:\Program Files\dotnet");
}

foreach (KeyValuePair<string, string> variable in extraVariables) {
    if (!environment.TrySetVariable(variable.Key, variable.Value)) {
        Oops($"The environment variable {variable.Key} isn't valid.");
    }
}

using SingleApplicationExecutor app = new(
    ram,
    vmd,
    exePath,
    new DefaultVMConsole(),
    environment,
    new DllLoadSafetyCheck());

Queue<VMApiCall> trace = new();

// The calls before the program's first debug output: programs (the .NET host among them)
// report failures there, so these lead up to the failure, not to the exit after it.
VMApiCall[]? traceAtFirstDebugOutput = null;

// The VM's own notes on why something failed, such as an exception unwind.
app.Diagnostic += message => Console.Error.WriteLine("[vm] " + message);

// What the program sends to the debugger (OutputDebugString), such as why it gave up.
app.DebugOutput += message => {
    traceAtFirstDebugOutput ??= trace.ToArray();
    Console.Error.WriteLine("[debug output] " + message.TrimEnd('\r', '\n'));
};

if (traceAll || traceCount > 0) {
    app.ApiCalled += call => {
        if (traceAll) {
            Console.Error.WriteLine(call);
            return;
        }

        if (trace.Count == traceCount) {
            trace.Dequeue();
        }

        trace.Enqueue(call);
    };
}

// Prints the API calls kept for --trace, the last one last: those before the first debug
// output if there was any, as well as the last ones.
void PrintTrace() {
    if (traceAtFirstDebugOutput is { Length: > 0 }) {
        Console.Error.WriteLine();
        Console.Error.WriteLine($"The {traceAtFirstDebugOutput.Length} API calls before the first debug output:");

        foreach (VMApiCall call in traceAtFirstDebugOutput) {
            Console.Error.WriteLine("  " + call);
        }
    }

    if (trace.Count == 0) {
        return;
    }

    Console.Error.WriteLine();
    Console.Error.WriteLine($"The last {trace.Count} API calls:");

    foreach (VMApiCall call in trace) {
        Console.Error.WriteLine("  " + call);
    }
}

System.Diagnostics.Stopwatch runTime = System.Diagnostics.Stopwatch.StartNew();

// Prints --stats, to stderr.
void PrintStats() {
    if (!stats) {
        return;
    }

    double seconds = runTime.Elapsed.TotalSeconds;
    ulong instructions = app.InstructionsRetired;
    ulong misses = app.DecodeCacheMisses;
    double hitRate = instructions == 0 ? 0 : 100.0 * (1.0 - ((double)misses / instructions));

    Console.Error.WriteLine();
    Console.Error.WriteLine($"[stats] {instructions:N0} instructions in {seconds:F2} s: {instructions / Math.Max(seconds, 1e-9) / 1e6:F2} million per second");
    Console.Error.WriteLine($"[stats] Decode cache: {misses:N0} misses, {hitRate:F2}% hits; {app.DecodeCacheStaleMisses:N0} of the misses were stale entries (code pages written to)");
}

while (!app.Halted) {
    try {
        app.Step();
    } catch (VMAccessViolationException) {
        PrintStats();
        PrintTrace();
        Console.WriteLine("FATAL: Access Violation Exception");
        Environment.Exit(1);
    } catch (VMBreakpointException) {
        PrintTrace();
        Console.WriteLine("FATAL: The program executed a debugger breakpoint.");
        Console.WriteLine("It is speculated that something might've gone haywire.");
        Environment.Exit(1);
    } catch (VMProcessCreationException) {
        PrintTrace();
        Console.WriteLine("FATAL: Application tried to start a process, but this environment is single-process only.");
        Environment.Exit(1);
    } catch (Exception) {
        // Such as a function the VM doesn't implement yet: what led there helps too.
        PrintTrace();
        throw;
    }
}

PrintStats();

if (app.ExitCode != 0) {
    PrintTrace();
}

Console.WriteLine("App exited with exit code: " + app.ExitCode);

static void Oops(string error) {
    Console.WriteLine("There was a problem:");
    Console.WriteLine(error);
    Environment.Exit(1);
}

// Copies a host folder's files and directories to the VM's C: drive, streaming each file.
static void CopyIntoVM(IFileSystem fs, string hostFolder) {
    string root = Path.GetFullPath(hostFolder);

    foreach (string directory in Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories)) {
        fs.CreateDirectory(ToVMPath(root, directory));
    }

    foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)) {
        using FileStream source = File.OpenRead(file);
        using Stream target = fs.CreateFile(ToVMPath(root, file));
        source.CopyTo(target);
    }
}

static UPath ToVMPath(string root, string hostPath) {
    return "/C/" + Path.GetRelativePath(root, hostPath).Replace(Path.DirectorySeparatorChar, '/');
}
