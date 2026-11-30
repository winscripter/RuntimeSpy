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

using System.Collections.Generic;

namespace RuntimeSpy.Contracts.VirtualMachine {
    /// <summary>
    /// The environment variables of the process running in the VM, such as PATH.
    /// </summary>
    /// <remarks>
    /// These belong to the VM alone: they never come from, or reach, the host's
    /// environment. Names are matched case-insensitively, as on Windows.
    /// </remarks>
    public interface IVMEnvironment {
        /// <summary>
        /// Gets a variable.
        /// </summary>
        /// <param name="name">The variable's name.</param>
        /// <param name="value">Its value, or null if it isn't set.</param>
        /// <returns>Whether it is set.</returns>
        bool TryGetVariable(string name, out string? value);

        /// <summary>
        /// Sets or removes a variable.
        /// </summary>
        /// <param name="name">The variable's name.</param>
        /// <param name="value">The new value, or null to remove the variable.</param>
        /// <returns>False if the name or value is invalid or too long, or the environment would grow too large.</returns>
        bool TrySetVariable(string name, string? value);

        /// <summary>
        /// Gets all variables, in the order they were first set.
        /// </summary>
        /// <returns>The variables.</returns>
        IReadOnlyList<KeyValuePair<string, string>> GetVariables();
    }
}
