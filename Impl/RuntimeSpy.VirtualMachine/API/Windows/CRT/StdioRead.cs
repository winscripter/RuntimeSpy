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
//  Implementation of api-ms-win-crt-stdio-l1-1-0.dll: reading, raw writing and positioning
//

// Almost all CRT methods aren't PascalCase, but casing must match with
// the generated ABI code.
#pragma warning disable IDE1006 // Naming rule violation

using System.Buffers.Binary;
using RuntimeSpy.VirtualMachine.Memory;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // Reading streams, writing raw blocks to them, and moving around in them.
    //
    // Streams read files on the VM's disk, and stdin the console, a line at a time as the
    // user finishes them; it's at end of file if the console has no input, or after Ctrl+Z
    // (which doesn't stick, as for the UCRT: another read waits again). Text mode reads "\r\n" as "\n", and stops at Ctrl-Z (0x1A), as
    // the UCRT does. Up to 16 characters can be pushed back with ungetc.
    //
    // A position (ftell, fgetpos) is a byte offset in the file, also in text mode, so it can
    // be handed back to fseek and fsetpos. Seeking drops what was pushed back, and clears
    // end of file.
    //
    // The UCRT's FILE has a buffer the C++ standard library's streams read and write
    // directly (_get_stream_buffer_pointers). Here it's always empty, so they call fgetc,
    // ungetc and fputc instead, which gives the same results.
    public partial class WindowsMethods {
        private const int SEEK_SET = 0;
        private const int SEEK_CUR = 1;
        private const int SEEK_END = 2;

        private const int ESPIPE = 29;

        /// <summary>
        /// The most characters ungetc can push back.
        /// </summary>
        private const int MaxPushback = 16;

        private const byte CtrlZ = 0x1A;

        /// <summary>
        /// Reads a character from a stream.
        /// </summary>
        /// <param name="stream">The stream.</param>
        /// <returns>The character as an unsigned char, or EOF at the end or after an error (errno says which).</returns>
        public int fgetc(ulong stream) {
            if (!TryGetCrtStream(stream, out CrtStream? crtStream))
                return EOF;

            return NeedsConsoleInput(crtStream) ? WaitForConsoleByte(crtStream) : ReadCrtByte(crtStream);
        }

        /// <summary>
        /// Pushes a character back, for the next read to return first.
        /// </summary>
        /// <param name="c">The character; EOF pushes nothing back.</param>
        /// <param name="stream">The stream.</param>
        /// <returns>The character as an unsigned char, or EOF if it's EOF or 16 are pushed back already.</returns>
        public int ungetc(int c, ulong stream) {
            if (!TryGetCrtStream(stream, out CrtStream? crtStream) || c == EOF || crtStream.Pushback.Count >= MaxPushback || crtStream.Closed)
                return EOF;

            crtStream.Pushback.Add((byte)c);
            crtStream.Eof = false;
            return (byte)c;
        }

        /// <summary>
        /// Reads items from a stream.
        /// </summary>
        /// <param name="buffer">Receives them.</param>
        /// <param name="size">Each item's size in bytes.</param>
        /// <param name="count">How many items to read.</param>
        /// <param name="stream">The stream.</param>
        /// <returns>How many whole items it read: fewer at the end of the file or after an error.</returns>
        /// <exception cref="VMAccessViolationException">The buffer isn't writable; on Windows the program would crash too.</exception>
        public ulong fread(ulong buffer, ulong size, ulong count, ulong stream) {
            if (size == 0 || count == 0)
                return 0;

            if (buffer == 0 || count > ulong.MaxValue / size) {
                PrintfInvalidParameter();
                return 0;
            }

            if (!TryGetCrtStream(stream, out CrtStream? crtStream))
                return 0;

            ulong total = size * count;

            if (NeedsConsoleInput(crtStream))
                return WaitForConsoleItems(crtStream, buffer, total, size);

            ulong done = 0;
            Span<byte> chunk = stackalloc byte[512];
            int used = 0;

            while (done < total) {
                // The console's line had less than the program wants: wait for more.
                if (NeedsConsoleInput(crtStream)) {
                    if (used != 0)
                        WriteGuestBytes(buffer + done - (ulong)used, chunk.Slice(0, used));

                    return WaitForConsoleItems(crtStream, buffer, total, size, done);
                }

                int b = ReadCrtByte(crtStream);

                if (b < 0)
                    break;

                chunk[used++] = (byte)b;
                done++;

                if (used == chunk.Length) {
                    WriteGuestBytes(buffer + done - (ulong)used, chunk);
                    used = 0;
                }
            }

            if (used != 0)
                WriteGuestBytes(buffer + done - (ulong)used, chunk.Slice(0, used));

            return done / size;
        }

        /// <summary>
        /// Writes items to a stream, as they are (text mode still writes "\n" as "\r\n").
        /// </summary>
        /// <param name="buffer">The items.</param>
        /// <param name="size">Each item's size in bytes.</param>
        /// <param name="count">How many items to write.</param>
        /// <param name="stream">The stream.</param>
        /// <returns><paramref name="count"/>, or 0 if writing failed (errno says why).</returns>
        /// <exception cref="VMAccessViolationException">The buffer isn't readable; on Windows the program would crash too.</exception>
        public ulong fwrite(ulong buffer, ulong size, ulong count, ulong stream) {
            if (size == 0 || count == 0)
                return 0;

            if (buffer == 0 || count > ulong.MaxValue / size) {
                PrintfInvalidParameter();
                return 0;
            }

            if (!TryGetCrtStream(stream, out CrtStream? crtStream))
                return 0;

            ulong total = size * count;
            CrtStreamSink sink = new(this, crtStream, wide: false);
            Span<byte> chunk = stackalloc byte[512];

            for (ulong done = 0; done < total && !sink.Failed;) {
                Span<byte> part = chunk.Slice(0, (int)Math.Min((ulong)chunk.Length, total - done));

                if (!memory.TryRead(buffer + done, part))
                    throw new VMAccessViolationException(buffer + done, MemoryAccessKind.Read);

                foreach (byte b in part)
                    sink.Put(b);

                done += (ulong)part.Length;
            }

            sink.Finish();
            return sink.Failed ? 0 : count;
        }

        /// <summary>
        /// Moves a stream's position.
        /// </summary>
        /// <param name="stream">The stream.</param>
        /// <param name="offset">The offset.</param>
        /// <param name="origin">SEEK_SET (from the start), SEEK_CUR (from the position) or SEEK_END (from the end).</param>
        /// <returns>0, or -1 with errno set: EINVAL for a position before the start, ESPIPE for the console, EBADF for a closed stream. Another origin fails fast.</returns>
        public int fseek(ulong stream, int offset, int origin) {
            return _fseeki64(stream, offset, origin);
        }

        /// <inheritdoc cref="fseek"/>
        public int _fseeki64(ulong stream, long offset, int origin) {
            if (origin is not (SEEK_SET or SEEK_CUR or SEEK_END)) {
                PrintfInvalidParameter();
                return -1;
            }

            if (!TryGetCrtStream(stream, out CrtStream? crtStream))
                return -1;

            if (!TryGetStreamFile(crtStream, out FileObject? file))
                return -1;

            long from = origin switch {
                SEEK_SET => 0,
                SEEK_CUR => GetLogicalPosition(crtStream, file),
                _ => file.Stream.Length,
            };

            long target;

            try {
                target = checked(from + offset);
            } catch (OverflowException) {
                target = -1;
            }

            if (target < 0) {
                SetErrno(EINVAL);
                return -1;
            }

            crtStream.Pushback.Clear();
            crtStream.Lookahead = -1;
            crtStream.Eof = false;
            file.Stream.Position = target;
            return 0;
        }

        /// <summary>
        /// Gets a stream's position.
        /// </summary>
        /// <param name="stream">The stream.</param>
        /// <returns>The position as a byte offset, or -1 with errno set: EINVAL if it doesn't fit a long, ESPIPE for the console, EBADF for a closed stream.</returns>
        public int ftell(ulong stream) {
            long position = _ftelli64(stream);

            if (position > int.MaxValue) {
                SetErrno(EINVAL);
                return -1;
            }

            return (int)position;
        }

        /// <inheritdoc cref="ftell"/>
        public long _ftelli64(ulong stream) {
            if (!TryGetCrtStream(stream, out CrtStream? crtStream) || !TryGetStreamFile(crtStream, out FileObject? file))
                return -1;

            return GetLogicalPosition(crtStream, file);
        }

        /// <summary>
        /// Gets a stream's position for fsetpos.
        /// </summary>
        /// <param name="stream">The stream.</param>
        /// <param name="pos">Receives it: an fpos_t, a 64-bit byte offset.</param>
        /// <returns>0, or -1 with errno set as by ftell.</returns>
        /// <exception cref="VMAccessViolationException"><paramref name="pos"/> isn't writable; on Windows the program would crash too.</exception>
        public int fgetpos(ulong stream, ulong pos) {
            if (pos == 0) {
                PrintfInvalidParameter();
                return -1;
            }

            long position = _ftelli64(stream);

            if (position < 0)
                return -1;

            Span<byte> bytes = stackalloc byte[8];
            BinaryPrimitives.WriteInt64LittleEndian(bytes, position);
            WriteGuestBytes(pos, bytes);
            return 0;
        }

        /// <summary>
        /// Moves a stream back to a position fgetpos got.
        /// </summary>
        /// <param name="stream">The stream.</param>
        /// <param name="pos">The fpos_t.</param>
        /// <returns>0, or -1 with errno set as by fseek.</returns>
        /// <exception cref="VMAccessViolationException"><paramref name="pos"/> isn't readable; on Windows the program would crash too.</exception>
        public int fsetpos(ulong stream, ulong pos) {
            if (pos == 0) {
                PrintfInvalidParameter();
                return -1;
            }

            if (!memory.TryReadUInt64(pos, out ulong position))
                throw new VMAccessViolationException(pos, MemoryAccessKind.Read);

            return _fseeki64(stream, (long)position, SEEK_SET);
        }

        /// <summary>
        /// Gets the addresses of a stream's buffer fields: where its buffer starts, the next
        /// character in it, and how many are left. The buffer is always empty.
        /// </summary>
        /// <param name="stream">The stream.</param>
        /// <param name="bufferBase">Receives the address of its base pointer, or NULL.</param>
        /// <param name="bufferPtr">Receives the address of its current pointer, or NULL.</param>
        /// <param name="bufferCount">Receives the address of its count, or NULL.</param>
        /// <returns>0. A stream that isn't one fails fast.</returns>
        /// <exception cref="VMAccessViolationException">An argument isn't writable; on Windows the program would crash too.</exception>
        public int _get_stream_buffer_pointers(ulong stream, ulong bufferBase, ulong bufferPtr, ulong bufferCount) {
            if (!TryGetCrtStream(stream, out _))
                return EINVAL;

            // The UCRT's FILE: _ptr, _base, _cnt. They stay NULL and 0.
            ulong size = (ulong)pointerSize;

            if (bufferBase != 0)
                WriteGuestPointer(bufferBase, stream + size);

            if (bufferPtr != 0)
                WriteGuestPointer(bufferPtr, stream);

            if (bufferCount != 0)
                WriteGuestPointer(bufferCount, stream + (2 * size));

            return 0;
        }

        /// <summary>
        /// Locks a stream against other threads. Each call runs on its own, so there's
        /// nothing to lock.
        /// </summary>
        /// <param name="stream">The stream.</param>
        public void _lock_file(ulong stream) {
        }

        /// <summary>
        /// Unlocks what _lock_file locked: nothing.
        /// </summary>
        /// <param name="stream">The stream.</param>
        public void _unlock_file(ulong stream) {
        }

        /// <summary>
        /// Reads a stream's next character, after what was pushed back.
        /// </summary>
        /// <returns>The character, or EOF at the end (the end-of-file flag is set) or after an error (errno says which).</returns>
        private int ReadCrtByte(CrtStream stream) {
            if (stream.Pushback.Count > 0) {
                byte pushed = stream.Pushback[stream.Pushback.Count - 1];
                stream.Pushback.RemoveAt(stream.Pushback.Count - 1);
                return pushed;
            }

            if (stream.Closed || !stream.CanRead || !handles.TryGet(stream.Handle, out KernelObject? target, out HandleAccess access) || (access & HandleAccess.Read) == 0) {
                FailCrtStream(stream, EBADF);
                return EOF;
            }

            FileObject? file = target as FileObject;

            if (file is null && target is not ConsoleObject) {
                FailCrtStream(stream, EBADF); // Pipes aren't supported yet.
                return EOF;
            }

            int b = ReadRawByte(stream, file);

            if (b == -2)
                return EOF;

            if (b < 0) {
                stream.Eof = true;
                return EOF;
            }

            if (!stream.Text)
                return b;

            // Ctrl-Z ends a text file; it stays unread, so the next read ends there too.
            if (b == CtrlZ) {
                stream.Lookahead = CtrlZ;
                stream.Eof = true;
                return EOF;
            }

            if (b == '\r') {
                int next = ReadRawByte(stream, file);

                if (next == '\n')
                    return '\n';

                if (next >= 0)
                    stream.Lookahead = next;
            }

            return b;
        }

        /// <summary>
        /// The file's or the console's next byte, after the one text mode read ahead.
        /// </summary>
        /// <returns>The byte, -1 at the end, or -2 after an error (errno is set).</returns>
        private int ReadRawByte(CrtStream stream, FileObject? file) {
            if (stream.Lookahead >= 0) {
                int ahead = stream.Lookahead;
                stream.Lookahead = -1;
                return ahead;
            }

            if (file is null) {
                Span<byte> next = stackalloc byte[1];
                return consoleInput is { HasInput: true } && consoleInput.Read(next) == 1 ? next[0] : -1;
            }

            try {
                return file.Stream.ReadByte();
            } catch (IOException) {
                FailCrtStream(stream, EIO);
                return -2;
            }
        }

        /// <summary>
        /// A stream's position: the file pointer, less what was read ahead or pushed back.
        /// </summary>
        private static long GetLogicalPosition(CrtStream stream, FileObject file) {
            long position = file.Stream.Position - (stream.Lookahead >= 0 ? 1 : 0) - stream.Pushback.Count;
            return Math.Max(0, position);
        }

        /// <summary>
        /// Drops what a stream read ahead or had pushed back, moving the file pointer to its position.
        /// </summary>
        private static void DropReadState(CrtStream stream, FileObject file) {
            if (stream.Lookahead < 0 && stream.Pushback.Count == 0)
                return;

            file.Stream.Position = GetLogicalPosition(stream, file);
            stream.Lookahead = -1;
            stream.Pushback.Clear();
        }

        /// <summary>
        /// The file a stream reads and writes, for positioning it.
        /// </summary>
        /// <returns>Whether it has one; otherwise errno is EBADF for a closed stream, or ESPIPE for the console.</returns>
        private bool TryGetStreamFile(CrtStream stream, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out FileObject? file) {
            file = null;

            if (stream.Closed || !handles.TryGet(stream.Handle, out KernelObject? target)) {
                SetErrno(EBADF);
                return false;
            }

            file = target as FileObject;

            if (file is null) {
                SetErrno(ESPIPE);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Whether the next read of a stream has to wait for the user to finish a line.
        /// </summary>
        private bool NeedsConsoleInput(CrtStream stream) {
            return consoleInput is { HasInput: false } && stream.Pushback.Count == 0 && stream.Lookahead < 0 && !stream.Closed && stream.CanRead &&
                handles.TryGet(stream.Handle, out ConsoleObject? _, out HandleAccess access) && (access & HandleAccess.Read) != 0;
        }

        /// <summary>
        /// fgetc on the console, once the user finishes a line.
        /// </summary>
        /// <returns>Nothing yet: the thread blocks, and gets the result when it goes on.</returns>
        private int WaitForConsoleByte(CrtStream stream) {
            int result = EOF;

            WaitForConsole(() => {
                if (NeedsConsoleInput(stream))
                    return false;

                result = ReadCrtByte(stream);
                return true;
            }, () => (uint)result);

            return 0;
        }

        /// <summary>
        /// fread on the console: reads lines as the user finishes them, until it has all the
        /// bytes or the input ends.
        /// </summary>
        /// <param name="stream">The stream.</param>
        /// <param name="buffer">Receives the bytes.</param>
        /// <param name="total">How many the program wants.</param>
        /// <param name="size">An item's size.</param>
        /// <param name="done">How many were read already.</param>
        /// <returns>Nothing yet: the thread blocks, and gets the result when it goes on.</returns>
        private ulong WaitForConsoleItems(CrtStream stream, ulong buffer, ulong total, ulong size, ulong done = 0) {
            WaitForConsole(() => {
                while (done < total) {
                    if (NeedsConsoleInput(stream))
                        return false;

                    int b = ReadCrtByte(stream);

                    if (b < 0)
                        return true;

                    WriteByte(buffer + done, (byte)b);
                    done++;
                }

                return true;
            }, () => done / size);

            return 0;
        }

        /// <summary>
        /// Blocks the calling thread until a read of the console is done.
        /// </summary>
        /// <param name="tryFinish">Reads what there is; false if the user has to finish another line first. An exception it throws is rethrown when the thread goes on.</param>
        /// <param name="getResult">The call's return value.</param>
        private void WaitForConsole(Func<bool> tryFinish, Func<ulong> getResult) {
            Exception? error = null;

            waits.Block(() => {
                // Another process's thread may be running, which mustn't get it.
                try {
                    return tryFinish();
                } catch (VMAccessViolationException e) {
                    error = e;
                    return true;
                }
            }, null, _ => {
                if (error is not null)
                    throw error;

                return getResult();
            }, hostCanEnd: true);
        }

        /// <exception cref="VMAccessViolationException">The memory isn't writable.</exception>
        private void WriteGuestBytes(ulong address, ReadOnlySpan<byte> bytes) {
            if (!memory.TryWrite(address, bytes))
                throw new VMAccessViolationException(address, MemoryAccessKind.Write);
        }
    }
}
