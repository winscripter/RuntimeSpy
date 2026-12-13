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
using System.IO;

namespace RuntimeSpy.Extensions.HelpViewer.Core.Hlp {
    /// <summary>
    /// The LZ77 variant of WinHelp: a flag byte announces eight items, least significant bit first.
    /// A clear bit is a literal byte; a set bit is a 16-bit word holding a 12-bit distance minus one
    /// and a 4-bit length minus three.
    /// </summary>
    static class HlpLz77 {
        const int MaxDistance = 4096;
        const int MinLength = 3;
        const int MaxLength = 18;
        const int HashSize = 1 << 12;

        /// <summary>
        /// Decompresses data, stopping at the end of the input or after <paramref name="maxOutput"/> bytes.
        /// </summary>
        public static byte[] Decompress(byte[] input, int offset, int count, int maxOutput) {
            byte[] output = new byte[Math.Max(16, Math.Min(maxOutput, count * 8))];
            int o = 0;
            int position = offset;
            int end = offset + count;
            while ((position < end) && (o < maxOutput)) {
                int flags = input[position++];
                for (int bit = 0; (bit < 8) && (position < end) && (o < maxOutput); bit++) {
                    if ((flags & (1 << bit)) == 0) {
                        Put(ref output, ref o, input[position++]);
                        continue;
                    }
                    if ((position + 1) >= end) {
                        position = end;
                        break;
                    }
                    int word = input[position] | (input[position + 1] << 8);
                    position += 2;
                    int length = (word >> 12) + MinLength;
                    int distance = (word & 0x0FFF) + 1;
                    for (int i = 0; (i < length) && (o < maxOutput); i++) {
                        int source = o - distance;
                        Put(ref output, ref o, source >= 0 ? output[source] : (byte)0);
                    }
                }
            }
            Array.Resize(ref output, o);
            return output;
        }

        static void Put(ref byte[] output, ref int o, byte value) {
            if (o == output.Length) {
                Array.Resize(ref output, output.Length * 2);
            }
            output[o++] = value;
        }

        /// <summary>
        /// Compresses as much input as fits, for one block of the <c>|TOPIC</c> file.
        /// </summary>
        /// <remarks>
        /// <para>
        /// A reader cannot tell where a block's compressed data ends, so a block must either decompress to
        /// exactly <paramref name="maxInput"/> bytes or fill exactly <paramref name="maxOutput"/> bytes.
        /// This method guarantees that: when it stops because the output is full, the output is full to the byte.
        /// </para>
        /// </remarks>
        /// <param name="input">The data.</param>
        /// <param name="start">Where to start compressing.</param>
        /// <param name="maxInput">The most input bytes to consume.</param>
        /// <param name="maxOutput">The most output bytes to produce.</param>
        /// <param name="literalsOnly">Whether to emit only literals, which makes the input consumed per block predictable.</param>
        /// <param name="output">Receives the compressed bytes.</param>
        /// <returns>The number of input bytes consumed.</returns>
        public static int CompressBlock(byte[] input, int start, int maxInput, int maxOutput, bool literalsOnly, MemoryStream output) {
            int end = Math.Min(input.Length, start + maxInput);
            byte[] buffer = new byte[maxOutput];
            int o = 0;
            int flagPosition = -1;
            int bit = 8;
            int[] head = new int[HashSize];
            int[] previous = new int[end - start];
            Array.Fill(head, -1);

            int position = start;
            while (position < end) {
                int bestLength = 0;
                int bestDistance = 0;
                if (!literalsOnly && ((end - position) >= MinLength)) {
                    int maxLength = Math.Min(MaxLength, end - position);
                    int candidate = head[Hash(input, position)];
                    for (int chain = 0; (candidate >= 0) && (chain < 32); chain++) {
                        int distance = position - (start + candidate);
                        if (distance > MaxDistance) {
                            break;
                        }
                        int length = 0;
                        while ((length < maxLength) && (input[start + candidate + length] == input[position + length])) {
                            length++;
                        }
                        if (length > bestLength) {
                            bestLength = length;
                            bestDistance = distance;
                            if (length == maxLength) {
                                break;
                            }
                        }
                        candidate = previous[candidate];
                    }
                }

                bool match = bestLength >= MinLength;
                int flagCost = bit == 8 ? 1 : 0;
                int remaining = maxOutput - o;
                if ((match ? 2 : 1) + flagCost > remaining) {
                    match = false;
                    if (1 + flagCost > remaining) {
                        if (remaining > 0) {
                            // A lone flag byte at the end of a block decodes to nothing; it just fills the block.
                            buffer[o++] = 0;
                        }
                        break;
                    }
                }

                if (bit == 8) {
                    flagPosition = o;
                    buffer[o++] = 0;
                    bit = 0;
                }
                int advance;
                if (match) {
                    buffer[flagPosition] |= (byte)(1 << bit);
                    int word = ((bestLength - MinLength) << 12) | (bestDistance - 1);
                    buffer[o++] = (byte)word;
                    buffer[o++] = (byte)(word >> 8);
                    advance = bestLength;
                } else {
                    buffer[o++] = input[position];
                    advance = 1;
                }
                bit++;

                for (int i = 0; i < advance; i++, position++) {
                    if ((end - position) >= MinLength) {
                        int h = Hash(input, position);
                        previous[position - start] = head[h];
                        head[h] = position - start;
                    }
                }
            }

            output.Write(buffer, 0, o);
            return position - start;
        }

        static int Hash(byte[] data, int position) =>
            (int)(((uint)((data[position] << 16) | (data[position + 1] << 8) | data[position + 2]) * 2654435761u) >> 20);
    }
}
