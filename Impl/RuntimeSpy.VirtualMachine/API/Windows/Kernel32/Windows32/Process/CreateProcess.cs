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

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // Starting processes. Every process runs in the same VM, from the VM's disk, sharing
    // its clock, its physical memory and the namespaces of named objects and
    // pipes; each has its own address space, handles and environment.
    //
    // A process shares its creator's console, and gets its standard handles, or with STARTF_USESTDHANDLES and
    // bInheritHandles, the creator's handles STARTUPINFO names. Other handles aren't
    // inherited. In a VM that runs one program only (SingleApplicationExecutor),
    // CreateProcess throws VMProcessCreationException out of the VM instead.
    public partial class WindowsMethods {
        // dwCreationFlags.
        private const uint DEBUG_PROCESS = 0x00000001;
        private const uint DEBUG_ONLY_THIS_PROCESS = 0x00000002;
        private const uint CREATE_UNICODE_ENVIRONMENT = 0x00000400;

        /// <summary>
        /// STARTUPINFO.dwFlags: hStdInput, hStdOutput and hStdError are the new process's
        /// standard handles.
        /// </summary>
        private const uint STARTF_USESTDHANDLES = 0x00000100;

        private const uint ERROR_BAD_ENVIRONMENT = 10;
        private const uint ERROR_BAD_EXE_FORMAT = 193;
        private const uint ERROR_DIRECTORY = 267;

        /// <summary>
        /// The longest command line, as on Windows.
        /// </summary>
        private const int MaxCommandLineChars = 32767;

        /// <summary>
        /// Starts a process running an executable on the VM's disk.
        /// </summary>
        /// <param name="lpApplicationName">The executable's path (relative paths are to the current directory, and no extension is added), or NULL to take it from the command line.</param>
        /// <param name="lpCommandLine">
        /// The command line, or NULL for the application name. Without an application name,
        /// its first word (quoted if it has spaces) names the executable: ".exe" is added if
        /// it has no extension, and a name without a path is searched for in the creator's
        /// executable's directory, the current directory, C:\Windows\System32, C:\Windows,
        /// then the directories in PATH.
        /// </param>
        /// <param name="lpProcessAttributes">Ignored: the VM has no security.</param>
        /// <param name="lpThreadAttributes">Ignored: the VM has no security.</param>
        /// <param name="bInheritHandles">Whether the standard handles STARTUPINFO names are passed on.</param>
        /// <param name="dwCreationFlags">CREATE_SUSPENDED and CREATE_UNICODE_ENVIRONMENT are used; DEBUG_PROCESS isn't supported; the rest (consoles, priorities) are ignored.</param>
        /// <param name="lpEnvironment">The new process's environment block (ANSI unless CREATE_UNICODE_ENVIRONMENT), or NULL for a copy of the creator's.</param>
        /// <param name="lpCurrentDirectory">The new process's current directory, or NULL for the creator's.</param>
        /// <param name="lpStartupInfo">A STARTUPINFOW; with STARTF_USESTDHANDLES (and bInheritHandles), its standard handles.</param>
        /// <param name="lpProcessInformation">Receives the PROCESS_INFORMATION: handles to the process and its main thread, with full access, and their IDs.</param>
        /// <returns>
        /// Whether it started. A DLL the executable needs that's missing or fails makes the
        /// new process exit with an NTSTATUS, as on Windows; CreateProcess still succeeds.
        /// Errors: ERROR_FILE_NOT_FOUND, ERROR_PATH_NOT_FOUND, ERROR_BAD_EXE_FORMAT,
        /// ERROR_ACCESS_DENIED (the VM's safety check refused the file), ERROR_DIRECTORY,
        /// ERROR_BAD_ENVIRONMENT, ERROR_NOT_SUPPORTED, ERROR_NOT_ENOUGH_MEMORY (also with too
        /// many processes), ERROR_TOO_MANY_OPEN_FILES, ERROR_INVALID_PARAMETER, ERROR_NOACCESS.
        /// </returns>
        /// <exception cref="VMProcessCreationException">The VM runs one program only.</exception>
        public bool CreateProcessW(ulong lpApplicationName, ulong lpCommandLine, ulong lpProcessAttributes, ulong lpThreadAttributes, bool bInheritHandles,
            uint dwCreationFlags, ulong lpEnvironment, ulong lpCurrentDirectory, ulong lpStartupInfo, ulong lpProcessInformation) {
            return CreateProcessCore(lpApplicationName, lpCommandLine, bInheritHandles, dwCreationFlags, lpEnvironment, lpCurrentDirectory, lpStartupInfo,
                lpProcessInformation, ansi: false);
        }

        /// <inheritdoc cref="CreateProcessW"/>
        /// <param name="lpApplicationName">The executable's path in the ANSI code page, or NULL.</param>
        /// <param name="lpCommandLine">The command line in the ANSI code page, or NULL.</param>
        /// <param name="lpProcessAttributes">Ignored: the VM has no security.</param>
        /// <param name="lpThreadAttributes">Ignored: the VM has no security.</param>
        /// <param name="bInheritHandles">Whether the standard handles STARTUPINFO names are passed on.</param>
        /// <param name="dwCreationFlags">CREATE_SUSPENDED and CREATE_UNICODE_ENVIRONMENT are used.</param>
        /// <param name="lpEnvironment">The environment block, or NULL.</param>
        /// <param name="lpCurrentDirectory">The current directory in the ANSI code page, or NULL.</param>
        /// <param name="lpStartupInfo">A STARTUPINFOA, laid out as STARTUPINFOW.</param>
        /// <param name="lpProcessInformation">Receives the PROCESS_INFORMATION.</param>
        public bool CreateProcessA(ulong lpApplicationName, ulong lpCommandLine, ulong lpProcessAttributes, ulong lpThreadAttributes, bool bInheritHandles,
            uint dwCreationFlags, ulong lpEnvironment, ulong lpCurrentDirectory, ulong lpStartupInfo, ulong lpProcessInformation) {
            return CreateProcessCore(lpApplicationName, lpCommandLine, bInheritHandles, dwCreationFlags, lpEnvironment, lpCurrentDirectory, lpStartupInfo,
                lpProcessInformation, ansi: true);
        }

        private bool CreateProcessCore(ulong lpApplicationName, ulong lpCommandLine, bool inheritHandles, uint flags, ulong lpEnvironment,
            ulong lpCurrentDirectory, ulong lpStartupInfo, ulong lpProcessInformation, bool ansi) {
            if ((flags & (DEBUG_PROCESS | DEBUG_ONLY_THIS_PROCESS)) != 0) {
                SetLastError(ERROR_NOT_SUPPORTED);
                return false;
            }

            if ((lpApplicationName == 0 && lpCommandLine == 0) || lpStartupInfo == 0 || lpProcessInformation == 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            if (!TryReadOptionalString(lpApplicationName, MaxPathChars, ansi, out string? applicationName) ||
                !TryReadOptionalString(lpCommandLine, MaxCommandLineChars, ansi, out string? commandLine) ||
                !TryReadOptionalString(lpCurrentDirectory, MaxPathChars, ansi, out string? directory))
                return false;

            string newDirectory = currentDirectory;

            if (directory is not null) {
                uint pathError = TryGetFullPath(directory, out newDirectory);

                if (pathError != ERROR_SUCCESS || !disk.TryResolve(newDirectory, out DiskPath resolved) || !resolved.IsDirectory) {
                    SetLastError(ERROR_DIRECTORY);
                    return false;
                }
            }

            uint error = TryFindProgram(applicationName, commandLine ?? string.Empty, out string imagePath);

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                return false;
            }

            IReadOnlyList<KeyValuePair<string, string>> variables;

            if (lpEnvironment == 0) {
                variables = environment.GetVariables();
            } else {
                error = TryReadEnvironmentBlock(lpEnvironment, (flags & CREATE_UNICODE_ENVIRONMENT) != 0, out variables);

                if (error != ERROR_SUCCESS) {
                    SetLastError(error);
                    return false;
                }
            }

            ProcessLaunch launch = new(imagePath, commandLine ?? applicationName!, newDirectory, variables) {
                Suspended = (flags & CREATE_SUSPENDED) != 0,
                Console = console,
            };

            // STARTUPINFO: dwFlags, then the standard handles at its end.
            ulong startupFlags = lpStartupInfo + (pointerSize == 4 ? 44UL : 60UL);
            ulong standardHandles = lpStartupInfo + (pointerSize == 4 ? 56UL : 80UL);

            if (!memory.TryReadUInt32(startupFlags, out uint startupInfoFlags)) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            if ((startupInfoFlags & STARTF_USESTDHANDLES) != 0 && inheritHandles) {
                launch.UseStandardHandles = true;
                launch.StandardInput = ResolveStandardHandle(standardHandles);
                launch.StandardOutput = ResolveStandardHandle(standardHandles + (ulong)pointerSize);
                launch.StandardError = ResolveStandardHandle(standardHandles + (2 * (ulong)pointerSize));
            }

            // Checked before starting it: a process that runs can't be taken back.
            if (!memory.TryGetRange(lpProcessInformation, (ulong)(2 * pointerSize) + 8, MemoryAccessKind.Write, out _)) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            if (handles.Count > HandleTable.MaxHandles - 2) {
                SetLastError(ERROR_TOO_MANY_OPEN_FILES);
                return false;
            }

            if (Namespace.Launcher is null) {
                SetLastError(ERROR_NOT_SUPPORTED);
                return false;
            }

            error = Namespace.Launcher.TryStartProcess(launch, out ProcessObject? process, out ThreadObject? mainThread);

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                return false;
            }

            process!.AddReference();
            handles.TryAdd(process, HandleAccess.All, out ulong processHandle);
            mainThread!.AddReference();
            handles.TryAdd(mainThread, HandleAccess.All, out ulong threadHandle);

            memory.TryWritePointer(lpProcessInformation, processHandle, pointerSize);
            memory.TryWritePointer(lpProcessInformation + (ulong)pointerSize, threadHandle, pointerSize);
            memory.TryWriteUInt32(lpProcessInformation + (2 * (ulong)pointerSize), process.Id);
            memory.TryWriteUInt32(lpProcessInformation + (2 * (ulong)pointerSize) + 4, mainThread.Id);
            SetLastError(ERROR_SUCCESS);
            return true;
        }

        /// <summary>
        /// Finds the executable CreateProcess is to start.
        /// </summary>
        /// <param name="applicationName">lpApplicationName, or null.</param>
        /// <param name="commandLine">The command line, whose first word names it if there's no application name.</param>
        /// <param name="imagePath">Its full path, or empty.</param>
        /// <returns>ERROR_SUCCESS, ERROR_FILE_NOT_FOUND, or a path error.</returns>
        private uint TryFindProgram(string? applicationName, string commandLine, out string imagePath) {
            imagePath = string.Empty;

            if (applicationName is not null) {
                uint error = TryGetFullPath(applicationName, out imagePath);
                return error != ERROR_SUCCESS ? error : IsFile(imagePath) ? ERROR_SUCCESS : ERROR_FILE_NOT_FOUND;
            }

            string name = GetFirstWord(commandLine);

            if (name.Length == 0)
                return ERROR_FILE_NOT_FOUND;

            if (Win32Path.GetFileName(name).IndexOf('.') < 0)
                name += ".exe";

            // A name with a path isn't searched for.
            if (name.IndexOfAny(new[] { '\\', '/', ':' }) >= 0) {
                uint error = TryGetFullPath(name, out imagePath);
                return error != ERROR_SUCCESS ? error : IsFile(imagePath) ? ERROR_SUCCESS : ERROR_FILE_NOT_FOUND;
            }

            List<string> directories = new();

            if (modules.TryGetModuleFileName(0, out string? exePath) && exePath is not null)
                directories.Add(exePath.Substring(0, exePath.LastIndexOf('\\') + 1));

            directories.Add(currentDirectory);
            directories.Add(@"C:\Windows\System32\");
            directories.Add(@"C:\Windows\");

            if (environment.TryGetVariable("PATH", out string? path) && path is not null) {
                foreach (string entry in path.Split(';')) {
                    if (entry.Length > 0)
                        directories.Add(entry.EndsWith('\\') ? entry : entry + "\\");
                }
            }

            foreach (string directory in directories) {
                if (Win32Path.TryGetFullPath(directory + name, currentDirectory, out string candidate) == Win32Path.ERROR_SUCCESS && IsFile(candidate)) {
                    imagePath = candidate;
                    return ERROR_SUCCESS;
                }
            }

            return ERROR_FILE_NOT_FOUND;
        }

        /// <summary>
        /// The first word of a command line: up to the closing quote if it starts with one,
        /// otherwise up to the first space or tab.
        /// </summary>
        private static string GetFirstWord(string commandLine) {
            string line = commandLine.TrimStart(' ', '\t');

            if (line.StartsWith('"')) {
                int end = line.IndexOf('"', 1);
                return end < 0 ? line.Substring(1) : line.Substring(1, end - 1);
            }

            int space = line.IndexOfAny(new[] { ' ', '\t' });
            return space < 0 ? line : line.Substring(0, space);
        }

        /// <summary>
        /// Whether a full path names a file (not a directory) on the VM's disk.
        /// </summary>
        private bool IsFile(string fullPath) => disk.TryResolve(fullPath, out DiskPath target) && target.Exists && !target.IsDirectory;

        /// <summary>
        /// Reads an environment block: "name=value" strings, each NUL-terminated, ending with
        /// an empty one.
        /// </summary>
        /// <param name="block">The block.</param>
        /// <param name="unicode">Whether it's UTF-16 rather than the ANSI code page.</param>
        /// <param name="variables">The variables, or empty.</param>
        /// <returns>ERROR_SUCCESS, ERROR_NOACCESS, or ERROR_BAD_ENVIRONMENT if it's longer than an environment can be.</returns>
        private uint TryReadEnvironmentBlock(ulong block, bool unicode, out IReadOnlyList<KeyValuePair<string, string>> variables) {
            List<KeyValuePair<string, string>> read = new();
            variables = read;
            long total = 0;
            ulong address = block;

            while (true) {
                GuestStringStatus status = unicode
                    ? memory.TryReadWideString(address, VMEnvironment.MaxTotalChars, out string? entry)
                    : memory.TryReadAnsiString(address, VMEnvironment.MaxTotalChars, out entry);

                if (status != GuestStringStatus.Ok)
                    return status == GuestStringStatus.TooLong ? ERROR_BAD_ENVIRONMENT : ERROR_NOACCESS;

                if (entry!.Length == 0)
                    return ERROR_SUCCESS;

                total += entry.Length + 1;

                if (total > VMEnvironment.MaxTotalChars)
                    return ERROR_BAD_ENVIRONMENT;

                // A name can start with '=' (Windows' per-drive variables).
                int equals = entry.IndexOf('=', 1);

                if (equals > 0)
                    read.Add(new KeyValuePair<string, string>(entry.Substring(0, equals), entry.Substring(equals + 1)));

                address += (ulong)(entry.Length + 1) * (unicode ? 2UL : 1UL);
            }
        }

        /// <summary>
        /// The object a standard handle in STARTUPINFO refers to, for the new process; none
        /// for NULL or a handle that isn't valid.
        /// </summary>
        private (KernelObject? Object, HandleAccess Access) ResolveStandardHandle(ulong field) {
            ulong handle;

            if (pointerSize == 4) {
                if (!memory.TryReadUInt32(field, out uint narrow))
                    return (null, HandleAccess.None);

                handle = narrow;
            } else if (!memory.TryReadUInt64(field, out handle)) {
                return (null, HandleAccess.None);
            }

            return handles.TryGet(handle, out KernelObject? obj, out HandleAccess access) ? (obj, access) : (null, HandleAccess.None);
        }

        /// <summary>
        /// Reads a string argument that may be NULL. Sets the last error on failure.
        /// </summary>
        private bool TryReadOptionalString(ulong address, int maxChars, bool ansi, out string? value) {
            value = null;

            if (address == 0)
                return true;

            GuestStringStatus status = ansi ? memory.TryReadAnsiString(address, maxChars, out value) : memory.TryReadWideString(address, maxChars, out value);

            if (status != GuestStringStatus.Ok) {
                SetLastError(GetStringReadError(status));
                return false;
            }

            return true;
        }
    }
}
