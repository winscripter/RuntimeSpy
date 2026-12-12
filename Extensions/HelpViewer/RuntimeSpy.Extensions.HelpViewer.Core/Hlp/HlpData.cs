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
using System.Buffers.Binary;
using System.IO;
using System.Text;

namespace RuntimeSpy.Extensions.HelpViewer.Core.Hlp {
    /// <summary>
    /// Reads and writes the primitive values of WinHelp files, including the "compressed" integers that
    /// take fewer bytes for small values.
    /// </summary>
    static class HlpData {
        public static void Check(byte[] data, int position, int count) {
            if ((position < 0) || (count < 0) || ((position + count) > data.Length)) {
                throw new InvalidDataException("A WinHelp structure is truncated.");
            }
        }

        public static byte ReadByte(byte[] data, ref int position) {
            Check(data, position, 1);
            return data[position++];
        }

        public static short ReadInt16(byte[] data, ref int position) {
            Check(data, position, 2);
            short value = BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(position));
            position += 2;
            return value;
        }

        public static ushort ReadUInt16(byte[] data, ref int position) {
            Check(data, position, 2);
            ushort value = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(position));
            position += 2;
            return value;
        }

        public static int ReadInt32(byte[] data, ref int position) {
            Check(data, position, 4);
            int value = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(position));
            position += 4;
            return value;
        }

        public static int ReadInt32(byte[] data, int position) => ReadInt32(data, ref position);

        public static short ReadInt16(byte[] data, int position) => ReadInt16(data, ref position);

        public static ushort ReadUInt16(byte[] data, int position) => ReadUInt16(data, ref position);

        /// <summary>
        /// Reads a compressed unsigned short: one byte holding <c>value * 2</c>, or two bytes holding <c>value * 2 + 1</c>.
        /// </summary>
        public static int ReadCompressedUInt16(byte[] data, ref int position) {
            Check(data, position, 1);
            if ((data[position] & 1) == 0) {
                return data[position++] >> 1;
            }
            return ReadUInt16(data, ref position) >> 1;
        }

        /// <summary>
        /// Reads a compressed signed short: like <see cref="ReadCompressedUInt16"/>, biased by 0x40 or 0x4000.
        /// </summary>
        public static int ReadCompressedInt16(byte[] data, ref int position) {
            Check(data, position, 1);
            if ((data[position] & 1) == 0) {
                return (data[position++] >> 1) - 0x40;
            }
            return (ReadUInt16(data, ref position) >> 1) - 0x4000;
        }

        /// <summary>
        /// Reads a compressed signed long: two bytes biased by 0x4000, or four bytes biased by 0x40000000.
        /// </summary>
        public static int ReadCompressedInt32(byte[] data, ref int position) {
            Check(data, position, 1);
            if ((data[position] & 1) == 0) {
                return (ReadUInt16(data, ref position) >> 1) - 0x4000;
            }
            Check(data, position, 4);
            uint value = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(position));
            position += 4;
            return (int)(value >> 1) - 0x40000000;
        }

        public static void WriteCompressedInt32(Stream stream, int value) {
            if ((value >= -0x4000) && (value < 0x4000)) {
                ushort encoded = (ushort)((value + 0x4000) << 1);
                stream.WriteByte((byte)encoded);
                stream.WriteByte((byte)(encoded >> 8));
            } else {
                uint encoded = ((uint)(value + 0x40000000) << 1) | 1;
                Span<byte> buffer = stackalloc byte[4];
                BinaryPrimitives.WriteUInt32LittleEndian(buffer, encoded);
                stream.Write(buffer);
            }
        }

        public static void WriteCompressedUInt16(Stream stream, int value) {
            if (value < 0x80) {
                stream.WriteByte((byte)(value << 1));
            } else {
                ushort encoded = (ushort)((value << 1) | 1);
                stream.WriteByte((byte)encoded);
                stream.WriteByte((byte)(encoded >> 8));
            }
        }

        /// <summary>
        /// Reads a NUL-terminated string. A missing terminator ends the string at <paramref name="end"/>.
        /// </summary>
        public static string ReadString(byte[] data, ref int position, int end, Encoding encoding) {
            end = Math.Min(end, data.Length);
            int start = position;
            while ((position < end) && (data[position] != 0)) {
                position++;
            }
            string value = encoding.GetString(data, start, position - start);
            if (position < end) {
                position++;
            }
            return value;
        }

        public static void WriteInt16(Stream stream, int value) {
            stream.WriteByte((byte)value);
            stream.WriteByte((byte)(value >> 8));
        }

        public static void WriteInt32(Stream stream, int value) {
            Span<byte> buffer = stackalloc byte[4];
            BinaryPrimitives.WriteInt32LittleEndian(buffer, value);
            stream.Write(buffer);
        }

        public static void WriteString(Stream stream, string value, Encoding encoding) {
            stream.Write(encoding.GetBytes(value));
            stream.WriteByte(0);
        }
    }
}
