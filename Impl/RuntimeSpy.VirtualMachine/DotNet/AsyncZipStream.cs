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

using System.Buffers.Binary;
using System.IO.Compression;

namespace RuntimeSpy.VirtualMachine.DotNet {
    /// <summary>
    /// Lets <see cref="ZipArchive"/> read from a stream that can only be read asynchronously,
    /// such as a file in the browser. Its asynchronous methods still read the list of entries,
    /// at the end of the file, synchronously, so that part is in memory.
    /// </summary>
    internal sealed class AsyncZipStream : Stream {
        private const uint EndSignature = 0x06054B50;
        private const int EndSize = 22;
        private const int MaxCommentSize = ushort.MaxValue;

        private readonly Stream file;
        private readonly byte[] tail;
        private readonly long tailStart;

        private AsyncZipStream(Stream file, byte[] tail) {
            this.file = file;
            this.tail = tail;
            tailStart = file.Length - tail.Length;
        }

        /// <summary>
        /// Opens a .zip file.
        /// </summary>
        /// <param name="file">The file, which has to be seekable. It isn't closed with the archive.</param>
        /// <param name="cancellationToken">Cancels reading.</param>
        /// <returns>The archive. Its entries have to be read asynchronously.</returns>
        /// <exception cref="InvalidDataException">It isn't a .zip file.</exception>
        public static async Task<ZipArchive> OpenAsync(Stream file, CancellationToken cancellationToken) {
            byte[] tail = await ReadTailAsync(file, Math.Min(file.Length, EndSize + MaxCommentSize), cancellationToken);
            int end = tail.Length - EndSize;

            while (end >= 0 && BinaryPrimitives.ReadUInt32LittleEndian(tail.AsSpan(end)) != EndSignature)
                end--;

            if (end < 0)
                throw new InvalidDataException("It isn't a .zip file, or not a complete one.");

            long entries = BinaryPrimitives.ReadUInt32LittleEndian(tail.AsSpan(end + 16));

            if (entries > file.Length)
                throw new InvalidDataException("The .zip file is damaged or too large.");

            if (entries < file.Length - tail.Length)
                tail = await ReadTailAsync(file, file.Length - entries, cancellationToken);

            return await ZipArchive.CreateAsync(new AsyncZipStream(file, tail), ZipArchiveMode.Read, leaveOpen: false, entryNameEncoding: null, cancellationToken);
        }

        /// <inheritdoc/>
        public override bool CanRead => true;

        /// <inheritdoc/>
        public override bool CanSeek => true;

        /// <inheritdoc/>
        public override bool CanWrite => false;

        /// <inheritdoc/>
        public override long Length => file.Length;

        /// <inheritdoc/>
        public override long Position { get; set; }

        /// <inheritdoc/>
        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        /// <inheritdoc/>
        public override int Read(Span<byte> buffer) {
            if (Position < tailStart)
                throw new NotSupportedException("The entries have to be read asynchronously.");

            int count = (int)Math.Min(buffer.Length, Math.Max(0, Length - Position));
            tail.AsSpan((int)Math.Min(Position - tailStart, tail.Length), count).CopyTo(buffer);
            Position += count;
            return count;
        }

        /// <inheritdoc/>
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) {
            return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
        }

        /// <inheritdoc/>
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) {
            if (Position >= tailStart)
                return Read(buffer.Span);

            file.Position = Position;
            int count = await file.ReadAsync(buffer, cancellationToken);
            Position += count;
            return count;
        }

        /// <inheritdoc/>
        public override long Seek(long offset, SeekOrigin origin) {
            return Position = offset + origin switch {
                SeekOrigin.Begin => 0,
                SeekOrigin.Current => Position,
                _ => Length
            };
        }

        /// <inheritdoc/>
        public override void Flush() {
        }

        /// <inheritdoc/>
        public override void SetLength(long value) => throw new NotSupportedException();

        /// <inheritdoc/>
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        private static async Task<byte[]> ReadTailAsync(Stream file, long size, CancellationToken cancellationToken) {
            if (size > Array.MaxLength)
                throw new InvalidDataException("The .zip file is damaged or too large.");

            byte[] bytes = new byte[size];
            file.Position = file.Length - size;
            await file.ReadExactlyAsync(bytes, cancellationToken);
            return bytes;
        }
    }
}
