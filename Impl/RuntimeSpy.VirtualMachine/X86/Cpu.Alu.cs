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

using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace RuntimeSpy.VirtualMachine.X86 {
    public partial class Cpu {
        private static CpuException DivideError() => new(Fault.DivideError);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int ShiftMask<T>() where T : unmanaged => Bits.Width<T>() == 64 ? 63 : 31;

        public T Add<T>(T a, T b) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            T r = a + b;
            Flags.UpdateAdd(a, b, r);
            return r;
        }

        public T Adc<T>(T a, T b) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            bool c = Flags.CF;
            T r = a + b + (c ? T.One : T.Zero);
            Flags.UpdateAdd(a, b, r, c);
            return r;
        }

        public T Sub<T>(T a, T b) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            T r = a - b;
            Flags.UpdateSub(a, b, r);
            return r;
        }

        public T Sbb<T>(T a, T b) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            bool c = Flags.CF;
            T r = a - b - (c ? T.One : T.Zero);
            Flags.UpdateSub(a, b, r, c);
            return r;
        }

        public void Cmp<T>(T a, T b) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T>
            => Flags.UpdateSub(a, b, a - b);

        public T And<T>(T a, T b) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            T r = a & b;
            Flags.UpdateLogic(r);
            return r;
        }

        public T Or<T>(T a, T b) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            T r = a | b;
            Flags.UpdateLogic(r);
            return r;
        }

        public T Xor<T>(T a, T b) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            T r = a ^ b;
            Flags.UpdateLogic(r);
            return r;
        }

        public void Test<T>(T a, T b) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T>
            => Flags.UpdateLogic(a & b);

        public static T Not<T>(T a) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> => ~a;

        public T Neg<T>(T a) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            T r = T.Zero - a;
            Flags.UpdateSub(T.Zero, a, r);
            return r;
        }

        public T Inc<T>(T a) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            bool cf = Flags.CF;
            T r = a + T.One;
            Flags.UpdateAdd(a, T.One, r);
            Flags.CF = cf;
            return r;
        }

        public T Dec<T>(T a) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            bool cf = Flags.CF;
            T r = a - T.One;
            Flags.UpdateSub(a, T.One, r);
            Flags.CF = cf;
            return r;
        }

        public T Shl<T>(T a, int count) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            int w = Bits.Width<T>();
            count &= ShiftMask<T>();
            if (count == 0)
                return a;
            T r = count >= w ? T.Zero : a << count;
            Flags.CF = count <= w && ((a >>> (w - count)) & T.One) != T.Zero;
            Flags.OF = Bits.Msb(r) != Flags.CF;
            Flags.UpdateSzp(r);
            return r;
        }

        public T Shr<T>(T a, int count) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            int w = Bits.Width<T>();
            count &= ShiftMask<T>();
            if (count == 0)
                return a;
            T r = count >= w ? T.Zero : a >>> count;
            Flags.CF = count <= w && ((a >>> (count - 1)) & T.One) != T.Zero;
            Flags.OF = Bits.Msb(a);
            Flags.UpdateSzp(r);
            return r;
        }

        public T Sar<T>(T a, int count) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            int w = Bits.Width<T>();
            count &= ShiftMask<T>();
            if (count == 0)
                return a;
            bool neg = Bits.Msb(a);
            T r;
            if (count >= w) {
                r = neg ? T.AllBitsSet : T.Zero;
                Flags.CF = neg;
            } else {
                r = a >>> count;
                if (neg)
                    r |= ~(T.AllBitsSet >>> count);
                Flags.CF = ((a >>> (count - 1)) & T.One) != T.Zero;
            }
            Flags.OF = false;
            Flags.UpdateSzp(r);
            return r;
        }

        public T Rol<T>(T a, int count) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            count &= ShiftMask<T>();
            if (count == 0)
                return a;
            T r = T.RotateLeft(a, count);
            Flags.CF = (r & T.One) != T.Zero;
            Flags.OF = Bits.Msb(r) != Flags.CF;
            return r;
        }

        public T Ror<T>(T a, int count) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            count &= ShiftMask<T>();
            if (count == 0)
                return a;
            T r = T.RotateRight(a, count);
            Flags.CF = Bits.Msb(r);
            Flags.OF = Bits.Msb(r) != (((r >>> (Bits.Width<T>() - 2)) & T.One) != T.Zero);
            return r;
        }

        private T RotateThroughCarry<T>(T a, int count) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            int w = Bits.Width<T>();
            int n = w + 1;
            UInt128 v = UInt128.CreateTruncating(a) | (Flags.CF ? UInt128.One << w : UInt128.Zero);
            v = ((v << count) | (v >> (n - count))) & ((UInt128.One << n) - 1);
            Flags.CF = (v >> w) != UInt128.Zero;
            return T.CreateTruncating(v);
        }

        public T Rcl<T>(T a, int count) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            count = (count & ShiftMask<T>()) % (Bits.Width<T>() + 1);
            if (count == 0)
                return a;
            T r = RotateThroughCarry(a, count);
            Flags.OF = Bits.Msb(r) != Flags.CF;
            return r;
        }

        public T Rcr<T>(T a, int count) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            int w = Bits.Width<T>();
            count = (count & ShiftMask<T>()) % (w + 1);
            if (count == 0)
                return a;
            T r = RotateThroughCarry(a, w + 1 - count);
            Flags.OF = Bits.Msb(r) != (((r >>> (w - 2)) & T.One) != T.Zero);
            return r;
        }

        public (T Low, T High) Mul<T>(T a, T b) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            UInt128 p = UInt128.CreateTruncating(a) * UInt128.CreateTruncating(b);
            T hi = T.CreateTruncating(p >>> Bits.Width<T>());
            Flags.CF = Flags.OF = hi != T.Zero;
            return (T.CreateTruncating(p), hi);
        }

        public (T Low, T High) ImulWide<T>(T a, T b) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            Int128 p = Bits.Sx(a) * Bits.Sx(b);
            T lo = T.CreateTruncating(p);
            Flags.CF = Flags.OF = Bits.Sx(lo) != p;
            return (lo, T.CreateTruncating(p >> Bits.Width<T>()));
        }

        public T Imul<T>(T a, T b) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T>
            => ImulWide(a, b).Low;

        public (T Quotient, T Remainder) Div<T>(T high, T low, T divisor) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            if (divisor == T.Zero)
                throw DivideError();
            UInt128 n = (UInt128.CreateTruncating(high) << Bits.Width<T>()) | UInt128.CreateTruncating(low);
            UInt128 d = UInt128.CreateTruncating(divisor);
            UInt128 q = n / d;
            return q > UInt128.CreateTruncating(T.AllBitsSet) ? throw DivideError() : ((T Quotient, T Remainder))(T.CreateTruncating(q), T.CreateTruncating(n % d));
        }

        public (T Quotient, T Remainder) Idiv<T>(T high, T low, T divisor) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            int w = Bits.Width<T>();
            Int128 d = Bits.Sx(divisor);
            if (d == 0)
                throw DivideError();
            int s = 128 - (2 * w);
            Int128 n = (Int128)(((UInt128.CreateTruncating(high) << w) | UInt128.CreateTruncating(low)) << s) >> s;
            if (d == -1 && n == Int128.MinValue)
                throw DivideError();
            Int128 q = n / d;
            Int128 max = (Int128.One << (w - 1)) - 1;
            return q > max || q < -max - 1 ? throw DivideError() : ((T Quotient, T Remainder))(T.CreateTruncating(q), T.CreateTruncating(n % d));
        }

        public static TTo Movzx<TFrom, TTo>(TFrom v)
            where TFrom : unmanaged, IBinaryInteger<TFrom>, IUnsignedNumber<TFrom>
            where TTo : unmanaged, IBinaryInteger<TTo>
            => TTo.CreateTruncating(v);

        public static TTo Movsx<TFrom, TTo>(TFrom v)
            where TFrom : unmanaged, IBinaryInteger<TFrom>, IUnsignedNumber<TFrom>
            where TTo : unmanaged, IBinaryInteger<TTo>
            => TTo.CreateTruncating(Bits.Sx(v));

        public static TTo Movsxd<TTo>(uint v) where TTo : unmanaged, IBinaryInteger<TTo> => Movsx<uint, TTo>(v);

        public void Cbw() => Regs.Ax = Movsx<byte, ushort>(Regs.Al);
        public void Cwde() => Regs.Eax = Movsx<ushort, uint>(Regs.Ax);
        public void Cdqe() => Regs.Rax = Movsx<uint, ulong>(Regs.Eax);
        public void Cwd() => Regs.Dx = Bits.Msb(Regs.Ax) ? ushort.MaxValue : (ushort)0;
        public void Cdq() => Regs.Edx = Bits.Msb(Regs.Eax) ? uint.MaxValue : 0;
        public void Cqo() => Regs.Rdx = Bits.Msb(Regs.Rax) ? ulong.MaxValue : 0;

        public static T Lea<T>(ulong effectiveAddress) where T : unmanaged, IBinaryInteger<T>
            => T.CreateTruncating(effectiveAddress);

        public static (T, T) Xchg<T>(T a, T b) where T : unmanaged => (b, a);

        public (T Dest, T Src) Xadd<T>(T dest, T src) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T>
            => (Add(dest, src), dest);

        public (T Dest, T Accumulator) Cmpxchg<T>(T accumulator, T dest, T src) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            Cmp(accumulator, dest);
            return Flags.ZF ? (src, accumulator) : (dest, dest);
        }

        public static T Bswap<T>(T v) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T>
            => Unsafe.SizeOf<T>() == 8
                ? T.CreateTruncating(BinaryPrimitives.ReverseEndianness(ulong.CreateTruncating(v)))
                : T.CreateTruncating(BinaryPrimitives.ReverseEndianness(uint.CreateTruncating(v)));

        public void Bt<T>(T v, int bit) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T>
            => Flags.CF = ((v >>> (bit & (Bits.Width<T>() - 1))) & T.One) != T.Zero;

        public T Bts<T>(T v, int bit) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            T m = T.One << (bit & (Bits.Width<T>() - 1));
            Flags.CF = (v & m) != T.Zero;
            return v | m;
        }

        public T Btr<T>(T v, int bit) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            T m = T.One << (bit & (Bits.Width<T>() - 1));
            Flags.CF = (v & m) != T.Zero;
            return v & ~m;
        }

        public T Btc<T>(T v, int bit) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            T m = T.One << (bit & (Bits.Width<T>() - 1));
            Flags.CF = (v & m) != T.Zero;
            return v ^ m;
        }

        public T Bsf<T>(T src, T dst) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            Flags.ZF = src == T.Zero;
            return Flags.ZF ? dst : T.TrailingZeroCount(src);
        }

        public T Bsr<T>(T src, T dst) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            Flags.ZF = src == T.Zero;
            return Flags.ZF ? dst : T.CreateTruncating(Bits.Width<T>() - 1) - T.LeadingZeroCount(src);
        }

        public T Popcnt<T>(T src) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            Flags.CF = Flags.OF = Flags.SF = Flags.AF = Flags.PF = false;
            Flags.ZF = src == T.Zero;
            return T.PopCount(src);
        }

        public T Tzcnt<T>(T src) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            T r = src == T.Zero ? T.CreateTruncating(Bits.Width<T>()) : T.TrailingZeroCount(src);
            Flags.CF = src == T.Zero;
            Flags.ZF = r == T.Zero;
            return r;
        }

        public T Andn<T>(T a, T b) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            T r = ~a & b;
            Flags.UpdateLogic(r);
            return r;
        }

        public T Bextr<T>(T src, T control) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            int w = Bits.Width<T>();
            int start = int.CreateTruncating(control & T.CreateTruncating(0xFF));
            int len = int.CreateTruncating((control >>> 8) & T.CreateTruncating(0xFF));
            T r = start >= w ? T.Zero : (src >>> start) & (len >= w ? T.AllBitsSet : ~(T.AllBitsSet << len));
            Flags.UpdateLogic(r);
            return r;
        }

        public T Blsi<T>(T src) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            T r = src & (T.Zero - src);
            Flags.UpdateLogic(r);
            Flags.CF = src != T.Zero;
            return r;
        }

        public T Blsmsk<T>(T src) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            T r = src ^ (src - T.One);
            Flags.UpdateLogic(r);
            Flags.CF = src == T.Zero;
            return r;
        }

        public T Blsr<T>(T src) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            T r = src & (src - T.One);
            Flags.UpdateLogic(r);
            Flags.CF = src == T.Zero;
            return r;
        }
    }
}
