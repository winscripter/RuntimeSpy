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
//  abi-gen-x8664.csx generates C# dispatchers implementing calling conventions
//  that directly modify VM state to provide parameters and return types for
//  existing DLL implementations.
//  Generated code uses Microsoft x64/Win64 ABI.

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

    public ParameterSpec() {
    }

    public ParameterSpec(string typeName, string name) {
        TypeName = typeName;
        Name = name;
    }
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
    /// Which emulated library exports it: "kernel32" (or null, the default) for kernel32.dll
    /// and the api-ms-win-core-* sets; "advapi32", "user32", "shell32", "ole32" or "oleaut32"
    /// for those DLLs; or "ucrt-&lt;group&gt;" for the C runtime (ucrtbase.dll, msvcrt.dll, and
    /// api-ms-win-crt-&lt;group&gt;-*.dll), such as "ucrt-math".
    /// </summary>
    [JsonProperty("library")]
    public string Library { get; set; }

    public MethodSpec() {
    }

    public MethodSpec(string returnType, string name, params ParameterSpec[] parameters) {
        ReturnType = returnType;
        Name = name;
        Parameters = new List<ParameterSpec>(parameters);
    }
}

public enum Win64ArgumentLocation {
    Gpr,
    Xmm,
    Stack
}

public sealed class Win64Argument {
    public string Name { get; set; }
    public string TypeName { get; set; }
    public Win64ArgumentLocation Location { get; set; }
    public int Position { get; set; }
    public int StackOffset { get; set; }
}

public static class Win64Classifier {
    private static readonly string[] GprArguments = { "Rcx", "Rdx", "R8", "R9" };

    public static Win64Argument Classify(ParameterSpec parameter, int position) {
        Win64Argument argument = new Win64Argument();

        argument.Name = parameter.Name;
        argument.TypeName = parameter.TypeName;
        argument.Position = position;

        if (position >= 4) {
            argument.Location = Win64ArgumentLocation.Stack;
            argument.StackOffset = 0x28 + ((position - 4) * 8);
        } else if (IsFloatingPoint(parameter.TypeName)) {
            argument.Location = Win64ArgumentLocation.Xmm;
        } else {
            argument.Location = Win64ArgumentLocation.Gpr;
        }

        return argument;
    }

    public static string GetGpr(int position) {
        return GprArguments[position];
    }

    /// <summary>
    /// The C# type the managed implementation uses for a dataset type. Dataset types
    /// are C# type names, except "ptr", which is a guest address kept as a ulong.
    /// </summary>
    public static string GetCSharpType(string type) {
        return type == "ptr" ? "ulong" : type;
    }

    public static bool IsFloatingPoint(string type) {
        return type == "float" || type == "double";
    }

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
}

public static class Win64AbiGenerator {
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
        output.AppendLine("    internal static class GeneratedWin64Bindings {");

        List<string> generatedNames = new List<string>();
        List<MethodSpec> generatedMethods = new List<MethodSpec>();

