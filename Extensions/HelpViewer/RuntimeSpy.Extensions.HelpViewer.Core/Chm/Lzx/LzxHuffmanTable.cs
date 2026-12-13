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

namespace RuntimeSpy.Extensions.HelpViewer.Core.Chm.Lzx {
    /// <summary>
    /// A canonical Huffman code, decoded through a table indexed by the next <c>maxLength</c> bits.
    /// </summary>
    sealed class LzxHuffmanTable {
        const ushort Unused = 0xFFFF;

        readonly string name;
        ushort[] table = Array.Empty<ushort>();
        int tableBits;

        public LzxHuffmanTable(string name, int symbolCount) {
            this.name = name;
            Lengths = new byte[symbolCount];
        }

        /// <summary>
        /// Gets the code length of each symbol. Zero means that the symbol is not used.
        /// </summary>
        public byte[] Lengths { get; }

        /// <summary>
        /// Gets whether no symbol has a code. Decoding from an empty table is an error.
        /// </summary>
        public bool IsEmpty { get; private set; } = true;

        public void Clear() {
            Array.Clear(Lengths, 0, Lengths.Length);
            IsEmpty = true;
        }

        public void Build() {
            int maxLength = 0;
            foreach (byte length in Lengths) {
                if (length > maxLength) {
                    maxLength = length;
                }
            }
            if (maxLength == 0) {
                IsEmpty = true;
                return;
            }
            if (maxLength > 16) {
                throw new InvalidDataException($"The LZX {name} tree has a code longer than 16 bits.");
            }

            int size = 1 << maxLength;
            if (table.Length != size) {
                table = new ushort[size];
            }
            tableBits = maxLength;

            int position = 0;
            for (int length = 1; length <= maxLength; length++) {
                int span = 1 << (maxLength - length);
                for (int symbol = 0; symbol < Lengths.Length; symbol++) {
                    if (Lengths[symbol] != length) {
                        continue;
                    }
                    if ((position + span) > size) {
                        throw new InvalidDataException($"The LZX {name} tree is over-subscribed.");
                    }
                    table.AsSpan(position, span).Fill((ushort)symbol);
                    position += span;
                }
            }
            // An incomplete code is tolerated; reading one of its unused codes is reported then.
            table.AsSpan(position).Fill(Unused);
            IsEmpty = false;
        }

        public int Decode(LzxBitReader reader) {
            if (IsEmpty) {
                throw new InvalidDataException($"The LZX {name} tree is empty but a symbol was read from it.");
            }
            reader.Ensure(16);
            ushort symbol = table[reader.Peek(tableBits)];
            if (symbol == Unused) {
                throw new InvalidDataException($"Invalid code in the LZX {name} tree.");
            }
            reader.Remove(Lengths[symbol]);
            return symbol;
        }
    }
}
