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
using System.Buffers;

namespace devenv.Programs {
    /// <summary>
    /// The console of a program running in the VM: keeps what the program writes until the
    /// terminal takes it (<see cref="TakeOutput"/>), and what the user types until the
    /// program reads it.
    /// </summary>
    sealed class ProgramConsole : IVMInteractiveConsole {
        /// <summary>
        /// The most output kept between two slices of the VM. A program that writes more at
        /// once loses the oldest of it, which would scroll out of the terminal anyway.
        /// </summary>
        const int MaxPendingOutput = 1024 * 1024;

        readonly ArrayBufferWriter<byte> output = new();

        public ProgramConsole() {
            Input = new VMConsoleInput(WriteText);
        }

        /// <summary>
        /// What the user types.
        /// </summary>
        public VMConsoleInput Input { get; }

        /// <inheritdoc/>
        public bool HasInput => Input.HasInput;

        /// <inheritdoc/>
        public int Read(Span<byte> destination) => Input.Read(destination);

        /// <inheritdoc/>
        public void Write(VMStandardStream stream, ReadOnlySpan<byte> data) {
            if (data.Length > MaxPendingOutput) {
                data = data.Slice(data.Length - MaxPendingOutput);
            }
            if (output.WrittenCount + data.Length > MaxPendingOutput) {
                output.Clear();
            }
            output.Write(data);
        }

        /// <summary>
        /// Writes text of the IDE's own, such as the echo of what the user types.
        /// </summary>
        public void WriteText(string text) {
            Write(VMStandardStream.Output, System.Text.Encoding.UTF8.GetBytes(text));
        }

        /// <summary>
        /// Takes what was written since the last call.
        /// </summary>
        /// <returns>The bytes, or null if there are none.</returns>
        public byte[]? TakeOutput() {
            if (output.WrittenCount == 0) {
                return null;
            }
            byte[] bytes = output.WrittenSpan.ToArray();
            output.Clear();
            return bytes;
        }
    }
}
