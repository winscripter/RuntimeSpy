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

namespace RuntimeSpy.VirtualMachine.X86 {
    /// <summary>
    /// How the status flags follow from the last operation that set them.
    /// </summary>
    internal enum LazyFlagsKind {
        /// <summary>
        /// They don't: the flags register has them.
        /// </summary>
        None,
        Add, Sub, Logic,

        /// <summary>
        /// An addition or subtraction of one that keeps the carry flag.
        /// </summary>
        Inc, Dec
    }

    /// <summary>
    /// The operands and result of the last operation that set the status flags. Most flags
    /// are overwritten before anything reads them, so they're only worked out when needed.
    /// </summary>
    internal struct LazyFlags {
        private const ulong CF = 0x1, PF = 0x4, AF = 0x10, ZF = 0x40, SF = 0x80, OF = 0x800;
        private const ulong StatusFlags = CF | PF | AF | ZF | SF | OF;

        public LazyFlagsKind Kind;

        /// <summary>
        /// The operands and the result, shifted left so that their top bit is bit 63.
        /// </summary>
        public ulong Left, Right, Result;

        /// <summary>
        /// By how much they're shifted.
        /// </summary>
        public int Shift;

        /// <summary>
        /// The carry flag, for the kinds that keep it.
        /// </summary>
        public bool KeptCarry;

        /// <summary>
        /// Whether the zero flag is set.
        /// </summary>
        /// <param name="flags">The flags register.</param>
        /// <returns>Whether it is.</returns>
        public readonly bool IsZero(ulong flags) => Kind == LazyFlagsKind.None ? (flags & ZF) != 0 : Result == 0;

        /// <summary>
        /// Whether the carry flag is set.
        /// </summary>
        /// <param name="flags">The flags register.</param>
        /// <returns>Whether it is.</returns>
        public readonly bool IsCarry(ulong flags) => Kind switch {
            LazyFlagsKind.None => (flags & CF) != 0,
            LazyFlagsKind.Add => Result < Left,
            LazyFlagsKind.Sub => Left < Right,
            LazyFlagsKind.Logic => false,
            _ => KeptCarry,
        };

        /// <summary>
        /// Whether a condition is met.
        /// </summary>
        /// <param name="condition">The <see cref="Condition"/>.</param>
        /// <param name="flags">The flags register.</param>
        /// <returns>Whether it is.</returns>
        public readonly bool IsMet(int condition, ulong flags) {
            // Each odd condition is the opposite of the one before.
            bool met = (condition >> 1) switch {
                0 => IsOverflow(flags),
                1 => IsCarry(flags),
                2 => IsZero(flags),
                3 => IsCarry(flags) || IsZero(flags),
                4 => IsSign(flags),
                5 => IsParity(flags),
                6 => IsLess(flags),
                _ => IsZero(flags) || IsLess(flags),
            };
            return met != ((condition & 1) != 0);
        }

        /// <summary>
        /// Works out the flags.
        /// </summary>
        /// <param name="flags">The flags register.</param>
        /// <returns>Its new value.</returns>
        public readonly ulong Apply(ulong flags) {
            if (Kind == LazyFlagsKind.None)
                return flags;

            ulong status = 0;

            if (IsCarry(flags))
                status |= CF;
            if (IsParity(flags))
                status |= PF;
            if (Kind != LazyFlagsKind.Logic)
                status |= ((Left ^ Right ^ Result) >> Shift) & AF;
            if (Result == 0)
                status |= ZF;
            if ((long)Result < 0)
                status |= SF;
            if (IsOverflow(flags))
                status |= OF;

            return (flags & ~StatusFlags) | status;
        }

        private readonly bool IsSign(ulong flags) => Kind == LazyFlagsKind.None ? (flags & SF) != 0 : (long)Result < 0;

        private readonly bool IsParity(ulong flags) {
            return Kind == LazyFlagsKind.None ? (flags & PF) != 0 : (BitOperations.PopCount((byte)(Result >> Shift)) & 1) == 0;
        }

        private readonly bool IsOverflow(ulong flags) => Kind switch {
            LazyFlagsKind.None => (flags & OF) != 0,
            LazyFlagsKind.Add or LazyFlagsKind.Inc => (long)((Left ^ Result) & (Right ^ Result)) < 0,
            LazyFlagsKind.Sub or LazyFlagsKind.Dec => (long)((Left ^ Right) & (Left ^ Result)) < 0,
            _ => false,
        };

        private readonly bool IsLess(ulong flags) {
            return Kind == LazyFlagsKind.Sub ? (long)Left < (long)Right : IsSign(flags) != IsOverflow(flags);
        }
    }
}
