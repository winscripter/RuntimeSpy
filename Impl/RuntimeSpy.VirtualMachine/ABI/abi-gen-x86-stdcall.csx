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
//
//
//  abi-gen-x86-stdcall.csx generates C# dispatchers implementing calling conventions
//  that directly modify VM state to provide parameters and return types for
//  existing DLL implementations.
//  Generated code uses the 32-bit Windows __stdcall ABI:
//    - Arguments are pushed right-to-left, so on entry [ESP] is the return address
//      and the first argument is at [ESP+4].
//    - Every argument occupies at least one 4-byte slot; 64-bit values take two.
//    - Integers and pointers return in EAX, 64-bit integers in EDX:EAX, and
//      floating-point values in ST(0).
//    - Structures larger than 8 bytes return through a hidden pointer passed as
//      the first argument; the pointer is also returned in EAX.
//    - The callee removes its arguments from the stack (equivalent to "ret N").
//
//  Functions marked "convention": "cdecl" in the dataset (the C runtime's, such as the
//  math functions) use the 32-bit __cdecl ABI instead, which differs only in that the
//  caller removes the arguments: the callee pops just the return address ("ret"),
//  including for a hidden structure-return pointer, as MSVC and MinGW do on Windows.
//  Without the property, a function is __stdcall. On Win64 there's one convention, so
//  abi-gen-x8664.csx ignores it.
//
//  The dataset is shared with abi-gen-x8664.csx (win64.json): a function's signature
//  is the same under both ABIs, only the marshalling differs. Use the "ptr" type for
//  pointers and handles: it is 4 bytes here and 8 bytes on Win64, and the managed
//  implementation always receives it as a ulong guest address.
//
//  Run from this directory:
//    csi abi-gen-x86-stdcall.csx

#r "..\..\..\Assemblies\net45\Newtonsoft.Json.dll"

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;

const string baseName = "WindowsMethods";

public sealed class ParameterSpec {
    [JsonProperty("type")]
    public string TypeName { get; set; }

    [JsonProperty("name")]
    public string Name { get; set; }
}

public sealed class MethodSpec {
    [JsonProperty("return")]
    public string ReturnType { get; set; }

    [JsonProperty("name")]
    public string Name { get; set; }

    [JsonProperty("returnsz")]
    public int ReturnSize { get; set; }

    [JsonProperty("parameters")]
    public List<ParameterSpec> Parameters { get; set; }

    /// <summary>
    /// "stdcall" (or null, the default) or "cdecl": who removes the arguments on 32-bit.
    /// </summary>
    [JsonProperty("convention")]
    public string Convention { get; set; }

    public bool IsCdecl => Convention == "cdecl";

    /// <summary>
    /// Which emulated library exports it: "kernel32" (or null, the default) for kernel32.dll
    /// and the api-ms-win-core-* sets; "advapi32", "user32", "shell32", "ole32" or "oleaut32"
    /// for those DLLs; or "ucrt-&lt;group&gt;" for the C runtime (ucrtbase.dll, msvcrt.dll, and
    /// api-ms-win-crt-&lt;group&gt;-*.dll), such as "ucrt-math".
    /// </summary>
    [JsonProperty("library")]
    public string Library { get; set; }
}

public static class StdcallClassifier {
    public static bool IsSupportedScalar(string type) {
        switch (type) {
            case "byte":
            case "sbyte":
            case "short":
            case "ushort":
            case "int":
            case "uint":
            case "long":
            case "ulong":
            case "IntPtr":
            case "UIntPtr":
            case "ptr":
            case "bool":
            case "float":
            case "double":
                return true;

            default:
                return false;
        }
    }

    /// <summary>
    /// The C# type the managed implementation uses for a dataset type. Dataset types
    /// are C# type names, except "ptr", which is a guest address kept as a ulong.
    /// </summary>
    public static string GetCSharpType(string type) {
        return type == "ptr" ? "ulong" : type;
    }

    /// <summary>
    /// Number of bytes an argument occupies on the stack.
    /// </summary>
    public static int GetStackSize(string type) {
        switch (type) {
            case "long":
            case "ulong":
            case "double":
                return 8;

            default:
                return 4;
        }
    }
}

