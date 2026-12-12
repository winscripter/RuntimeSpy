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

namespace RuntimeSpy.Extensions.HelpViewer.Core.Chm.Lzx {
    /// <summary>
    /// The result of <see cref="LzxEncoder.Compress"/>.
    /// </summary>
    public sealed class LzxCompressedData {
        public LzxCompressedData(byte[] data, long[] frameOffsets) {
            Data = data;
            FrameOffsets = frameOffsets;
        }

        /// <summary>
        /// Gets the compressed bitstream.
        /// </summary>
        public byte[] Data { get; }

        /// <summary>
        /// Gets the compressed offset at which each 32 KiB frame begins. This is the CHM reset table.
        /// </summary>
        public long[] FrameOffsets { get; }
    }

    /// <summary>
    /// Compresses data into LZX the way CHM files store it: one verbatim block per reset interval,
    /// greedy hash-chain matching, and no x86 call translation.
    /// </summary>
    public static class LzxEncoder {
        const int HashBits = 15;
        const int MaxChain = 48;
        const int MinEncodedMatch = 3;

        /// <summary>
        /// Compresses data.
        /// </summary>
        /// <param name="data">The data to compress.</param>
        /// <param name="windowBits">The base-2 logarithm of the window size, between 15 and 21.</param>
        /// <param name="resetIntervalFrames">The number of 32 KiB frames between resets. Must be at least 1.</param>
        /// <returns>The compressed data and the offset of every frame.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="resetIntervalFrames"/> is smaller than 1.</exception>
        public static LzxCompressedData Compress(byte[] data, int windowBits, int resetIntervalFrames) {
            if (resetIntervalFrames < 1) {
                throw new ArgumentOutOfRangeException(nameof(resetIntervalFrames));
            }
            int positionSlots = LzxConstants.GetPositionSlots(windowBits);
            int maxOffset = (1 << windowBits) - 3;
            int chunkSize = resetIntervalFrames * LzxConstants.FrameSize;
            int frameCount = (data.Length + LzxConstants.FrameSize - 1) / LzxConstants.FrameSize;

            LzxBitWriter writer = new();
            long[] frameOffsets = new long[frameCount];
            for (int chunkStart = 0; chunkStart < data.Length; chunkStart += chunkSize) {
                int chunkLength = Math.Min(chunkSize, data.Length - chunkStart);
                List<Token> tokens = FindMatches(data, chunkStart, chunkLength, maxOffset);
                EncodeChunk(writer, tokens, chunkStart, chunkLength, positionSlots, frameOffsets);
            }
            return new LzxCompressedData(writer.ToArray(), frameOffsets);
        }

        readonly struct Token {
            public Token(byte literal) {
                Length = 0;
                Offset = literal;
            }

            public Token(int length, int offset) {
                Length = length;
                Offset = offset;
            }

            /// <summary>
            /// The match length, or zero for a literal.
            /// </summary>
            public readonly int Length;

            /// <summary>
            /// The match distance, or the literal byte.
            /// </summary>
            public readonly int Offset;
        }

        static List<Token> FindMatches(byte[] data, int start, int length, int maxOffset) {
            List<Token> tokens = new(length / 2);
            int[] head = new int[1 << HashBits];
            int[] previous = new int[length];
            Array.Fill(head, -1);

            int end = start + length;
            int position = start;
            while (position < end) {
                // Matches never cross a frame boundary: the decoder realigns its input there.
                int frameEnd = Math.Min(end, start + (((position - start) / LzxConstants.FrameSize) + 1) * LzxConstants.FrameSize);
                int maxLength = Math.Min(LzxConstants.MaxMatch, frameEnd - position);

                int bestLength = 0;
                int bestOffset = 0;
                if (maxLength >= MinEncodedMatch) {
                    int chain = head[Hash(data, position)];
                    int remaining = MaxChain;
                    while ((chain >= 0) && (remaining-- > 0)) {
                        int candidate = start + chain;
                        int offset = position - candidate;
                        if (offset > maxOffset) {
                            break;
                        }
                        if (data[candidate + bestLength] == data[position + bestLength]) {
                            int matched = 0;
                            while ((matched < maxLength) && (data[candidate + matched] == data[position + matched])) {
                                matched++;
                            }
                            if (matched > bestLength) {
                                bestLength = matched;
                                bestOffset = offset;
                                if (matched == maxLength) {
                                    break;
                                }
                            }
                        }
                        chain = previous[chain];
                    }
                }

                int advance;
                if (bestLength >= MinEncodedMatch) {
                    tokens.Add(new Token(bestLength, bestOffset));
                    advance = bestLength;
                } else {
                    tokens.Add(new Token(data[position]));
                    advance = 1;
                }
                for (int i = 0; i < advance; i++, position++) {
                    if ((end - position) >= MinEncodedMatch) {
                        int h = Hash(data, position);
                        previous[position - start] = head[h];
                        head[h] = position - start;
                    }
                }
            }
            return tokens;
        }

        static int Hash(byte[] data, int position) =>
            (int)(((uint)((data[position] << 16) | (data[position + 1] << 8) | data[position + 2]) * 2654435761u) >> (32 - HashBits));

        static int GetPositionSlot(int formattedOffset) {
            int slot = 0;
            while (LzxConstants.PositionBase[slot + 1] <= formattedOffset) {
                slot++;
            }
            return slot;
        }

