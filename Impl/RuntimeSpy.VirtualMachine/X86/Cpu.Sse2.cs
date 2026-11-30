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
    public partial class Cpu {
        private static Vector128<double> WithLow(Vector128<double> d, Vector128<double> r)
            => d.AsUInt64().WithElement(0, r.AsUInt64().GetElement(0)).AsDouble();

        private static Vector128<double> CmpMask(Vector128<double> a, Vector128<double> b, int predicate) => (predicate & 7) switch {
            0 => Vector128.Equals(a, b),
            1 => Vector128.LessThan(a, b),
            2 => Vector128.LessThanOrEqual(a, b),
            3 => ~(Vector128.Equals(a, a) & Vector128.Equals(b, b)),
            4 => ~Vector128.Equals(a, b),
            5 => ~Vector128.LessThan(a, b),
            6 => ~Vector128.LessThanOrEqual(a, b),
            _ => Vector128.Equals(a, a) & Vector128.Equals(b, b),
        };

        public static Vector128<double> Addpd(Vector128<double> a, Vector128<double> b) => a + b;
        public static Vector128<double> Subpd(Vector128<double> a, Vector128<double> b) => a - b;
        public static Vector128<double> Mulpd(Vector128<double> a, Vector128<double> b) => a * b;
        public static Vector128<double> Divpd(Vector128<double> a, Vector128<double> b) => a / b;
        public static Vector128<double> Sqrtpd(Vector128<double> s) => Vector128.Sqrt(s);
        public static Vector128<double> Minpd(Vector128<double> a, Vector128<double> b) => Vector128.ConditionalSelect(Vector128.LessThan(a, b), a, b);
        public static Vector128<double> Maxpd(Vector128<double> a, Vector128<double> b) => Vector128.ConditionalSelect(Vector128.GreaterThan(a, b), a, b);

        public static Vector128<double> Addsd(Vector128<double> a, Vector128<double> b) => WithLow(a, a + b);
        public static Vector128<double> Subsd(Vector128<double> a, Vector128<double> b) => WithLow(a, a - b);
        public static Vector128<double> Mulsd(Vector128<double> a, Vector128<double> b) => WithLow(a, a * b);
        public static Vector128<double> Divsd(Vector128<double> a, Vector128<double> b) => WithLow(a, a / b);
        public static Vector128<double> Sqrtsd(Vector128<double> d, Vector128<double> s) => WithLow(d, Vector128.Sqrt(s));
        public static Vector128<double> Minsd(Vector128<double> a, Vector128<double> b) => WithLow(a, Minpd(a, b));
        public static Vector128<double> Maxsd(Vector128<double> a, Vector128<double> b) => WithLow(a, Maxpd(a, b));

        public static Vector128<double> Cmppd(Vector128<double> a, Vector128<double> b, int predicate) => CmpMask(a, b, predicate);
        public static Vector128<double> Cmpsd(Vector128<double> a, Vector128<double> b, int predicate) => WithLow(a, CmpMask(a, b, predicate));

        public static Vector128<double> Andpd(Vector128<double> a, Vector128<double> b) => a & b;
        public static Vector128<double> Andnpd(Vector128<double> a, Vector128<double> b) => Vector128.AndNot(b, a);
        public static Vector128<double> Orpd(Vector128<double> a, Vector128<double> b) => a | b;
        public static Vector128<double> Xorpd(Vector128<double> a, Vector128<double> b) => a ^ b;

        public static Vector128<double> Shufpd(Vector128<double> d, Vector128<double> s, int imm)
            => Vector128.Create(d.GetElement(imm & 1), s.GetElement((imm >> 1) & 1));

        public static Vector128<double> Unpcklpd(Vector128<double> a, Vector128<double> b) => Vector128.Create(a.GetElement(0), b.GetElement(0));
        public static Vector128<double> Unpckhpd(Vector128<double> a, Vector128<double> b) => Vector128.Create(a.GetElement(1), b.GetElement(1));

        public static Vector128<double> Movsd(Vector128<double> d, Vector128<double> s) => WithLow(d, s);
        public Vector128<double> MovsdLoad(ulong address) => Vector128.CreateScalar(Bus.Read<ulong>(address)).AsDouble();
        public void MovsdStore(ulong address, Vector128<double> v) => Bus.Write(address, v.AsUInt64().GetElement(0));

        public static uint Movmskpd(Vector128<double> v) => Vector128.ExtractMostSignificantBits(v.AsUInt64());

        public void Comisd(Vector128<double> a, Vector128<double> b) => SetComi(a.GetElement(0), b.GetElement(0));
        public void Ucomisd(Vector128<double> a, Vector128<double> b) => SetComi(a.GetElement(0), b.GetElement(0));

        public static Vector128<double> Cvtsi2sd(Vector128<double> d, long value) => d.WithElement(0, value);
        public T Cvtsd2si<T>(Vector128<double> s) where T : unmanaged, IBinaryInteger<T> => ToInteger<T>(RoundMxcsr(s.GetElement(0)));
        public static T Cvttsd2si<T>(Vector128<double> s) where T : unmanaged, IBinaryInteger<T> => ToInteger<T>(s.GetElement(0));
        public static Vector128<double> Cvtss2sd(Vector128<double> d, Vector128<float> s) => d.WithElement(0, (double)s.GetElement(0));
        public static Vector128<float> Cvtsd2ss(Vector128<float> d, Vector128<double> s) => d.WithElement(0, (float)s.GetElement(0));

        public static Vector128<double> Cvtps2pd(Vector128<float> v) => Vector128.Create((double)v.GetElement(0), (double)v.GetElement(1));
        public static Vector128<float> Cvtpd2ps(Vector128<double> v) => Vector128.Create((float)v.GetElement(0), (float)v.GetElement(1), 0f, 0f);
        public static Vector128<float> Cvtdq2ps(Vector128<int> v) => Vector128.ConvertToSingle(v);
        public static Vector128<double> Cvtdq2pd(Vector128<int> v) => Vector128.Create(v.GetElement(0), (double)v.GetElement(1));

        public Vector128<int> Cvtps2dq(Vector128<float> v) => Vector128.Create(
            ToInt32(RoundMxcsr(v.GetElement(0))), ToInt32(RoundMxcsr(v.GetElement(1))),
            ToInt32(RoundMxcsr(v.GetElement(2))), ToInt32(RoundMxcsr(v.GetElement(3))));

        public static Vector128<int> Cvttps2dq(Vector128<float> v) => Vector128.Create(
            ToInt32(v.GetElement(0)), ToInt32(v.GetElement(1)), ToInt32(v.GetElement(2)), ToInt32(v.GetElement(3)));

        public Vector128<int> Cvtpd2dq(Vector128<double> v)
            => Vector128.Create(ToInt32(RoundMxcsr(v.GetElement(0))), ToInt32(RoundMxcsr(v.GetElement(1))), 0, 0);

        public static Vector128<int> Cvttpd2dq(Vector128<double> v)
            => Vector128.Create(ToInt32(v.GetElement(0)), ToInt32(v.GetElement(1)), 0, 0);

        public static Vector128<ulong> MovdToXmm(uint v) => Vector128.CreateScalar((ulong)v);
        public static Vector128<ulong> MovqToXmm(ulong v) => Vector128.CreateScalar(v);
        public static Vector128<ulong> MovqLow(Vector128<ulong> s) => Vector128.CreateScalar(s.GetElement(0));
        public static uint MovdFromXmm(Vector128<ulong> v) => (uint)v.GetElement(0);
        public static ulong MovqFromXmm(Vector128<ulong> v) => v.GetElement(0);

        public static Vector128<T> Pand<T>(Vector128<T> a, Vector128<T> b) where T : unmanaged => a & b;
        public static Vector128<T> Pandn<T>(Vector128<T> a, Vector128<T> b) where T : unmanaged => Vector128.AndNot(b, a);
        public static Vector128<T> Por<T>(Vector128<T> a, Vector128<T> b) where T : unmanaged => a | b;
        public static Vector128<T> Pxor<T>(Vector128<T> a, Vector128<T> b) where T : unmanaged => a ^ b;

        public static Vector128<T> Padd<T>(Vector128<T> a, Vector128<T> b) where T : unmanaged => a + b;
        public static Vector128<T> Psub<T>(Vector128<T> a, Vector128<T> b) where T : unmanaged => a - b;
        public static Vector128<T> Pcmpeq<T>(Vector128<T> a, Vector128<T> b) where T : unmanaged => Vector128.Equals(a, b);
        public static Vector128<T> Pcmpgt<T>(Vector128<T> a, Vector128<T> b) where T : unmanaged => Vector128.GreaterThan(a, b);
        public static Vector128<T> Pmax<T>(Vector128<T> a, Vector128<T> b) where T : unmanaged => Vector128.Max(a, b);
        public static Vector128<T> Pmin<T>(Vector128<T> a, Vector128<T> b) where T : unmanaged => Vector128.Min(a, b);

        public static Vector128<short> Pmullw(Vector128<short> a, Vector128<short> b) => a * b;

        public static Vector128<ulong> Pmuludq(Vector128<ulong> a, Vector128<ulong> b) {
            Vector128<ulong> m = Vector128.Create(0xFFFFFFFFUL);
            return (a & m) * (b & m);
        }

        // Saturating adds and subtracts: results clamp to the element type's range instead of wrapping.
        public static Vector128<sbyte> Paddsb(Vector128<sbyte> a, Vector128<sbyte> b) => Saturate8(a, b, (x, y) => x + y, sbyte.MinValue, sbyte.MaxValue);
        public static Vector128<short> Paddsw(Vector128<short> a, Vector128<short> b) => Saturate16(a, b, (x, y) => x + y, short.MinValue, short.MaxValue);
        public static Vector128<sbyte> Psubsb(Vector128<sbyte> a, Vector128<sbyte> b) => Saturate8(a, b, (x, y) => x - y, sbyte.MinValue, sbyte.MaxValue);
        public static Vector128<short> Psubsw(Vector128<short> a, Vector128<short> b) => Saturate16(a, b, (x, y) => x - y, short.MinValue, short.MaxValue);

        public static Vector128<byte> Paddusb(Vector128<byte> a, Vector128<byte> b) {
            Vector128<byte> sum = a + b;
            return Vector128.ConditionalSelect(Vector128.LessThan(sum, a), Vector128<byte>.AllBitsSet, sum);
        }

        public static Vector128<ushort> Paddusw(Vector128<ushort> a, Vector128<ushort> b) {
            Vector128<ushort> sum = a + b;
            return Vector128.ConditionalSelect(Vector128.LessThan(sum, a), Vector128<ushort>.AllBitsSet, sum);
        }

        public static Vector128<byte> Psubusb(Vector128<byte> a, Vector128<byte> b) => Vector128.Max(a, b) - b;
        public static Vector128<ushort> Psubusw(Vector128<ushort> a, Vector128<ushort> b) => Vector128.Max(a, b) - b;

        private static Vector128<sbyte> Saturate8(Vector128<sbyte> a, Vector128<sbyte> b, Func<int, int, int> op, int min, int max) {
            Span<sbyte> r = stackalloc sbyte[16];

            for (int i = 0; i < 16; i++)
                r[i] = (sbyte)Math.Clamp(op(a.GetElement(i), b.GetElement(i)), min, max);

            return Vector128.Create((ReadOnlySpan<sbyte>)r);
        }

        private static Vector128<short> Saturate16(Vector128<short> a, Vector128<short> b, Func<int, int, int> op, int min, int max) {
            Span<short> r = stackalloc short[8];

            for (int i = 0; i < 8; i++)
                r[i] = (short)Math.Clamp(op(a.GetElement(i), b.GetElement(i)), min, max);

            return Vector128.Create((ReadOnlySpan<short>)r);
        }

        // Packs: the destination's elements fill the low half, the source's the high half,
        // each narrowed with saturation.
        public static Vector128<sbyte> Packsswb(Vector128<short> a, Vector128<short> b) {
            Span<sbyte> r = stackalloc sbyte[16];

            for (int i = 0; i < 8; i++) {
                r[i] = (sbyte)Math.Clamp((int)a.GetElement(i), sbyte.MinValue, sbyte.MaxValue);
                r[i + 8] = (sbyte)Math.Clamp((int)b.GetElement(i), sbyte.MinValue, sbyte.MaxValue);
            }

            return Vector128.Create((ReadOnlySpan<sbyte>)r);
        }

        public static Vector128<byte> Packuswb(Vector128<short> a, Vector128<short> b) {
            Span<byte> r = stackalloc byte[16];

            for (int i = 0; i < 8; i++) {
                r[i] = (byte)Math.Clamp((int)a.GetElement(i), 0, byte.MaxValue);
                r[i + 8] = (byte)Math.Clamp((int)b.GetElement(i), 0, byte.MaxValue);
            }

            return Vector128.Create((ReadOnlySpan<byte>)r);
        }

        public static Vector128<short> Packssdw(Vector128<int> a, Vector128<int> b) {
            Span<short> r = stackalloc short[8];

            for (int i = 0; i < 4; i++) {
                r[i] = (short)Math.Clamp(a.GetElement(i), short.MinValue, short.MaxValue);
                r[i + 4] = (short)Math.Clamp(b.GetElement(i), short.MinValue, short.MaxValue);
            }

            return Vector128.Create((ReadOnlySpan<short>)r);
        }

        // Averages, rounded up: (a + b + 1) >> 1, without overflowing.
        public static Vector128<byte> Pavgb(Vector128<byte> a, Vector128<byte> b) {
            Span<byte> r = stackalloc byte[16];

            for (int i = 0; i < 16; i++)
                r[i] = (byte)((a.GetElement(i) + b.GetElement(i) + 1) >> 1);

            return Vector128.Create((ReadOnlySpan<byte>)r);
        }

        public static Vector128<ushort> Pavgw(Vector128<ushort> a, Vector128<ushort> b) {
            Span<ushort> r = stackalloc ushort[8];

            for (int i = 0; i < 8; i++)
                r[i] = (ushort)((a.GetElement(i) + b.GetElement(i) + 1) >> 1);

            return Vector128.Create((ReadOnlySpan<ushort>)r);
        }

        // The high 16 bits of each 32-bit product.
        public static Vector128<short> Pmulhw(Vector128<short> a, Vector128<short> b) {
            Span<short> r = stackalloc short[8];

            for (int i = 0; i < 8; i++)
                r[i] = (short)((a.GetElement(i) * b.GetElement(i)) >> 16);

            return Vector128.Create((ReadOnlySpan<short>)r);
        }

        public static Vector128<ushort> Pmulhuw(Vector128<ushort> a, Vector128<ushort> b) {
            Span<ushort> r = stackalloc ushort[8];

            for (int i = 0; i < 8; i++)
                r[i] = (ushort)(((uint)a.GetElement(i) * b.GetElement(i)) >> 16);

            return Vector128.Create((ReadOnlySpan<ushort>)r);
        }

        // Multiplies signed words and adds adjacent pairs into dwords (which wraps only for
        // -32768 * -32768 twice, as on the hardware).
        public static Vector128<int> Pmaddwd(Vector128<short> a, Vector128<short> b) {
            Span<int> r = stackalloc int[4];

            for (int i = 0; i < 4; i++)
                r[i] = unchecked((a.GetElement(2 * i) * b.GetElement(2 * i)) + (a.GetElement((2 * i) + 1) * b.GetElement((2 * i) + 1)));

            return Vector128.Create((ReadOnlySpan<int>)r);
        }

        // The sum of absolute differences of each 8-byte half, in the low word of its qword.
        public static Vector128<ulong> Psadbw(Vector128<byte> a, Vector128<byte> b) {
            ulong low = 0, high = 0;

            for (int i = 0; i < 8; i++) {
                low += (ulong)Math.Abs(a.GetElement(i) - b.GetElement(i));
                high += (ulong)Math.Abs(a.GetElement(i + 8) - b.GetElement(i + 8));
            }

            return Vector128.Create(low, high);
        }

        public static uint Pmovmskb(Vector128<byte> v) => Vector128.ExtractMostSignificantBits(v);

        public static T Pextr<T>(Vector128<T> v, int index) where T : unmanaged
            => v.GetElement(index & (Vector128<T>.Count - 1));

        public static Vector128<T> Pinsr<T>(Vector128<T> v, T value, int index) where T : unmanaged
            => v.WithElement(index & (Vector128<T>.Count - 1), value);

        public static Vector128<ushort> Psllw(Vector128<ushort> v, ulong c) => c > 15 ? default : Vector128.ShiftLeft(v, (int)c);
        public static Vector128<uint> Pslld(Vector128<uint> v, ulong c) => c > 31 ? default : Vector128.ShiftLeft(v, (int)c);
        public static Vector128<ulong> Psllq(Vector128<ulong> v, ulong c) => c > 63 ? default : Vector128.ShiftLeft(v, (int)c);
        public static Vector128<ushort> Psrlw(Vector128<ushort> v, ulong c) => c > 15 ? default : Vector128.ShiftRightLogical(v, (int)c);
        public static Vector128<uint> Psrld(Vector128<uint> v, ulong c) => c > 31 ? default : Vector128.ShiftRightLogical(v, (int)c);
        public static Vector128<ulong> Psrlq(Vector128<ulong> v, ulong c) => c > 63 ? default : Vector128.ShiftRightLogical(v, (int)c);
        public static Vector128<short> Psraw(Vector128<short> v, ulong c) => Vector128.ShiftRightArithmetic(v, (int)Math.Min(c, 15UL));
        public static Vector128<int> Psrad(Vector128<int> v, ulong c) => Vector128.ShiftRightArithmetic(v, (int)Math.Min(c, 31UL));

        public static Vector128<byte> Pslldq(Vector128<byte> v, int count)
            => count > 15 ? default : Unsafe.BitCast<UInt128, Vector128<byte>>(Unsafe.BitCast<Vector128<byte>, UInt128>(v) << (count * 8));

        public static Vector128<byte> Psrldq(Vector128<byte> v, int count)
            => count > 15 ? default : Unsafe.BitCast<UInt128, Vector128<byte>>(Unsafe.BitCast<Vector128<byte>, UInt128>(v) >>> (count * 8));

        public static Vector128<uint> Pshufd(Vector128<uint> v, int imm) => Vector128.Create(
            v.GetElement(imm & 3), v.GetElement((imm >> 2) & 3), v.GetElement((imm >> 4) & 3), v.GetElement((imm >> 6) & 3));

        public static Vector128<ushort> Pshuflw(Vector128<ushort> v, int imm) => Vector128.Create(
            v.GetElement(imm & 3), v.GetElement((imm >> 2) & 3), v.GetElement((imm >> 4) & 3), v.GetElement((imm >> 6) & 3),
            v.GetElement(4), v.GetElement(5), v.GetElement(6), v.GetElement(7));

        public static Vector128<ushort> Pshufhw(Vector128<ushort> v, int imm) => Vector128.Create(
            v.GetElement(0), v.GetElement(1), v.GetElement(2), v.GetElement(3),
            v.GetElement(4 + (imm & 3)), v.GetElement(4 + ((imm >> 2) & 3)), v.GetElement(4 + ((imm >> 4) & 3)), v.GetElement(4 + ((imm >> 6) & 3)));

        public static Vector128<T> Punpckl<T>(Vector128<T> a, Vector128<T> b) where T : unmanaged {
            Vector128<T> r = default;
            for (int i = 0; i < Vector128<T>.Count / 2; i++)
                r = r.WithElement(2 * i, a.GetElement(i)).WithElement((2 * i) + 1, b.GetElement(i));
            return r;
        }

        public static Vector128<T> Punpckh<T>(Vector128<T> a, Vector128<T> b) where T : unmanaged {
            int h = Vector128<T>.Count / 2;
            Vector128<T> r = default;
            for (int i = 0; i < h; i++)
                r = r.WithElement(2 * i, a.GetElement(h + i)).WithElement((2 * i) + 1, b.GetElement(h + i));
            return r;
        }
    }
}
