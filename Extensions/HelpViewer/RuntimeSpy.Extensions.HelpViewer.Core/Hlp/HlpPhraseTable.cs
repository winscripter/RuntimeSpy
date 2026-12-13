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
    /// The phrase dictionary that topic text is compressed against: either the classic <c>|Phrases</c>
    /// file, or the Hall compression of Help Workshop 4 (<c>|PhrIndex</c> and <c>|PhrImage</c>).
    /// </summary>
    sealed class HlpPhraseTable {
        readonly byte[] text;
        readonly int[] offsets;
        readonly bool hall;

        HlpPhraseTable(byte[] text, int[] offsets, bool hall) {
            this.text = text;
            this.offsets = offsets;
            this.hall = hall;
        }

        public int Count => offsets.Length - 1;

        /// <summary>
        /// Loads the classic <c>|Phrases</c> file.
        /// </summary>
        public static HlpPhraseTable LoadClassic(byte[] data, int minorVersion) {
            int position = 0;
            int count = HlpData.ReadUInt16(data, ref position);
            HlpData.ReadUInt16(data, ref position); // always 0x0100
            int decompressedSize = 0;
            bool compressed = minorVersion > 16;
            if (compressed) {
                decompressedSize = HlpData.ReadInt32(data, ref position);
            }
            int[] offsets = new int[count + 1];
            for (int i = 0; i <= count; i++) {
                offsets[i] = HlpData.ReadUInt16(data, ref position);
            }
            int textStart = offsets[0];
            for (int i = 0; i <= count; i++) {
                offsets[i] -= textStart;
            }
            byte[] text = compressed
                ? HlpLz77.Decompress(data, position, data.Length - position, Math.Max(decompressedSize, offsets[count]))
                : data.AsSpan(position).ToArray();
            return new HlpPhraseTable(text, offsets, hall: false);
        }

        /// <summary>
        /// Loads the Hall phrase dictionary.
        /// </summary>
        public static HlpPhraseTable LoadHall(byte[] index, byte[] image) {
            int count = HlpData.ReadInt32(index, 4);
            int imageSize = HlpData.ReadInt32(index, 12);
            int imageCompressedSize = HlpData.ReadInt32(index, 16);
            int bits = HlpData.ReadUInt16(index, 24) & 0x0F;
            if ((count < 0) || (count > 0x100000)) {
                throw new InvalidDataException("The Hall phrase index is invalid.");
            }

            int[] offsets = new int[count + 1];
            BitReader reader = new(index, 28);
            int offset = 0;
            for (int i = 0; i < count; i++) {
                int length = 1;
                while (reader.Next()) {
                    length += 1 << bits;
                }
                for (int b = 0; b < Math.Max(1, bits); b++) {
                    if (reader.Next()) {
                        length += 1 << b;
                    }
                }
                offset += length;
                offsets[i + 1] = offset;
            }

            byte[] text = imageSize == imageCompressedSize
                ? image
                : HlpLz77.Decompress(image, 0, image.Length, imageSize);
            return new HlpPhraseTable(text, offsets, hall: true);
        }

        /// <summary>
        /// Expands phrase-compressed topic text.
        /// </summary>
        /// <param name="data">The compressed bytes.</param>
        /// <param name="expectedLength">The length of the expanded text.</param>
        /// <returns>The expanded text.</returns>
        public byte[] Expand(byte[] data, int expectedLength) {
            MemoryStream output = new(expectedLength);
            int position = 0;
            while ((position < data.Length) && (output.Length < expectedLength)) {
                int c = data[position++];
                if (hall) {
                    if ((c & 1) == 0) {
                        WritePhrase(output, c >> 1);
                    } else if ((c & 3) == 1) {
                        int next = position < data.Length ? data[position++] : 0;
                        WritePhrase(output, 128 + ((c >> 2) * 256) + next);
                    } else if ((c & 7) == 3) {
                        int length = (c >> 3) + 1;
                        length = Math.Min(length, data.Length - position);
                        output.Write(data, position, length);
                        position += length;
                    } else if ((c & 15) == 7) {
                        for (int i = (c >> 4) + 1; i > 0; i--) {
                            output.WriteByte((byte)' ');
                        }
                    } else {
                        for (int i = (c >> 4) + 1; i > 0; i--) {
                            output.WriteByte(0);
                        }
                    }
                } else if ((c > 0) && (c < 0x10)) {
                    int next = position < data.Length ? data[position++] : 0;
                    int code = ((c - 1) * 256) + next;
                    WritePhrase(output, code >> 1);
                    if ((code & 1) != 0) {
                        output.WriteByte((byte)' ');
                    }
                } else {
                    output.WriteByte((byte)c);
                }
            }
            byte[] result = output.ToArray();
            return result.Length > expectedLength ? result.AsSpan(0, expectedLength).ToArray() : result;
        }

        void WritePhrase(MemoryStream output, int phrase) {
            if ((phrase < 0) || (phrase >= Count)) {
                throw new InvalidDataException($"Phrase {phrase} does not exist.");
            }
            int start = offsets[phrase];
            int end = Math.Min(offsets[phrase + 1], text.Length);
            if (start < end) {
                output.Write(text, start, end - start);
            }
        }

        /// <summary>
        /// Reads bits least significant first from little-endian 32-bit words.
        /// </summary>
        sealed class BitReader {
            readonly byte[] data;
            int position;
            uint value;
            uint mask;

            public BitReader(byte[] data, int position) {
                this.data = data;
                this.position = position;
            }

            public bool Next() {
                mask <<= 1;
                if (mask == 0) {
                    value = (position + 4) <= data.Length ? (uint)HlpData.ReadInt32(data, position) : 0;
                    position += 4;
                    mask = 1;
                }
                return (value & mask) != 0;
            }
        }
    }
}
