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

using System.Diagnostics.CodeAnalysis;
using RuntimeSpy.VirtualMachine.ABI;

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// The system DLLs the VM implements itself, rather than loading from its disk, and which
    /// of the implemented functions each one exports.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every implemented function belongs to a library, which win64.json's "library" says
    /// (see the ABI generators): "kernel32" by default, another system DLL's name such as
    /// "advapi32", or a C runtime group such as "ucrt-math". The DLL names map onto them as
    /// on Windows:
    /// </para>
    /// <list type="bullet">
    /// <item><description>kernel32.dll and kernelbase.dll export the "kernel32" functions.</description></item>
    /// <item><description>advapi32.dll, user32.dll, shell32.dll, ole32.dll and oleaut32.dll export their own library's functions.</description></item>
    /// <item><description>ntdll.dll exports the "ntdll" functions, and the Rtl* functions of "kernel32", which are really ntdll's (kernel32 forwards to them).</description></item>
    /// <item><description>The api-ms-win-core-* API sets export the "kernel32", "advapi32" and "combase" functions: Windows moved much of advapi32 (the registry, security) into them, and the WinRT sets (api-ms-win-core-winrt-*) are combase's.</description></item>
    /// <item><description>combase.dll exports its own library's functions (RoInitialize and the like), and so does version.dll (file version information).</description></item>
    /// <item><description>ucrtbase.dll and msvcrt.dll (MinGW's C runtime) export every C runtime group.</description></item>
    /// <item><description>
    /// The api-ms-win-crt-&lt;group&gt;-lX-Y-Z.dll API sets export every C runtime group too,
    /// not just their own: programs don't always import from the set the group names say
    /// (clrjit.dll imports _fdopen, a stdio function, from the math set). The groups only
    /// organize the implementation.
    /// </description></item>
    /// </list>
    /// <para>
    /// An emulated DLL is there even while the VM implements none of its functions: imports
    /// from it always bind, and calling one that isn't implemented is what reports it. So a
    /// program gets as far as its first call the VM can't make yet.
    /// </para>
    /// <para>
    /// A core API set exports any of those functions, not just its own share of them:
    /// telling them apart would need Windows' own API set schema, and no program suffers
    /// from finding a function in a set that doesn't really have it.
    /// </para>
    /// </remarks>
    internal static class EmulatedLibraries {
        private const string Kernel32 = "kernel32";
        private const string Advapi32 = "advapi32";
        private const string Ntdll = "ntdll";
        private const string Combase = "combase";
        private const string CrtPrefix = "ucrt-";

        /// <summary>
        /// What the api-ms-win-core-* API sets export: the "kernel32", "advapi32" and "combase" functions.
        /// </summary>
        private const string Core = "core";

        /// <summary>
        /// The system DLLs that export just their own library, which has their name.
        /// </summary>
        private static readonly string[] OwnLibraries = { "advapi32", "user32", "shell32", "ole32", "oleaut32", "ntdll", "combase", "version" };

        /// <summary>
        /// What ucrtbase.dll and msvcrt.dll export: every C runtime group.
        /// </summary>
        private const string AllCrt = "ucrt";

        private const string CoreApiSetPrefix = "api-ms-win-core-";
        private const string CrtApiSetPrefix = "api-ms-win-crt-";

        /// <summary>
        /// Whether the VM implements a DLL itself.
        /// </summary>
        /// <param name="fileName">The DLL's file name, such as <c>kernel32.dll</c>.</param>
        /// <returns>Whether it's emulated.</returns>
        public static bool IsEmulated(string fileName) => GetFamily(fileName) is not null;

        /// <summary>
        /// Whether an emulated DLL exports an implemented function.
        /// </summary>
        /// <param name="fileName">The DLL's file name.</param>
        /// <param name="function">The function's name.</param>
        /// <param name="bitness">The program's bitness, 32 or 64, whose bindings to look in.</param>
        /// <returns>Whether the DLL exports it and the VM implements it.</returns>
        public static bool Exports(string fileName, string function, int bitness) {
            string? family = GetFamily(fileName);
            string? library = bitness == 32 ? GeneratedWin32Bindings.GetLibrary(function) : GeneratedWin64Bindings.GetLibrary(function);

            if (family is null || library is null)
                return false;

            return family switch {
                AllCrt => library.StartsWith(CrtPrefix, StringComparison.Ordinal),
                Core => library is Kernel32 or Advapi32 or Combase,

                // kernel32's Rtl* functions are ntdll's, which kernel32 forwards to.
                Ntdll => library == Ntdll || (library == Kernel32 && function.StartsWith("Rtl", StringComparison.Ordinal)),
                _ => family == library,
            };
        }

        /// <summary>
        /// Which library an emulated DLL exports: "kernel32", another system DLL's name (such
        /// as "ntdll"), "core" for a core API set, or "ucrt" for the whole C runtime (ucrtbase,
        /// msvcrt and the C runtime API sets); null for a DLL that isn't emulated.
        /// </summary>
        private static string? GetFamily(string fileName) {
            string name = fileName.ToLowerInvariant();

            if (name is "kernel32.dll" or "kernelbase.dll")
                return Kernel32;

            if (name is "ucrtbase.dll" or "msvcrt.dll")
                return AllCrt;

            if (!name.EndsWith(".dll", StringComparison.Ordinal))
                return null;

            string stem = name.Substring(0, name.Length - ".dll".Length);

            if (Array.IndexOf(OwnLibraries, stem) >= 0)
                return stem;

            if (name.StartsWith(CoreApiSetPrefix, StringComparison.Ordinal) && TryGetApiSetGroup(name, CoreApiSetPrefix, out _))
                return Core;

            // Each C runtime API set exports the whole C runtime, as ucrtbase.dll does: programs
            // don't always import from the set the group names say (clrjit.dll imports _fdopen,
            // a stdio function, from api-ms-win-crt-math-l1-1-0.dll).
            if (name.StartsWith(CrtApiSetPrefix, StringComparison.Ordinal) && TryGetApiSetGroup(name, CrtApiSetPrefix, out _))
                return AllCrt;

            return null;
        }

        /// <summary>
        /// Gets the group of an API set's name, such as "math" from
        /// <c>api-ms-win-crt-math-l1-1-0.dll</c>: what's between the prefix and the version
        /// (<c>-lX-Y-Z</c>).
        /// </summary>
        private static bool TryGetApiSetGroup(string name, string prefix, out string? group) {
            group = null;

            // "-l" + major + "-" + minor + "-" + revision + ".dll", all digits.
            string stem = name.Substring(0, name.Length - ".dll".Length);
            string[] parts = stem.Substring(prefix.Length).Split('-');

            if (parts.Length < 4)
                return false;

            string level = parts[parts.Length - 3];

            if (level.Length < 2 || level[0] != 'l' || !IsDigits(level.Substring(1)) || !IsDigits(parts[parts.Length - 2]) || !IsDigits(parts[parts.Length - 1]))
                return false;

            group = string.Join("-", parts, 0, parts.Length - 3);
            return group.Length > 0;
        }

        private static bool IsDigits(string text) => text.Length > 0 && text.All(char.IsDigit);

        /// <summary>
        /// oleaut32.dll's exports by ordinal, as Windows numbers them, for programs that
        /// import them that way (as coreclr.dll does).
        /// </summary>
        private static readonly Dictionary<ushort, string> OleAut32Ordinals = new() {
            [2] = "SysAllocString",
            [4] = "SysAllocStringLen",
            [6] = "SysFreeString",
            [7] = "SysStringLen",
            [8] = "VariantInit",
            [9] = "VariantClear",
            [12] = "VariantChangeType",
            [16] = "SafeArrayDestroy",
            [17] = "SafeArrayGetDim",
            [18] = "SafeArrayGetElemsize",
            [20] = "SafeArrayGetLBound",
            [26] = "SafeArrayPutElement",
            [37] = "SafeArrayAllocData",
            [41] = "SafeArrayAllocDescriptorEx",
            [44] = "SafeArraySetRecordInfo",
            [77] = "SafeArrayGetVartype",
            [147] = "VariantChangeTypeEx",
            [149] = "SysStringByteLen",
            [150] = "SysAllocStringByteLen",
            [162] = "LoadRegTypeLib",
            [164] = "QueryPathOfRegTypeLib",
            [183] = "LoadTypeLibEx",
            [200] = "GetErrorInfo",
            [201] = "SetErrorInfo",
            [202] = "CreateErrorInfo",
            [228] = "VarCyFromDec",
            [323] = "GetRecordInfoFromTypeInfo",
            [411] = "SafeArrayCreateVector",
        };

        /// <summary>
        /// Gets the name of an emulated DLL's export from its ordinal.
        /// </summary>
        /// <param name="fileName">The DLL's file name.</param>
        /// <param name="ordinal">The export's ordinal.</param>
        /// <param name="function">The function's name.</param>
        /// <returns>Whether the DLL has an export with that ordinal the VM knows the name of.</returns>
        public static bool TryGetOrdinalName(string fileName, ushort ordinal, [NotNullWhen(true)] out string? function) {
            function = null;
            return GetFamily(fileName) == "oleaut32" && OleAut32Ordinals.TryGetValue(ordinal, out function);
        }
    }
}
