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
//  Implementation of api-ms-win-crt-math-l1-1-0.dll
//

// Almost all CRT methods aren't PascalCase, but casing must match with
// the generated ABI code.
#pragma warning disable IDE1006 // Naming rule violation

using System.Runtime.InteropServices;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    public partial class WindowsMethods {
        public double cosh(double x) {
            return Math.Cosh(x);
        }

        public double cos(double x) {
            return Math.Cos(x);
        }

        public float cosf(float x) {
            return MathF.Cos(x);
        }

        public float ceilf(float x) {
            return MathF.Ceiling(x);
        }

        public double ceil(double x) {
            return Math.Ceiling(x);
        }

        public float atanf(float x) {
            return MathF.Atan(x);
        }

        public double log2(double x) {
            return Math.Log2(x);
        }

        public float atan2f(float y, float x) {
            return MathF.Atan2(y, x);
        }

        public double atan2(double y, double x) {
            return Math.Atan2(y, x);
        }

        public double atan(double x) {
            return Math.Atan(x);
        }

        public float log2f(float x) {
            return MathF.Log2(x);
        }

        public float logf(float x) {
            return MathF.Log(x);
        }

        public double pow(double x, double y) {
            return Math.Pow(x, y);
        }

        public float log10f(float x) {
            return MathF.Log10(x);
        }

        public float asinf(float x) {
            return MathF.Asin(x);
        }

        public double asin(double x) {
            return Math.Asin(x);
        }

        public float acosf(float x) {
            return MathF.Acos(x);
        }

        public double acos(double x) {
            return Math.Acos(x);
        }

        public double fma(double x, double y, double z) {
            return Math.FusedMultiplyAdd(x, y, z);
        }

        public float powf(float x, float y) {
            return MathF.Pow(x, y);
        }

        public float fmaf(float x, float y, float z) {
            return MathF.FusedMultiplyAdd(x, y, z);
        }

        public float fmodf(float x, float y) {
            return x % y;
        }

        public double fmod(double x, double y) {
            return x % y;
        }

        public float roundf(float x) {
            return MathF.Round(x, MidpointRounding.AwayFromZero);
        }

        public double sin(double x) {
            return Math.Sin(x);
        }

        public double exp(double x) {
            return Math.Exp(x);
        }

        public double log(double x) {
            return Math.Log(x);
        }

        public float sinf(float x) {
            return MathF.Sin(x);
        }

        public double sinh(double x) {
            return Math.Sinh(x);
        }

        public float sinhf(float x) {
            return MathF.Sinh(x);
        }

        public double sqrt(double x) {
            return Math.Sqrt(x);
        }

        public double log10(double x) {
            return Math.Log10(x);
        }

        public double round(double x) {
            return Math.Round(x, MidpointRounding.AwayFromZero);
        }

        public float expf(float x) {
            return MathF.Exp(x);
        }

        public double tan(double x) {
            return Math.Tan(x);
        }

        public double modf(double x, ulong integerPart) {
            double dIntegerPart = Math.Truncate(x);
            Span<byte> bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref dIntegerPart, 1));
            this.memory.TryWrite(integerPart, bytes);
            return x - dIntegerPart;
        }

        public double atanh(double x) {
            return Math.Atanh(x);
        }

        public double acosh(double x) {
            return Math.Acosh(x);
        }

        public double cbrt(double x) {
            return Math.Cbrt(x);
        }

        public double asinh(double x) {
            return Math.Asinh(x);
        }

        public float asinhf(float x) {
            return MathF.Asinh(x);
        }

        public float modff(float x, ulong integerPart) {
            float fIntegerPart = MathF.Truncate(x);
            Span<byte> bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref fIntegerPart, 1));
            this.memory.TryWrite(integerPart, bytes);
            return x - fIntegerPart;
        }

        public float atanhf(float x) {
            return MathF.Atanh(x);
        }

        public float cbrtf(float x) {
            return MathF.Cbrt(x);
        }

        public float acoshf(float x) {
            return MathF.Acosh(x);
        }

        public float tanf(float x) {
            return MathF.Tan(x);
        }

        public double tanh(double x) {
            return Math.Tanh(x);
        }

        public float tanhf(float x) {
            return MathF.Tanh(x);
        }

        public float coshf(float x) {
            return MathF.Cosh(x);
        }
    }
}
