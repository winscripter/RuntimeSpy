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
using System.Runtime.CompilerServices;
using Xunit;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core.Tests {
    public class VirtualMachineTests {
        sealed class NoConsole : IVMConsole {
            public void Write(VMStandardStream stream, ReadOnlySpan<byte> data) {
            }
        }

        static string GetWarmUpProgram(string name, [CallerFilePath] string path = "") {
            return Path.Combine(Path.GetDirectoryName(path)!, "../../RuntimeSpy/devenv/wwwroot/vmfiles", name);
        }

        [Theory]
        [InlineData("vminit32.exe")]
        [InlineData("vminit64.exe")]
        public void InstructionsRetired_CountsEndedProcessesCompletely(string name) {
            VMDisk disk = new();
            disk.FileSystem.WriteAllBytes("/C/" + name, File.ReadAllBytes(GetWarmUpProgram(name)));
            disk.RecalculateUsage();
            using VirtualMachine.VirtualMachine vm = new(16 * 1024 * 1024, disk, new NoConsole());

            ulong total = 0;
            for (int i = 0; i < 2; i++) {
                VMProcess process = vm.StartProcess("C:\\" + name);
                vm.Run(100_000);
                Assert.Equal(123456789U, process.ExitCode);
                total += process.InstructionsRetired;
                Assert.Equal(total, vm.InstructionsRetired);
            }
        }
    }
}
