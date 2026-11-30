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

namespace RuntimeSpy.Contracts.VirtualMachine {
    /// <summary>
    /// The modules (the executable and its DLLs) of the process running in the VM.
    /// </summary>
    /// <remarks>
    /// Module handles are the modules' base addresses, as on Windows. Only files on the
    /// VM's disk can be loaded.
    /// </remarks>
    public interface IVMModuleService {
        /// <summary>
        /// Loads a DLL and the DLLs it imports from, or adds a reference to it if it's
        /// already loaded. DLL entry points (DllMain) run once the API call that asked
        /// for the load returns; if one fails, the load is undone and the call returns
        /// NULL with ERROR_DLL_INIT_FAILED.
        /// </summary>
        /// <param name="name">A file name, searched for as Windows does, or a path.</param>
        /// <param name="currentDirectory">The process's current directory, for relative paths and the search.</param>
        /// <param name="module">The module's handle, or 0.</param>
        /// <returns>0 (ERROR_SUCCESS), or a Win32 error code such as ERROR_MOD_NOT_FOUND.</returns>
        uint LoadLibrary(string name, string currentDirectory, out ulong module);

        /// <summary>
        /// Maps a DLL or executable only to read its resources (LOAD_LIBRARY_AS_DATAFILE or
        /// LOAD_LIBRARY_AS_IMAGE_RESOURCE): read-only, its imports not bound, nothing run. It
        /// isn't a module the program can find by name. Mapping the same file again adds a
        /// reference.
        /// </summary>
        /// <param name="name">A file name, searched for as Windows does, or a path.</param>
        /// <param name="currentDirectory">The process's current directory, for relative paths and the search.</param>
        /// <param name="asImageResource">Whether it was asked for as an image resource; the handle's low bits say which, as on Windows.</param>
        /// <param name="module">The handle: the mapping's address, plus 1 for a data file or 2 for an image resource.</param>
        /// <returns>0 (ERROR_SUCCESS), or a Win32 error code such as ERROR_MOD_NOT_FOUND or ERROR_BAD_EXE_FORMAT.</returns>
        uint LoadDataFile(string name, string currentDirectory, bool asImageResource, out ulong module);

        /// <summary>
        /// Gets a guest-callable address for a function the VM implements, for the VM's own
        /// use: such as the methods of a COM object it hands to the program.
        /// </summary>
        /// <param name="dll">The emulated DLL, such as <c>ole32.dll</c>.</param>
        /// <param name="function">The function's name.</param>
        /// <returns>The address, or 0 if the DLL doesn't export it or it isn't implemented.</returns>
        ulong GetEmulatedFunction(string dll, string function);

        /// <summary>
        /// Gets where a module's image, or a data file's, is mapped, to read its resources.
        /// </summary>
        /// <param name="module">A module's handle, a data file's (low bits set), or 0 for the executable.</param>
        /// <param name="imageBase">Where it's mapped.</param>
        /// <returns>False if it isn't one, or is a DLL the VM implements (which has no resources).</returns>
        bool TryGetResourceImage(ulong module, out ulong imageBase);

        /// <summary>
        /// Drops a reference to a module. The last one unloads it, after its DllMain
        /// runs with DLL_PROCESS_DETACH, once the calling API returns. A data file's last
        /// reference unmaps it.
        /// </summary>
        /// <param name="module">The module's handle.</param>
        /// <returns>False if it isn't a module.</returns>
        bool FreeLibrary(ulong module);

        /// <summary>
        /// Adds a reference to a module, or pins it so it's never unloaded.
        /// </summary>
        /// <param name="module">The module's handle.</param>
        /// <param name="pin">Whether to pin it.</param>
        /// <returns>False if it isn't a module.</returns>
        bool AddReference(ulong module, bool pin);

        /// <summary>
        /// Finds an export of a module.
        /// </summary>
        /// <param name="module">The module's handle.</param>
        /// <param name="name">The export's name, or null to look up <paramref name="ordinal"/>.</param>
        /// <param name="ordinal">The export's ordinal, used when <paramref name="name"/> is null.</param>
        /// <returns>The export's address, or 0 if there is no such module or export.</returns>
        ulong GetProcAddress(ulong module, string? name, ushort ordinal);

        /// <summary>
        /// Finds a loaded module by name, without loading anything.
        /// </summary>
        /// <param name="name">A file name or path, or null for the executable.</param>
        /// <param name="module">The module's handle, or 0.</param>
        /// <returns>Whether it's loaded.</returns>
        bool TryGetModuleHandle(string? name, out ulong module);

        /// <summary>
        /// Finds the loaded module that contains an address.
        /// </summary>
        /// <param name="address">Any guest address.</param>
        /// <param name="module">The module's handle, or 0.</param>
        /// <returns>Whether a module contains the address.</returns>
        bool TryGetModuleFromAddress(ulong address, out ulong module);

        /// <summary>
        /// Gets the full path inside the VM a module was loaded from.
        /// </summary>
        /// <param name="module">The module's handle, or 0 for the executable.</param>
        /// <param name="path">The path, or null.</param>
        /// <returns>False if it isn't a module.</returns>
        bool TryGetModuleFileName(ulong module, out string? path);

        /// <summary>
        /// Turns off a DLL's DLL_THREAD_ATTACH and DLL_THREAD_DETACH notifications, TLS
        /// callbacks included.
        /// </summary>
        /// <param name="module">The module's handle.</param>
        /// <returns>Whether it's a loaded module.</returns>
        bool DisableThreadLibraryCalls(ulong module);
    }
}
