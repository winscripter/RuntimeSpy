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
using System.Collections.Generic;
using System.IO;

namespace RuntimeSpy.Extensions.HelpViewer.Core.Chm.Lzx {
    /// <summary>
    /// Decompresses LZX data as stored in CHM files.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The decoder always starts at a reset point, so the output buffer itself serves as the window:
    /// a match can never refer to data from before the reset point.
    /// </para>
    /// </remarks>
    public sealed class LzxDecoder {
        readonly int windowSize;
        readonly int mainElements;
        readonly LzxHuffmanTable preTree = new("pre", LzxConstants.PreTreeNumElements);
        readonly LzxHuffmanTable mainTree;
        readonly LzxHuffmanTable lengthTree = new("length", LzxConstants.NumSecondaryLengths);
        readonly LzxHuffmanTable alignedTree = new("aligned", LzxConstants.AlignedNumElements);

        LzxBitReader reader = null!;
        uint r0, r1, r2;
        bool headerRead;
        int intelFileSize;
        bool intelStarted;
        int blockType;
        int blockLength;
        int blockRemaining;

        /// <summary>
        /// Initializes a new instance of the <see cref="LzxDecoder"/> class.
        /// </summary>
        /// <param name="windowBits">The base-2 logarithm of the window size, between 15 and 21.</param>
        public LzxDecoder(int windowBits) {
            windowSize = 1 << windowBits;
            mainElements = LzxConstants.NumChars + (LzxConstants.GetPositionSlots(windowBits) << 3);
            mainTree = new LzxHuffmanTable("main", mainElements);
        }

        /// <summary>
        /// Decompresses data that begins at a reset point.
        /// </summary>
        /// <param name="input">The buffer that holds the compressed data.</param>
        /// <param name="offset">The offset of the compressed data in <paramref name="input"/>.</param>
        /// <param name="count">The number of compressed bytes available.</param>
        /// <param name="outputLength">The number of bytes to decompress.</param>
        /// <param name="resetIntervalFrames">The number of 32 KiB frames between resets, or zero if the stream never resets.</param>
        /// <param name="streamOffset">The offset of the output in the whole uncompressed stream; used by the x86 call translation.</param>
        /// <returns>The decompressed bytes.</returns>
        /// <exception cref="InvalidDataException">The data is not valid LZX.</exception>
        public byte[] Decompress(byte[] input, int offset, int count, int outputLength, int resetIntervalFrames, long streamOffset) {
            reader = new LzxBitReader(input, offset, count);
            byte[] output = new byte[outputLength];
            List<(int Start, int Length, int FileSize)>? translatedFrames = null;

            int position = 0;
            int frame = 0;
            while (position < outputLength) {
                if ((frame == 0) || ((resetIntervalFrames > 0) && ((frame % resetIntervalFrames) == 0))) {
                    ResetState();
                }

                int frameStart = frame * LzxConstants.FrameSize;
                int frameEnd = Math.Min(frameStart + LzxConstants.FrameSize, outputLength);
                while (position < frameEnd) {
                    if (blockRemaining == 0) {
                        ReadBlockHeader();
                    }
                    int run = Math.Min(blockRemaining, frameEnd - position);
                    int produced = blockType == LzxConstants.BlockTypeUncompressed
                        ? CopyUncompressed(output, position, run)
                        : DecodeCompressed(output, position, run);
                    if (produced > blockRemaining) {
                        throw new InvalidDataException("An LZX match runs past the end of its block.");
                    }
                    blockRemaining -= produced;
                    position += produced;
                }

                if (intelStarted && (intelFileSize != 0) && ((frameEnd - frameStart) > 10) && ((streamOffset / LzxConstants.FrameSize) + frame < 32768)) {
                    translatedFrames ??= new List<(int, int, int)>();
                    translatedFrames.Add((frameStart, frameEnd - frameStart, intelFileSize));
                }

                reader.AlignToWord();
                frame++;
            }

            if (translatedFrames != null) {
                // Matches refer to untranslated data, so the translation happens only after decoding.
                foreach ((int start, int length, int fileSize) in translatedFrames) {
                    UndoIntelTranslation(output, start, length, fileSize, streamOffset + start);
                }
            }
            return output;
        }

        void ResetState() {
            r0 = r1 = r2 = 1;
            headerRead = false;
            intelFileSize = 0;
            intelStarted = false;
            blockType = 0;
            blockLength = 0;
            blockRemaining = 0;
            mainTree.Clear();
            lengthTree.Clear();
        }

        void ReadBlockHeader() {
            if ((blockType == LzxConstants.BlockTypeUncompressed) && ((blockLength & 1) != 0)) {
                reader.ReadRawByte();
            }

            if (!headerRead) {
                if (reader.Read(1) != 0) {
                    uint high = reader.Read(16);
                    uint low = reader.Read(16);
                    intelFileSize = (int)((high << 16) | low);
                }
                headerRead = true;
            }

            blockType = (int)reader.Read(3);
            uint lengthHigh = reader.Read(16);
            uint lengthLow = reader.Read(8);
            blockLength = (int)((lengthHigh << 8) | lengthLow);
            blockRemaining = blockLength;

            switch (blockType) {
                case LzxConstants.BlockTypeAligned:
                    for (int i = 0; i < LzxConstants.AlignedNumElements; i++) {
                        alignedTree.Lengths[i] = (byte)reader.Read(3);
                    }
                    alignedTree.Build();
                    ReadMainAndLengthTrees();
                    break;
                case LzxConstants.BlockTypeVerbatim:
                    ReadMainAndLengthTrees();
                    break;
                case LzxConstants.BlockTypeUncompressed:
                    intelStarted = true;
                    reader.BeginRawBytes();
                    r0 = reader.ReadRawUInt32();
                    r1 = reader.ReadRawUInt32();
                    r2 = reader.ReadRawUInt32();
                    break;
                default:
                    throw new InvalidDataException($"Invalid LZX block type {blockType}.");
            }
        }

