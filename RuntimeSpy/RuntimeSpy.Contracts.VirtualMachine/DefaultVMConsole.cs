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

using System;
using System.IO;

namespace RuntimeSpy.Contracts.VirtualMachine {
    /// <summary>
    /// The default console: what programs in the VM write goes to the host process's own
    /// standard output and standard error, byte for byte.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The bytes are passed on as they are, without decoding, as Windows passes a program's
    /// WriteFile to a redirected standard handle; whatever reads the host's output decides
    /// how to show them. Nothing is buffered, so output appears in the order it's written.
    /// </para>
    /// <para>
    /// The host's streams are opened when the console is created and stay open for its
    /// lifetime; they belong to the host process, so the console never closes them.
    /// </para>
    /// </remarks>
    public sealed class DefaultVMConsole : IVMConsole {
        private readonly Stream output;
        private readonly Stream error;

        /// <summary>
        /// Creates a console that writes to the host's standard output and standard error.
        /// </summary>
        public DefaultVMConsole() {
            output = Console.OpenStandardOutput();
            error = Console.OpenStandardError();
        }

        /// <inheritdoc/>
        /// <remarks>
        /// <see cref="VMStandardStream.Error"/> goes to the host's standard error; anything
        /// else to its standard output.
        /// </remarks>
        public void Write(VMStandardStream stream, ReadOnlySpan<byte> data) {
            Stream target = stream == VMStandardStream.Error ? error : output;
            target.Write(data);
            target.Flush();
        }
    }
}
