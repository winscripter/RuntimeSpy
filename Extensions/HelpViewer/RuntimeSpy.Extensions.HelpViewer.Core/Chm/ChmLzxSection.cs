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

using RuntimeSpy.Extensions.HelpViewer.Core.Chm.Lzx;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace RuntimeSpy.Extensions.HelpViewer.Core.Chm {
    /// <summary>
    /// The LZX-compressed content section (section 1) of a CHM file. Data is decompressed one reset
    /// interval at a time, and the most recently used intervals are kept.
    /// </summary>
    sealed class ChmLzxSection {
        const int CacheCapacity = 8;

        readonly Func<long, int, byte[]> readCompressed;
        readonly long compressedLength;
        readonly long uncompressedLength;
        readonly int windowBits;
        readonly int resetIntervalBytes;
        readonly int resetIntervalFrames;
        readonly int entriesPerReset;
        readonly long[] resetTable;
        readonly LinkedList<(long Index, byte[] Data)> cache = new();

        ChmLzxSection(Func<long, int, byte[]> readCompressed, long compressedLength, long uncompressedLength,
            int windowBits, int resetIntervalBytes, int blockSize, long[] resetTable) {
            this.readCompressed = readCompressed;
            this.compressedLength = compressedLength;
            this.uncompressedLength = uncompressedLength;
            this.windowBits = windowBits;
            this.resetIntervalBytes = resetIntervalBytes;
            this.resetTable = resetTable;
            resetIntervalFrames = resetIntervalBytes / LzxConstants.FrameSize;
            entriesPerReset = resetIntervalBytes / blockSize;
        }

        public long Length => uncompressedLength;

        /// <summary>
        /// Opens the section from its storage files.
        /// </summary>
        /// <param name="controlData">The <c>ControlData</c> file.</param>
        /// <param name="resetTableData">The <c>ResetTable</c> file.</param>
        /// <param name="compressedLength">The length of the <c>Content</c> file.</param>
        /// <param name="readCompressed">Reads bytes of the <c>Content</c> file: offset, count.</param>
        /// <returns>The section.</returns>
        /// <exception cref="InvalidDataException">The control data or reset table is invalid.</exception>
        public static ChmLzxSection Open(byte[] controlData, byte[] resetTableData, long compressedLength, Func<long, int, byte[]> readCompressed) {
            if ((controlData.Length < 24) || (BinaryPrimitives.ReadUInt32LittleEndian(controlData.AsSpan(4)) != 0x43585A4C)) {
                throw new InvalidDataException("The MSCompressed control data is not LZXC.");
            }
            uint version = BinaryPrimitives.ReadUInt32LittleEndian(controlData.AsSpan(8));
            long resetInterval = BinaryPrimitives.ReadUInt32LittleEndian(controlData.AsSpan(12));
            long windowSize = BinaryPrimitives.ReadUInt32LittleEndian(controlData.AsSpan(16));
            if (version == 2) {
                resetInterval *= LzxConstants.FrameSize;
                windowSize *= LzxConstants.FrameSize;
            }
            if ((windowSize == 0) || !BitOperations.IsPow2(windowSize)) {
                throw new InvalidDataException($"Invalid LZX window size {windowSize}.");
            }
            int windowBits = BitOperations.Log2((ulong)windowSize);
            LzxConstants.GetPositionSlots(windowBits);
            if ((resetInterval == 0) || ((resetInterval % LzxConstants.FrameSize) != 0) || (resetInterval > (1 << 30))) {
                throw new InvalidDataException($"Invalid LZX reset interval {resetInterval}.");
            }

            if (resetTableData.Length < 0x28) {
                throw new InvalidDataException("The LZX reset table is too short.");
            }
            int entryCount = BinaryPrimitives.ReadInt32LittleEndian(resetTableData.AsSpan(4));
            int entrySize = BinaryPrimitives.ReadInt32LittleEndian(resetTableData.AsSpan(8));
            int tableOffset = BinaryPrimitives.ReadInt32LittleEndian(resetTableData.AsSpan(12));
            long uncompressedLength = BinaryPrimitives.ReadInt64LittleEndian(resetTableData.AsSpan(16));
            long blockSize = BinaryPrimitives.ReadInt64LittleEndian(resetTableData.AsSpan(32));
            if ((blockSize <= 0) || ((resetInterval % blockSize) != 0) || ((entrySize != 8) && (entrySize != 4))) {
                throw new InvalidDataException("The LZX reset table has an unsupported layout.");
            }
            long[] table = new long[Math.Max(0, entryCount)];
            for (int i = 0; i < table.Length; i++) {
                int position = tableOffset + (i * entrySize);
                if ((position + entrySize) > resetTableData.Length) {
                    Array.Resize(ref table, i);
                    break;
                }
                table[i] = entrySize == 8
                    ? BinaryPrimitives.ReadInt64LittleEndian(resetTableData.AsSpan(position))
                    : BinaryPrimitives.ReadUInt32LittleEndian(resetTableData.AsSpan(position));
            }
            return new ChmLzxSection(readCompressed, compressedLength, uncompressedLength, windowBits, (int)resetInterval, (int)blockSize, table);
        }

        /// <summary>
        /// Reads uncompressed bytes.
        /// </summary>
        /// <param name="offset">The offset in the uncompressed section.</param>
        /// <param name="count">The number of bytes.</param>
        /// <returns>The bytes.</returns>
        /// <exception cref="InvalidDataException">The range lies outside the section.</exception>
        public byte[] Read(long offset, int count) {
            if ((offset < 0) || ((offset + count) > uncompressedLength)) {
                throw new InvalidDataException("A CHM file lies outside the compressed section.");
            }
            byte[] result = new byte[count];
            int done = 0;
            while (done < count) {
                long position = offset + done;
                long interval = position / resetIntervalBytes;
                byte[] chunk = GetInterval(interval);
                int start = (int)(position - (interval * resetIntervalBytes));
                int take = Math.Min(count - done, chunk.Length - start);
                Buffer.BlockCopy(chunk, start, result, done, take);
                done += take;
            }
            return result;
        }

        byte[] GetInterval(long index) {
            for (LinkedListNode<(long Index, byte[] Data)>? node = cache.First; node != null; node = node.Next) {
                if (node.Value.Index == index) {
                    cache.Remove(node);
                    cache.AddFirst(node);
                    return node.Value.Data;
                }
            }

            long entry = index * entriesPerReset;
            if (entry >= resetTable.Length) {
                throw new InvalidDataException("The LZX reset table does not cover the requested data.");
            }
            long start = resetTable[entry];
            // Give the decoder everything up to the end of the stream; it stops on its own once the interval is done.
            long nextEntry = entry + entriesPerReset;
            long end = nextEntry < resetTable.Length ? Math.Min(compressedLength, resetTable[nextEntry] + 64) : compressedLength;
            byte[] input = readCompressed(start, (int)(end - start));
            int outputLength = (int)Math.Min(resetIntervalBytes, uncompressedLength - (index * resetIntervalBytes));

            LzxDecoder decoder = new(windowBits);
            byte[] data = decoder.Decompress(input, 0, input.Length, outputLength, resetIntervalFrames, index * resetIntervalBytes);

            cache.AddFirst((index, data));
            if (cache.Count > CacheCapacity) {
                cache.RemoveLast();
            }
            return data;
        }
    }
}