        void ReadMainAndLengthTrees() {
            ReadLengths(mainTree.Lengths, 0, LzxConstants.NumChars);
            ReadLengths(mainTree.Lengths, LzxConstants.NumChars, mainElements);
            mainTree.Build();
            if (mainTree.Lengths[0xE8] != 0) {
                intelStarted = true;
            }
            ReadLengths(lengthTree.Lengths, 0, LzxConstants.NumSecondaryLengths);
            lengthTree.Build();
        }

        void ReadLengths(byte[] lengths, int first, int last) {
            for (int i = 0; i < LzxConstants.PreTreeNumElements; i++) {
                preTree.Lengths[i] = (byte)reader.Read(4);
            }
            preTree.Build();

            int x = first;
            while (x < last) {
                int code = preTree.Decode(reader);
                switch (code) {
                    case 17: {
                        int run = (int)reader.Read(4) + 4;
                        FillZero(lengths, ref x, run, last);
                        break;
                    }
                    case 18: {
                        int run = (int)reader.Read(5) + 20;
                        FillZero(lengths, ref x, run, last);
                        break;
                    }
                    case 19: {
                        int run = (int)reader.Read(1) + 4;
                        int delta = preTree.Decode(reader);
                        if (delta > 16) {
                            throw new InvalidDataException("Invalid LZX length delta.");
                        }
                        if ((x + run) > last) {
                            throw new InvalidDataException("An LZX length run overflows the tree.");
                        }
                        int value = lengths[x] - delta;
                        if (value < 0) {
                            value += 17;
                        }
                        while (run-- > 0) {
                            lengths[x++] = (byte)value;
                        }
                        break;
                    }
                    default: {
                        int value = lengths[x] - code;
                        if (value < 0) {
                            value += 17;
                        }
                        lengths[x++] = (byte)value;
                        break;
                    }
                }
            }
        }

        static void FillZero(byte[] lengths, ref int x, int run, int last) {
            if ((x + run) > last) {
                throw new InvalidDataException("An LZX length run overflows the tree.");
            }
            Array.Clear(lengths, x, run);
            x += run;
        }

        int CopyUncompressed(byte[] output, int position, int run) {
            for (int i = 0; i < run; i++) {
                output[position + i] = reader.ReadRawByte();
            }
            return run;
        }

        int DecodeCompressed(byte[] output, int position, int run) {
            int start = position;
            int end = position + run;
            bool aligned = blockType == LzxConstants.BlockTypeAligned;
            while (position < end) {
                int element = mainTree.Decode(reader);
                if (element < LzxConstants.NumChars) {
                    output[position++] = (byte)element;
                    continue;
                }

                element -= LzxConstants.NumChars;
                int matchLength = element & LzxConstants.NumPrimaryLengths;
                if (matchLength == LzxConstants.NumPrimaryLengths) {
                    matchLength += lengthTree.Decode(reader);
                }
                matchLength += LzxConstants.MinMatch;

                int slot = element >> 3;
                uint matchOffset;
                if (slot > 2) {
                    int extra = LzxConstants.ExtraBits[slot];
                    matchOffset = (uint)(LzxConstants.PositionBase[slot] - 2);
                    if (aligned && (extra >= 3)) {
                        if (extra > 3) {
                            matchOffset += reader.Read(extra - 3) << 3;
                        }
                        matchOffset += (uint)alignedTree.Decode(reader);
                    } else if (extra > 0) {
                        matchOffset += reader.Read(extra);
                    }
                    r2 = r1;
                    r1 = r0;
                    r0 = matchOffset;
                } else if (slot == 0) {
                    matchOffset = r0;
                } else if (slot == 1) {
                    matchOffset = r1;
                    r1 = r0;
                    r0 = matchOffset;
                } else {
                    matchOffset = r2;
                    r2 = r0;
                    r0 = matchOffset;
                }

                if ((matchOffset == 0) || (matchOffset > position) || (matchOffset > windowSize)) {
                    throw new InvalidDataException("An LZX match refers to data before the start of the window.");
                }
                if ((position + matchLength) > output.Length) {
                    throw new InvalidDataException("An LZX match runs past the end of the output.");
                }
                int source = position - (int)matchOffset;
                for (int i = 0; i < matchLength; i++) {
                    output[position++] = output[source++];
                }
            }
            return position - start;
        }

        static void UndoIntelTranslation(byte[] data, int start, int length, int fileSize, long currentPosition) {
            int end = start + length - 10;
            int i = start;
            while (i < end) {
                if (data[i++] != 0xE8) {
                    currentPosition++;
                    continue;
                }
                int absolute = data[i] | (data[i + 1] << 8) | (data[i + 2] << 16) | (data[i + 3] << 24);
                if ((absolute >= -currentPosition) && (absolute < fileSize)) {
                    int relative = absolute >= 0 ? (int)(absolute - currentPosition) : absolute + fileSize;
                    data[i] = (byte)relative;
                    data[i + 1] = (byte)(relative >> 8);
                    data[i + 2] = (byte)(relative >> 16);
                    data[i + 3] = (byte)(relative >> 24);
                }
                i += 4;
                currentPosition += 5;
            }
        }
    }
}
