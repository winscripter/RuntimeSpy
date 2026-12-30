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
    /// What a VM's programs were doing when <see cref="VirtualMachine.RunSlice"/> returned.
    /// </summary>
    public enum VMRunState {
        /// <summary>
        /// They have more to run.
        /// </summary>
        Running,

        /// <summary>
        /// All of them wait, and one's timeout ends its wait after <see cref="VirtualMachine.IdleTime"/>.
        /// </summary>
        Sleeping,

        /// <summary>
        /// All of them wait, and only something outside the VM can wake one: the user typing,
        /// or the host's end of a pipe.
        /// </summary>
        WaitingForHost,

        /// <summary>
        /// Nothing is left to run: every process has ended, or only suspended threads are left.
        /// </summary>
        Finished,
    }
}
