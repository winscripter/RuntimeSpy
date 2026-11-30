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
using System.Text;

namespace RuntimeSpy.Contracts.VirtualMachine {
    /// <summary>
    /// A console that writes what programs in the VM write to <see cref="TextWriter"/>s,
    /// decoding their bytes to text.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each stream has its own decoder, which keeps its state between writes, so a
    /// character whose bytes a program writes in two calls still comes out whole. Bytes
    /// that aren't valid in the encoding become its replacement character.
    /// </para>
    /// <para>
    /// The bytes are decoded a fixed-size piece at a time, so however much a program
    /// writes in one call, the host allocates nothing for it beyond that piece.
    /// </para>
    /// <para>
    /// The writers belong to the caller: the console never flushes or closes them, and
    /// isn't safe to use from several host threads at once unless they are.
    /// </para>
    /// </remarks>
    public sealed class TextVMConsole : IVMConsole {
        /// <summary>
        /// How many characters are decoded at a time.
        /// </summary>
        private const int ChunkChars = 1024;

        private readonly TextWriter output;
        private readonly TextWriter error;
        private readonly Decoder outputDecoder;
        private readonly Decoder errorDecoder;
        private readonly char[] chunk;

        /// <summary>
        /// Creates a console that writes to text writers.
        /// </summary>
        /// <param name="output">Where standard output goes.</param>
        /// <param name="error">Where standard error goes; <paramref name="output"/> if null.</param>
        /// <param name="encoding">How the programs' bytes are decoded; UTF-8 if null.</param>
        /// <exception cref="ArgumentNullException"><paramref name="output"/> is null.</exception>
        public TextVMConsole(TextWriter output, TextWriter? error = null, Encoding? encoding = null) {
            this.output = output ?? throw new ArgumentNullException(nameof(output));
            this.error = error ?? output;

            encoding ??= Encoding.UTF8;
            outputDecoder = encoding.GetDecoder();
            errorDecoder = encoding.GetDecoder();
            chunk = new char[Math.Max(ChunkChars, encoding.GetMaxCharCount(1))];
        }

        /// <inheritdoc/>
        /// <remarks>
        /// <see cref="VMStandardStream.Error"/> goes to the error writer; anything else to
        /// the output writer.
        /// </remarks>
        public void Write(VMStandardStream stream, ReadOnlySpan<byte> data) {
            bool isError = stream == VMStandardStream.Error;
            TextWriter target = isError ? error : output;
            Decoder decoder = isError ? errorDecoder : outputDecoder;

            // Convert stops when the chunk is full; what's left of the bytes is decoded on
            // the next round. Incomplete characters at the end wait in the decoder.
            while (!data.IsEmpty) {
                decoder.Convert(data, chunk, flush: false, out int bytesUsed, out int charsUsed, out _);
                target.Write(chunk, 0, charsUsed);
                data = data.Slice(bytesUsed);
            }
        }
    }
}
