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
using RuntimeSpy.VirtualMachine.Memory;
using RuntimeSpy.VirtualMachine.Threading;
using RuntimeSpy.VirtualMachine.X86;
using System.Buffers.Binary;
using Zio;

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// A module of the process: the executable, a DLL, or an emulated system DLL.
    /// </summary>
    internal sealed class LoadedModule {
        public LoadedModule(string name, string path, ulong imageBase, ulong size, ulong entryPoint, bool isDll, bool isEmulated, ExportDirectory? exports,
            TlsDirectory? tls = null) {
            Name = name;
            Path = path;
            Base = imageBase;
            Size = size;
            EntryPoint = entryPoint;
            IsDll = isDll;
            IsEmulated = isEmulated;
            Exports = exports;
            Tls = tls;
        }

        /// <summary>
        /// The image's TLS directory, or null if it has no static TLS.
        /// </summary>
        public TlsDirectory? Tls { get; }

        /// <summary>
        /// The image's static TLS index, or -1 if it has none (yet).
        /// </summary>
        public int TlsIndex { get; set; } = -1;

        /// <summary>
        /// The file name, such as <c>TestDll.dll</c>.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// The full path inside the VM it was loaded from.
        /// </summary>
        public string Path { get; }

        /// <summary>
        /// The base address, which is also the module's handle.
        /// </summary>
        public ulong Base { get; }

        public ulong Size { get; }

        /// <summary>
        /// The entry point (DllMain for a DLL), or 0.
        /// </summary>
        public ulong EntryPoint { get; }

        public bool IsDll { get; }

        /// <summary>
        /// Whether this is a system DLL the VM implements in managed code (kernel32.dll):
        /// its exports are thunks.
        /// </summary>
        public bool IsEmulated { get; }

        public ExportDirectory? Exports { get; }

        public int References { get; set; }

        /// <summary>
        /// Whether the module can never be unloaded.
        /// </summary>
        public bool Pinned { get; set; }

        /// <summary>
        /// Whether its TLS callbacks and DllMain have been called with DLL_PROCESS_ATTACH
        /// (or queued to be).
        /// </summary>
        public bool Initialized { get; set; }

        /// <summary>
        /// Whether DisableThreadLibraryCalls turned off its DLL_THREAD_ATTACH and
        /// DLL_THREAD_DETACH notifications, TLS callbacks included.
        /// </summary>
        public bool ThreadCallsDisabled { get; set; }

        /// <summary>
        /// The modules it imports from; it holds one reference to each.
        /// </summary>
        public List<LoadedModule> Dependencies { get; } = new();
    }

    /// <summary>
    /// The loader: maps executables and DLLs from the VM's disk, binds their imports,
    /// runs their DllMains and unloads them.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Only the VM's own disk and environment are consulted. A DLL is searched for, as
    /// Windows does in safe search mode, in: the loaded modules, the executable's
    /// directory, C:\Windows\System32, C:\Windows, the current directory, then each
    /// directory in the VM's PATH. A name without an extension gets ".dll".
    /// </para>
    /// <para>
    /// kernel32.dll, the C runtime (ucrtbase.dll, msvcrt.dll) and the API sets
    /// (api-ms-win-core-*, api-ms-win-crt-*) are emulated (see <see cref="EmulatedLibraries"/>):
    /// each is a pseudo-module whose exports are thunks to the managed implementations, so
    /// imports from it and GetProcAddress on it work like for any other DLL.
    /// </para>
    /// <para>
    /// When the executable can't start because a DLL it imports from is missing, or doesn't
    /// export what it imports, <see cref="LastMissingImport"/> says which.
    /// </para>
    /// <para>
    /// DllMains are guest code, so they run through the <see cref="GuestCallQueue"/> once
    /// the API call that loaded or freed the DLLs returns (or before the entry point, for
    /// the DLLs an executable imports). If one fails, the load is undone, as on Windows.
    /// </para>
    /// <para>
    /// An image with a TLS directory gets its static TLS when it's mapped, and its TLS
    /// callbacks run right before its DllMain, on attach and on detach, as on Windows.
    /// The executable's run after every DLL's, right before its entry point.
    /// </para>
    /// <para>
    /// Threads notify the initialized DLLs as in ntdll: when one starts, each gets
    /// DLL_THREAD_ATTACH in the order they were initialized; when one exits, each gets
    /// DLL_THREAD_DETACH in the reverse order; the executable's TLS callbacks come last
    /// both times. ExitProcess sends DLL_PROCESS_DETACH the same way as a thread's exit,
    /// with lpReserved non-NULL.
    /// </para>
    /// <para>
    /// Not supported yet: delay-load imports, forwarders to DLLs that aren't loaded yet,
    /// and loading as a data file.
    /// </para>
    /// </remarks>
    internal sealed class ModuleManager : IVMModuleService {
        // Win32 error codes (winerror.h).
        public const uint ERROR_SUCCESS = 0;
        public const uint ERROR_NOT_ENOUGH_MEMORY = 8;
        public const uint ERROR_MOD_NOT_FOUND = 126;
        public const uint ERROR_PROC_NOT_FOUND = 127;
        public const uint ERROR_BAD_EXE_FORMAT = 193;
        public const uint ERROR_DLL_INIT_FAILED = 1114;

        // NTSTATUS codes a process that can't start exits with.
        public const uint STATUS_DLL_NOT_FOUND = 0xC0000135;
        public const uint STATUS_ENTRYPOINT_NOT_FOUND = 0xC0000139;
        public const uint STATUS_INVALID_IMAGE_FORMAT = 0xC000007B;
        public const uint STATUS_NO_MEMORY = 0xC0000017;
        public const uint STATUS_DLL_INIT_FAILED = 0xC0000142;

        private const ulong DLL_PROCESS_DETACH = 0;
        private const ulong DLL_PROCESS_ATTACH = 1;
        private const ulong DLL_THREAD_ATTACH = 2;
        private const ulong DLL_THREAD_DETACH = 3;

        public const int MaxModules = 1024;
        private const int MaxLoadDepth = 64;
        private const int MaxForwarderDepth = 8;

        /// <summary>
        /// Most TLS callbacks run for one image; the array is guest data.
        /// </summary>
        private const int MaxTlsCallbacks = 256;

        private const string SystemDirectory = @"C:\Windows\System32\";
        private const string WindowsDirectory = @"C:\Windows\";

        private readonly VirtualMemory space;
        private readonly Cpu cpu;
        private readonly VMDisk disk;
        private readonly IVMEnvironment environment;
        private readonly IVMDllLoadSafetyCheck safetyCheck;
        private readonly ThunkTable thunks;
        private readonly GuestCallQueue calls;
        private readonly ThreadLocalStorage tls;
        private readonly int bitness;
        private readonly Func<string, string, bool> isEmulatedFunction;
        private readonly Action<uint> setLastError;
        private readonly Action<uint> terminate;
        private readonly List<LoadedModule> modules = new();

        /// <summary>
        /// The modules whose DLL_PROCESS_ATTACH has run (or is queued), in that order.
        /// </summary>
        private readonly List<LoadedModule> initializationOrder = new();

        private List<GuestCall>? pendingCalls;
        private Action<bool>? pendingCompletion;

        /// <summary>
        /// Creates the loader for a process.
        /// </summary>
        /// <param name="space">The program's address space.</param>
        /// <param name="cpu">The CPU, whose return value register a failed load clears.</param>
        /// <param name="disk">The VM's disk, the only place files are loaded from.</param>
        /// <param name="environment">The VM's environment, for PATH.</param>
        /// <param name="safetyCheck">Decides whether a file may be read and loaded.</param>
        /// <param name="thunks">The process's thunks, for emulated DLLs.</param>
        /// <param name="calls">Runs DllMains and TLS callbacks.</param>
        /// <param name="tls">Gives images their static TLS.</param>
        /// <param name="bitness">The program's bitness: 32 or 64. DLLs must match it.</param>
        /// <param name="isEmulatedFunction">Whether an emulated DLL (its file name) exports an implemented function (its name), for GetProcAddress.</param>
        /// <param name="setLastError">Sets the program's last error, for loads that fail in DllMain.</param>
        /// <param name="terminate">Ends the process with a status, for an executable whose DLLs fail to start.</param>
        public ModuleManager(VirtualMemory space, Cpu cpu, VMDisk disk, IVMEnvironment environment, IVMDllLoadSafetyCheck safetyCheck,
            ThunkTable thunks, GuestCallQueue calls, ThreadLocalStorage tls, int bitness, Func<string, string, bool> isEmulatedFunction,
            Action<uint> setLastError, Action<uint> terminate) {
            this.space = space;
            this.cpu = cpu;
            this.disk = disk;
            this.environment = environment;
            this.safetyCheck = safetyCheck;
            this.thunks = thunks;
            this.calls = calls;
            this.tls = tls;
            this.bitness = bitness;
            this.isEmulatedFunction = isEmulatedFunction;
            this.setLastError = setLastError;
            this.terminate = terminate;
        }

        /// <summary>
        /// The executable, once adopted.
        /// </summary>
        public LoadedModule? MainModule { get; private set; }

        /// <summary>
        /// The import the last load (of the executable's DLLs, or LoadLibrary's) couldn't
        /// resolve, or null if it didn't fail that way: the deepest one, in the DLL that
        /// needed it.
        /// </summary>
        public VMMissingImport? LastMissingImport { get; private set; }

        /// <summary>
        /// Reads an executable or DLL from the VM's disk and parses it, after asking the
        /// safety check.
        /// </summary>
        /// <param name="disk">The VM's disk.</param>
        /// <param name="safetyCheck">Decides whether the file may be read.</param>
        /// <param name="fullPath">The file's normalized full path inside the VM.</param>
        /// <param name="pe">The parsed image, or null.</param>
        /// <returns>ERROR_SUCCESS, ERROR_MOD_NOT_FOUND, ERROR_NOT_ENOUGH_MEMORY (refused by the safety check) or ERROR_BAD_EXE_FORMAT.</returns>
        public static uint TryReadImage(VMDisk disk, IVMDllLoadSafetyCheck safetyCheck, string fullPath, out PeFile? pe) {
            pe = null;

            if (!disk.TryResolve(fullPath, out DiskPath target) || !target.Exists || target.IsDirectory)
                return ERROR_MOD_NOT_FOUND;

            long size = disk.FileSystem.GetFileLength(target.Path);

            if (!safetyCheck.IsSafeToLoad(fullPath, size))
                return ERROR_NOT_ENOUGH_MEMORY;

            try {
                PeFile parsed = new(disk.FileSystem.ReadAllBytes(target.Path));

                if (parsed.ImageNtHeaders is null)
                    return ERROR_BAD_EXE_FORMAT;

                PeImageLoader.GetBitness(parsed);
                pe = parsed;
                return ERROR_SUCCESS;
            } catch (Exception e) when (e is not OutOfMemoryException) {
                // Whatever a malformed file makes the parser throw, it's just a bad image.
                return ERROR_BAD_EXE_FORMAT;
            }
        }

        /// <summary>
        /// Makes a mapped executable the process's main module.
        /// </summary>
        /// <param name="fullPath">Where it was loaded from.</param>
        /// <param name="image">The mapped image.</param>
        /// <exception cref="OutOfMemoryException">There isn't enough VM memory for its static TLS.</exception>
        public void AdoptMainImage(string fullPath, MappedImage image) {
            LoadedModule main = new(Win32Path.GetFileName(fullPath), fullPath, image.ImageBase, image.ImageSize, image.EntryPoint,
                isDll: false, isEmulated: false, image.Exports, image.Tls) {
                References = 1,
                Pinned = true,
            };

            if (TryAllocateStaticTls(main) != ERROR_SUCCESS)
                throw new OutOfMemoryException("Not enough VM memory for the executable's thread-local storage.");

            modules.Add(main);
            MainModule = main;
        }

        /// <summary>
        /// Binds the executable's imports, loading the DLLs it needs, and queues their
        /// DllMains to run before the entry point (see <see cref="StartPendingCalls"/>).
        /// </summary>
        /// <param name="imports">The executable's imports.</param>
        /// <param name="currentDirectory">The process's current directory.</param>
        /// <returns>0 on success, or the NTSTATUS the process fails to start with.</returns>
        public uint BindMainImage(IReadOnlyList<ImportReference> imports, string currentDirectory) {
            LoadedModule main = MainModule ?? throw new InvalidOperationException("There is no main module.");
            List<LoadedModule> created = new();
            LastMissingImport = null;

            uint error = TryBindImports(main, imports, currentDirectory, created, 0);

            if (error != ERROR_SUCCESS) {
                Rollback(created);

                return error switch {
                    ERROR_MOD_NOT_FOUND => STATUS_DLL_NOT_FOUND,
                    ERROR_PROC_NOT_FOUND => STATUS_ENTRYPOINT_NOT_FOUND,
                    ERROR_NOT_ENOUGH_MEMORY => STATUS_NO_MEMORY,
                    _ => STATUS_INVALID_IMAGE_FORMAT,
                };
            }

            QueueInitialization(main, isStatic: true, succeeded => {
                if (!succeeded)
                    terminate(STATUS_DLL_INIT_FAILED);
            });

            return 0;
        }

        /// <summary>
        /// Runs the DllMains queued by the last load or unload, if any. Called once the
        /// API call that asked for them has returned, or before the entry point.
        /// </summary>
        public void StartPendingCalls() {
            // A batch with no calls completes at once, and its completion may queue more:
            // exit runs the atexit functions, then ExitProcess queues DLL_PROCESS_DETACH.
            while (pendingCompletion is not null) {
                List<GuestCall> queued = pendingCalls ?? new List<GuestCall>();
                Action<bool> completion = pendingCompletion;

                pendingCalls = null;
                pendingCompletion = null;
                calls.Start(queued, completion);
            }
        }

        /// <summary>
        /// Queues guest calls like a load does, to run once the API call returns (see
        /// <see cref="StartPendingCalls"/>).
        /// </summary>
        /// <param name="queued">The calls, in order. A failure doesn't stop them.</param>
        /// <param name="completion">Runs once they're done.</param>
        public void QueueCalls(List<GuestCall> queued, Action completion) {
            pendingCalls = queued;
            pendingCompletion = _ => completion();
        }

        /// <summary>
        /// The notifications for a thread that starts or exits: each initialized DLL's TLS
        /// callbacks and DllMain, unless it called DisableThreadLibraryCalls, in the order
        /// they were initialized (reversed for an exit); then the executable's TLS callbacks.
        /// </summary>
        /// <param name="attach">DLL_THREAD_ATTACH if true, DLL_THREAD_DETACH if false.</param>
        /// <returns>The calls, to make on the thread.</returns>
        public List<GuestCall> CollectThreadNotifications(bool attach) {
            ulong reason = attach ? DLL_THREAD_ATTACH : DLL_THREAD_DETACH;
            List<GuestCall> notifications = new();

            foreach (LoadedModule dll in InitializedDlls(reverse: !attach)) {
                if (dll.ThreadCallsDisabled)
                    continue;

                AddTlsCallbacks(dll, reason, 0, notifications);

                if (dll.EntryPoint != 0)
                    notifications.Add(new GuestCall(dll.EntryPoint, new[] { dll.Base, reason, 0UL }, mustSucceed: false));
            }

            if (MainModule is { Initialized: true })
                AddTlsCallbacks(MainModule, reason, 0, notifications);

            return notifications;
        }

        /// <summary>
        /// Queues DLL_PROCESS_DETACH for the process's exit, to run once the API call
        /// returns: each initialized DLL's TLS callbacks and DllMain, in the reverse order
        /// they were initialized, then the executable's TLS callbacks. lpReserved is
        /// non-NULL, as for ExitProcess on Windows. Nothing is unloaded.
        /// </summary>
        /// <param name="completion">Runs once they're done.</param>
        public void QueueProcessDetach(Action completion) {
            List<GuestCall> detach = new();

            foreach (LoadedModule dll in InitializedDlls(reverse: true)) {
                AddTlsCallbacks(dll, DLL_PROCESS_DETACH, 1, detach);

                if (dll.EntryPoint != 0)
                    detach.Add(new GuestCall(dll.EntryPoint, new[] { dll.Base, DLL_PROCESS_DETACH, 1UL }, mustSucceed: false));
            }

            if (MainModule is { Initialized: true })
                AddTlsCallbacks(MainModule, DLL_PROCESS_DETACH, 1, detach);

            QueueCalls(detach, completion);
        }

        /// <summary>
        /// Turns off a DLL's DLL_THREAD_ATTACH and DLL_THREAD_DETACH notifications.
        /// </summary>
        /// <param name="module">The module's handle.</param>
        /// <returns>Whether it's a loaded module.</returns>
        public bool DisableThreadLibraryCalls(ulong module) {
            LoadedModule? target = FindByHandle(module);

            if (target is null)
                return false;

            target.ThreadCallsDisabled = true;
            return true;
        }

        /// <summary>
        /// Finds the module containing an address.
        /// </summary>
        /// <param name="address">Any guest address.</param>
        /// <returns>The module, or null.</returns>
        public LoadedModule? FindModule(ulong address) {
            foreach (LoadedModule module in modules) {
                if (address >= module.Base && address - module.Base < module.Size)
                    return module;
            }

            return null;
        }

        /// <inheritdoc/>
        public uint LoadLibrary(string name, string currentDirectory, out ulong module) {
            module = 0;
            List<LoadedModule> created = new();
            LastMissingImport = null;

            uint error = TryLoad(name, currentDirectory, created, 0, out LoadedModule? loaded);

            if (error != ERROR_SUCCESS) {
                Rollback(created);
                return error;
            }

            loaded!.References++;
            module = loaded.Base;

            QueueInitialization(loaded, isStatic: false, succeeded => {
                if (succeeded)
                    return;

                // As on Windows, a failed DllMain undoes the whole load.
                Rollback(created);

                if (!created.Contains(loaded))
                    loaded.References--;

                cpu.Regs.Rax = 0;
                setLastError(ERROR_DLL_INIT_FAILED);
            });

            return ERROR_SUCCESS;
        }

        /// <summary>
        /// The files mapped only for their resources, by where they're mapped, with their
        /// paths and how many references each has.
        /// </summary>
        private readonly Dictionary<ulong, (string Path, int References)> dataFiles = new();

        /// <inheritdoc/>
        public uint LoadDataFile(string name, string currentDirectory, bool asImageResource, out ulong module) {
            module = 0;
            ulong tag = asImageResource ? 2UL : 1UL;
            uint error = TryFindFile(name, currentDirectory, out string fullPath);

            if (error != ERROR_SUCCESS)
                return error;

            foreach (KeyValuePair<ulong, (string Path, int References)> mapped in dataFiles) {
                if (string.Equals(mapped.Value.Path, fullPath, StringComparison.OrdinalIgnoreCase)) {
                    dataFiles[mapped.Key] = (mapped.Value.Path, mapped.Value.References + 1);
                    module = mapped.Key | tag;
                    return ERROR_SUCCESS;
                }
            }

            if (dataFiles.Count >= MaxModules)
                return ERROR_NOT_ENOUGH_MEMORY;

            error = TryReadImage(disk, safetyCheck, fullPath, out PeFile? pe);

            if (error != ERROR_SUCCESS)
                return error;

            try {
                // Laid out as an image (any bitness), then read-only: nothing runs from it.
                MappedImage image = PeImageLoader.Map(pe!, space);
                space.Protect(image.ImageBase, image.ImageSize, PageProtection.Read, out _);
                dataFiles[image.ImageBase] = (fullPath, 1);
                module = image.ImageBase | tag;
                return ERROR_SUCCESS;
            } catch (BadImageFormatException) {
                return ERROR_BAD_EXE_FORMAT;
            } catch (OutOfMemoryException) {
                return ERROR_NOT_ENOUGH_MEMORY;
            }
        }

        /// <inheritdoc/>
        public ulong GetEmulatedFunction(string dll, string function) {
            if (TryGetEmulated(WithDefaultExtension(dll), out LoadedModule? module) != ERROR_SUCCESS || !isEmulatedFunction(module!.Name, function))
                return 0;

            return thunks.GetOrCreate(module.Name, function);
        }

        /// <inheritdoc/>
        public bool TryGetResourceImage(ulong module, out ulong imageBase) {
            imageBase = 0;

            if ((module & 3) != 0) {
                imageBase = module & ~3UL;
                return dataFiles.ContainsKey(imageBase);
            }

            LoadedModule? target = module == 0 ? MainModule : FindByHandle(module);

            if (target is null || target.IsEmulated)
                return false;

            imageBase = target.Base;
            return true;
        }

        /// <inheritdoc/>
        public bool FreeLibrary(ulong module) {
            // A data file: its last reference unmaps it.
            if ((module & 3) != 0) {
                ulong mappedBase = module & ~3UL;

                if (!dataFiles.TryGetValue(mappedBase, out (string Path, int References) entry))
                    return false;

                if (entry.References > 1) {
                    dataFiles[mappedBase] = (entry.Path, entry.References - 1);
                } else {
                    dataFiles.Remove(mappedBase);
                    space.Unmap(mappedBase);
                }

                return true;
            }

            LoadedModule? target = FindByHandle(module);

            if (target is null)
                return false;

            if (target.IsEmulated || target.Pinned || target == MainModule || --target.References > 0)
                return true;

            // Unload it and the dependencies it was the last user of; dependents first.
            List<LoadedModule> unload = new();
            CollectUnload(target, unload);

            List<GuestCall> detach = new();

            foreach (LoadedModule dll in unload) {
                if (!dll.Initialized)
                    continue;

                // As in ntdll: TLS callbacks first, then DllMain.
                AddTlsCallbacks(dll, DLL_PROCESS_DETACH, 0, detach);

                if (dll.EntryPoint != 0)
                    detach.Add(new GuestCall(dll.EntryPoint, new[] { dll.Base, DLL_PROCESS_DETACH, 0UL }, mustSucceed: false));
            }

            pendingCalls = detach;
            pendingCompletion = _ => {
                foreach (LoadedModule dll in unload)
                    Unmap(dll);
            };

            return true;
        }

        /// <inheritdoc/>
        public bool AddReference(ulong module, bool pin) {
            LoadedModule? target = FindByHandle(module);

            if (target is null)
                return false;

            if (pin)
                target.Pinned = true;
            else
                target.References++;

            return true;
        }

        /// <inheritdoc/>
        public ulong GetProcAddress(ulong module, string? name, ushort ordinal) {
            LoadedModule? target = module == 0 ? MainModule : FindByHandle(module);
            return target is null ? 0 : Resolve(target, name, ordinal, strict: true, 0);
        }

        /// <inheritdoc/>
        public bool TryGetModuleHandle(string? name, out ulong module) {
            LoadedModule? found = name is null ? MainModule : FindLoaded(name);
            module = found?.Base ?? 0;
            return found is not null;
        }

        /// <inheritdoc/>
        public bool TryGetModuleFromAddress(ulong address, out ulong module) {
            LoadedModule? found = FindModule(address);
            module = found?.Base ?? 0;
            return found is not null;
        }

        /// <inheritdoc/>
        public bool TryGetModuleFileName(ulong module, out string? path) {
            LoadedModule? found = module == 0 ? MainModule : FindByHandle(module);
            path = found?.Path;
            return found is not null;
        }

        private uint TryLoad(string name, string currentDirectory, List<LoadedModule> created, int depth, out LoadedModule? module) {
            module = null;

            if (depth > MaxLoadDepth)
                return ERROR_NOT_ENOUGH_MEMORY;

            string fileName = WithDefaultExtension(Win32Path.GetFileName(name));

            if (EmulatedLibraries.IsEmulated(fileName))
                return TryGetEmulated(fileName, out module);

            module = FindLoaded(name);

            if (module is not null)
                return ERROR_SUCCESS;

            if (modules.Count >= MaxModules)
                return ERROR_NOT_ENOUGH_MEMORY;

            uint error = TryFindFile(name, currentDirectory, out string fullPath);

            if (error != ERROR_SUCCESS)
                return error;

            // The same file under a different name (for example a full path).
            foreach (LoadedModule loaded in modules) {
                if (string.Equals(loaded.Path, fullPath, StringComparison.OrdinalIgnoreCase)) {
                    module = loaded;
                    return ERROR_SUCCESS;
                }
            }

            error = TryReadImage(disk, safetyCheck, fullPath, out PeFile? pe);

            if (error != ERROR_SUCCESS)
                return error;

            MappedImage image;

            try {
                if (PeImageLoader.GetBitness(pe!) != bitness)
                    return ERROR_BAD_EXE_FORMAT;

                image = PeImageLoader.Map(pe!, space);
            } catch (BadImageFormatException) {
                return ERROR_BAD_EXE_FORMAT;
            } catch (OutOfMemoryException) {
                return ERROR_NOT_ENOUGH_MEMORY;
            }

            LoadedModule dll = new(Win32Path.GetFileName(fullPath), fullPath, image.ImageBase, image.ImageSize, image.EntryPoint,
                image.IsDll, isEmulated: false, image.Exports, image.Tls);

            // Registered before its imports are bound, so DLLs that import each other work.
            modules.Add(dll);
            created.Add(dll);

            error = TryAllocateStaticTls(dll);

            if (error != ERROR_SUCCESS)
                return error;

            error = TryBindImports(dll, image.Imports, currentDirectory, created, depth);

            if (error != ERROR_SUCCESS)
                return error;

            module = dll;
            return ERROR_SUCCESS;
        }

        /// <summary>
        /// Writes the address of every function a module imports into its IAT, loading the
        /// DLLs it needs. The module takes one reference on each DLL it imports from.
        /// </summary>
        private uint TryBindImports(LoadedModule module, IReadOnlyList<ImportReference> imports, string currentDirectory, List<LoadedModule> created, int depth) {
            Dictionary<string, LoadedModule> resolved = new(StringComparer.OrdinalIgnoreCase);
            Span<byte> slot = stackalloc byte[8];

            foreach (ImportReference import in imports) {
                if (!resolved.TryGetValue(import.Dll, out LoadedModule? dependency)) {
                    uint error = TryLoad(import.Dll, currentDirectory, created, depth + 1, out dependency);

                    if (error != ERROR_SUCCESS) {
                        // A DLL deeper down already said what it missed.
                        if (error == ERROR_MOD_NOT_FOUND)
                            LastMissingImport ??= new VMMissingImport(import.Dll, null, 0, module.Name);

                        return error;
                    }

                    resolved.Add(import.Dll, dependency!);

                    if (!module.Dependencies.Contains(dependency!)) {
                        module.Dependencies.Add(dependency!);
                        dependency!.References++;
                    }
                }

                // Imports from an emulated DLL always get a thunk, even for functions that
                // aren't implemented yet: calling one is what reports it.
                ulong address = Resolve(dependency!, import.Name, import.Ordinal, strict: false, 0);

                if (address == 0) {
                    LastMissingImport ??= new VMMissingImport(import.Dll, import.Name, import.Ordinal, module.Name);
                    return ERROR_PROC_NOT_FOUND;
                }

                if (bitness == 32)
                    BinaryPrimitives.WriteUInt32LittleEndian(slot, checked((uint)address));
                else
                    BinaryPrimitives.WriteUInt64LittleEndian(slot, address);

                space.WritePrivileged(import.Slot, slot.Slice(0, bitness / 8));
            }

            return ERROR_SUCCESS;
        }

        /// <summary>
        /// Finds an export's address, following forwarders (<c>OtherDll.Function</c>) to
        /// DLLs that are already loaded.
        /// </summary>
        /// <param name="module">The module.</param>
        /// <param name="name">The export's name, or null for <paramref name="ordinal"/>.</param>
        /// <param name="ordinal">The export's ordinal.</param>
        /// <param name="strict">For emulated DLLs: whether only implemented functions resolve.</param>
        /// <param name="depth">How many forwarders have been followed.</param>
        /// <returns>The address, or 0.</returns>
        private ulong Resolve(LoadedModule module, string? name, ushort ordinal, bool strict, int depth) {
            if (module.IsEmulated) {
                // By ordinal: the function it's Windows' number for, where the VM knows it.
                if (name is null && !EmulatedLibraries.TryGetOrdinalName(module.Name, ordinal, out name))
                    return 0;

                return !strict || isEmulatedFunction(module.Name, name) ? thunks.GetOrCreate(module.Name, name) : 0;
            }

            ExportDirectory? exports = module.Exports;

            if (exports is null)
                return 0;

            uint index;

            if (name is not null) {
                if (!TryFindExportIndex(module, exports, name, out index))
                    return 0;
            } else {
                if (ordinal < exports.OrdinalBase || ordinal - exports.OrdinalBase >= exports.NumberOfFunctions)
                    return 0;

                index = ordinal - exports.OrdinalBase;
            }

            if (!TryReadUInt32(module.Base + exports.FunctionsRva + (4UL * index), out uint rva) || rva == 0)
                return 0;

            // An address inside the export directory is a forwarder string, not code.
            if (rva < exports.DirectoryRva || rva - exports.DirectoryRva >= exports.DirectorySize)
                return module.Base + rva;

            if (depth >= MaxForwarderDepth)
                return 0;

            string forwarder;

            try {
                forwarder = PeImageLoader.ReadAsciiZ(space, module.Base + rva, module.Base + module.Size);
            } catch (BadImageFormatException) {
                return 0;
            }

            int dot = forwarder.LastIndexOf('.');

            if (dot <= 0)
                return 0;

            string targetName = WithDefaultExtension(forwarder.Substring(0, dot));
            string function = forwarder.Substring(dot + 1);
            LoadedModule? target = EmulatedLibraries.IsEmulated(targetName) && TryGetEmulated(targetName, out LoadedModule? emulated) == ERROR_SUCCESS
                ? emulated
                : FindLoaded(targetName);

            if (target is null)
                return 0;

            return function.StartsWith('#') && ushort.TryParse(function.AsSpan(1), out ushort forwardedOrdinal)
                ? Resolve(target, null, forwardedOrdinal, strict, depth + 1)
                : Resolve(target, function, 0, strict, depth + 1);
        }

        /// <summary>
        /// Finds an export by name with a binary search of the (sorted) name table in the
        /// mapped image, as Windows does. Nothing is copied out of guest memory but the
        /// names compared along the way.
        /// </summary>
        private bool TryFindExportIndex(LoadedModule module, ExportDirectory exports, string name, out uint index) {
            index = 0;

            if (name.Length > PeImageLoader.MaxNameLength)
                return false;

            long low = 0;
            long high = (long)exports.NumberOfNames - 1;
            ulong imageEnd = module.Base + module.Size;

            while (low <= high) {
                long middle = (low + high) / 2;

                if (!TryReadUInt32(module.Base + exports.NamesRva + (4UL * (ulong)middle), out uint nameRva))
                    return false;

                string candidate;

                try {
                    candidate = PeImageLoader.ReadAsciiZ(space, module.Base + nameRva, imageEnd);
                } catch (BadImageFormatException) {
                    return false;
                }

                int comparison = string.CompareOrdinal(candidate, name);

                if (comparison < 0) {
                    low = middle + 1;
                } else if (comparison > 0) {
                    high = middle - 1;
                } else {
                    Span<byte> bytes = stackalloc byte[2];

                    if (!space.TryReadPrivileged(module.Base + exports.NameOrdinalsRva + (2UL * (ulong)middle), bytes))
                        return false;

                    index = BinaryPrimitives.ReadUInt16LittleEndian(bytes);
                    return index < exports.NumberOfFunctions;
                }
            }

            return false;
        }

        /// <summary>
        /// Searches the VM's disk for a DLL, in Windows' safe search order.
        /// </summary>
        private uint TryFindFile(string name, string currentDirectory, out string fullPath) {
            fullPath = string.Empty;
            string file = WithDefaultExtension(name);
            List<string> candidates = new();

            if (file.IndexOfAny(new[] { '\\', '/' }) >= 0) {
                candidates.Add(file);
            } else {
                if (MainModule is not null)
                    candidates.Add(Win32Path.GetDirectory(MainModule.Path) + file);

                candidates.Add(SystemDirectory + file);
                candidates.Add(WindowsDirectory + file);
                candidates.Add(currentDirectory + file);

                if (environment.TryGetVariable("PATH", out string? path) && path is not null) {
                    foreach (string entry in path.Split(';')) {
                        string directory = entry.Trim().Trim('"');

                        if (directory.Length == 0)
                            continue;

                        candidates.Add(directory.EndsWith('\\') || directory.EndsWith('/') ? directory + file : directory + "\\" + file);
                    }
                }
            }

            foreach (string candidate in candidates) {
                if (Win32Path.TryGetFullPath(candidate, currentDirectory, out string full) != Win32Path.ERROR_SUCCESS)
                    continue;

                if (disk.TryResolve(full, out DiskPath target) && target.Exists && !target.IsDirectory) {
                    fullPath = full;
                    return ERROR_SUCCESS;
                }
            }

            return ERROR_MOD_NOT_FOUND;
        }

        /// <summary>
        /// Gets the pseudo-module of an emulated system DLL, creating it the first time:
        /// a reserved, read-only region whose base address is its handle.
        /// </summary>
        private uint TryGetEmulated(string fileName, out LoadedModule? module) {
            module = FindLoaded(fileName);

            if (module is not null)
                return ERROR_SUCCESS;

            const ulong size = VirtualMemory.AllocationGranularity;

            if (space.Reserve(0, size, PageProtection.Read, RegionType.Image, out ulong imageBase) != MemoryResult.Success)
                return ERROR_NOT_ENOUGH_MEMORY;

            if (space.Commit(imageBase, VirtualMemory.PageSize, PageProtection.Read, out _) != MemoryResult.Success) {
                space.Unmap(imageBase);
                return ERROR_NOT_ENOUGH_MEMORY;
            }

            string canonical = fileName.ToLowerInvariant();

            module = new LoadedModule(canonical, SystemDirectory + canonical, imageBase, size, 0, isDll: true, isEmulated: true, exports: null) {
                References = 1,
                Pinned = true,
                Initialized = true,
            };

            modules.Add(module);
            return ERROR_SUCCESS;
        }

        /// <summary>
        /// Queues DLL_PROCESS_ATTACH for every module reachable from <paramref name="root"/>
        /// that hasn't been initialized, dependencies before the modules that use them:
        /// each one's TLS callbacks, then its DllMain. The executable has no DllMain, but
        /// its TLS callbacks run too, last.
        /// </summary>
        private void QueueInitialization(LoadedModule root, bool isStatic, Action<bool> completion) {
            List<GuestCall> attach = new();
            HashSet<LoadedModule> visited = new();

            // As on Windows, lpReserved is non-NULL for modules loaded with the executable.
            ulong reserved = isStatic ? 1UL : 0UL;

            void Visit(LoadedModule module) {
                if (!visited.Add(module))
                    return;

                foreach (LoadedModule dependency in module.Dependencies)
                    Visit(dependency);

                if (module.Initialized || module.IsEmulated)
                    return;

                module.Initialized = true;
                initializationOrder.Add(module);
                AddTlsCallbacks(module, DLL_PROCESS_ATTACH, reserved, attach);

                if (module.IsDll && module.EntryPoint != 0)
                    attach.Add(new GuestCall(module.EntryPoint, new[] { module.Base, DLL_PROCESS_ATTACH, reserved }, mustSucceed: true));
            }

            Visit(root);
            pendingCalls = attach;
            pendingCompletion = completion;
        }

        /// <summary>
        /// Gives a module static TLS if its image has a TLS directory.
        /// </summary>
        private uint TryAllocateStaticTls(LoadedModule module) {
            if (module.Tls is null)
                return ERROR_SUCCESS;

            uint error = tls.TryAllocateStatic(module.Tls, out int index);
            module.TlsIndex = index;
            return error;
        }

        /// <summary>
        /// Queues a module's TLS callbacks. The array is read now, not when the image was
        /// mapped, because a program may change it (MSVC's dynamic TLS initializers do).
        /// It ends at the first NULL, or after <see cref="MaxTlsCallbacks"/> entries.
        /// </summary>
        private void AddTlsCallbacks(LoadedModule module, ulong reason, ulong reserved, List<GuestCall> queue) {
            if (module.Tls is null || module.Tls.AddressOfCallBacks == 0)
                return;

            int pointerSize = bitness / 8;
            Span<byte> entry = stackalloc byte[8];
            entry = entry.Slice(0, pointerSize);

            for (int i = 0; i < MaxTlsCallbacks; i++) {
                if (!space.TryReadPrivileged(module.Tls.AddressOfCallBacks + ((ulong)i * (ulong)pointerSize), entry))
                    return;

                ulong callback = pointerSize == 4 ? BinaryPrimitives.ReadUInt32LittleEndian(entry) : BinaryPrimitives.ReadUInt64LittleEndian(entry);

                if (callback == 0)
                    return;

                // PIMAGE_TLS_CALLBACK returns nothing, so there's no result to check.
                queue.Add(new GuestCall(callback, new[] { module.Base, reason, reserved }, mustSucceed: false));
            }
        }

        /// <summary>
        /// Adds a module, and the dependencies whose last reference it holds, to the list
        /// of modules to unload.
        /// </summary>
        private void CollectUnload(LoadedModule module, List<LoadedModule> unload) {
            unload.Add(module);

            foreach (LoadedModule dependency in module.Dependencies) {
                if (dependency.IsEmulated || dependency.Pinned || dependency == MainModule || unload.Contains(dependency))
                    continue;

                if (--dependency.References == 0)
                    CollectUnload(dependency, unload);
            }
        }

        /// <summary>
        /// Undoes a load that failed: unmaps the modules it created, and drops the
        /// references they took on modules that were already loaded.
        /// </summary>
        private void Rollback(List<LoadedModule> created) {
            foreach (LoadedModule module in created) {
                foreach (LoadedModule dependency in module.Dependencies) {
                    if (!created.Contains(dependency))
                        dependency.References--;
                }

                Unmap(module);
            }
        }

        private void Unmap(LoadedModule module) {
            if (!modules.Remove(module))
                return;

            initializationOrder.Remove(module);

            tls.FreeStatic(module.TlsIndex);
            module.TlsIndex = -1;
            space.Unmap(module.Base);
        }

        /// <summary>
        /// The initialized DLLs, in the order they were initialized or the reverse.
        /// </summary>
        private IEnumerable<LoadedModule> InitializedDlls(bool reverse) {
            for (int i = 0; i < initializationOrder.Count; i++) {
                LoadedModule module = initializationOrder[reverse ? initializationOrder.Count - 1 - i : i];

                if (module.IsDll && !module.IsEmulated)
                    yield return module;
            }
        }

        private LoadedModule? FindByHandle(ulong handle) {
            foreach (LoadedModule module in modules) {
                if (module.Base == handle)
                    return module;
            }

            return null;
        }

        /// <summary>
        /// Finds a loaded module by file name (paths are matched by their file name too).
        /// </summary>
        private LoadedModule? FindLoaded(string name) {
            string fileName = WithDefaultExtension(Win32Path.GetFileName(name));

            foreach (LoadedModule module in modules) {
                if (string.Equals(module.Name, fileName, StringComparison.OrdinalIgnoreCase))
                    return module;
            }

            return null;
        }

        /// <summary>
        /// Adds ".dll" to a name without an extension, as LoadLibrary does. A trailing dot
        /// means "no extension" and is removed.
        /// </summary>
        private static string WithDefaultExtension(string name) {
            if (name.EndsWith('.'))
                return name.TrimEnd('.');

            string fileName = Win32Path.GetFileName(name);
            return fileName.Contains('.') ? name : name + ".dll";
        }

        private bool TryReadUInt32(ulong address, out uint value) {
            Span<byte> bytes = stackalloc byte[4];

            if (!space.TryReadPrivileged(address, bytes)) {
                value = 0;
                return false;
            }

            value = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
            return true;
        }
    }
}
