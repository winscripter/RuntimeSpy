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

using System.Runtime.CompilerServices;

namespace RuntimeSpy.VirtualMachine.X86;

[InlineArray(16)]
public struct GprFile { private ulong _e; }

public partial struct Registers
{
    private GprFile gpr;
    public ulong this[int index] { readonly get => gpr[index]; set => gpr[index] = value; }
    public ulong Rax { readonly get => gpr[0]; set => gpr[0] = value; }
    public ulong Rcx { readonly get => gpr[1]; set => gpr[1] = value; }
    public ulong Rdx { readonly get => gpr[2]; set => gpr[2] = value; }
    public ulong Rbx { readonly get => gpr[3]; set => gpr[3] = value; }
    public ulong Rsp { readonly get => gpr[4]; set => gpr[4] = value; }
    public ulong Rbp { readonly get => gpr[5]; set => gpr[5] = value; }
    public ulong Rsi { readonly get => gpr[6]; set => gpr[6] = value; }
    public ulong Rdi { readonly get => gpr[7]; set => gpr[7] = value; }
    public ulong R8 { readonly get => gpr[8]; set => gpr[8] = value; }
    public ulong R9 { readonly get => gpr[9]; set => gpr[9] = value; }
    public ulong R10 { readonly get => gpr[10]; set => gpr[10] = value; }
    public ulong R11 { readonly get => gpr[11]; set => gpr[11] = value; }
    public ulong R12 { readonly get => gpr[12]; set => gpr[12] = value; }
    public ulong R13 { readonly get => gpr[13]; set => gpr[13] = value; }
    public ulong R14 { readonly get => gpr[14]; set => gpr[14] = value; }
    public ulong R15 { readonly get => gpr[15]; set => gpr[15] = value; }
    public uint Eax { readonly get => (uint)gpr[0]; set => gpr[0] = value; }
    public uint Ecx { readonly get => (uint)gpr[1]; set => gpr[1] = value; }
    public uint Edx { readonly get => (uint)gpr[2]; set => gpr[2] = value; }
    public uint Ebx { readonly get => (uint)gpr[3]; set => gpr[3] = value; }
    public uint Esp { readonly get => (uint)gpr[4]; set => gpr[4] = value; }
    public uint Ebp { readonly get => (uint)gpr[5]; set => gpr[5] = value; }
    public uint Esi { readonly get => (uint)gpr[6]; set => gpr[6] = value; }
    public uint Edi { readonly get => (uint)gpr[7]; set => gpr[7] = value; }
    public uint R8d { readonly get => (uint)gpr[8]; set => gpr[8] = value; }
    public uint R9d { readonly get => (uint)gpr[9]; set => gpr[9] = value; }
    public uint R10d { readonly get => (uint)gpr[10]; set => gpr[10] = value; }
    public uint R11d { readonly get => (uint)gpr[11]; set => gpr[11] = value; }
    public uint R12d { readonly get => (uint)gpr[12]; set => gpr[12] = value; }
    public uint R13d { readonly get => (uint)gpr[13]; set => gpr[13] = value; }
    public uint R14d { readonly get => (uint)gpr[14]; set => gpr[14] = value; }
    public uint R15d { readonly get => (uint)gpr[15]; set => gpr[15] = value; }
    public ushort Ax { readonly get => (ushort)gpr[0]; set => gpr[0] = (gpr[0] & ~0xFFFFUL) | value; }
    public ushort Cx { readonly get => (ushort)gpr[1]; set => gpr[1] = (gpr[1] & ~0xFFFFUL) | value; }
    public ushort Dx { readonly get => (ushort)gpr[2]; set => gpr[2] = (gpr[2] & ~0xFFFFUL) | value; }
    public ushort Bx { readonly get => (ushort)gpr[3]; set => gpr[3] = (gpr[3] & ~0xFFFFUL) | value; }
    public ushort Sp { readonly get => (ushort)gpr[4]; set => gpr[4] = (gpr[4] & ~0xFFFFUL) | value; }
    public ushort Bp { readonly get => (ushort)gpr[5]; set => gpr[5] = (gpr[5] & ~0xFFFFUL) | value; }
    public ushort Si { readonly get => (ushort)gpr[6]; set => gpr[6] = (gpr[6] & ~0xFFFFUL) | value; }
    public ushort Di { readonly get => (ushort)gpr[7]; set => gpr[7] = (gpr[7] & ~0xFFFFUL) | value; }
    public ushort R8w { readonly get => (ushort)gpr[8]; set => gpr[8] = (gpr[8] & ~0xFFFFUL) | value; }
    public ushort R9w { readonly get => (ushort)gpr[9]; set => gpr[9] = (gpr[9] & ~0xFFFFUL) | value; }
    public ushort R10w { readonly get => (ushort)gpr[10]; set => gpr[10] = (gpr[10] & ~0xFFFFUL) | value; }
    public ushort R11w { readonly get => (ushort)gpr[11]; set => gpr[11] = (gpr[11] & ~0xFFFFUL) | value; }
    public ushort R12w { readonly get => (ushort)gpr[12]; set => gpr[12] = (gpr[12] & ~0xFFFFUL) | value; }
    public ushort R13w { readonly get => (ushort)gpr[13]; set => gpr[13] = (gpr[13] & ~0xFFFFUL) | value; }
    public ushort R14w { readonly get => (ushort)gpr[14]; set => gpr[14] = (gpr[14] & ~0xFFFFUL) | value; }
    public ushort R15w { readonly get => (ushort)gpr[15]; set => gpr[15] = (gpr[15] & ~0xFFFFUL) | value; }
    public byte Al { readonly get => (byte)gpr[0]; set => gpr[0] = (gpr[0] & ~0xFFUL) | value; }
    public byte Cl { readonly get => (byte)gpr[1]; set => gpr[1] = (gpr[1] & ~0xFFUL) | value; }
    public byte Dl { readonly get => (byte)gpr[2]; set => gpr[2] = (gpr[2] & ~0xFFUL) | value; }
    public byte Bl { readonly get => (byte)gpr[3]; set => gpr[3] = (gpr[3] & ~0xFFUL) | value; }
    public byte Spl { readonly get => (byte)gpr[4]; set => gpr[4] = (gpr[4] & ~0xFFUL) | value; }
    public byte Bpl { readonly get => (byte)gpr[5]; set => gpr[5] = (gpr[5] & ~0xFFUL) | value; }
    public byte Sil { readonly get => (byte)gpr[6]; set => gpr[6] = (gpr[6] & ~0xFFUL) | value; }
    public byte Dil { readonly get => (byte)gpr[7]; set => gpr[7] = (gpr[7] & ~0xFFUL) | value; }
    public byte R8b { readonly get => (byte)gpr[8]; set => gpr[8] = (gpr[8] & ~0xFFUL) | value; }
    public byte R9b { readonly get => (byte)gpr[9]; set => gpr[9] = (gpr[9] & ~0xFFUL) | value; }
    public byte R10b { readonly get => (byte)gpr[10]; set => gpr[10] = (gpr[10] & ~0xFFUL) | value; }
    public byte R11b { readonly get => (byte)gpr[11]; set => gpr[11] = (gpr[11] & ~0xFFUL) | value; }
    public byte R12b { readonly get => (byte)gpr[12]; set => gpr[12] = (gpr[12] & ~0xFFUL) | value; }
    public byte R13b { readonly get => (byte)gpr[13]; set => gpr[13] = (gpr[13] & ~0xFFUL) | value; }
    public byte R14b { readonly get => (byte)gpr[14]; set => gpr[14] = (gpr[14] & ~0xFFUL) | value; }
    public byte R15b { readonly get => (byte)gpr[15]; set => gpr[15] = (gpr[15] & ~0xFFUL) | value; }
    public byte Ah { readonly get => (byte)(gpr[0] >> 8); set => gpr[0] = (gpr[0] & ~0xFF00UL) | ((ulong)value << 8); }
    public byte Ch { readonly get => (byte)(gpr[1] >> 8); set => gpr[1] = (gpr[1] & ~0xFF00UL) | ((ulong)value << 8); }
    public byte Dh { readonly get => (byte)(gpr[2] >> 8); set => gpr[2] = (gpr[2] & ~0xFF00UL) | ((ulong)value << 8); }
    public byte Bh { readonly get => (byte)(gpr[3] >> 8); set => gpr[3] = (gpr[3] & ~0xFF00UL) | ((ulong)value << 8); }
}
