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

namespace RuntimeSpy.VirtualMachine.API.Windows {
    /// <summary>
    /// What CreateProcess asks for: the program, how it starts, and what it gets.
    /// </summary>
    internal sealed class ProcessLaunch {
        public ProcessLaunch(string imagePath, string commandLine, string currentDirectory, IReadOnlyList<KeyValuePair<string, string>> environment) {
            ImagePath = imagePath;
            CommandLine = commandLine;
            CurrentDirectory = currentDirectory;
            Environment = environment;
        }

        /// <summary>
        /// The executable's full path on the VM's disk.
        /// </summary>
        public string ImagePath { get; }

        public string CommandLine { get; }

        /// <summary>
        /// The new process's current directory, a full path.
        /// </summary>
        public string CurrentDirectory { get; }

        /// <summary>
        /// The new process's environment variables.
        /// </summary>
        public IReadOnlyList<KeyValuePair<string, string>> Environment { get; }

        /// <summary>
        /// Whether its main thread starts suspended (CREATE_SUSPENDED).
        /// </summary>
        public bool Suspended { get; set; }

        /// <summary>
        /// The console it shares with its creator, or null for the VM's.
        /// </summary>
        public IVMConsole? Console { get; set; }

        /// <summary>
        /// Whether it gets <see cref="StandardInput"/>, <see cref="StandardOutput"/> and
        /// <see cref="StandardError"/> as its standard handles (STARTF_USESTDHANDLES) rather
        /// than the console's.
        /// </summary>
        public bool UseStandardHandles { get; set; }

        public (KernelObject? Object, HandleAccess Access) StandardInput { get; set; }

        public (KernelObject? Object, HandleAccess Access) StandardOutput { get; set; }

        public (KernelObject? Object, HandleAccess Access) StandardError { get; set; }
    }

    /// <summary>
    /// Starts processes for CreateProcess, and finds them for OpenProcess.
    /// </summary>
    internal interface IProcessLauncher {
        /// <summary>
        /// Starts a process.
        /// </summary>
        /// <param name="launch">What to start, and how.</param>
        /// <param name="process">The new process's object, or null.</param>
        /// <param name="mainThread">Its main thread's object, or null.</param>
        /// <returns>
        /// ERROR_SUCCESS; ERROR_FILE_NOT_FOUND, ERROR_ACCESS_DENIED (the VM's safety check
        /// refused the file), ERROR_BAD_EXE_FORMAT, or ERROR_NOT_ENOUGH_MEMORY (also with too
        /// many processes).
        /// </returns>
        /// <exception cref="VMProcessCreationException">The VM runs one program only, which may not start others.</exception>
        uint TryStartProcess(ProcessLaunch launch, out ProcessObject? process, out ThreadObject? mainThread);

        /// <summary>
        /// Finds a process that hasn't exited.
        /// </summary>
        /// <param name="processId">Its ID.</param>
        /// <returns>Its object, or null.</returns>
        ProcessObject? FindProcess(uint processId);
    }
}
