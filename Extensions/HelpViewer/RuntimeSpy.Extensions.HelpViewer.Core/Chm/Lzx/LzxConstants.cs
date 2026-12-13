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

using System;

namespace RuntimeSpy.Extensions.HelpViewer.Core.Chm.Lzx {
    /// <summary>
    /// Constants and lookup tables of the LZX compression format, as used by the
    /// MSCompressed section of CHM files.
    /// </summary>
    static class LzxConstants {
        public const int MinMatch = 2;
        public const int MaxMatch = 257;
        public const int NumChars = 256;

        public const int BlockTypeVerbatim = 1;
        public const int BlockTypeAligned = 2;
        public const int BlockTypeUncompressed = 3;

        public const int PreTreeNumElements = 20;
        public const int AlignedNumElements = 8;
        public const int NumPrimaryLengths = 7;
        public const int NumSecondaryLengths = 249;

        /// <summary>
        /// The number of output bytes in one LZX frame. The input bitstream is realigned to 16 bits after each frame.
        /// </summary>
        public const int FrameSize = 32768;

        public const int MaxPositionSlots = 51;

        /// <summary>
        /// Gets the number of extra bits that follow each position slot.
        /// </summary>
        public static readonly byte[] ExtraBits = CreateExtraBits();

        /// <summary>
        /// Gets the smallest formatted offset of each position slot.
        /// </summary>
        public static readonly int[] PositionBase = CreatePositionBase();

        /// <summary>
        /// Gets the number of position slots of a window size.
        /// </summary>
        /// <param name="windowBits">The base-2 logarithm of the window size, between 15 and 21.</param>
        /// <returns>The number of position slots.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="windowBits"/> is not between 15 and 21.</exception>
        public static int GetPositionSlots(int windowBits) {
            switch (windowBits) {
                case 15: return 30;
                case 16: return 32;
                case 17: return 34;
                case 18: return 36;
                case 19: return 38;
                case 20: return 42;
                case 21: return 50;
                default: throw new ArgumentOutOfRangeException(nameof(windowBits), windowBits, "LZX window size must be between 2^15 and 2^21.");
            }
        }

        static byte[] CreateExtraBits() {
            byte[] bits = new byte[MaxPositionSlots + 1];
            int j = 0;
            for (int i = 0; i < MaxPositionSlots; i += 2) {
                bits[i] = (byte)j;
                bits[i + 1] = (byte)j;
                if ((i != 0) && (j < 17)) {
                    j++;
                }
            }
            return bits;
        }

        static int[] CreatePositionBase() {
            int[] positionBase = new int[MaxPositionSlots + 1];
            for (int i = 1; i <= MaxPositionSlots; i++) {
                positionBase[i] = positionBase[i - 1] + (1 << ExtraBits[i - 1]);
            }
            return positionBase;
        }
    }
}
