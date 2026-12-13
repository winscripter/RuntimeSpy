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

using System.IO;

namespace RuntimeSpy.Extensions.HelpViewer.Core.Chm.Lzx {
    /// <summary>
    /// Writes the LZX bitstream: bits are packed most significant first into 16-bit little-endian words.
    /// </summary>
    sealed class LzxBitWriter {
        readonly MemoryStream output = new();
        uint accumulator;
        int pendingBits;

        /// <summary>
        /// Gets the number of complete bytes written so far.
        /// </summary>
        public long Length => output.Length;

        public void Write(uint value, int count) {
            if (count == 0) {
                return;
            }
            if (count > 16) {
                Write(value >> 16, count - 16);
                count = 16;
            }
            accumulator = (accumulator << count) | (value & ((1u << count) - 1));
            pendingBits += count;
            while (pendingBits >= 16) {
                uint word = (accumulator >> (pendingBits - 16)) & 0xFFFF;
                output.WriteByte((byte)word);
                output.WriteByte((byte)(word >> 8));
                pendingBits -= 16;
            }
        }

        /// <summary>
        /// Pads with zero bits up to the next 16-bit boundary.
        /// </summary>
        public void AlignToWord() {
            if (pendingBits > 0) {
                Write(0, 16 - pendingBits);
            }
        }

        public byte[] ToArray() {
            AlignToWord();
            return output.ToArray();
        }
    }
}
