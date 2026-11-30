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
    /// <summary>
    /// What the VM's processes share: the namespace of named objects (events, mutexes,
    /// file mappings and the like) and of named pipes, the data in pipes, which threads own
    /// which mutexes, and the I/O operations in progress. A process's handles can refer to
    /// objects other processes created.
    /// </summary>
    internal sealed class KernelNamespace {
        /// <summary>
        /// The named objects.
        /// </summary>
        public NamedObjects Objects { get; } = new();

        /// <summary>
        /// The named pipes, by name, case-insensitively.
        /// </summary>
        public Dictionary<string, NamedPipe> Pipes { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// How many bytes all pipes hold.
        /// </summary>
        public long PipeBytes { get; set; }

        /// <summary>
        /// The I/O operations that haven't completed, of every process, in the order they started.
        /// </summary>
        public List<IoOperation> PendingIo { get; } = new();

        /// <summary>
        /// Which threads, of every process, own which mutexes.
        /// </summary>
        public MutexOwnership Mutexes { get; } = new();

        /// <summary>
        /// Starts processes for CreateProcess and finds them for OpenProcess, or null if the
        /// VM has no processes but the one.
        /// </summary>
        public IProcessLauncher? Launcher { get; set; }
    }
}