public static class StdcallAbiGenerator {
    public static string Generate(IEnumerable<MethodSpec> methods) {
        StringBuilder output = new StringBuilder();
        HashSet<string> names = new HashSet<string>();

        output.AppendLine(@"// Copyright (C) 2023-2026, RuntimeSpy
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
using RuntimeSpy.VirtualMachine.API.Windows;
using RuntimeSpy.VirtualMachine.Memory;");
        output.AppendLine();
        output.AppendLine("namespace RuntimeSpy.VirtualMachine.ABI {");
        output.AppendLine("    internal static class GeneratedWin32Bindings {");

        List<string> generatedNames = new List<string>();
        List<MethodSpec> generatedMethods = new List<MethodSpec>();

        foreach (MethodSpec method in methods) {
            Validate(method);

            if (!names.Add(method.Name))
                throw new InvalidOperationException("Duplicate method: " + method.Name);

            GenerateMethod(output, method);
            generatedNames.Add(method.Name);
            generatedMethods.Add(method);
        }

        GenerateDispatcher(output, generatedNames);
        GenerateLibraries(output, generatedMethods);

        output.AppendLine("    }");

        output.AppendLine();
        GenerateMemoryHelper(output);
        output.AppendLine("}");

        return output.ToString();
    }

    /// <summary>
    /// Generates TryInvoke, which dispatches an imported function by name. Each
    /// Invoke_ method performs the stdcall (or cdecl) return itself.
    /// </summary>
    private static void GenerateDispatcher(StringBuilder output, List<string> methodNames) {
        output.AppendLine("        public static bool TryInvoke(string name, " + baseName + " host, IVMABIWin32Registers registers, GuestMemory memory) {");
        output.AppendLine("            switch (name) {");

        foreach (string name in methodNames) {
            output.AppendLine("                case \"" + name + "\":");
            output.AppendLine("                    Invoke_" + name + "(host, registers, memory);");
            output.AppendLine("                    return true;");
        }

        output.AppendLine("                default:");
        output.AppendLine("                    return false;");
        output.AppendLine("            }");
        output.AppendLine("        }");

        // Contains tells the loader which functions exist, for GetProcAddress.
        output.AppendLine();
        output.AppendLine("        public static bool Contains(string name) {");
        output.AppendLine("            switch (name) {");

        foreach (string name in methodNames)
            output.AppendLine("                case \"" + name + "\":");

        output.AppendLine("                    return true;");
        output.AppendLine("                default:");
        output.AppendLine("                    return false;");
        output.AppendLine("            }");
        output.AppendLine("        }");
    }

    /// <summary>
    /// Generates GetLibrary, which tells the loader which emulated library exports each
    /// function: "kernel32" unless the dataset says otherwise, or null if there's no such
    /// function.
    /// </summary>
    private static void GenerateLibraries(StringBuilder output, List<MethodSpec> methods) {
        Dictionary<string, List<string>> byLibrary = new Dictionary<string, List<string>>();

        foreach (MethodSpec method in methods) {
            if (method.Library == null || method.Library == "kernel32")
                continue;

            if (!byLibrary.TryGetValue(method.Library, out List<string> names)) {
                names = new List<string>();
                byLibrary.Add(method.Library, names);
            }

            names.Add(method.Name);
        }

        output.AppendLine();
        output.AppendLine("        public static string GetLibrary(string name) {");
        output.AppendLine("            switch (name) {");

        foreach (KeyValuePair<string, List<string>> library in byLibrary) {
            foreach (string name in library.Value)
                output.AppendLine("                case \"" + name + "\":");

            output.AppendLine("                    return \"" + library.Key + "\";");
        }

        output.AppendLine("                default:");
        output.AppendLine("                    return Contains(name) ? \"kernel32\" : null;");
        output.AppendLine("            }");
        output.AppendLine("        }");
    }

    private static void Validate(MethodSpec method) {
        ValidateIdentifier(method.Name);

        if (method.Library != null && Array.IndexOf(SystemLibraries, method.Library) < 0 && !IsCrtLibrary(method.Library))
            throw new NotSupportedException("Unsupported library for " + method.Name + ": " + method.Library);

        if (method.Convention != null && method.Convention != "stdcall" && method.Convention != "cdecl")
            throw new NotSupportedException("Unsupported calling convention for " + method.Name + ": " + method.Convention);

        if (method.Parameters == null)
            method.Parameters = new List<ParameterSpec>();

        if (method.ReturnType != "void" &&
            !StdcallClassifier.IsSupportedScalar(method.ReturnType) &&
            method.ReturnType != "byte[]")
            throw new NotSupportedException("Unsupported return type: " + method.ReturnType);

        if (method.ReturnType == "byte[]" && method.ReturnSize <= 8)
            throw new ArgumentException("Indirect structure returns must exceed 8 bytes.");

        if (method.ReturnType != "byte[]" && method.ReturnSize != 0)
            throw new ArgumentException("ReturnSize is only valid for byte[] returns.");

        if (method.Parameters.Count > 1024)
            throw new ArgumentException("Too many parameters.");

        foreach (ParameterSpec parameter in method.Parameters) {
            ValidateIdentifier(parameter.Name);

            if (!StdcallClassifier.IsSupportedScalar(parameter.TypeName))
                throw new NotSupportedException("Unsupported parameter: " + parameter.TypeName);
        }
    }

    /// <summary>
    /// The system DLLs whose functions the VM can implement, as "library" names them.
    /// </summary>
    private static readonly string[] SystemLibraries = { "kernel32", "advapi32", "user32", "shell32", "ole32", "oleaut32", "ntdll", "combase", "version" };

    /// <summary>
    /// Whether a library name is a C runtime group: "ucrt-" and lowercase letters, as in
    /// the api-ms-win-crt-&lt;group&gt;-l1-1-0.dll names.
    /// </summary>
    private static bool IsCrtLibrary(string library) {
        if (!library.StartsWith("ucrt-", StringComparison.Ordinal) || library.Length == 5)
            return false;

        for (int i = 5; i < library.Length; i++) {
            if (library[i] < 'a' || library[i] > 'z')
                return false;
        }

        return true;
    }

    private static void ValidateIdentifier(string name) {
        if (string.IsNullOrEmpty(name))
            throw new ArgumentException("Empty identifier.");

        if (!(char.IsLetter(name[0]) || name[0] == '_'))
            throw new ArgumentException("Invalid identifier: " + name);

        for (int i = 1; i < name.Length; i++) {
            if (!(char.IsLetterOrDigit(name[i]) || name[i] == '_'))
                throw new ArgumentException("Invalid identifier: " + name);
        }
    }

    private static void GenerateMethod(StringBuilder output, MethodSpec method) {
        bool indirectReturn = method.ReturnType == "byte[]";

        output.AppendLine("        public static void Invoke_" + method.Name + "(" + baseName + " host, IVMABIWin32Registers registers, GuestMemory memory) {");
        output.AppendLine("            uint esp = registers.Esp;");

        // [ESP] holds the return address; arguments start right after it.
        int offset = 4;

        if (indirectReturn) {
            output.AppendLine("            uint returnBuffer = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, " + offset + "));");
            offset += 4;
        }

        List<string> arguments = new List<string>();

        for (int i = 0; i < method.Parameters.Count; i++) {
            ParameterSpec parameter = method.Parameters[i];
            int size = StdcallClassifier.GetStackSize(parameter.TypeName);

            string rawName = "raw" + i;
            string valueName = "arg" + i;
            string read = size == 8 ? "ReadUInt64" : "ReadUInt32";

            output.AppendLine("            ulong " + rawName + " = Win32Memory." + read + "(memory, Win32Memory.Add(esp, " + offset + "));");
            output.AppendLine("            " + StdcallClassifier.GetCSharpType(parameter.TypeName) + " " + valueName + " = " + ConvertArgument(parameter.TypeName, rawName) + ";");

            arguments.Add(valueName);
            offset += size;
        }

        int argumentBytes = offset - 4;
        string invocation = "host." + method.Name + "(" + string.Join(", ", arguments.ToArray()) + ")";

        if (method.ReturnType == "void") {
            output.AppendLine("            " + invocation + ";");
        } else if (indirectReturn) {
            output.AppendLine("            byte[] result = " + invocation + ";");
            output.AppendLine("            if (result == null || result.Length != " + method.ReturnSize + ")");
            output.AppendLine("                throw new InvalidOperationException(\"Invalid structure return size.\");");
            output.AppendLine("            Win32Memory.WriteBytes(memory, returnBuffer, result);");
            output.AppendLine("            registers.Eax = returnBuffer;");
        } else {
            output.AppendLine("            " + StdcallClassifier.GetCSharpType(method.ReturnType) + " result = " + invocation + ";");

            GenerateReturn(output, method.ReturnType);
        }

        // __stdcall: the callee pops the return address and its own arguments.
        // __cdecl: only the return address; the caller pops the arguments.
        int popped = method.IsCdecl ? 4 : 4 + argumentBytes;

        output.AppendLine("            registers.Eip = Win32Memory.ReadUInt32(memory, esp);");
        output.AppendLine("            registers.Esp = Win32Memory.Add(esp, " + popped + ");");
        output.AppendLine("        }");
        output.AppendLine();
    }

    private static string ConvertArgument(string type, string raw) {
        switch (type) {
            case "byte":
                return "unchecked((byte)" + raw + ")";

            case "sbyte":
                return "unchecked((sbyte)(byte)" + raw + ")";

            case "short":
                return "unchecked((short)(ushort)" + raw + ")";

            case "ushort":
                return "unchecked((ushort)" + raw + ")";

            case "int":
                return "unchecked((int)(uint)" + raw + ")";

            case "uint":
                return "unchecked((uint)" + raw + ")";

            case "long":
                return "unchecked((long)" + raw + ")";

            case "ulong":
                return raw;

            case "IntPtr":
                return "new IntPtr(unchecked((int)(uint)" + raw + "))";

            case "UIntPtr":
                return "new UIntPtr(unchecked((uint)" + raw + "))";

            case "ptr":
                // A guest address or handle, kept as a ulong on the managed side.
                return raw;

            case "bool":
                // Win32 BOOL: any non-zero 32-bit value is TRUE.
                return "unchecked((uint)" + raw + ") != 0";

            case "float":
                return "BitConverter.Int32BitsToSingle(unchecked((int)(uint)" + raw + "))";

            case "double":
                return "BitConverter.Int64BitsToDouble(unchecked((long)" + raw + "))";

            default:
                throw new NotSupportedException(type);
        }
    }

    private static void GenerateReturn(StringBuilder output, string type) {
        switch (type) {
            case "float":
            case "double":
                output.AppendLine("            registers.FpuPush(result);");
                break;

            case "long":
            case "ulong":
                output.AppendLine("            registers.Eax = unchecked((uint)result);");
                output.AppendLine("            registers.Edx = unchecked((uint)((ulong)result >> 32));");
                break;

            case "IntPtr":
                output.AppendLine("            registers.Eax = unchecked((uint)result.ToInt32());");
                break;

            case "UIntPtr":
                output.AppendLine("            registers.Eax = result.ToUInt32();");
                break;

            case "ptr":
                // Truncation keeps all-ones values such as INVALID_HANDLE_VALUE intact.
                output.AppendLine("            registers.Eax = unchecked((uint)result);");
                break;

            case "bool":
                output.AppendLine("            registers.Eax = result ? 1u : 0u;");
                break;

            case "sbyte":
            case "short":
            case "int":
                output.AppendLine("            registers.Eax = unchecked((uint)(int)result);");
                break;

            default:
                output.AppendLine("            registers.Eax = result;");
                break;
        }
    }

    private static void GenerateMemoryHelper(StringBuilder output) {
        output.AppendLine("    public static class Win32Memory {");

        output.AppendLine("        public static uint Add(uint address, uint offset) {");
        output.AppendLine("            return checked(address + offset);");
        output.AppendLine("        }");

        // Stack arguments are read with the program's own access rights. A stack that
        // isn't readable faults like it would inside the real API on Windows.
        output.AppendLine();
        output.AppendLine("        public static uint ReadUInt32(GuestMemory memory, uint address) {");
        output.AppendLine("            if (!memory.TryReadUInt32(address, out uint value))");
        output.AppendLine("                throw new VMAccessViolationException(address, MemoryAccessKind.Read);");
        output.AppendLine("            return value;");
        output.AppendLine("        }");

        output.AppendLine();
        output.AppendLine("        public static ulong ReadUInt64(GuestMemory memory, uint address) {");
        output.AppendLine("            if (!memory.TryReadUInt64(address, out ulong value))");
        output.AppendLine("                throw new VMAccessViolationException(address, MemoryAccessKind.Read);");
        output.AppendLine("            return value;");
        output.AppendLine("        }");

        output.AppendLine();
        output.AppendLine("        public static void WriteBytes(GuestMemory memory, uint address, byte[] data) {");
        output.AppendLine("            if (!memory.TryWrite(address, data))");
        output.AppendLine("                throw new VMAccessViolationException(address, MemoryAccessKind.Write);");
        output.AppendLine("        }");

        output.AppendLine("    }");
    }
}

MethodSpec[] dataset = JsonConvert.DeserializeObject<MethodSpec[]>(File.ReadAllText("win64.json"));

string generated = StdcallAbiGenerator.Generate(dataset);

File.WriteAllText("GeneratedWin32Bindings.g.cs", generated);

Console.WriteLine("Generated " + dataset.Length + " Win32 (stdcall) bindings.");
