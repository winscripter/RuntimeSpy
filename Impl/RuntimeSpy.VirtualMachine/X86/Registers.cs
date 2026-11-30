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
    public partial struct Registers {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly T Get<T>(int index) where T : unmanaged, IBinaryInteger<T>
            => T.CreateTruncating(gpr[index]);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set<T>(int index, T value) where T : unmanaged, IBinaryInteger<T> {
            ulong v = ulong.CreateTruncating(value);
            if (Unsafe.SizeOf<T>() >= 4) {
                gpr[index] = v;
            } else {
                ulong mask = ulong.CreateTruncating(T.AllBitsSet);
                gpr[index] = (gpr[index] & ~mask) | (v & mask);
            }
        }

        public readonly byte GetHigh8(int index) => (byte)(gpr[index] >> 8);
        public void SetHigh8(int index, byte value) => gpr[index] = (gpr[index] & ~0xFF00UL) | ((ulong)value << 8);
    }
}
