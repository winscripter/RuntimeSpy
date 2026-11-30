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
using RuntimeSpy.VirtualMachine;
using System;
using TheVM = RuntimeSpy.VirtualMachine.VirtualMachine;

namespace RuntimeSpy {
    public static class VM {
        const int DefaultRAM = 128 * 1024 * 1024;
        const int DefaultStorage = 256 * 1024 * 1024;

        public static readonly TheVM Instance = new(
            ram: DefaultRAM,
            disk: new VMDisk(DefaultStorage),
            console: new DefaultVMConsole(),
            safetyCheck: new DllLoadSafetyCheck(),
            startTimeUtc: DateTime.Now);
    }
}
