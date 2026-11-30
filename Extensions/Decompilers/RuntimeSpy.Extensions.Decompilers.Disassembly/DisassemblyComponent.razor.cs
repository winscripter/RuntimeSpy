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

using AsmArm64;
using Iced.Intel;
using Microsoft.AspNetCore.Components;
using RuntimeSpy.Extensions.Decompilers.Disassembly.Resources;
using RuntimeSpy.UI.Razor.Iron;
using System.Linq.Expressions;
using System.Text;
using IcedDecoder = Iced.Intel.Decoder;

namespace RuntimeSpy.Extensions.Decompilers.Disassembly {
    public partial class DisassemblyComponent {
        private string disassembledText = string.Empty;
        private string inputMachineCode = string.Empty;
        private string byteFormat = "HexSeparated";
        private string arch = "x86-64";
        private string assembler = "gas";

        private void InputByteFormatChanged() {
            RefreshDecompilation();
        }

        private void InputArchChanged() {
            VerifyFormatterCompatibility();
            RefreshDecompilation();
        }

        private void AssemblerChanged() {
            VerifyFormatterCompatibility();
            RefreshDecompilation();
        }

        private void Disassemble() => RefreshDecompilation();

        private byte[] GetInputDecompiledBytes() {
            switch (byteFormat) {
                case "Base64Utf8":
                    return Encoding.UTF8.GetBytes(inputMachineCode);
                case "Hex0x":
                    return Convert.FromHexString(
                        inputMachineCode.Replace("0x", "", StringComparison.OrdinalIgnoreCase)
                        .Replace(" ", ""));
                case "HexSeparated":
                    return Convert.FromHexString(inputMachineCode.Replace(" ", ""));
                case "HexStr":
                    return Convert.FromHexString(inputMachineCode);
                default:
                    throw new InvalidOperationException("Invalid byte-format");
            }
        }

        private Formatter GetIcedFormatter() {
            switch (assembler) {
                case "gas":
                    return new GasFormatter();
                case "nasm":
                    return new NasmFormatter();
                case "masm":
                    return new MasmFormatter();
                case "intel":
                    return new IntelFormatter();
                default:
                    throw new InvalidOperationException("Invalid iced formatter");
            }
        }

        private void VerifyFormatterCompatibility() {
            if (arch.StartsWith("arm-")) {
                // ARM formatter only supports gas and llvm
                if (assembler is not "llvm" and not "gas") {
                    IronMessageBox.ShowAsync(
                        Strings.ERR_ArmAssemblerIncompatibleFormatter,
                        "RuntimeSpy",
                        IronMessageBoxButtons.OK,
                        IronMessageBoxIcon.Warning);
                    assembler = "llvm";
                    StateHasChanged();
                }
            }
            else if (arch.StartsWith("x86-")) {
                if (assembler == "llvm") {
                    IronMessageBox.ShowAsync(
                        Strings.ERR_X86AssemblerIncompatibleFormatter,
                        "RuntimeSpy",
                        IronMessageBoxButtons.OK,
                        IronMessageBoxIcon.Warning);
                    assembler = "gas";
                    StateHasChanged();
                }
            }
        }

        private void DecompileX86() {
            try {
                int bitness = int.Parse(arch["x86-".Length..]);
                IcedDecoder decoder = IcedDecoder.Create(bitness, GetInputDecompiledBytes());
                Formatter formatter = GetIcedFormatter();
                StringBuilder sb = new();
                StringOutput output = new();
                foreach (Instruction instruction in decoder) {
                    formatter.Format(in instruction, output);
                    sb.AppendLine(output.ToStringAndReset());
                }
                ShowAsDecompilerResult(sb.ToString());
            }
            catch {
                IronMessageBox.ShowAsync(
                    Strings.ERR_InvalidInputString,
                    "RuntimeSpy",
                    IronMessageBoxButtons.OK,
                    IronMessageBoxIcon.Error);
            }
        }

        private void DecodeARM() {
            Arm64Disassembler dis = new();

            // We have a check to make sure that only LLVM and Gas assemblers are allowed. As such, other
            // assemblers should not be seen in this scope.
            dis.Options.Style = assembler == "llvm" ? Arm64DisassemblyStyle.Llvm : Arm64DisassemblyStyle.Gas;

            dis.Options.IndentSize = 4;
            dis.Options.InvalidDataMode = Arm64InvalidDataMode.Ignore;

            try {
                ShowAsDecompilerResult(dis.Disassemble(GetInputDecompiledBytes()));
            } catch {
                IronMessageBox.ShowAsync(
                    Strings.ERR_InvalidInputString,
                    "RuntimeSpy",
                    IronMessageBoxButtons.OK,
                    IronMessageBoxIcon.Error);
            }
        }

        private void ShowAsDecompilerResult(string decompilerResult) {
            disassembledText = decompilerResult;
            StateHasChanged();
        }

        private void RefreshDecompilation() {
            if (arch.StartsWith("x86-")) {
                DecompileX86();
            } else {
                DecodeARM();
            }
        }
    }
}
