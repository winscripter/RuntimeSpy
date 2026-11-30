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
using Zio;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    /// <summary>
    /// An object that handles refer to. Several handles can refer to the same object
    /// (for example after DuplicateHandle); it is closed when the last one is.
    /// </summary>
    internal abstract class KernelObject {
        private int references = 1;

        /// <summary>
        /// The namespace it's registered in under <see cref="Name"/>, or null if it's unnamed.
        /// </summary>
        public NamedObjects? Directory { get; set; }

        /// <summary>
        /// Its full name in <see cref="Directory"/>, such as <c>Local\Ready</c>, or null.
        /// </summary>
        public string? Name { get; set; }

        public void AddReference() => references++;

        /// <summary>
        /// Drops one reference and closes the object when none are left. A named object
        /// leaves the namespace then, as on Windows.
        /// </summary>
        public void Release() {
            if (--references != 0)
                return;

            if (Directory is not null && Name is not null)
                Directory.Remove(Name, this);

            OnClose();
        }

        protected virtual void OnClose() {
        }
    }

    /// <summary>
    /// One of the process's standard streams, backed by the VM's console.
    /// </summary>
    internal sealed class ConsoleObject : KernelObject {
        public ConsoleObject(VMStandardStream stream) {
            Stream = stream;
        }

        public VMStandardStream Stream { get; }
    }

    /// <summary>
    /// An open file on the VM's disk. Handles duplicated from one another share it,
    /// and with it the file pointer.
    /// </summary>
    internal sealed class FileObject : KernelObject {
        public FileObject(Stream stream, UPath path) {
            Stream = stream;
            Path = path;
        }

        /// <summary>
        /// The file's data. Its position is the file pointer.
        /// </summary>
        public Stream Stream { get; }

        /// <summary>
        /// Where the file lives on the VM's disk, with the casing stored on disk.
        /// </summary>
        public UPath Path { get; }

        /// <summary>
        /// Whether it was opened for overlapped I/O (FILE_FLAG_OVERLAPPED): reads and writes
        /// need an OVERLAPPED, whose offset they use instead of the file pointer.
        /// </summary>
        public bool Overlapped { get; set; }

        protected override void OnClose() => Stream.Dispose();
    }

    /// <summary>
    /// A process of the VM. The process itself holds a reference while it runs, and handles
    /// to it (of its own or of other processes) keep it after it exits, for its exit code.
    /// It's signaled once the process exits.
    /// </summary>
    internal sealed class ProcessObject : WaitableObject {
        /// <summary>
        /// STILL_ACTIVE: the exit code of a process that's running.
        /// </summary>
        public const uint StillActive = 259;

        public ProcessObject(uint id) {
            Id = id;
        }

        /// <summary>
        /// The process's ID.
        /// </summary>
        public uint Id { get; }

        /// <summary>
        /// Whether the process has exited.
        /// </summary>
        public bool Exited { get; set; }

        /// <summary>
        /// Its exit code: STILL_ACTIVE until it exits.
        /// </summary>
        public uint ExitCode { get; set; } = StillActive;

        /// <summary>
        /// Ends the process at once with an exit code, as TerminateProcess does; null once
        /// it has exited, or for a process that ends itself only.
        /// </summary>
        public Action<uint>? Terminate { get; set; }

        public override bool IsSignaled => Exited;
    }
}
