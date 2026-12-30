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

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// How <see cref="VirtualMachine.StartProcess(VMProcessStartInfo)"/> starts a process.
    /// </summary>
    public sealed class VMProcessStartInfo {
        /// <summary>
        /// Creates the start info of a program.
        /// </summary>
        /// <param name="imagePath">The program's path on the VM's disk, such as <c>C:\Tests\HelloWorld.exe</c>.</param>
        public VMProcessStartInfo(string imagePath) {
            ImagePath = imagePath;
        }

        /// <summary>
        /// The program's path on the VM's disk.
        /// </summary>
        public string ImagePath { get; }

        /// <summary>
        /// Its command line, starting with the program; its quoted path if null.
        /// </summary>
        public string? CommandLine { get; set; }

        /// <summary>
        /// Its current directory.
        /// </summary>
        public string CurrentDirectory { get; set; } = @"C:\";

        /// <summary>
        /// Its environment variables; a copy of <see cref="VirtualMachine.Environment"/> if null.
        /// </summary>
        public IVMEnvironment? Environment { get; set; }

        /// <summary>
        /// Its console, which the processes it starts share; the VM's if null. It can type
        /// to the program if it's an <see cref="IVMInteractiveConsole"/>.
        /// </summary>
        public IVMConsole? Console { get; set; }

        /// <summary>
        /// Whether its memory is given back to the VM when it ends, which it should be if the
        /// VM goes on running others. If not, diagnostics can still look at it.
        /// </summary>
        public bool FreeMemoryOnExit { get; set; } = true;
    }
}
