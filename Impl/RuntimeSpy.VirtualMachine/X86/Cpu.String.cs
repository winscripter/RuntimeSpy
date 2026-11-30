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

using System.Numerics;
using System.Runtime.CompilerServices;

namespace RuntimeSpy.VirtualMachine.X86 {
    public partial class Cpu {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private ulong StringDelta<T>() where T : unmanaged
            => Flags.DF ? (ulong)-Unsafe.SizeOf<T>() : (ulong)Unsafe.SizeOf<T>();

        public T In<T>(ushort port) where T : unmanaged, IBinaryInteger<T>
            => T.CreateTruncating(Ports?.In(port, Unsafe.SizeOf<T>()) ?? uint.MaxValue);

        public void Out<T>(ushort port, T value) where T : unmanaged, IBinaryInteger<T>
            => Ports?.Out(port, Unsafe.SizeOf<T>(), uint.CreateTruncating(value));

        public void Movs<T>(RepPrefix rep = RepPrefix.None) where T : unmanaged {
            ulong d = StringDelta<T>();
            do {
                if (rep != RepPrefix.None && Regs.Rcx == 0)
                    return;
                Bus.Write(Regs.Rdi, Bus.Read<T>(Regs.Rsi));
                Regs.Rsi += d;
                Regs.Rdi += d;
            } while (rep != RepPrefix.None && --Regs.Rcx != 0);
        }

        public void Stos<T>(RepPrefix rep = RepPrefix.None) where T : unmanaged, IBinaryInteger<T> {
            ulong d = StringDelta<T>();
            do {
                if (rep != RepPrefix.None && Regs.Rcx == 0)
                    return;
                Bus.Write(Regs.Rdi, Regs.Get<T>(0));
                Regs.Rdi += d;
            } while (rep != RepPrefix.None && --Regs.Rcx != 0);
        }

        public void Lods<T>(RepPrefix rep = RepPrefix.None) where T : unmanaged, IBinaryInteger<T> {
            ulong d = StringDelta<T>();
            do {
                if (rep != RepPrefix.None && Regs.Rcx == 0)
                    return;
                Regs.Set(0, Bus.Read<T>(Regs.Rsi));
                Regs.Rsi += d;
            } while (rep != RepPrefix.None && --Regs.Rcx != 0);
        }

        public void Ins<T>(RepPrefix rep = RepPrefix.None) where T : unmanaged, IBinaryInteger<T> {
            ulong d = StringDelta<T>();
            do {
                if (rep != RepPrefix.None && Regs.Rcx == 0)
                    return;
                Bus.Write(Regs.Rdi, In<T>(Regs.Dx));
                Regs.Rdi += d;
            } while (rep != RepPrefix.None && --Regs.Rcx != 0);
        }

        public void Outs<T>(RepPrefix rep = RepPrefix.None) where T : unmanaged, IBinaryInteger<T> {
            ulong d = StringDelta<T>();
            do {
                if (rep != RepPrefix.None && Regs.Rcx == 0)
                    return;
                Out(Regs.Dx, Bus.Read<T>(Regs.Rsi));
                Regs.Rsi += d;
            } while (rep != RepPrefix.None && --Regs.Rcx != 0);
        }

        public void Cmps<T>(RepPrefix rep = RepPrefix.None) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            ulong d = StringDelta<T>();
            do {
                if (rep != RepPrefix.None && Regs.Rcx == 0)
                    return;
                Cmp(Bus.Read<T>(Regs.Rsi), Bus.Read<T>(Regs.Rdi));
                Regs.Rsi += d;
                Regs.Rdi += d;
                if (rep != RepPrefix.None) {
                    Regs.Rcx--;
                    if (Flags.ZF == (rep == RepPrefix.Repne))
                        return;
                }
            } while (rep != RepPrefix.None);
        }

        public void Scas<T>(RepPrefix rep = RepPrefix.None) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            ulong d = StringDelta<T>();
            do {
                if (rep != RepPrefix.None && Regs.Rcx == 0)
                    return;
                Cmp(Regs.Get<T>(0), Bus.Read<T>(Regs.Rdi));
                Regs.Rdi += d;
                if (rep != RepPrefix.None) {
                    Regs.Rcx--;
                    if (Flags.ZF == (rep == RepPrefix.Repne))
                        return;
                }
            } while (rep != RepPrefix.None);
        }
    }
}
