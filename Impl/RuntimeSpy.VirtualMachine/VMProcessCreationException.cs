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

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// Thrown when a program tries to start another process (CreateProcess) in a VM that
    /// runs one program only (<see cref="SingleApplicationExecutor"/>). A
    /// <see cref="VirtualMachine"/> starts it instead.
    /// </summary>
    public sealed class VMProcessCreationException : Exception {
        public VMProcessCreationException() : base("The program tried to start another process, which this VM doesn't run.") {
        }

        public VMProcessCreationException(string message) : base(message) {
        }

        public VMProcessCreationException(string message, Exception innerException) : base(message, innerException) {
        }

        /// <summary>
        /// Creates the exception for a process the program tried to start.
        /// </summary>
        /// <param name="imagePath">The executable it named, on the VM's disk.</param>
        /// <param name="commandLine">The command line it gave.</param>
        public VMProcessCreationException(string imagePath, string? commandLine)
            : base($"The program tried to start {imagePath}, which a SingleApplicationExecutor doesn't run; use a VirtualMachine.") {
            ImagePath = imagePath;
            CommandLine = commandLine;
        }

        /// <summary>
        /// The executable the program tried to start, or null.
        /// </summary>
        public string? ImagePath { get; }

        /// <summary>
        /// The command line it gave, or null.
        /// </summary>
        public string? CommandLine { get; }
    }
}
