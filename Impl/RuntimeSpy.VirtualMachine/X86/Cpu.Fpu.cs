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

namespace RuntimeSpy.VirtualMachine.X86 {
    [InlineArray(8)]
    public struct FpuFile { private double _e; }

    public partial class Cpu {
        private static readonly double Indefinite = BitConverter.UInt64BitsToDouble(0xFFF8000000000000UL);

        public FpuFile FpuRegs;
        public int FpuTop;
        public ushort FpuControl = 0x037F;
        private ushort fpuStatus;
        private byte fpuValid;

        private int FpuPhys(int i) => (FpuTop + i) & 7;

        public double St(int i) {
            int p = FpuPhys(i);
            if (((fpuValid >> p) & 1) == 0) {
                fpuStatus |= 0x41;
                fpuStatus &= 0xFDFF;
                return Indefinite;
            }
            return FpuRegs[p];
        }

        public void SetSt(int i, double v) {
            int p = FpuPhys(i);
            FpuRegs[p] = v;
            fpuValid |= (byte)(1 << p);
        }

        public void FpuPush(double v) {
            FpuTop = (FpuTop - 1) & 7;
            if (((fpuValid >> FpuTop) & 1) != 0) {
                fpuStatus |= 0x241;
                v = Indefinite;
            }
            FpuRegs[FpuTop] = v;
            fpuValid |= (byte)(1 << FpuTop);
        }

        public void FpuPop() {
            fpuValid &= (byte)~(1 << FpuTop);
            FpuTop = (FpuTop + 1) & 7;
        }

        private void SetCond(bool c0, bool c2, bool c3)
            => fpuStatus = (ushort)((fpuStatus & ~0x4700) | (c0 ? 0x100 : 0) | (c2 ? 0x400 : 0) | (c3 ? 0x4000 : 0));

        private void SetC2(bool v) => fpuStatus = (ushort)(v ? fpuStatus | 0x400 : fpuStatus & ~0x400);

        private double FpuRound(double x) => ((FpuControl >> 10) & 3) switch {
            0 => Math.Round(x, MidpointRounding.ToEven),
            1 => Math.Floor(x),
            2 => Math.Ceiling(x),
            _ => Math.Truncate(x),
        };

        private static double Ext80ToDouble(ulong mantissa, ushort signExp) {
            int e = signExp & 0x7FFF;
            double r = e == 0x7FFF ? ((mantissa << 1) == 0 ? double.PositiveInfinity : double.NaN)
                     : mantissa == 0 ? 0.0
                     : Math.ScaleB(mantissa, (e == 0 ? 1 : e) - 16383 - 63);
            return (signExp & 0x8000) != 0 ? -r : r;
        }

        private static (ulong Mantissa, ushort SignExp) DoubleToExt80(double v) {
            ushort sign = (ushort)(double.IsNegative(v) ? 0x8000 : 0);
            if (double.IsNaN(v))
                return (0xC000000000000000UL, (ushort)(sign | 0x7FFF));
            if (double.IsInfinity(v))
                return (0x8000000000000000UL, (ushort)(sign | 0x7FFF));
            if (v == 0)
                return (0, sign);
            double a = Math.Abs(v);
            int e = Math.ILogB(a);
            return ((ulong)Math.ScaleB(a, 63 - e), (ushort)(sign | (e + 16383)));
        }

        public void Fld(double v) => FpuPush(v);
        public void FldSt(int i) => FpuPush(St(i));
        public void Fild(long v) => FpuPush(v);
        public void Fldz() => FpuPush(0.0);
        public void Fld1() => FpuPush(1.0);
        public void Fldpi() => FpuPush(Math.PI);
        public void Fldl2e() => FpuPush(Math.Log2(Math.E));
        public void Fldl2t() => FpuPush(Math.Log2(10.0));
        public void Fldlg2() => FpuPush(Math.Log10(2.0));
        public void Fldln2() => FpuPush(Math.Log(2.0));
        public void FldTbyte(ulong address) => FpuPush(Ext80ToDouble(Bus.Read<ulong>(address), Bus.Read<ushort>(address + 8)));

        public double FstValue() => St(0);
        public double FstpValue() { double v = St(0); FpuPop(); return v; }
        public void Fst(int i) => SetSt(i, St(0));
        public void Fstp(int i) { SetSt(i, St(0)); FpuPop(); }
        public void FstTbyte(ulong address) => StoreTbyte(address, St(0));
        public void FstpTbyte(ulong address) { StoreTbyte(address, St(0)); FpuPop(); }

        private void StoreTbyte(ulong address, double v) {
            var (m, se) = DoubleToExt80(v);
            Bus.Write(address, m);
            Bus.Write(address + 8, se);
        }

