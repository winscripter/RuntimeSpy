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

using Microsoft.JSInterop;
using RuntimeSpy;
using RuntimeSpy.VirtualMachine;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace devenv.Programs {
    /// <summary>
    /// The environment variables of the programs in <see cref="VM.Instance"/>, which the
    /// browser remembers until the next visit.
    /// </summary>
    public sealed class EnvironmentStore {
        const string StorageKey = "runtimespy.environment";

        readonly IJSRuntime js;

        public EnvironmentStore(IJSRuntime js) {
            this.js = js;
        }

        /// <summary>
        /// Gives the VM the variables saved earlier, if there are any that can be read.
        /// </summary>
        /// <returns>A task that completes when programs started from then on get them.</returns>
        public async Task LoadAsync() {
            try {
                string? saved = await js.InvokeAsync<string?>("localStorage.getItem", StorageKey);

                if (saved != null && JsonNode.Parse(saved) is JsonObject variables) {
                    VM.Instance.Environment = new VMEnvironment(
                        variables.Select(v => KeyValuePair.Create(v.Key, v.Value?.GetValue<string>() ?? "")).ToArray());
                }
            } catch (Exception e) when (e is JSException or JsonException or InvalidOperationException or ArgumentException) {
                // Storage may be turned off, or hold something else. The defaults do.
                Console.WriteLine(e);
            }
        }

        /// <summary>
        /// Lets programs find .NET, unless the variables for that are set already.
        /// </summary>
        /// <param name="folder">The folder with dotnet.exe, as programs in the VM see it.</param>
        /// <param name="bitness">Whether it's for 32-bit or 64-bit programs: 32 or 64.</param>
        /// <returns>A task that completes when the variables are saved.</returns>
        public async Task AddDotNetAsync(string folder, int bitness) {
            VMEnvironment environment = new(VM.Instance.Environment.GetVariables());

            // Programs for .NET 5 and earlier only know the second one.
            foreach (string name in bitness == 32 ? new[] { "DOTNET_ROOT_X86", "DOTNET_ROOT(x86)" } : ["DOTNET_ROOT_X64", "DOTNET_ROOT"]) {
                if (!environment.TryGetVariable(name, out _)) {
                    environment.TrySetVariable(name, folder);
                }
            }

            environment.TryGetVariable("PATH", out string? path);
            string[] folders = (path ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries);

            if (!folders.Any(f => f.TrimEnd('\\').Equals(folder, StringComparison.OrdinalIgnoreCase))) {
                environment.TrySetVariable("PATH", string.Join(';', folders.Append(folder)));
            }

            await ApplyAsync(environment);
        }

        /// <summary>
        /// Gives programs started from now on these variables, and saves them.
        /// </summary>
        /// <param name="environment">The variables. They're copied.</param>
        /// <returns>
        /// Whether they were saved. If not, such as because the browser's storage is full or
        /// turned off, they apply until the page is closed.
        /// </returns>
        public async Task<bool> ApplyAsync(VMEnvironment environment) {
            IReadOnlyList<KeyValuePair<string, string>> variables = environment.GetVariables();
            VM.Instance.Environment = new VMEnvironment(variables);

            // Without the serializer, which needs reflection that publishing may trim.
            JsonObject json = new();

            foreach (KeyValuePair<string, string> variable in variables) {
                json[variable.Key] = JsonValue.Create(variable.Value);
            }

            try {
                await js.InvokeVoidAsync("localStorage.setItem", StorageKey, json.ToJsonString());
                return true;
            } catch (JSException e) {
                Console.WriteLine(e);
                return false;
            }
        }
    }
}
