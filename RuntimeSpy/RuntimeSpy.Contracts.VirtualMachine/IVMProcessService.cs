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
    /// Controls the lifetime of the process running in the VM.
    /// </summary>
    public interface IVMProcessService {
        /// <summary>
        /// The process's ID, as GetCurrentProcessId returns it.
        /// </summary>
        uint ProcessId { get; }

        /// <summary>
        /// The ID of the thread that is running, as GetCurrentThreadId returns it.
        /// </summary>
        uint CurrentThreadId { get; }

        /// <summary>
        /// The address of the running thread's TEB, which holds what's per thread: its
        /// stack bounds, last error, TLS slots and, on 32-bit, its exception handler chain.
        /// </summary>
        ulong CurrentThreadEnvironmentBlock { get; }

        /// <summary>
        /// Whether a debugger is attached to the process, as IsDebuggerPresent reports it:
        /// PEB.BeingDebugged, which the program can also read itself.
        /// </summary>
        bool IsBeingDebugged { get; }

        /// <summary>
        /// Ends the process. No further guest instructions run afterwards.
        /// </summary>
        /// <param name="exitCode">The process's exit code.</param>
        void Exit(uint exitCode);

        /// <summary>
        /// Finds the loaded image (executable or DLL) that contains an address.
        /// </summary>
        /// <param name="address">Any guest address.</param>
        /// <param name="imageBase">The image's base address, or 0.</param>
        /// <param name="imageSize">The image's size in bytes (SizeOfImage), or 0.</param>
        /// <returns>False if no loaded image contains the address.</returns>
        bool TryFindImage(ulong address, out ulong imageBase, out ulong imageSize);
    }
}
