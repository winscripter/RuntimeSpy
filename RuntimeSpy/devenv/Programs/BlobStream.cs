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

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace devenv.Programs {
    /// <summary>
    /// A file the user picked, read from the browser as needed. Unlike the stream of
    /// Blazor's InputFile, it can seek.
    /// </summary>
    sealed class BlobStream : Stream {
        const int BlockSize = 1024 * 1024;

        readonly IJSObjectReference file;
        byte[] block = [];
        long blockStart;

        BlobStream(IJSObjectReference file, string name, long length) {
            this.file = file;
            Name = name;
            Length = length;
        }

        /// <summary>
        /// Opens the file picked in an input element, and empties the element.
        /// </summary>
        /// <param name="js">The browser.</param>
        /// <param name="input">The element.</param>
        /// <returns>The file.</returns>
        public static async Task<BlobStream> OpenAsync(IJSRuntime js, ElementReference input) {
            await using IJSObjectReference module = await js.InvokeAsync<IJSObjectReference>("import", "./js/blob-stream.js");
            IJSObjectReference file = await module.InvokeAsync<IJSObjectReference>("open", input);
            return new BlobStream(file, await file.InvokeAsync<string>("name"), await file.InvokeAsync<long>("size"));
        }

        /// <summary>
        /// The name of the file.
        /// </summary>
        public string Name { get; }

        public override bool CanRead => true;

        public override bool CanSeek => true;

        public override bool CanWrite => false;

        public override long Length { get; }

        public override long Position { get; set; }

        public override int Read(byte[] buffer, int offset, int count) {
            throw new NotSupportedException("The browser can only read files asynchronously.");
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) {
            return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) {
            if (Position >= Length || buffer.IsEmpty) {
                return 0;
            }
            if (Position < blockStart || Position >= blockStart + block.Length) {
                long start = Position;
                try {
                    block = await file.InvokeAsync<byte[]>("read", cancellationToken, start, Math.Min(start + BlockSize, Length));
                } catch (JSException e) {
                    throw new IOException("The browser couldn't read the file. It may have been changed or moved.", e);
                }
                blockStart = start;
            }
            int offset = (int)(Position - blockStart);
            int count = Math.Min(buffer.Length, block.Length - offset);
            block.AsMemory(offset, count).CopyTo(buffer);
            Position += count;
            return count;
        }

        public override long Seek(long offset, SeekOrigin origin) {
            return Position = offset + origin switch {
                SeekOrigin.Begin => 0,
                SeekOrigin.Current => Position,
                _ => Length
            };
        }

        public override void Flush() {
        }

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override async ValueTask DisposeAsync() {
            await file.DisposeAsync();
            await base.DisposeAsync();
        }
    }
}
