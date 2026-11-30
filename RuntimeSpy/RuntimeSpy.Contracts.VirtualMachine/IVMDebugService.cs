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

namespace RuntimeSpy.Contracts.VirtualMachine {
    /// <summary>
    /// The debug service allows access to debugger functions by the programs.
    /// </summary>
    public interface IVMDebugService {
        /// <summary>
        /// Hit a breakpoint.
        /// </summary>
        void Break();

        /// <summary>
        /// Shows a message from the program in the debugger, as OutputDebugString does.
        /// </summary>
        /// <param name="message">The message, as the program wrote it.</param>
        void Output(string message);
    }
}
