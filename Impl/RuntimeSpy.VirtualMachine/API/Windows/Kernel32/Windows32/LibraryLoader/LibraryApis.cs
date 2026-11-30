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
using System.Text;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    public partial class WindowsMethods {
        // LoadLibraryEx flags (libloaderapi.h) that change what is loaded. The data-file ones
        // map the file only for its resources (see IVMModuleService.LoadDataFile);
        // DONT_RESOLVE_DLL_REFERENCES isn't supported yet.
        private const uint DONT_RESOLVE_DLL_REFERENCES = 0x1;
        private const uint LOAD_LIBRARY_AS_DATAFILE = 0x2;
        private const uint LOAD_LIBRARY_AS_IMAGE_RESOURCE = 0x20;
        private const uint LOAD_LIBRARY_AS_DATAFILE_EXCLUSIVE = 0x40;

        // GetModuleHandleEx flags.
        private const uint GET_MODULE_HANDLE_EX_FLAG_PIN = 0x1;
        private const uint GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT = 0x2;
        private const uint GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS = 0x4;

        private const uint ERROR_MOD_NOT_FOUND = 126;
        private const uint ERROR_PROC_NOT_FOUND = 127;
        private const uint ERROR_INSUFFICIENT_BUFFER = 122;

        /// <summary>
        /// Loads a DLL; see <see cref="LoadLibraryExW"/>.
        /// </summary>
        /// <param name="lpLibFileName">The DLL's name or path.</param>
        /// <returns>The module's handle, or NULL.</returns>
        public ulong LoadLibraryW(ulong lpLibFileName) => LoadLibraryExW(lpLibFileName, 0, 0);

        /// <summary>
        /// Loads a DLL; see <see cref="LoadLibraryExW"/>.
        /// </summary>
        /// <param name="lpLibFileName">The DLL's name or path, in the ANSI code page.</param>
        /// <returns>The module's handle, or NULL.</returns>
        public ulong LoadLibraryA(ulong lpLibFileName) => LoadLibraryExA(lpLibFileName, 0, 0);

        /// <summary>
        /// Loads a DLL from the VM's disk, and the DLLs it imports from. Its DllMain runs
        /// before the call returns.
        /// </summary>
        /// <param name="lpLibFileName">The DLL's name, searched for as Windows does, or a path. ".dll" is added if there's no extension.</param>
        /// <param name="hFile">Reserved; must be NULL.</param>
        /// <param name="dwFlags">
        /// Search flags (LOAD_WITH_ALTERED_SEARCH_PATH, LOAD_LIBRARY_SEARCH_*) are accepted
        /// and the standard search order is used. LOAD_LIBRARY_AS_DATAFILE(_EXCLUSIVE) and
        /// LOAD_LIBRARY_AS_IMAGE_RESOURCE map the file only for its resources, returning a
        /// handle with its low bits set; DONT_RESOLVE_DLL_REFERENCES isn't supported yet and
        /// fails with ERROR_NOT_SUPPORTED.
        /// </param>
        /// <returns>The module's handle, or NULL with the last error set (for example ERROR_MOD_NOT_FOUND).</returns>
        public ulong LoadLibraryExW(ulong lpLibFileName, ulong hFile, uint dwFlags) {
            GuestStringStatus status = memory.TryReadWideString(lpLibFileName, MaxPathChars, out string? name);

            if (status != GuestStringStatus.Ok) {
                SetLastError(GetStringReadError(status));
                return 0;
            }

            return LoadLibraryCore(name!, hFile, dwFlags);
        }

        /// <inheritdoc cref="LoadLibraryExW"/>
        public ulong LoadLibraryExA(ulong lpLibFileName, ulong hFile, uint dwFlags) {
            GuestStringStatus status = memory.TryReadAnsiString(lpLibFileName, MaxPathChars, out string? name);

            if (status != GuestStringStatus.Ok) {
                SetLastError(GetStringReadError(status));
                return 0;
            }

            return LoadLibraryCore(name!, hFile, dwFlags);
        }

        private ulong LoadLibraryCore(string name, ulong hFile, uint flags) {
            CallDetail = flags == 0 ? name : name + " | flags 0x" + flags.ToString("X", System.Globalization.CultureInfo.InvariantCulture);

            if (hFile != 0 || name.Length == 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            if ((flags & DONT_RESOLVE_DLL_REFERENCES) != 0) {
                SetLastError(ERROR_NOT_SUPPORTED);
                return 0;
            }

            uint error;
            ulong module;

            // Only for its resources: mapped read-only, nothing bound or run.
            if ((flags & (LOAD_LIBRARY_AS_DATAFILE | LOAD_LIBRARY_AS_IMAGE_RESOURCE | LOAD_LIBRARY_AS_DATAFILE_EXCLUSIVE)) != 0) {
                error = modules.LoadDataFile(name, currentDirectory, (flags & LOAD_LIBRARY_AS_IMAGE_RESOURCE) != 0, out module);

                if (error != ERROR_SUCCESS) {
                    SetLastError(error);
                    return 0;
                }

                return module;
            }

            error = modules.LoadLibrary(name, currentDirectory, out module);

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                return 0;
            }

            return module;
        }

        /// <summary>
        /// Drops a reference to a module; the last one unloads it, after its DllMain runs
        /// with DLL_PROCESS_DETACH.
        /// </summary>
        /// <param name="hLibModule">The module's handle.</param>
        /// <returns>Whether it succeeded.</returns>
        public bool FreeLibrary(ulong hLibModule) {
            if (!modules.FreeLibrary(hLibModule)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Finds an exported function or variable of a module.
        /// </summary>
        /// <param name="hModule">The module's handle, or NULL for the executable.</param>
        /// <param name="lpProcName">The export's name, or an ordinal in the low word (with a zero high word).</param>
        /// <returns>The export's address, or NULL with ERROR_PROC_NOT_FOUND.</returns>
        public ulong GetProcAddress(ulong hModule, ulong lpProcName) {
            ulong address;

            if (lpProcName <= ushort.MaxValue) {
                address = modules.GetProcAddress(hModule, null, (ushort)lpProcName);
            } else {
                GuestStringStatus status = memory.TryReadAnsiString(lpProcName, PeImageLoader.MaxNameLength, out string? name);

                if (status != GuestStringStatus.Ok) {
                    SetLastError(status == GuestStringStatus.TooLong ? ERROR_PROC_NOT_FOUND : ERROR_NOACCESS);
                    return 0;
                }

                CallDetail = name;

                address = modules.GetProcAddress(hModule, name, 0);
            }

            if (address == 0)
                SetLastError(ERROR_PROC_NOT_FOUND);

            return address;
        }

        /// <summary>
        /// Finds a loaded module by name, without loading it or adding a reference.
        /// </summary>
        /// <param name="lpModuleName">The module's name (".dll" is added if there's no extension), or NULL for the executable.</param>
        /// <returns>The module's handle, or NULL with ERROR_MOD_NOT_FOUND.</returns>
        public ulong GetModuleHandleW(ulong lpModuleName) {
            string? name = null;

            if (lpModuleName != 0) {
                GuestStringStatus status = memory.TryReadWideString(lpModuleName, MaxPathChars, out name);

                if (status != GuestStringStatus.Ok) {
                    SetLastError(GetStringReadError(status));
                    return 0;
                }
            }

            if (!modules.TryGetModuleHandle(name, out ulong module)) {
                SetLastError(ERROR_MOD_NOT_FOUND);
                return 0;
            }

            return module;
        }

        /// <summary>
        /// Finds a loaded module by name or by an address inside it, adding a reference
        /// unless asked not to.
        /// </summary>
        /// <param name="dwFlags">GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS, _UNCHANGED_REFCOUNT and _PIN.</param>
        /// <param name="lpModuleName">The module's name, NULL for the executable, or (with FROM_ADDRESS) an address inside it.</param>
        /// <param name="phModule">Receives the module's handle, or NULL.</param>
        /// <returns>Whether it succeeded.</returns>
        /// <exception cref="VMAccessViolationException"><paramref name="phModule"/> isn't writable; on Windows the program would crash too.</exception>
        public bool GetModuleHandleExW(uint dwFlags, ulong lpModuleName, ulong phModule) {
            ulong module;
            bool found;

            if ((dwFlags & GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS) != 0) {
                found = modules.TryGetModuleFromAddress(lpModuleName, out module);
            } else {
                string? name = null;

                if (lpModuleName != 0 && memory.TryReadWideString(lpModuleName, MaxPathChars, out name) != GuestStringStatus.Ok) {
                    SetLastError(ERROR_INVALID_PARAMETER);
                    return false;
                }

                found = modules.TryGetModuleHandle(name, out module);
            }

            if (found && (dwFlags & GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT) == 0)
                modules.AddReference(module, (dwFlags & GET_MODULE_HANDLE_EX_FLAG_PIN) != 0);

            if (!memory.TryWritePointer(phModule, found ? module : 0, pointerSize))
                throw new VMAccessViolationException(phModule, MemoryAccessKind.Write);

            if (!found)
                SetLastError(ERROR_MOD_NOT_FOUND);

            return found;
        }

        /// <summary>
        /// Gets the full path inside the VM that a module was loaded from.
        /// </summary>
        /// <param name="hModule">The module's handle, or NULL for the executable.</param>
        /// <param name="lpFilename">Receives the path.</param>
        /// <param name="nSize">The buffer's size in characters.</param>
        /// <returns>
        /// The path's length without the terminator. If the buffer is too small, the path
        /// is truncated to fit (terminator included), the return value is
        /// <paramref name="nSize"/> and the last error is ERROR_INSUFFICIENT_BUFFER. 0 on failure.
        /// </returns>
        public uint GetModuleFileNameW(ulong hModule, ulong lpFilename, uint nSize) {
            if (!modules.TryGetModuleFileName(hModule, out string? path) || path is null) {
                SetLastError(ERROR_MOD_NOT_FOUND);
                return 0;
            }

            if (nSize == 0) {
                SetLastError(ERROR_INSUFFICIENT_BUFFER);
                return 0;
            }

            bool truncated = (uint)path.Length + 1 > nSize;
            string written = truncated ? path.Substring(0, (int)nSize - 1) : path;
            byte[] bytes = new byte[(written.Length + 1) * 2];
            Encoding.Unicode.GetBytes(written, bytes);

            if (!memory.TryWrite(lpFilename, bytes)) {
                SetLastError(ERROR_NOACCESS);
                return 0;
            }

            if (truncated) {
                SetLastError(ERROR_INSUFFICIENT_BUFFER);
                return nSize;
            }

            SetLastError(ERROR_SUCCESS);
            return (uint)path.Length;
        }

        /// <summary>
        /// Turns off DLL_THREAD_ATTACH and DLL_THREAD_DETACH for a module, its TLS
        /// callbacks included: threads that start or exit from now on don't notify it.
        /// </summary>
        /// <param name="hLibModule">The module's handle.</param>
        /// <returns>Whether it's a module.</returns>
        public bool DisableThreadLibraryCalls(ulong hLibModule) {
            if (!modules.DisableThreadLibraryCalls(hLibModule)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            return true;
        }
    }
}
