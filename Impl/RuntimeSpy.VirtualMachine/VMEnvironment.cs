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

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// The default environment of a process in the VM: a few variables a Windows
    /// process expects, pointing into the VM's own disk. Nothing is taken from the host.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Like Windows, a value can be at most 32,767 characters long. On top of that, the
    /// whole environment (names, values and separators) is capped at
    /// <see cref="MaxTotalChars"/> characters, so a program can't grow host memory by
    /// setting variables in a loop.
    /// </para>
    /// <para>
    /// Names are matched case-insensitively and keep the casing they were first set with.
    /// </para>
    /// </remarks>
    public sealed class VMEnvironment : IVMEnvironment {
        public const int MaxValueChars = 32767;
        public const int MaxTotalChars = 1024 * 1024;

        private readonly Dictionary<string, int> indices = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<KeyValuePair<string, string>> variables = new();
        private long totalChars;

        /// <summary>
        /// Creates an environment with the defaults: PATH, SystemRoot, windir and SystemDrive.
        /// </summary>
        public VMEnvironment() {
            TrySetVariable("PATH", @"C:\Windows\System32;C:\Windows");
            TrySetVariable("SystemDrive", "C:");
            TrySetVariable("SystemRoot", @"C:\Windows");
            TrySetVariable("windir", @"C:\Windows");
        }

        /// <summary>
        /// Creates an environment with these variables only, as a new process gets them.
        /// Those that aren't valid, or don't fit in the limits, are left out.
        /// </summary>
        /// <param name="variables">The variables, by name and value.</param>
        public VMEnvironment(IEnumerable<KeyValuePair<string, string>> variables) {
            foreach (KeyValuePair<string, string> variable in variables)
                TrySetVariable(variable.Key, variable.Value);
        }

        /// <inheritdoc/>
        public bool TryGetVariable(string name, out string? value) {
            if (indices.TryGetValue(name, out int index)) {
                value = variables[index].Value;
                return true;
            }

            value = null;
            return false;
        }

        /// <inheritdoc/>
        /// <remarks>
        /// A name must be non-empty and can't contain '=' (except as its first character,
        /// as Windows allows for its per-drive variables) or a NUL.
        /// </remarks>
        public bool TrySetVariable(string name, string? value) {
            if (name.Length == 0 || name.IndexOf('=', 1) >= 0 || name.IndexOf('\0') >= 0 || name.Length > MaxValueChars)
                return false;

            bool exists = indices.TryGetValue(name, out int index);
            long oldChars = exists ? variables[index].Key.Length + variables[index].Value.Length + 2 : 0;

            if (value is null) {
                if (exists) {
                    variables.RemoveAt(index);
                    RebuildIndices();
                    totalChars -= oldChars;
                }

                return true;
            }

            if (value.Length > MaxValueChars || value.IndexOf('\0') >= 0)
                return false;

            string key = exists ? variables[index].Key : name;
            long newChars = key.Length + value.Length + 2;

            if (totalChars - oldChars + newChars > MaxTotalChars)
                return false;

            if (exists) {
                variables[index] = new KeyValuePair<string, string>(key, value);
            } else {
                indices.Add(key, variables.Count);
                variables.Add(new KeyValuePair<string, string>(key, value));
            }

            totalChars += newChars - oldChars;
            return true;
        }

        /// <inheritdoc/>
        public IReadOnlyList<KeyValuePair<string, string>> GetVariables() => variables.ToArray();

        private void RebuildIndices() {
            indices.Clear();

            for (int i = 0; i < variables.Count; i++)
                indices.Add(variables[i].Key, i);
        }
    }
}
