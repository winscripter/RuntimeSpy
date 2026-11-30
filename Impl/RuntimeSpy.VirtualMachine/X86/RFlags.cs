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
    public partial struct RFlags {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void UpdateSzp<T>(T r) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            ZF = r == T.Zero;
            SF = Bits.Msb(r);
            PF = (byte.PopCount(byte.CreateTruncating(r)) & 1) == 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void UpdateAdd<T>(T a, T b, T r, bool carryIn = false) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            UpdateSzp(r);
            CF = carryIn ? r <= a : r < a;
            OF = Bits.Msb((a ^ r) & (b ^ r));
            AF = ((a ^ b ^ r) & T.CreateTruncating(0x10)) != T.Zero;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void UpdateSub<T>(T a, T b, T r, bool borrowIn = false) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            UpdateSzp(r);
            CF = borrowIn ? a <= b : a < b;
            OF = Bits.Msb((a ^ b) & (a ^ r));
            AF = ((a ^ b ^ r) & T.CreateTruncating(0x10)) != T.Zero;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void UpdateLogic<T>(T r) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            UpdateSzp(r);
            CF = OF = AF = false;
        }
    }
}