        private T FpuToInt<T>(double x) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            int bits = Bits.Width<T>();
            double lim = Math.ScaleB(1.0, bits - 1);
            if (!(x >= -lim && x < lim)) {
                fpuStatus |= 1;
                return T.One << (bits - 1);
            }
            return T.CreateTruncating((long)x);
        }

        public T Fist<T>() where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> => FpuToInt<T>(FpuRound(St(0)));
        public T Fistp<T>() where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> { T r = Fist<T>(); FpuPop(); return r; }
        public T Fisttp<T>() where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> { T r = FpuToInt<T>(Math.Truncate(St(0))); FpuPop(); return r; }

        private double FpuApply(FpuOp op, double a, double b) {
            if (op is FpuOp.Div or FpuOp.Divr) {
                (double n, double d) = op == FpuOp.Div ? (a, b) : (b, a);
                if (d == 0 && n != 0 && !double.IsNaN(n))
                    fpuStatus |= 4;
            }
            return op switch {
                FpuOp.Add => a + b,
                FpuOp.Sub => a - b,
                FpuOp.Subr => b - a,
                FpuOp.Mul => a * b,
                FpuOp.Div => a / b,
                _ => b / a,
            };
        }

        public void Fop(FpuOp op, int dst, int src) => SetSt(dst, FpuApply(op, St(dst), St(src)));
        public void FopMem(FpuOp op, double value) => SetSt(0, FpuApply(op, St(0), value));
        public void Fopp(FpuOp op, int dst) { SetSt(dst, FpuApply(op, St(dst), St(0))); FpuPop(); }

        private void FcomCore(double a, double b) {
            bool un = double.IsNaN(a) || double.IsNaN(b);
            SetCond(un || a < b, un, un || a == b);
        }

        public void Fcom(double other) => FcomCore(St(0), other);
        public void Fcomp(double other) { FcomCore(St(0), other); FpuPop(); }
        public void Fcompp() { FcomCore(St(0), St(1)); FpuPop(); FpuPop(); }
        public void Ftst() => FcomCore(St(0), 0.0);
        public void Fcomi(int i) => SetComi(St(0), St(i));
        public void Fcomip(int i) { SetComi(St(0), St(i)); FpuPop(); }

        public void Fcmovb(int i) { if (Flags.B) SetSt(0, St(i)); }
        public void Fcmove(int i) { if (Flags.E) SetSt(0, St(i)); }
        public void Fcmovbe(int i) { if (Flags.BE) SetSt(0, St(i)); }
        public void Fcmovu(int i) { if (Flags.P) SetSt(0, St(i)); }
        public void Fcmovnb(int i) { if (Flags.AE) SetSt(0, St(i)); }
        public void Fcmovne(int i) { if (Flags.NE) SetSt(0, St(i)); }
        public void Fcmovnbe(int i) { if (Flags.A) SetSt(0, St(i)); }
        public void Fcmovnu(int i) { if (Flags.NP) SetSt(0, St(i)); }

        public void Fchs() => SetSt(0, -St(0));
        public void Fabs() => SetSt(0, Math.Abs(St(0)));
        public void Frndint() => SetSt(0, FpuRound(St(0)));

        public void Fsqrt() {
            double x = St(0);
            if (x < 0) {
                fpuStatus |= 1;
                SetSt(0, Indefinite);
            } else
                SetSt(0, Math.Sqrt(x));
        }

        public void Fxch(int i) { double a = St(0), b = St(i); SetSt(0, b); SetSt(i, a); }
        public void Fdecstp() => FpuTop = (FpuTop - 1) & 7;
        public void Fincstp() => FpuTop = (FpuTop + 1) & 7;
        public void Ffree(int i) => fpuValid &= (byte)~(1 << FpuPhys(i));
        public void Fnop() { }

        public void Fsin() {
            double x = St(0);
            bool big = !(Math.Abs(x) < 9.2233720368547758E18);
            SetC2(big);
            if (!big)
                SetSt(0, Math.Sin(x));
        }

        public void Fcos() {
            double x = St(0);
            bool big = !(Math.Abs(x) < 9.2233720368547758E18);
            SetC2(big);
            if (!big)
                SetSt(0, Math.Cos(x));
        }

        public void Fsincos() {
            double x = St(0);
            bool big = !(Math.Abs(x) < 9.2233720368547758E18);
            SetC2(big);
            if (big)
                return;
            SetSt(0, Math.Sin(x));
            FpuPush(Math.Cos(x));
        }

        public void Fptan() {
            double x = St(0);
            bool big = !(Math.Abs(x) < 9.2233720368547758E18);
            SetC2(big);
            if (big)
                return;
            SetSt(0, Math.Tan(x));
            FpuPush(1.0);
        }

