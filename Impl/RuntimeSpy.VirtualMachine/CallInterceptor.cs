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
    /// Lets managed code take over when the CPU is about to execute a given address.
    /// The CPU asks before decoding each instruction.
    /// </summary>
    internal interface IX86CallInterceptor {
        /// <summary>
        /// Whether execution at <paramref name="target"/> is handled by managed code.
        /// </summary>
        bool InterceptsCall(ulong target);

        /// <summary>
        /// Runs the managed code for <paramref name="target"/>. It is responsible for
        /// leaving the CPU in a consistent state, including returning to the caller.
        /// </summary>
        void InterceptCall(ulong target);
    }
}