        foreach (MethodSpec method in methods) {
            if (method.Parameters == null)
                method.Parameters = new List<ParameterSpec>();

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
    /// Generates TryInvoke, which dispatches an imported function by name. The
    /// caller performs the return ("ret") afterwards, unless the process exited.
    /// </summary>
    private static void GenerateDispatcher(StringBuilder output, List<string> methodNames) {
        output.AppendLine("        public static bool TryInvoke(string name, " + baseName + " host, IVMABIWin64Registers registers, GuestMemory memory) {");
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

    private static void Validate(MethodSpec method) {
        ValidateIdentifier(method.Name);

        if (method.Library != null && Array.IndexOf(SystemLibraries, method.Library) < 0 && !IsCrtLibrary(method.Library))
            throw new NotSupportedException("Unsupported library for " + method.Name + ": " + method.Library);

        if (method.ReturnType != "void" &&
            !Win64Classifier.IsSupportedScalar(method.ReturnType) &&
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

            if (!Win64Classifier.IsSupportedScalar(parameter.TypeName))
                throw new NotSupportedException("Unsupported parameter: " + parameter.TypeName);
        }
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
        int hiddenArguments = indirectReturn ? 1 : 0;

        output.AppendLine("        public static void Invoke_" + method.Name + "(" + baseName + " host, IVMABIWin64Registers registers, GuestMemory memory) {");

        if (indirectReturn) {
            output.AppendLine("            ulong returnAddress = registers.GetGpr(Win64Gpr.Rcx);");
        }

        List<string> arguments = new List<string>();

        for (int i = 0; i < method.Parameters.Count; i++) {
            ParameterSpec parameter = method.Parameters[i];
            int position = i + hiddenArguments;

            Win64Argument argument = Win64Classifier.Classify(parameter, position);

            string rawName = "raw" + i;
            string valueName = "arg" + i;

            GenerateArgumentRead(output, argument, rawName);

            output.AppendLine("            " + Win64Classifier.GetCSharpType(parameter.TypeName) + " " + valueName + " = " + ConvertArgument(parameter.TypeName, rawName) + ";");

            arguments.Add(valueName);
        }

        string invocation = "host." + method.Name + "(" + string.Join(", ", arguments.ToArray()) + ")";

        if (method.ReturnType == "void") {
            output.AppendLine("            " + invocation + ";");
        } else if (indirectReturn) {
            output.AppendLine("            byte[] result = " + invocation + ";");
            output.AppendLine("            if (result == null || result.Length != " + method.ReturnSize + ")");
            output.AppendLine("                throw new InvalidOperationException(\"Invalid structure return size.\");");
            output.AppendLine("            Win64Memory.WriteBytes(memory, returnAddress, result);");
            output.AppendLine("            registers.SetGpr(Win64Gpr.Rax, returnAddress);");
        } else {
            output.AppendLine("            " + Win64Classifier.GetCSharpType(method.ReturnType) + " result = " + invocation + ";");

            GenerateReturn(output, method.ReturnType);
        }

        output.AppendLine("        }");
        output.AppendLine();
    }

    private static void GenerateArgumentRead(StringBuilder output, Win64Argument argument, string rawName) {
        string source;

        if (argument.Location == Win64ArgumentLocation.Gpr) {
            source = "registers.GetGpr(Win64Gpr." + Win64Classifier.GetGpr(argument.Position) + ")";
        } else if (argument.Location == Win64ArgumentLocation.Xmm) {
            source = "registers.GetXmmLow(" + argument.Position + ")";
        } else {
            string address = "Win64Memory.Add(registers.Rsp, " + argument.StackOffset + ")";

            if (argument.TypeName == "float")
                source = "Win64Memory.ReadUInt32(memory, " + address + ")";
            else
                source = "Win64Memory.ReadUInt64(memory, " + address + ")";
        }

        output.AppendLine("            ulong " + rawName + " = unchecked((ulong)(" + source + "));");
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
                return "new IntPtr(unchecked((long)" + raw + "))";

            case "UIntPtr":
                return "new UIntPtr(" + raw + ")";

            case "ptr":
                // A guest address or handle, kept as a ulong on the managed side.
                return raw;

            case "bool":
                return raw + " != 0";

            case "float":
                return "BitConverter.ToSingle(BitConverter.GetBytes(unchecked((int)" + raw + ")), 0)";

            case "double":
                return "BitConverter.ToDouble(BitConverter.GetBytes(unchecked((long)" + raw + ")), 0)";

            default:
                throw new NotSupportedException(type);
        }
    }

    private static void GenerateReturn(StringBuilder output, string type) {
        if (type == "float") {
            output.AppendLine("            registers.SetXmmLow(0, unchecked((uint)BitConverter.ToInt32(BitConverter.GetBytes(result), 0)));");
        } else if (type == "double") {
            output.AppendLine("            registers.SetXmmLow(0, unchecked((ulong)BitConverter.ToInt64(BitConverter.GetBytes(result), 0)));");
        } else if (type == "IntPtr") {
            output.AppendLine("            registers.SetGpr(Win64Gpr.Rax, unchecked((ulong)result.ToInt64()));");
        } else if (type == "UIntPtr") {
            output.AppendLine("            registers.SetGpr(Win64Gpr.Rax, result.ToUInt64());");
        } else if (type == "bool") {
            output.AppendLine("            registers.SetGpr(Win64Gpr.Rax, result ? 1UL : 0UL);");
        } else {
            output.AppendLine("            registers.SetGpr(Win64Gpr.Rax, unchecked((ulong)result));");
        }
    }

    private static void GenerateMemoryHelper(StringBuilder output) {
        output.AppendLine("    public static class Win64Memory {");

        output.AppendLine("        public static ulong Add(ulong address, ulong offset) {");
        output.AppendLine("            return checked(address + offset);");
        output.AppendLine("        }");

        // Stack arguments are read with the program's own access rights. A stack that
        // isn't readable faults like it would inside the real API on Windows.
        output.AppendLine();
        output.AppendLine("        public static uint ReadUInt32(GuestMemory memory, ulong address) {");
        output.AppendLine("            if (!memory.TryReadUInt32(address, out uint value))");
        output.AppendLine("                throw new VMAccessViolationException(address, MemoryAccessKind.Read);");
        output.AppendLine("            return value;");
        output.AppendLine("        }");

        output.AppendLine();
        output.AppendLine("        public static ulong ReadUInt64(GuestMemory memory, ulong address) {");
        output.AppendLine("            if (!memory.TryReadUInt64(address, out ulong value))");
        output.AppendLine("                throw new VMAccessViolationException(address, MemoryAccessKind.Read);");
        output.AppendLine("            return value;");
        output.AppendLine("        }");

        output.AppendLine();
        output.AppendLine("        public static void WriteBytes(GuestMemory memory, ulong address, byte[] data) {");
        output.AppendLine("            if (!memory.TryWrite(address, data))");
        output.AppendLine("                throw new VMAccessViolationException(address, MemoryAccessKind.Write);");
        output.AppendLine("        }");

        output.AppendLine("    }");
    }
}

MethodSpec[] dataset = JsonConvert.DeserializeObject<MethodSpec[]>(File.ReadAllText("win64.json"));

string generated = Win64AbiGenerator.Generate(dataset);

File.WriteAllText("GeneratedWin64Bindings.g.cs", generated);

Console.WriteLine("Generated " + dataset.Length + " Win64 bindings.");