        public void Fpatan() { SetSt(1, Math.Atan2(St(1), St(0))); FpuPop(); }
        public void F2xm1() => SetSt(0, double.ExpM1(St(0) * Math.Log(2.0)));
        public void Fyl2x() { SetSt(1, St(1) * Math.Log2(St(0))); FpuPop(); }
        public void Fyl2xp1() { SetSt(1, St(1) * double.Log2P1(St(0))); FpuPop(); }

        public void Fscale() {
            double x = St(0), t = Math.Truncate(St(1));
            SetSt(0, double.IsFinite(x) && double.IsFinite(t)
                ? Math.ScaleB(x, (int)Math.Clamp(t, -100000, 100000))
                : x * Math.Pow(2.0, t));
        }

        public void Fxtract() {
            double x = St(0), e, s;
            if (x == 0) {
                e = double.NegativeInfinity;
                s = x;
                fpuStatus |= 4;
            } else if (!double.IsFinite(x)) {
                e = double.IsNaN(x) ? x : double.PositiveInfinity;
                s = x;
            } else {
                int k = Math.ILogB(x);
                e = k;
                s = Math.ScaleB(x, -k);
            }
            SetSt(0, e);
            FpuPush(s);
        }

        private void Prem(bool ieee) {
            double a = St(0), b = St(1);
            double r = ieee ? Math.IEEERemainder(a, b) : a % b;
            double q = Math.Abs(ieee ? Math.Round(a / b, MidpointRounding.ToEven) : Math.Truncate(a / b));
            long qi = q < 9e18 ? (long)q : 0;
            SetSt(0, r);
            fpuStatus = (ushort)((fpuStatus & ~0x4700) | ((qi & 4) != 0 ? 0x100 : 0) | ((qi & 1) != 0 ? 0x200 : 0) | ((qi & 2) != 0 ? 0x4000 : 0));
        }

        public void Fprem() => Prem(false);
        public void Fprem1() => Prem(true);

        public void Fxam() {
            int p = FpuPhys(0);
            if (((fpuValid >> p) & 1) == 0) {
                SetCond(true, false, true);
                fpuStatus &= 0xFDFF;
                return;
            }
            double x = FpuRegs[p];
            (bool c0, bool c2, bool c3) = double.IsNaN(x) ? (true, false, false)
                : double.IsInfinity(x) ? (true, true, false)
                : x == 0 ? (false, false, true)
                : double.IsSubnormal(x) ? (false, true, true)
                : (false, true, false);
            SetCond(c0, c2, c3);
            if (double.IsNegative(x))
                fpuStatus |= 0x200;
        }

        public void Fninit() { FpuControl = 0x037F; fpuStatus = 0; FpuTop = 0; fpuValid = 0; }
        public void Fnclex() => fpuStatus &= 0x7F00;
        public void Fldcw(ushort value) => FpuControl = value;
        public ushort Fnstcw() => FpuControl;
        public ushort Fnstsw() => (ushort)(fpuStatus | (FpuTop << 11));

        public void Fxsave(ulong a) {
            Bus.Write(a, FpuControl);
            Bus.Write(a + 2, Fnstsw());
            Bus.Write(a + 4, fpuValid);
            Bus.Write<byte>(a + 5, 0);
            Bus.Write<ushort>(a + 6, 0);
            Bus.Write<ulong>(a + 8, 0);
            Bus.Write<ulong>(a + 16, 0);
            Bus.Write(a + 24, Mxcsr);
            Bus.Write<uint>(a + 28, 0xFFFF);
            for (int i = 0; i < 8; i++) {
                int p = FpuPhys(i);
                var (m, se) = DoubleToExt80(((fpuValid >> p) & 1) != 0 ? FpuRegs[p] : 0.0);
                ulong s = a + 32 + (16 * (ulong)i);
                Bus.Write(s, m);
                Bus.Write(s + 8, se);
                Bus.Write<uint>(s + 10, 0);
                Bus.Write<ushort>(s + 14, 0);
            }
            for (int i = 0; i < 16; i++)
                Bus.Write(a + 160 + (16 * (ulong)i), Xmm[i]);
        }

        public void Fxrstor(ulong a) {
            FpuControl = Bus.Read<ushort>(a);
            ushort sw = Bus.Read<ushort>(a + 2);
            fpuStatus = (ushort)(sw & ~0x3800);
            FpuTop = (sw >> 11) & 7;
            fpuValid = Bus.Read<byte>(a + 4);
            Mxcsr = Bus.Read<uint>(a + 24) & 0xFFFF;
            for (int i = 0; i < 8; i++) {
                ulong s = a + 32 + (16 * (ulong)i);
                FpuRegs[FpuPhys(i)] = Ext80ToDouble(Bus.Read<ulong>(s), Bus.Read<ushort>(s + 8));
            }
            for (int i = 0; i < 16; i++)
                Xmm[i] = Bus.Read<Vector128<ulong>>(a + 160 + (16 * (ulong)i));
        }
    }
}
