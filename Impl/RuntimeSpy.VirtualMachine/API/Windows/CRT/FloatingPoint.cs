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
//  Implementation of api-ms-win-crt-math-l1-1-0.dll: taking floating-point numbers apart
//

// Almost all CRT methods aren't PascalCase, but casing must match with
// the generated ABI code.
#pragma warning disable IDE1006 // Naming rule violation

using RuntimeSpy.VirtualMachine.Memory;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // Classifying floating-point numbers and taking them apart. These are exact: they work
    // on the bits, not by computing.
    public partial class WindowsMethods {
        /// <summary>
        /// Splits a number into a fraction and a power of 2: x = fraction * 2^exp, with the
        /// fraction's magnitude in [0.5, 1).
        /// </summary>
        /// <param name="x">The number.</param>
        /// <param name="expptr">Receives the exponent; 0 for 0, infinity and NaN.</param>
        /// <returns>The fraction; <paramref name="x"/> itself for 0, infinity and NaN.</returns>
        /// <exception cref="VMAccessViolationException"><paramref name="expptr"/> isn't writable; on Windows the program would crash too.</exception>
        public double frexp(double x, ulong expptr) {
            int exponent = 0;
            double fraction = x;

            if (x != 0 && double.IsFinite(x)) {
                exponent = Math.ILogB(x) + 1;
                fraction = Math.ScaleB(x, -exponent);
            }

            if (!memory.TryWriteUInt32(expptr, (uint)exponent))
                throw new VMAccessViolationException(expptr, Memory.MemoryAccessKind.Write);

            return fraction;
        }

        /// <summary>
        /// The unbiased binary exponent: floor(log2(|x|)).
        /// </summary>
        /// <returns>The exponent; INT_MIN (FP_ILOGB0) for 0, INT_MAX for infinity and NaN.</returns>
        public int ilogb(double x) {
            return Math.ILogB(x);
        }

        /// <inheritdoc cref="ilogb"/>
        public int ilogbf(float x) {
            return MathF.ILogB(x);
        }

        /// <summary>
        /// Rounds down to a whole number.
        /// </summary>
        public double floor(double x) {
            return Math.Floor(x);
        }

        /// <inheritdoc cref="floor"/>
        public float floorf(float x) {
            return MathF.Floor(x);
        }

        /// <summary>
        /// The square root.
        /// </summary>
        public float sqrtf(float x) {
            return MathF.Sqrt(x);
        }

        /// <summary>
        /// <paramref name="x"/>'s magnitude with <paramref name="y"/>'s sign.
        /// </summary>
        public double _copysign(double x, double y) {
            return Math.CopySign(x, y);
        }

        /// <inheritdoc cref="_copysign"/>
        public float _copysignf(float x, float y) {
            return MathF.CopySign(x, y);
        }

        /// <summary>
        /// Whether a number is finite: not infinite or NaN.
        /// </summary>
        /// <returns>Nonzero if it is.</returns>
        public int _finite(double x) {
            return double.IsFinite(x) ? 1 : 0;
        }

        /// <summary>
        /// Whether a number is NaN.
        /// </summary>
        /// <returns>Nonzero if it is.</returns>
        public int _isnan(double x) {
            return double.IsNaN(x) ? 1 : 0;
        }

        /// <inheritdoc cref="_isnan"/>
        public int _isnanf(float x) {
            return float.IsNaN(x) ? 1 : 0;
        }
    }
}
