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

public enum Condition : byte
{
    O, NO, B, AE, E, NE, BE, A, S, NS, P, NP, L, GE, LE, G
}

public partial struct RFlags
{
    public ulong Value;
    public RFlags(ulong value) => Value = value | 2;
    public const ulong UserMask = 0x244DD5UL;
    public bool CF { readonly get => (Value & 0x1UL) != 0; set => Value = value ? Value | 0x1UL : Value & ~0x1UL; }
    public bool PF { readonly get => (Value & 0x4UL) != 0; set => Value = value ? Value | 0x4UL : Value & ~0x4UL; }
    public bool AF { readonly get => (Value & 0x10UL) != 0; set => Value = value ? Value | 0x10UL : Value & ~0x10UL; }
    public bool ZF { readonly get => (Value & 0x40UL) != 0; set => Value = value ? Value | 0x40UL : Value & ~0x40UL; }
    public bool SF { readonly get => (Value & 0x80UL) != 0; set => Value = value ? Value | 0x80UL : Value & ~0x80UL; }
    public bool TF { readonly get => (Value & 0x100UL) != 0; set => Value = value ? Value | 0x100UL : Value & ~0x100UL; }
    public bool IF { readonly get => (Value & 0x200UL) != 0; set => Value = value ? Value | 0x200UL : Value & ~0x200UL; }
    public bool DF { readonly get => (Value & 0x400UL) != 0; set => Value = value ? Value | 0x400UL : Value & ~0x400UL; }
    public bool OF { readonly get => (Value & 0x800UL) != 0; set => Value = value ? Value | 0x800UL : Value & ~0x800UL; }
    public bool NT { readonly get => (Value & 0x4000UL) != 0; set => Value = value ? Value | 0x4000UL : Value & ~0x4000UL; }
    public bool RF { readonly get => (Value & 0x10000UL) != 0; set => Value = value ? Value | 0x10000UL : Value & ~0x10000UL; }
    public bool VM { readonly get => (Value & 0x20000UL) != 0; set => Value = value ? Value | 0x20000UL : Value & ~0x20000UL; }
    public bool AC { readonly get => (Value & 0x40000UL) != 0; set => Value = value ? Value | 0x40000UL : Value & ~0x40000UL; }
    public bool VIF { readonly get => (Value & 0x80000UL) != 0; set => Value = value ? Value | 0x80000UL : Value & ~0x80000UL; }
    public bool VIP { readonly get => (Value & 0x100000UL) != 0; set => Value = value ? Value | 0x100000UL : Value & ~0x100000UL; }
    public bool ID { readonly get => (Value & 0x200000UL) != 0; set => Value = value ? Value | 0x200000UL : Value & ~0x200000UL; }
    public readonly bool O => OF;
    public readonly bool NO => !OF;
    public readonly bool B => CF;
    public readonly bool AE => !CF;
    public readonly bool E => ZF;
    public readonly bool NE => !ZF;
    public readonly bool BE => CF || ZF;
    public readonly bool A => !CF && !ZF;
    public readonly bool S => SF;
    public readonly bool NS => !SF;
    public readonly bool P => PF;
    public readonly bool NP => !PF;
    public readonly bool L => SF != OF;
    public readonly bool GE => SF == OF;
    public readonly bool LE => ZF || SF != OF;
    public readonly bool G => !ZF && SF == OF;
    public readonly bool Test(Condition cc) => cc switch
    {
        Condition.O => O,
        Condition.NO => NO,
        Condition.B => B,
        Condition.AE => AE,
        Condition.E => E,
        Condition.NE => NE,
        Condition.BE => BE,
        Condition.A => A,
        Condition.S => S,
        Condition.NS => NS,
        Condition.P => P,
        Condition.NP => NP,
        Condition.L => L,
        Condition.GE => GE,
        Condition.LE => LE,
        Condition.G => G,
        _ => false,
    };
}
