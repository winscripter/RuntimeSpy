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
    internal static class Bits {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Width<T>() where T : unmanaged => Unsafe.SizeOf<T>() * 8;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool Msb<T>(T v) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T>
            => (v >>> (Width<T>() - 1)) != T.Zero;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Int128 Sx<T>(T v) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            int s = 128 - Width<T>();
            return (Int128)(UInt128.CreateTruncating(v) << s) >> s;
        }
    }
}
