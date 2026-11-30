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
using System.Runtime.Intrinsics;

namespace RuntimeSpy.VirtualMachine.X86;

[InlineArray(16)]
public struct XmmFile { private Vector128<ulong> _e; }

public partial class Cpu {
    public XmmFile Xmm;
    public uint Mxcsr = 0x1F80;

    public void Ldmxcsr(uint value) => Mxcsr = value & 0xFFFF;
    public uint Stmxcsr() => Mxcsr;

    public Vector128<T> Load128<T>(ulong address) where T : unmanaged => Bus.Read<Vector128<T>>(address);
    public void Store128<T>(ulong address, Vector128<T> value) where T : unmanaged => Bus.Write(address, value);

    private static Vector128<float> WithLow(Vector128<float> d, Vector128<float> r)
        => d.AsUInt32().WithElement(0, r.AsUInt32().GetElement(0)).AsSingle();

    private static long ToInt64(double x) => x is >= -9.2233720368547758E18 and < 9.2233720368547758E18 ? (long)x : long.MinValue;
    private static int ToInt32(double x) => x is > -2147483649.0 and < 2147483648.0 ? (int)x : int.MinValue;

    private static T ToInteger<T>(double x) where T : unmanaged, IBinaryInteger<T>
        => Unsafe.SizeOf<T>() == 8 ? T.CreateTruncating(ToInt64(x)) : T.CreateTruncating(ToInt32(x));

    private double RoundMxcsr(double x) => ((Mxcsr >> 13) & 3) switch {
        0 => Math.Round(x, MidpointRounding.ToEven),
        1 => Math.Floor(x),
        2 => Math.Ceiling(x),
        _ => Math.Truncate(x),
    };

    private void SetComi(double a, double b) {
        Flags.OF = Flags.SF = Flags.AF = false;
        if (double.IsNaN(a) || double.IsNaN(b))
            Flags.ZF = Flags.PF = Flags.CF = true;
        else {
            Flags.PF = false;
            Flags.ZF = a == b;
            Flags.CF = a < b;
        }
    }

    private static Vector128<float> CmpMask(Vector128<float> a, Vector128<float> b, int predicate) => (predicate & 7) switch {
        0 => Vector128.Equals(a, b),
        1 => Vector128.LessThan(a, b),
        2 => Vector128.LessThanOrEqual(a, b),
        3 => ~(Vector128.Equals(a, a) & Vector128.Equals(b, b)),
        4 => ~Vector128.Equals(a, b),
        5 => ~Vector128.LessThan(a, b),
        6 => ~Vector128.LessThanOrEqual(a, b),
        _ => Vector128.Equals(a, a) & Vector128.Equals(b, b),
    };

    public static Vector128<float> Addps(Vector128<float> a, Vector128<float> b) => a + b;
    public static Vector128<float> Subps(Vector128<float> a, Vector128<float> b) => a - b;
    public static Vector128<float> Mulps(Vector128<float> a, Vector128<float> b) => a * b;
    public static Vector128<float> Divps(Vector128<float> a, Vector128<float> b) => a / b;
    public static Vector128<float> Sqrtps(Vector128<float> s) => Vector128.Sqrt(s);
    public static Vector128<float> Rcpps(Vector128<float> s) => Vector128<float>.One / s;
    public static Vector128<float> Rsqrtps(Vector128<float> s) => Vector128<float>.One / Vector128.Sqrt(s);
    public static Vector128<float> Minps(Vector128<float> a, Vector128<float> b) => Vector128.ConditionalSelect(Vector128.LessThan(a, b), a, b);
    public static Vector128<float> Maxps(Vector128<float> a, Vector128<float> b) => Vector128.ConditionalSelect(Vector128.GreaterThan(a, b), a, b);