        static void EncodeChunk(LzxBitWriter writer, List<Token> tokens, int chunkStart, int chunkLength, int positionSlots, long[] frameOffsets) {
            int mainElements = LzxConstants.NumChars + (positionSlots << 3);
            int[] mainFrequencies = new int[mainElements];
            int[] lengthFrequencies = new int[LzxConstants.NumSecondaryLengths];

            // First pass: turn tokens into symbols, tracking the repeated-offset register R0 like the decoder does.
            int[] mainSymbols = new int[tokens.Count];
            int[] footers = new int[tokens.Count];
            int[] slots = new int[tokens.Count];
            uint r0 = 1;
            for (int i = 0; i < tokens.Count; i++) {
                Token token = tokens[i];
                if (token.Length == 0) {
                    mainSymbols[i] = token.Offset;
                    mainFrequencies[token.Offset]++;
                    continue;
                }
                int slot;
                if (token.Offset == r0) {
                    slot = 0;
                } else {
                    slot = GetPositionSlot(token.Offset + 2);
                    r0 = (uint)token.Offset;
                }
                int lengthHeader = Math.Min(token.Length - LzxConstants.MinMatch, LzxConstants.NumPrimaryLengths);
                int symbol = LzxConstants.NumChars + (slot << 3) + lengthHeader;
                mainSymbols[i] = symbol;
                slots[i] = slot;
                mainFrequencies[symbol]++;
                if (lengthHeader == LzxConstants.NumPrimaryLengths) {
                    footers[i] = token.Length - LzxConstants.MinMatch - LzxConstants.NumPrimaryLengths;
                    lengthFrequencies[footers[i]]++;
                }
            }

            byte[] mainLengths = HuffmanCodeBuilder.BuildLengths(mainFrequencies, 16);
            byte[] lengthLengths = HuffmanCodeBuilder.BuildLengths(lengthFrequencies, 16);
            ushort[] mainCodes = HuffmanCodeBuilder.BuildCodes(mainLengths);
            ushort[] lengthCodes = HuffmanCodeBuilder.BuildCodes(lengthLengths);

            // Every chunk starts at a reset point, where the decoder clears its previous tree lengths.
            frameOffsets[chunkStart / LzxConstants.FrameSize] = writer.Length;
            writer.Write(0, 1); // no x86 call translation
            writer.Write(LzxConstants.BlockTypeVerbatim, 3);
            writer.Write((uint)(chunkLength >> 8), 16);
            writer.Write((uint)(chunkLength & 0xFF), 8);
            byte[] zero = new byte[mainElements];
            WriteLengths(writer, mainLengths, zero, 0, LzxConstants.NumChars);
            WriteLengths(writer, mainLengths, zero, LzxConstants.NumChars, mainElements);
            WriteLengths(writer, lengthLengths, zero, 0, LzxConstants.NumSecondaryLengths);

            int position = 0;
            for (int i = 0; i < tokens.Count; i++) {
                Token token = tokens[i];
                int symbol = mainSymbols[i];
                writer.Write(mainCodes[symbol], mainLengths[symbol]);
                if (token.Length == 0) {
                    position++;
                } else {
                    if ((token.Length - LzxConstants.MinMatch) >= LzxConstants.NumPrimaryLengths) {
                        writer.Write(lengthCodes[footers[i]], lengthLengths[footers[i]]);
                    }
                    int slot = slots[i];
                    if (slot > 2) {
                        int extra = LzxConstants.ExtraBits[slot];
                        writer.Write((uint)(token.Offset + 2 - LzxConstants.PositionBase[slot]), extra);
                    }
                    position += token.Length;
                }

                if (((position % LzxConstants.FrameSize) == 0) || (position == chunkLength)) {
                    writer.AlignToWord();
                    int nextFrame = (chunkStart + position) / LzxConstants.FrameSize;
                    if ((position < chunkLength) && (nextFrame < frameOffsets.Length)) {
                        frameOffsets[nextFrame] = writer.Length;
                    }
                }
            }
        }

        static void WriteLengths(LzxBitWriter writer, byte[] lengths, byte[] previous, int first, int last) {
            List<(int Symbol, int ExtraBits, int Extra)> codes = new();
            int[] frequencies = new int[LzxConstants.PreTreeNumElements];
            int x = first;
            while (x < last) {
                if (lengths[x] == 0) {
                    int run = 0;
                    while (((x + run) < last) && (lengths[x + run] == 0) && (run < 51)) {
                        run++;
                    }
                    if (run >= 20) {
                        codes.Add((18, 5, run - 20));
                        frequencies[18]++;
                        x += run;
                        continue;
                    }
                    if (run >= 4) {
                        codes.Add((17, 4, run - 4));
                        frequencies[17]++;
                        x += run;
                        continue;
                    }
                }
                int delta = ((previous[x] - lengths[x]) + 17) % 17;
                codes.Add((delta, 0, 0));
                frequencies[delta]++;
                x++;
            }

            byte[] preLengths = HuffmanCodeBuilder.BuildLengths(frequencies, 15);
            ushort[] preCodes = HuffmanCodeBuilder.BuildCodes(preLengths);
            for (int i = 0; i < LzxConstants.PreTreeNumElements; i++) {
                writer.Write(preLengths[i], 4);
            }
            foreach ((int symbol, int extraBits, int extra) in codes) {
                writer.Write(preCodes[symbol], preLengths[symbol]);
                writer.Write((uint)extra, extraBits);
            }
        }
    }
}
