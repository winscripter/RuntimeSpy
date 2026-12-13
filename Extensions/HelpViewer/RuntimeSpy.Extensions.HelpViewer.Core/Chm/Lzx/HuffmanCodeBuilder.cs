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

using System.Collections.Generic;

namespace RuntimeSpy.Extensions.HelpViewer.Core.Chm.Lzx {
    /// <summary>
    /// Builds length-limited canonical Huffman codes for the LZX encoder.
    /// </summary>
    static class HuffmanCodeBuilder {
        /// <summary>
        /// Computes code lengths from symbol frequencies. At least two symbols are always given a code,
        /// because LZX decoders reject a tree that is not complete.
        /// </summary>
        /// <param name="frequencies">The frequency of each symbol.</param>
        /// <param name="maxLength">The longest allowed code.</param>
        /// <returns>The code length of each symbol.</returns>
        public static byte[] BuildLengths(int[] frequencies, int maxLength) {
            long[] weights = new long[frequencies.Length];
            int used = 0;
            for (int i = 0; i < frequencies.Length; i++) {
                weights[i] = frequencies[i];
                if (weights[i] > 0) {
                    used++;
                }
            }
            for (int i = 0; (used < 2) && (i < weights.Length); i++) {
                if (weights[i] == 0) {
                    weights[i] = 1;
                    used++;
                }
            }

            while (true) {
                byte[] lengths = ComputeLengths(weights, out int longest);
                if (longest <= maxLength) {
                    return lengths;
                }
                // Flatten the distribution and try again; this converges quickly.
                for (int i = 0; i < weights.Length; i++) {
                    if (weights[i] > 0) {
                        weights[i] = (weights[i] + 1) >> 1;
                    }
                }
            }
        }

        /// <summary>
        /// Assigns canonical codes: shorter codes first, and in symbol order within one length.
        /// </summary>
        /// <param name="lengths">The code length of each symbol.</param>
        /// <returns>The code of each symbol, right-aligned.</returns>
        public static ushort[] BuildCodes(byte[] lengths) {
            int[] lengthCount = new int[18];
            foreach (byte length in lengths) {
                lengthCount[length]++;
            }
            lengthCount[0] = 0;
            int[] nextCode = new int[18];
            int code = 0;
            for (int bits = 1; bits < 18; bits++) {
                code = (code + lengthCount[bits - 1]) << 1;
                nextCode[bits] = code;
            }
            ushort[] codes = new ushort[lengths.Length];
            for (int symbol = 0; symbol < lengths.Length; symbol++) {
                int length = lengths[symbol];
                if (length != 0) {
                    codes[symbol] = (ushort)nextCode[length]++;
                }
            }
            return codes;
        }

        static byte[] ComputeLengths(long[] weights, out int longest) {
            int symbolCount = weights.Length;
            // Nodes 0..symbolCount-1 are leaves; internal nodes are appended after them.
            List<int> parent = new(symbolCount * 2);
            PriorityQueue<int, (long Weight, int Order)> queue = new();
            for (int i = 0; i < symbolCount; i++) {
                parent.Add(-1);
                if (weights[i] > 0) {
                    queue.Enqueue(i, (weights[i], i));
                }
            }
            int order = symbolCount;
            while (queue.Count > 1) {
                queue.TryDequeue(out int a, out (long Weight, int Order) wa);
                queue.TryDequeue(out int b, out (long Weight, int Order) wb);
                int node = parent.Count;
                parent.Add(-1);
                parent[a] = node;
                parent[b] = node;
                queue.Enqueue(node, (wa.Weight + wb.Weight, order++));
            }

            byte[] lengths = new byte[symbolCount];
            longest = 0;
            for (int i = 0; i < symbolCount; i++) {
                if (weights[i] == 0) {
                    continue;
                }
                int depth = 0;
                for (int n = i; parent[n] != -1; n = parent[n]) {
                    depth++;
                }
                lengths[i] = (byte)(depth > 255 ? 255 : depth);
                if (depth > longest) {
                    longest = depth;
                }
            }
            return lengths;
        }
    }
}
