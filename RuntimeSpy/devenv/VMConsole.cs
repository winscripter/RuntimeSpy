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

using RuntimeSpy.UI.Razor.Components;
using RuntimeSpy.VirtualMachine;

namespace devenv {
    public class VMConsole {
        private readonly VirtualMachine vm;
        private readonly ConsoleComponent cc;

        public VMConsole(VirtualMachine vm, ConsoleComponent cc) {
            this.vm = vm;
            this.cc = cc;
        }

        public async Task InitializeAsync() {
            await cc.WhenAttached;
            await cc.WriteLineAsync("RuntimeSpy Virtual Machine Console");
            await cc.WriteLineAsync("Copyright (c) 2023-2026, RuntimeSpy and Contributors");
            await cc.WriteLineAsync("Licensed under GPLv3 License");
            await cc.WriteLineAsync(string.Empty);
            await VMCoreAsync();
        }

        private async Task VMCoreAsync() {
            while (true) {
                await cc.WriteLineAsync("VMC >> ");
                string command = await cc.ReadLineAsync();

                if (command.Equals("help", StringComparison.InvariantCultureIgnoreCase)) {
                    await HelpAsync();
                    continue;
                }
                else if (command.Equals("vminfo", StringComparison.InvariantCultureIgnoreCase)) {
                    await SpecAsync();
                    continue;
                }
                else if (command.StartsWith("proc ", StringComparison.InvariantCultureIgnoreCase)) {
                    //await ProcAsync();
                    continue;
                }
                else if (command.Equals("shutdown", StringComparison.InvariantCultureIgnoreCase)) {
                   // await ShutdownAsync();
                    continue;
                }
                else if (command.StartsWith("expand ", StringComparison.InvariantCultureIgnoreCase)) {
                    //await ExpandAsync();
                    continue;
                }
                else if (command.Equals("envall", StringComparison.InvariantCultureIgnoreCase)) {
                    //await EnvallAsync();
                    continue;
                }
            }
        }

        private async Task HelpAsync() {
            await cc.WriteLineAsync("Help not yet supported");
        }

        private async Task SpecAsync() {
            await cc.WriteLineAsync("Kernel information");
            await cc.WriteLineAsync(string.Empty);
            await cc.WriteLineAsync($"    ---- Memory ----");
            await cc.WriteLineAsync($"    RAM: {this.vm.RAM / (1024f * 1024)}MB");
            await cc.WriteLineAsync($"    Committed Pages: {this.vm.CommittedPages}");
            await cc.WriteLineAsync($"    Total Pages: {this.vm.TotalPages}");
            await cc.WriteLineAsync(string.Empty);
            await cc.WriteLineAsync($"    ---- Storage ----");
            await cc.WriteLineAsync($"    Used space: {this.vm.StorageUsagePercentage}%");
        }
    }
}
