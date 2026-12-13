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
    /// Reads the LZX bitstream: 16-bit little-endian words whose bits are consumed most significant first.
    /// </summary>
    sealed class LzxBitReader {
        // A truncated stream is padded with zeroes, but only a little: real streams never need more.
        const int MaxOverrun = 32;

        readonly byte[] data;
        readonly int end;
        int position;
        ulong buffer;
        int bitsLeft;

        public LzxBitReader(byte[] data, int offset, int length) {
            this.data = data;
            position = offset;
            end = offset + length;
        }

        public void Ensure(int count) {
            while (bitsLeft < count) {
                if (position >= end + MaxOverrun) {
                    throw new InvalidDataException("The LZX stream ended unexpectedly.");
                }
                int b0 = position < end ? data[position] : 0;
                int b1 = (position + 1) < end ? data[position + 1] : 0;
                position += 2;
                buffer |= (ulong)(uint)((b1 << 8) | b0) << (48 - bitsLeft);
                bitsLeft += 16;
            }
        }

        public uint Peek(int count) => count == 0 ? 0 : (uint)(buffer >> (64 - count));

        public void Remove(int count) {
            buffer <<= count;
            bitsLeft -= count;
        }

        public uint Read(int count) {
            if (count == 0) {
                return 0;
            }
            Ensure(count);
            uint value = Peek(count);
            Remove(count);
            return value;
        }

        /// <summary>
        /// Drops bits until the stream is at a 16-bit boundary. Done at the end of every frame.
        /// </summary>
        public void AlignToWord() {
            if (bitsLeft > 0) {
                Ensure(16);
            }
            int extra = bitsLeft & 15;
            if (extra != 0) {
                Remove(extra);
            }
        }

        /// <summary>
        /// Switches to byte-level reading for an uncompressed block: the block header is followed by
        /// 1 to 16 bits of padding up to the next 16-bit boundary.
        /// </summary>
        public void BeginRawBytes() {
            Ensure(16);
            if (bitsLeft > 16) {
                position -= 2;
            }
            bitsLeft = 0;
            buffer = 0;
        }

        public byte ReadRawByte() {
            if (position >= end) {
                throw new InvalidDataException("The LZX stream ended inside an uncompressed block.");
            }
            return data[position++];
        }

        public uint ReadRawUInt32() {
            uint b0 = ReadRawByte();
            uint b1 = ReadRawByte();
            uint b2 = ReadRawByte();
            uint b3 = ReadRawByte();
            return b0 | (b1 << 8) | (b2 << 16) | (b3 << 24);
        }
    }
}
