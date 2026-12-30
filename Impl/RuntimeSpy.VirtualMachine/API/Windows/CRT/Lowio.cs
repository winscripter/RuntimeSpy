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
//  Implementation of api-ms-win-crt-stdio-l1-1-0.dll: file descriptors, and line I/O
//

// Almost all CRT methods aren't PascalCase, but casing must match with
// the generated ABI code.
#pragma warning disable IDE1006 // Naming rule violation

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // The C runtime's file descriptors: small numbers for handles, with a text or binary
    // mode. 0, 1 and 2 are stdin, stdout and stderr, on the process's standard handles;
    // every stream _wfopen opens gets the lowest free one above them. At most 8192 are open,
    // as in the UCRT.
    //
    // A descriptor that isn't open is an invalid parameter, which fails fast, as the UCRT
    // does without a handler. _setmode supports text and binary mode; the Unicode modes
    // (_O_WTEXT, _O_U16TEXT, _O_U8TEXT) aren't supported and fail with EINVAL.
    public partial class WindowsMethods {
        private const int _O_WTEXT = 0x10000;
        private const int _O_U16TEXT = 0x20000;
        private const int _O_U8TEXT = 0x40000;

        /// <summary>
        /// The most descriptors open at once (_NHANDLE_).
        /// </summary>
        private const int MaxCrtDescriptors = 8192;

        /// <summary>
        /// The open descriptors.
        /// </summary>
        private readonly Dictionary<int, CrtDescriptor> crtDescriptors = new();

        /// <summary>
        /// Gets a stream's file descriptor.
        /// </summary>
        /// <param name="stream">The stream.</param>
        /// <returns>The descriptor. A stream that isn't one fails fast.</returns>
        public int _fileno(ulong stream) {
            return TryGetCrtStream(stream, out CrtStream? crtStream) ? crtStream.Descriptor : -1;
        }

        /// <summary>
        /// Duplicates a descriptor: a new one for the same file, with its own handle (as DuplicateHandle makes).
        /// </summary>
        /// <param name="fd">The descriptor.</param>
        /// <returns>The new descriptor, or -1 with errno set: EBADF if its handle was closed, EMFILE if too many are open. A descriptor that isn't open fails fast.</returns>
        public int _dup(int fd) {
            if (!TryGetCrtDescriptor(fd, out CrtDescriptor? entry))
                return -1;

            if (!handles.TryGet(entry.Handle, out KernelObject? target, out HandleAccess access)) {
                SetErrno(EBADF);
                return -1;
            }

            target.AddReference();

            if (!handles.TryAdd(target, access, out ulong handle)) {
                target.Release();
                SetErrno(EMFILE);
                return -1;
            }

            int duplicate = AddCrtDescriptor(handle, entry.Text);

            if (duplicate < 0) {
                handles.TryClose(handle);
                SetErrno(EMFILE);
                return -1;
            }

            return duplicate;
        }

        /// <summary>
        /// Sets a descriptor's translation mode, and so its streams'.
        /// </summary>
        /// <param name="fd">The descriptor.</param>
        /// <param name="mode">_O_TEXT or _O_BINARY.</param>
        /// <returns>The previous mode; or -1 with errno EINVAL for a Unicode mode, which isn't supported. A descriptor that isn't open, or another mode, fails fast.</returns>
        public int _setmode(int fd, int mode) {
            if (!TryGetCrtDescriptor(fd, out CrtDescriptor? entry))
                return -1;

            if (mode is _O_WTEXT or _O_U16TEXT or _O_U8TEXT) {
                SetErrno(EINVAL);
                return -1;
            }

            if (mode is not (_O_TEXT or _O_BINARY)) {
                PrintfInvalidParameter();
                return -1;
            }

            int previous = entry.Text ? _O_TEXT : _O_BINARY;
            SetCrtDescriptorText(fd, entry, mode == _O_TEXT);
            return previous;
        }

        /// <summary>
        /// Opens a stream on a descriptor, which the stream then owns: fclose closes it.
        /// </summary>
        /// <param name="fd">The descriptor.</param>
        /// <param name="mode">The mode, as for fopen; 'b' or 't' also sets the descriptor's mode.</param>
        /// <returns>The stream, or NULL with errno set: EMFILE or ENOMEM. A descriptor that isn't open, or a bad mode, fails fast.</returns>
        /// <exception cref="VMAccessViolationException">The mode isn't readable; on Windows the program would crash too.</exception>
        public ulong _fdopen(int fd, ulong mode) {
            if (!TryGetCrtDescriptor(fd, out CrtDescriptor? entry))
                return 0;

            if (mode == 0 || memory.TryReadAnsiString(mode, 64, out string? modeText) != GuestStringStatus.Ok ||
                !TryParseOpenMode(modeText!, out uint access, out _, out bool append, out bool? binary, out bool encoding) || encoding) {
                PrintfInvalidParameter();
                return 0;
            }

            if (crtOpenFiles >= MaxCrtOpenFiles) {
                SetErrno(EMFILE);
                return 0;
            }

            if (binary.HasValue)
                SetCrtDescriptorText(fd, entry, !binary.Value);

            return AddCrtStream(fd, (access & GENERIC_READ) != 0, (access & GENERIC_WRITE) != 0, append);
        }

        /// <summary>
        /// Flushes every stream. Streams aren't buffered, so there's nothing to do.
        /// </summary>
        /// <returns>How many streams are open.</returns>
        public int _flushall() {
            return crtStreams.Values.Count(s => !s.Closed);
        }

        /// <summary>
        /// Writes a wide string and a newline to stdout.
        /// </summary>
        /// <param name="str">The string.</param>
        /// <returns>0, or WEOF with errno set.</returns>
        /// <exception cref="VMAccessViolationException">The string isn't readable; on Windows the program would crash too.</exception>
        public int _putws(ulong str) {
            if (str == 0) {
                PrintfInvalidParameter();
                return WEOF;
            }

            ulong stdout = __acrt_iob_func(1);

            if (stdout == 0 || !crtStreams.TryGetValue(stdout, out CrtStream? stream)) {
                SetErrno(ENOMEM);
                return WEOF;
            }

            if (!PutString(stream, str, wide: true))
                return WEOF;

            CrtStreamSink sink = new(this, stream, wide: true);
            sink.Put('\n');
            sink.Finish();
            return sink.Failed ? WEOF : 0;
        }

        /// <summary>
        /// Reads a line from a stream: up to and including a newline, or until the buffer is full.
        /// </summary>
        /// <param name="str">Receives the line, terminated.</param>
        /// <param name="numChars">The buffer's size in characters.</param>
        /// <param name="stream">The stream.</param>
        /// <returns><paramref name="str"/>; or NULL at the end of the file before any character (the buffer is left as it was), or after an error.</returns>
        /// <exception cref="VMAccessViolationException">The buffer isn't writable; on Windows the program would crash too.</exception>
        public ulong fgets(ulong str, int numChars, ulong stream) {
            if (str == 0 || numChars <= 0) {
                PrintfInvalidParameter();
                return 0;
            }

            if (!TryGetCrtStream(stream, out CrtStream? crtStream))
                return 0;

            ulong count = 0;

            if (NeedsConsoleInput(crtStream)) {
                WaitForConsoleString(crtStream, str, (ulong)(numChars - 1));
                return 0;
            }

            while (count < (ulong)(numChars - 1)) {
                int c = ReadCrtByte(crtStream);

                if (c < 0) {
                    if (count == 0 || crtStream.Error)
                        return 0;

                    break;
                }

                WriteByte(str + count, (byte)c);
                count++;

                if (c == '\n')
                    break;
            }

            WriteByte(str + count, 0);
            return str;
        }

        /// <summary>
        /// fgets on the console, once the user finishes a line. The thread blocks, and gets the
        /// result when it goes on.
        /// </summary>
        private void WaitForConsoleString(CrtStream stream, ulong str, ulong maxChars) {
            ulong count = 0;
            bool failed = false;

            WaitForConsole(() => {
                while (count < maxChars) {
                    if (NeedsConsoleInput(stream))
                        return false;

                    int c = ReadCrtByte(stream);

                    if (c < 0) {
                        failed = count == 0 || stream.Error;
                        break;
                    }

                    WriteByte(str + count, (byte)c);
                    count++;

                    if (c == '\n')
                        break;
                }

                if (!failed)
                    WriteByte(str + count, 0);

                return true;
            }, () => failed ? 0 : str);
        }

        /// <summary>
        /// Makes descriptors 0, 1 and 2 for the standard handles, if they aren't yet.
        /// </summary>
        private void EnsureStandardDescriptors() {
            if (crtDescriptors.ContainsKey(0))
                return;

            crtDescriptors[0] = new CrtDescriptor(stdInputHandle, text: true);
            crtDescriptors[1] = new CrtDescriptor(stdOutputHandle, text: true);
            crtDescriptors[2] = new CrtDescriptor(stdErrorHandle, text: true);
        }

        /// <summary>
        /// Gives a handle the lowest free descriptor above the standard ones; the descriptor
        /// owns the handle.
        /// </summary>
        /// <returns>The descriptor, or -1 if too many are open.</returns>
        private int AddCrtDescriptor(ulong handle, bool text) {
            EnsureStandardDescriptors();

            if (crtDescriptors.Count >= MaxCrtDescriptors)
                return -1;

            int fd = 3;

            while (crtDescriptors.ContainsKey(fd))
                fd++;

            crtDescriptors[fd] = new CrtDescriptor(handle, text);
            return fd;
        }

        /// <summary>
        /// Closes a descriptor above the standard ones, and its handle.
        /// </summary>
        private void CloseCrtDescriptor(int fd) {
            if (fd > 2 && crtDescriptors.Remove(fd, out CrtDescriptor? entry))
                handles.TryClose(entry.Handle);
        }

        /// <summary>
        /// Finds an open descriptor; one that isn't open is an invalid parameter (EBADF), which fails fast.
        /// </summary>
        private bool TryGetCrtDescriptor(int fd, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out CrtDescriptor? entry) {
            EnsureStandardDescriptors();

            if (crtDescriptors.TryGetValue(fd, out entry))
                return true;

            SetErrno(EBADF);
            CrtFailFast(FAST_FAIL_INVALID_ARG);
            return false;
        }

        /// <summary>
        /// Sets a descriptor's mode, and that of the streams on it.
        /// </summary>
        private void SetCrtDescriptorText(int fd, CrtDescriptor entry, bool text) {
            entry.Text = text;

            foreach (CrtStream stream in crtStreams.Values) {
                if (stream.Descriptor == fd)
                    stream.Text = text;
            }
        }

        /// <summary>
        /// A file descriptor.
        /// </summary>
        private sealed class CrtDescriptor {
            public CrtDescriptor(ulong handle, bool text) {
                Handle = handle;
                Text = text;
            }

            /// <summary>
            /// The handle it stands for.
            /// </summary>
            public ulong Handle { get; }

            /// <summary>
            /// Whether it's in text mode (_O_TEXT) rather than binary (_O_BINARY).
            /// </summary>
            public bool Text { get; set; }
        }
    }
}
