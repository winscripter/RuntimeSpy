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

namespace RuntimeSpy.VirtualMachine.X86;

public partial class Cpu
{
    public void Jo(ulong target) { if (Flags.O) Bus.Ip = target; }
    public byte Seto() => Flags.O ? (byte)1 : (byte)0;
    public T Cmovo<T>(T dest, T src) where T : unmanaged => Flags.O ? src : dest;
    public void Jno(ulong target) { if (Flags.NO) Bus.Ip = target; }
    public byte Setno() => Flags.NO ? (byte)1 : (byte)0;
    public T Cmovno<T>(T dest, T src) where T : unmanaged => Flags.NO ? src : dest;
    public void Jb(ulong target) { if (Flags.B) Bus.Ip = target; }
    public byte Setb() => Flags.B ? (byte)1 : (byte)0;
    public T Cmovb<T>(T dest, T src) where T : unmanaged => Flags.B ? src : dest;
    public void Jae(ulong target) { if (Flags.AE) Bus.Ip = target; }
    public byte Setae() => Flags.AE ? (byte)1 : (byte)0;
    public T Cmovae<T>(T dest, T src) where T : unmanaged => Flags.AE ? src : dest;
    public void Je(ulong target) { if (Flags.E) Bus.Ip = target; }
    public byte Sete() => Flags.E ? (byte)1 : (byte)0;
    public T Cmove<T>(T dest, T src) where T : unmanaged => Flags.E ? src : dest;
    public void Jne(ulong target) { if (Flags.NE) Bus.Ip = target; }
    public byte Setne() => Flags.NE ? (byte)1 : (byte)0;
    public T Cmovne<T>(T dest, T src) where T : unmanaged => Flags.NE ? src : dest;
    public void Jbe(ulong target) { if (Flags.BE) Bus.Ip = target; }
    public byte Setbe() => Flags.BE ? (byte)1 : (byte)0;
    public T Cmovbe<T>(T dest, T src) where T : unmanaged => Flags.BE ? src : dest;
    public void Ja(ulong target) { if (Flags.A) Bus.Ip = target; }
    public byte Seta() => Flags.A ? (byte)1 : (byte)0;
    public T Cmova<T>(T dest, T src) where T : unmanaged => Flags.A ? src : dest;
    public void Js(ulong target) { if (Flags.S) Bus.Ip = target; }
    public byte Sets() => Flags.S ? (byte)1 : (byte)0;
    public T Cmovs<T>(T dest, T src) where T : unmanaged => Flags.S ? src : dest;
    public void Jns(ulong target) { if (Flags.NS) Bus.Ip = target; }
    public byte Setns() => Flags.NS ? (byte)1 : (byte)0;
    public T Cmovns<T>(T dest, T src) where T : unmanaged => Flags.NS ? src : dest;
    public void Jp(ulong target) { if (Flags.P) Bus.Ip = target; }
    public byte Setp() => Flags.P ? (byte)1 : (byte)0;
    public T Cmovp<T>(T dest, T src) where T : unmanaged => Flags.P ? src : dest;
    public void Jnp(ulong target) { if (Flags.NP) Bus.Ip = target; }
    public byte Setnp() => Flags.NP ? (byte)1 : (byte)0;
    public T Cmovnp<T>(T dest, T src) where T : unmanaged => Flags.NP ? src : dest;
    public void Jl(ulong target) { if (Flags.L) Bus.Ip = target; }
    public byte Setl() => Flags.L ? (byte)1 : (byte)0;
    public T Cmovl<T>(T dest, T src) where T : unmanaged => Flags.L ? src : dest;
    public void Jge(ulong target) { if (Flags.GE) Bus.Ip = target; }
    public byte Setge() => Flags.GE ? (byte)1 : (byte)0;
    public T Cmovge<T>(T dest, T src) where T : unmanaged => Flags.GE ? src : dest;
    public void Jle(ulong target) { if (Flags.LE) Bus.Ip = target; }
    public byte Setle() => Flags.LE ? (byte)1 : (byte)0;
    public T Cmovle<T>(T dest, T src) where T : unmanaged => Flags.LE ? src : dest;
    public void Jg(ulong target) { if (Flags.G) Bus.Ip = target; }
    public byte Setg() => Flags.G ? (byte)1 : (byte)0;
    public T Cmovg<T>(T dest, T src) where T : unmanaged => Flags.G ? src : dest;
}