    public static Vector128<float> Addss(Vector128<float> a, Vector128<float> b) => WithLow(a, a + b);
    public static Vector128<float> Subss(Vector128<float> a, Vector128<float> b) => WithLow(a, a - b);
    public static Vector128<float> Mulss(Vector128<float> a, Vector128<float> b) => WithLow(a, a * b);
    public static Vector128<float> Divss(Vector128<float> a, Vector128<float> b) => WithLow(a, a / b);
    public static Vector128<float> Sqrtss(Vector128<float> d, Vector128<float> s) => WithLow(d, Vector128.Sqrt(s));
    public static Vector128<float> Rcpss(Vector128<float> d, Vector128<float> s) => WithLow(d, Rcpps(s));
    public static Vector128<float> Rsqrtss(Vector128<float> d, Vector128<float> s) => WithLow(d, Rsqrtps(s));
    public static Vector128<float> Minss(Vector128<float> a, Vector128<float> b) => WithLow(a, Minps(a, b));
    public static Vector128<float> Maxss(Vector128<float> a, Vector128<float> b) => WithLow(a, Maxps(a, b));

    public static Vector128<float> Cmpps(Vector128<float> a, Vector128<float> b, int predicate) => CmpMask(a, b, predicate);
    public static Vector128<float> Cmpss(Vector128<float> a, Vector128<float> b, int predicate) => WithLow(a, CmpMask(a, b, predicate));

    public static Vector128<float> Andps(Vector128<float> a, Vector128<float> b) => a & b;
    public static Vector128<float> Andnps(Vector128<float> a, Vector128<float> b) => Vector128.AndNot(b, a);
    public static Vector128<float> Orps(Vector128<float> a, Vector128<float> b) => a | b;
    public static Vector128<float> Xorps(Vector128<float> a, Vector128<float> b) => a ^ b;

    public static Vector128<float> Shufps(Vector128<float> d, Vector128<float> s, int imm)
        => Vector128.Create(d.GetElement(imm & 3), d.GetElement((imm >> 2) & 3), s.GetElement((imm >> 4) & 3), s.GetElement((imm >> 6) & 3));

    public static Vector128<float> Unpcklps(Vector128<float> a, Vector128<float> b)
        => Vector128.Create(a.GetElement(0), b.GetElement(0), a.GetElement(1), b.GetElement(1));

    public static Vector128<float> Unpckhps(Vector128<float> a, Vector128<float> b)
        => Vector128.Create(a.GetElement(2), b.GetElement(2), a.GetElement(3), b.GetElement(3));

    public static Vector128<float> Movlhps(Vector128<float> d, Vector128<float> s)
        => Vector128.Create(d.AsUInt64().GetElement(0), s.AsUInt64().GetElement(0)).AsSingle();

    public static Vector128<float> Movhlps(Vector128<float> d, Vector128<float> s)
        => Vector128.Create(s.AsUInt64().GetElement(1), d.AsUInt64().GetElement(1)).AsSingle();

    public static Vector128<float> Movss(Vector128<float> d, Vector128<float> s) => WithLow(d, s);
    public Vector128<float> MovssLoad(ulong address) => Vector128.CreateScalar(Bus.Read<uint>(address)).AsSingle();
    public void MovssStore(ulong address, Vector128<float> v) => Bus.Write(address, v.AsUInt32().GetElement(0));

    public static uint Movmskps(Vector128<float> v) => Vector128.ExtractMostSignificantBits(v.AsUInt32());

    public void Comiss(Vector128<float> a, Vector128<float> b) => SetComi(a.GetElement(0), b.GetElement(0));
    public void Ucomiss(Vector128<float> a, Vector128<float> b) => SetComi(a.GetElement(0), b.GetElement(0));

    public static Vector128<float> Cvtsi2ss(Vector128<float> d, long value) => d.WithElement(0, value);
    public T Cvtss2si<T>(Vector128<float> s) where T : unmanaged, IBinaryInteger<T> => ToInteger<T>(RoundMxcsr(s.GetElement(0)));
    public static T Cvttss2si<T>(Vector128<float> s) where T : unmanaged, IBinaryInteger<T> => ToInteger<T>(s.GetElement(0));
}
