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

namespace RuntimeSpy.VirtualMachine.API.Windows {
    public partial class WindowsMethods {
        /// <summary>
        /// Ends the process: the other threads end at once (their objects are signaled,
        /// with <paramref name="uExitCode"/> as their exit code); once the call returns,
        /// the DLLs get DLL_PROCESS_DETACH on the calling thread, with lpReserved non-NULL;
        /// then the process exits. Called again from a DllMain while that runs, it exits at once.
        /// </summary>
        /// <param name="uExitCode">The process's exit code.</param>
        public void ExitProcess(uint uExitCode) {
            processExiting = true;
            threads.ExitProcess(uExitCode, id => MarkThreadExited(id, uExitCode, threads.GetThreadCycles(id)));
        }

        /// <summary>
        /// Whether ExitProcess has been called: the DLLs are being told DLL_PROCESS_DETACH.
        /// </summary>
        private bool processExiting;

        /// <summary>
        /// Tells whether the process is shutting down: whether ExitProcess was called, so the
        /// DLLs' DLL_PROCESS_DETACH is for the process ending rather than a FreeLibrary.
        /// </summary>
        /// <returns>TRUE (1) once ExitProcess has been called, else FALSE (0); a BOOLEAN.</returns>
        public uint RtlDllShutdownInProgress() {
            return processExiting ? 1u : 0u;
        }
    }
}
