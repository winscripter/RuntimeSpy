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
    /// An import that kept a program from starting: a DLL that isn't on the VM's disk (and
    /// that the VM doesn't emulate), or a function a DLL doesn't export.
    /// </summary>
    public sealed class VMMissingImport {
        /// <summary>
        /// Creates the description of a missing import.
        /// </summary>
        /// <param name="dll">The DLL imported from, as the import table names it.</param>
        /// <param name="function">The function's name, or null for a missing DLL or an import by ordinal.</param>
        /// <param name="ordinal">The function's ordinal, for an import by ordinal; otherwise 0.</param>
        /// <param name="importedBy">The file name of the module whose import it is.</param>
        public VMMissingImport(string dll, string? function, ushort ordinal, string importedBy) {
            Dll = dll;
            Function = function;
            Ordinal = ordinal;
            ImportedBy = importedBy;
        }

        /// <summary>
        /// The DLL imported from, as the import table names it, such as <c>ADVAPI32.dll</c>.
        /// </summary>
        public string Dll { get; }

        /// <summary>
        /// The function the DLL doesn't export, or null if it's the DLL that's missing (or the
        /// import is by ordinal).
        /// </summary>
        public string? Function { get; }

        /// <summary>
        /// The ordinal the DLL doesn't export, for an import by ordinal; otherwise 0.
        /// </summary>
        public ushort Ordinal { get; }

        /// <summary>
        /// The file name of the module whose import it is: the executable, or a DLL it loads.
        /// </summary>
        public string ImportedBy { get; }

        /// <summary>
        /// Whether the DLL itself is missing, rather than one of its functions.
        /// </summary>
        public bool IsDllMissing => Function is null && Ordinal == 0;

        /// <summary>
        /// Describes it as Windows' loader error does, such as "apphost.exe needs
        /// ADVAPI32.dll, which isn't on the VM's disk."
        /// </summary>
        /// <returns>The description.</returns>
        public override string ToString() {
            if (IsDllMissing)
                return $"{ImportedBy} needs {Dll}, which isn't on the VM's disk.";

            string function = Function ?? $"#{Ordinal}";
            return $"{ImportedBy} imports {function} from {Dll}, which doesn't export it.";
        }
    }
}
