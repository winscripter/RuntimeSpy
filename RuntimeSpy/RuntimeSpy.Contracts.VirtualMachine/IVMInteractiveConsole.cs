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
    /// A console that programs in the VM can also read from, such as a terminal the user
    /// types in. On a console that's only an <see cref="IVMConsole"/>, standard input is
    /// always at its end.
    /// </summary>
    /// <remarks>
    /// Input comes a line at a time, like a Windows console in its default mode: a program
    /// that reads waits until the user presses Enter.
    /// </remarks>
    public interface IVMInteractiveConsole : IVMConsole {
        /// <summary>
        /// Whether <see cref="Read"/> has something to give now: a line, or the end of the input.
        /// </summary>
        bool HasInput { get; }

        /// <summary>
        /// Reads from the first line that hasn't been read completely, but never past its
        /// end. Only called while <see cref="HasInput"/> is true.
        /// </summary>
        /// <param name="destination">Receives UTF-8 bytes. A line ends with "\r\n".</param>
        /// <returns>How many bytes were read; 0 at the end of the input (Ctrl+Z).</returns>
        int Read(Span<byte> destination);
    }
}
