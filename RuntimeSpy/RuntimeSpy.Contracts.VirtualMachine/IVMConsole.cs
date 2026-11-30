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

namespace RuntimeSpy.Contracts.VirtualMachine {
    /// <summary>
    /// The standard streams of a program running in the VM.
    /// </summary>
    public enum VMStandardStream {
        Input,
        Output,
        Error
    }

    /// <summary>
    /// The console a program running in the VM writes to, such as a terminal pane in the IDE.
    /// </summary>
    /// <remarks>
    /// Output is passed as raw bytes rather than strings. The data is a view into guest
    /// memory: it is not copied, decoded or allocated on the host, so a program cannot
    /// make the host allocate memory by writing large or unterminated buffers.
    /// Implementations decide how to decode the bytes (for example with the console's
    /// code page) and must not keep the span after <see cref="Write"/> returns, because
    /// the program may change that memory.
    /// </remarks>
    public interface IVMConsole {
        /// <summary>
        /// Writes bytes the program sent to <paramref name="stream"/>.
        /// </summary>
        void Write(VMStandardStream stream, ReadOnlySpan<byte> data);
    }
}
