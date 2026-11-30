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
//  Implementation of api-ms-win-crt-stdio-l1-1-0.dll
//

// Almost all CRT methods aren't PascalCase, but casing must match with
// the generated ABI code.
#pragma warning disable IDE1006 // Naming rule violation

using System.Diagnostics.CodeAnalysis;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // The C runtime's streams (FILE*) and formatted output.
    //
    // A FILE is a small block of the process heap that stands for a stream the VM keeps:
    // stdin, stdout and stderr (on the process's standard handles as they were when first
    // used), and files _wfopen opened on the VM's disk. Programs built against the UCRT
    // never look inside a FILE, so the block's contents don't matter.
    //
    // Streams aren't buffered: every call writes through at once, so setvbuf only checks
    // its arguments and fflush has nothing to do. Text-mode streams (the standard ones, and
    // files without 'b' unless _set_fmode chose binary) write "\n" as "\r\n". Wide output to
    // a text-mode stream goes through the C locale: a character above 0xFF fails with
    // EILSEQ. Wide output to a binary stream writes the UTF-16 units as they are.
    //
    // Streams write to the console and to files, and read files (see StdioRead.cs); streams
    // on pipes aren't supported yet. A stream on a handle that's gone fails with EBADF.
    // Each stream is on a file descriptor (see Lowio.cs), which holds its handle and its
    // text or binary mode.
    //
    // Bad arguments (a NULL stream or format, a bad mode) call the invalid parameter handler,
    // which fails fast, as the UCRT does without a handler set.
    public partial class WindowsMethods {
        // fopen's sharing: _SH_DENYNO, FILE_SHARE_READ | FILE_SHARE_WRITE.
        private const uint CrtShareMode = 0x1 | 0x2;

        private const int ENOENT = 2;
        private const int EIO = 5;
        private const int EBADF = 9;
        private const int EACCES = 13;
        private const int EEXIST = 17;
        private const int EMFILE = 24;
        private const int ENOSPC = 28;

        /// <summary>
        /// EOF, what the narrow functions return on failure.
        /// </summary>
        private const int EOF = -1;

        /// <summary>
        /// WEOF, what the wide functions return on failure.
        /// </summary>
        private const ushort WEOF = 0xFFFF;

        // _wfsopen's sharing flags.
        private const int _SH_DENYRW = 0x10;
        private const int _SH_DENYWR = 0x20;
        private const int _SH_DENYRD = 0x30;
        private const int _SH_DENYNO = 0x40;

        // setvbuf's modes.
        private const int _IOFBF = 0x0000;
        private const int _IOLBF = 0x0040;
        private const int _IONBF = 0x0004;

        /// <summary>
        /// The size of each FILE block.
        /// </summary>
        private const ulong CrtFileSize = 64;

        /// <summary>
        /// The most streams _wfopen can have open at once, as the UCRT's default (_getmaxstdio).
        /// </summary>
        private const int MaxCrtOpenFiles = 512;

        /// <summary>
        /// Every stream, by its FILE block.
        /// </summary>
        private readonly Dictionary<ulong, CrtStream> crtStreams = new();

        /// <summary>
        /// The FILE blocks of stdin, stdout and stderr, one after another; 0 until first used.
        /// </summary>
        private ulong crtStandardStreams;

        /// <summary>
        /// How many streams _wfopen has open.
        /// </summary>
        private int crtOpenFiles;

        /// <summary>
        /// Gets stdin (0), stdout (1) or stderr (2).
        /// </summary>
        /// <param name="index">Which one.</param>
        /// <returns>Its FILE, or NULL for another index or without memory for it.</returns>
        public ulong __acrt_iob_func(uint index) {
            if (index > 2 || !TryCreateStandardStreams())
                return 0;

            return crtStandardStreams + (index * CrtFileSize);
        }

        /// <summary>
        /// Opens a file as a stream.
        /// </summary>
        /// <param name="filename">The file's path.</param>
        /// <param name="mode">
        /// "r" (read an existing file), "w" (create or empty it, then write) or "a" (create it
        /// or append to it), then any of: '+' to read and write, 'b' binary, 't' text, 'x'
        /// (with "w") to fail if it exists. The hints 'c', 'n', 'N', 'S', 'R', 'T' and 'D'
        /// are accepted and ignored. ",ccs=" encodings aren't supported: EINVAL.
        /// </param>
        /// <returns>
        /// The stream, or NULL with errno set: ENOENT, EACCES, EEXIST, EMFILE, ENOSPC, ENOMEM
        /// or EINVAL; the last error says more.
        /// </returns>
        public ulong _wfopen(ulong filename, ulong mode) {
            return OpenCrtStream(filename, mode, CrtShareMode);
        }

        /// <summary>
        /// Opens a file as a stream, choosing what others may do with it while it's open.
        /// </summary>
        /// <param name="filename">The file's path.</param>
        /// <param name="mode">The mode, as for _wfopen.</param>
        /// <param name="shflag">
        /// _SH_DENYRW (others can't open it), _SH_DENYWR (others can only read it),
        /// _SH_DENYRD (others can only write it) or _SH_DENYNO (others can do both, as with _wfopen).
        /// </param>
        /// <returns>The stream, or NULL with errno set as by _wfopen. Another sharing flag fails fast.</returns>
        public ulong _wfsopen(ulong filename, ulong mode, int shflag) {
            uint share;

            switch (shflag) {
                case _SH_DENYRW:
                    share = 0;
                    break;
                case _SH_DENYWR:
                    share = 0x1; // FILE_SHARE_READ
                    break;
                case _SH_DENYRD:
                    share = 0x2; // FILE_SHARE_WRITE
                    break;
                case _SH_DENYNO:
                    share = CrtShareMode;
                    break;
                default:
                    PrintfInvalidParameter();
                    return 0;
            }

            return OpenCrtStream(filename, mode, share);
        }

        /// <summary>
        /// Opens a file as a stream, with a narrow (ANSI code page) path and mode.
        /// </summary>
        /// <param name="filename">The file's path.</param>
        /// <param name="mode">The mode, as for _wfopen.</param>
        /// <returns>The stream, or NULL with errno set as by _wfopen.</returns>
        public ulong fopen(ulong filename, ulong mode) {
            if (filename == 0 || mode == 0) {
                PrintfInvalidParameter();
                return 0;
            }

            GuestStringStatus status = memory.TryReadAnsiString(mode, 64, out string? modeText);

            if (status != GuestStringStatus.Ok) {
                PrintfInvalidParameter();
                return 0;
            }

            status = memory.TryReadAnsiString(filename, MaxPathChars, out string? fileName);

            if (status != GuestStringStatus.Ok) {
                SetLastError(GetStringReadError(status));
                SetErrno(status == GuestStringStatus.TooLong ? ENOENT : EINVAL);
                return 0;
            }

            return OpenCrtStreamCore(fileName!, modeText!, CrtShareMode);
        }

        private ulong OpenCrtStream(ulong filename, ulong mode, uint share) {
            if (filename == 0 || mode == 0) {
                PrintfInvalidParameter();
                return 0;
            }

            GuestStringStatus status = memory.TryReadWideString(mode, 64, out string? modeText);

            if (status != GuestStringStatus.Ok) {
                PrintfInvalidParameter();
                return 0;
            }

            status = memory.TryReadWideString(filename, MaxPathChars, out string? fileName);

            if (status != GuestStringStatus.Ok) {
                SetLastError(GetStringReadError(status));
                SetErrno(status == GuestStringStatus.TooLong ? ENOENT : EINVAL);
                return 0;
            }

            return OpenCrtStreamCore(fileName!, modeText!, share);
        }

        private ulong OpenCrtStreamCore(string fileName, string modeText, uint share) {
            if (!TryParseOpenMode(modeText, out uint access, out uint disposition, out bool append, out bool? binary, out bool encoding)) {
                PrintfInvalidParameter();
                return 0;
            }

            if (encoding) {
                SetErrno(EINVAL);
                return 0;
            }

            if (crtOpenFiles >= MaxCrtOpenFiles) {
                SetErrno(EMFILE);
                return 0;
            }

            ulong handle = CreateFileCore(fileName, access, share, disposition, 0);

            if (handle == INVALID_HANDLE_VALUE) {
                SetErrno(MapWin32ErrorToErrno(GetLastError()));
                return 0;
            }

            bool text = binary.HasValue ? !binary.Value : fileMode != _O_BINARY;
            int descriptor = AddCrtDescriptor(handle, text);

            if (descriptor < 0) {
                handles.TryClose(handle);
                SetErrno(EMFILE);
                return 0;
            }

            ulong file = AddCrtStream(descriptor, (access & GENERIC_READ) != 0, (access & GENERIC_WRITE) != 0, append);

            if (file == 0)
                CloseCrtDescriptor(descriptor);

            return file;
        }

        /// <summary>
        /// Makes a stream on a descriptor, in a new FILE block; it owns the descriptor.
        /// </summary>
        /// <returns>The FILE, or NULL with errno ENOMEM.</returns>
        private ulong AddCrtStream(int descriptor, bool canRead, bool canWrite, bool append) {
            if (!heaps.TryAllocate(processHeap, CrtFileSize, zero: true, out ulong file)) {
                SetErrno(ENOMEM);
                return 0;
            }

            CrtDescriptor entry = crtDescriptors[descriptor];
            crtStreams.Add(file, new CrtStream(descriptor, entry.Handle, canRead, canWrite, entry.Text, append, standard: false));
            crtOpenFiles++;
            return file;
        }

        /// <summary>
        /// Closes a stream. Closing stdin, stdout or stderr only stops the stream; the
        /// process's standard handles stay open.
        /// </summary>
        /// <param name="stream">The stream.</param>
        /// <returns>0, or EOF if it was closed already.</returns>
        public int fclose(ulong stream) {
            if (!TryGetCrtStream(stream, out CrtStream? crtStream))
                return EOF;

            if (crtStream.Closed) {
                SetErrno(EBADF);
                return EOF;
            }

            crtStream.Closed = true;

            if (!crtStream.Standard) {
                CloseCrtDescriptor(crtStream.Descriptor);
                crtStreams.Remove(stream);
                heaps.TryFree(processHeap, stream);
                crtOpenFiles--;
            }

            return 0;
        }

        /// <summary>
        /// Flushes a stream's buffer, or every stream's for NULL. Streams aren't buffered, so
        /// there's nothing to do.
        /// </summary>
        /// <param name="stream">The stream, or NULL.</param>
        /// <returns>0, or EOF for a closed stream.</returns>
        public int fflush(ulong stream) {
            if (stream == 0)
                return 0;

            if (!TryGetCrtStream(stream, out CrtStream? crtStream))
                return EOF;

            if (crtStream.Closed) {
                SetErrno(EBADF);
                return EOF;
            }

            return 0;
        }

        /// <summary>
        /// Sets how a stream is buffered. Streams aren't buffered, so it only checks the arguments.
        /// </summary>
        /// <param name="stream">The stream.</param>
        /// <param name="buffer">The buffer to use, or NULL.</param>
        /// <param name="mode">_IOFBF, _IOLBF or _IONBF.</param>
        /// <param name="size">The buffer's size: 2 to INT_MAX, unless the mode is _IONBF.</param>
        /// <returns>0; bad arguments fail fast.</returns>
        public int setvbuf(ulong stream, ulong buffer, int mode, ulong size) {
            if (!TryGetCrtStream(stream, out _))
                return -1;

            if ((mode != _IOFBF && mode != _IOLBF && mode != _IONBF) || (mode != _IONBF && (size < 2 || size > int.MaxValue))) {
                PrintfInvalidParameter();
                return -1;
            }

            return 0;
        }

        /// <summary>
        /// Writes a wide character to a stream.
        /// </summary>
        /// <param name="c">The character.</param>
        /// <param name="stream">The stream.</param>
        /// <returns>The character, or WEOF with errno set.</returns>
        public ushort fputwc(uint c, ulong stream) {
            if (!TryGetCrtStream(stream, out CrtStream? crtStream))
                return WEOF;

            CrtStreamSink sink = new(this, crtStream, wide: true);
            sink.Put((ushort)c);
            sink.Finish();
            return sink.Failed ? WEOF : (ushort)c;
        }

        /// <summary>
        /// Writes a wide string to a stream.
        /// </summary>
        /// <param name="str">The string.</param>
        /// <param name="stream">The stream.</param>
        /// <returns>0, or WEOF with errno set.</returns>
        /// <exception cref="VMAccessViolationException">The string isn't readable; on Windows the program would crash too.</exception>
        public int fputws(ulong str, ulong stream) {
            if (str == 0) {
                PrintfInvalidParameter();
                return WEOF;
            }

            if (!TryGetCrtStream(stream, out CrtStream? crtStream))
                return WEOF;

            return PutString(crtStream, str, wide: true) ? 0 : WEOF;
        }

        /// <summary>
        /// Writes a character to a stream.
        /// </summary>
        /// <param name="c">The character, converted to unsigned char.</param>
        /// <param name="stream">The stream.</param>
        /// <returns>The character written, or EOF with errno set.</returns>
        public int fputc(int c, ulong stream) {
            if (!TryGetCrtStream(stream, out CrtStream? crtStream))
                return EOF;

            CrtStreamSink sink = new(this, crtStream, wide: false);
            sink.Put((byte)c);
            sink.Finish();
            return sink.Failed ? EOF : (byte)c;
        }

        /// <summary>
        /// Writes a string to a stream.
        /// </summary>
        /// <param name="str">The string.</param>
        /// <param name="stream">The stream.</param>
        /// <returns>0, or EOF with errno set.</returns>
        /// <exception cref="VMAccessViolationException">The string isn't readable; on Windows the program would crash too.</exception>
        public int fputs(ulong str, ulong stream) {
            if (str == 0) {
                PrintfInvalidParameter();
                return EOF;
            }

            if (!TryGetCrtStream(stream, out CrtStream? crtStream))
                return EOF;

            return PutString(crtStream, str, wide: false) ? 0 : EOF;
        }

        /// <summary>
        /// Formats wide output to a stream: vfwprintf and friends.
        /// </summary>
        /// <param name="options">The _CRT_INTERNAL_PRINTF_* options.</param>
        /// <param name="stream">The stream.</param>
        /// <param name="format">The format.</param>
        /// <param name="locale">The locale; ignored, since there's only the C locale.</param>
        /// <param name="argList">The va_list.</param>
        /// <returns>How many characters it wrote, or a negative value with errno set.</returns>
        /// <exception cref="VMAccessViolationException">The format or an argument isn't readable; on Windows the program would crash too.</exception>
        public int __stdio_common_vfwprintf(ulong options, ulong stream, ulong format, ulong locale, ulong argList) {
            return CommonFilePrintf(options, stream, format, argList, wide: true);
        }

        /// <summary>
        /// Formats output to a stream: vfprintf and friends.
        /// </summary>
        /// <inheritdoc cref="__stdio_common_vfwprintf"/>
        public int __stdio_common_vfprintf(ulong options, ulong stream, ulong format, ulong locale, ulong argList) {
            return CommonFilePrintf(options, stream, format, argList, wide: false);
        }

        /// <summary>
        /// Formats wide output into a buffer: vswprintf, _vsnwprintf, _vscwprintf and friends.
        /// </summary>
        /// <param name="options">
        /// The _CRT_INTERNAL_PRINTF_* options. With _CRT_INTERNAL_PRINTF_STANDARD_SNPRINTF_BEHAVIOR,
        /// output that doesn't fit is cut off and terminated, and the full length returned
        /// (C99's vsnprintf). Without it, -1 is returned then (the buffer's last character
        /// becomes the terminator), unless _CRT_INTERNAL_PRINTF_LEGACY_VSPRINTF_NULL_TERMINATION
        /// and it fits exactly without one.
        /// </param>
        /// <param name="buffer">The buffer, or NULL with a count of 0 to only count.</param>
        /// <param name="bufferCount">The buffer's size in characters.</param>
        /// <param name="format">The format.</param>
        /// <param name="locale">The locale; ignored, since there's only the C locale.</param>
        /// <param name="argList">The va_list.</param>
        /// <returns>How many characters the output has, without the terminator; or a negative value with errno set.</returns>
        /// <exception cref="VMAccessViolationException">The buffer, format or an argument isn't accessible; on Windows the program would crash too.</exception>
        public int __stdio_common_vswprintf(ulong options, ulong buffer, ulong bufferCount, ulong format, ulong locale, ulong argList) {
            return CommonBufferPrintf(options, buffer, bufferCount, format, argList, wide: true);
        }

        /// <summary>
        /// Formats output into a buffer: vsprintf, _vsnprintf, _vscprintf and friends.
        /// </summary>
        /// <inheritdoc cref="__stdio_common_vswprintf"/>
        public int __stdio_common_vsprintf(ulong options, ulong buffer, ulong bufferCount, ulong format, ulong locale, ulong argList) {
            return CommonBufferPrintf(options, buffer, bufferCount, format, argList, wide: false);
        }

        /// <summary>
        /// Formats wide output into a buffer that must hold it all: vswprintf_s.
        /// </summary>
        /// <param name="options">The _CRT_INTERNAL_PRINTF_* options.</param>
        /// <param name="buffer">The buffer.</param>
        /// <param name="bufferCount">Its size in characters.</param>
        /// <param name="format">The format.</param>
        /// <param name="locale">The locale; ignored, since there's only the C locale.</param>
        /// <param name="argList">The va_list.</param>
        /// <returns>How many characters it wrote, without the terminator. Output that doesn't fit empties the buffer and fails fast.</returns>
        /// <exception cref="VMAccessViolationException">The buffer, format or an argument isn't accessible; on Windows the program would crash too.</exception>
        public int __stdio_common_vswprintf_s(ulong options, ulong buffer, ulong bufferCount, ulong format, ulong locale, ulong argList) {
            return CommonSecureBufferPrintf(options, buffer, bufferCount, format, argList, wide: true);
        }

        /// <summary>
        /// Formats output into a buffer that must hold it all: vsprintf_s.
        /// </summary>
        /// <inheritdoc cref="__stdio_common_vswprintf_s"/>
        public int __stdio_common_vsprintf_s(ulong options, ulong buffer, ulong bufferCount, ulong format, ulong locale, ulong argList) {
            return CommonSecureBufferPrintf(options, buffer, bufferCount, format, argList, wide: false);
        }

        /// <summary>
        /// Formats wide output into a buffer, at most a number of characters: _vsnwprintf_s.
        /// </summary>
        /// <param name="options">The _CRT_INTERNAL_PRINTF_* options.</param>
        /// <param name="buffer">The buffer.</param>
        /// <param name="bufferCount">Its size in characters.</param>
        /// <param name="maxCount">
        /// The most characters to write, without the terminator; or _TRUNCATE ((size_t)-1)
        /// for as many as fit.
        /// </param>
        /// <param name="format">The format.</param>
        /// <param name="locale">The locale; ignored, since there's only the C locale.</param>
        /// <param name="argList">The va_list.</param>
        /// <returns>
        /// How many characters it wrote, without the terminator. Output longer than
        /// <paramref name="maxCount"/> (or, with _TRUNCATE, than the buffer) is cut off and
        /// terminated, and -1 returned. Output that doesn't fit the buffer otherwise empties
        /// it and fails fast, as do a NULL buffer or format.
        /// </returns>
        /// <exception cref="VMAccessViolationException">The buffer, format or an argument isn't accessible; on Windows the program would crash too.</exception>
        public int __stdio_common_vsnwprintf_s(ulong options, ulong buffer, ulong bufferCount, ulong maxCount, ulong format, ulong locale, ulong argList) {
            return CommonCountedSecurePrintf(options, buffer, bufferCount, maxCount, format, argList, wide: true);
        }

        /// <summary>
        /// Formats output into a buffer, at most a number of characters: _vsnprintf_s.
        /// </summary>
        /// <inheritdoc cref="__stdio_common_vsnwprintf_s"/>
        public int __stdio_common_vsnprintf_s(ulong options, ulong buffer, ulong bufferCount, ulong maxCount, ulong format, ulong locale, ulong argList) {
            return CommonCountedSecurePrintf(options, buffer, bufferCount, maxCount, format, argList, wide: false);
        }

        private int CommonCountedSecurePrintf(ulong options, ulong buffer, ulong bufferCount, ulong maxCount, ulong format, ulong argList, bool wide) {
            if (format == 0)
                return (int)PrintfInvalidParameter();

            // Nothing to do.
            if (maxCount == 0 && buffer == 0 && bufferCount == 0)
                return 0;

            if (buffer == 0 || bufferCount == 0)
                return (int)PrintfInvalidParameter();

            ulong truncate = pointerSize == 4 ? uint.MaxValue : ulong.MaxValue;

            // With a count below the buffer's size, the output stops there; otherwise at the
            // buffer's end. _TRUNCATE is never below it.
            bool limitedByCount = bufferCount > maxCount;
            ulong capacity = limitedByCount ? maxCount + 1 : bufferCount;
            GuestBufferSink sink = new(this, buffer, capacity, wide);
            long result = FormatPrintf(sink, format, wide, options, argList);

            if (result < 0) {
                WriteUnit(buffer, 0, 0, wide);
                return -1;
            }

            if ((ulong)result < capacity) {
                WriteUnit(buffer, (ulong)result, 0, wide);
                return (int)result;
            }

            // Cut off: terminated where it stops.
            WriteUnit(buffer, capacity - 1, 0, wide);

            if (limitedByCount || maxCount == truncate)
                return -1;

            // Too long for the buffer, and cutting off wasn't asked for.
            WriteUnit(buffer, 0, 0, wide);
            SetErrno(ERANGE);
            CrtFailFast(FAST_FAIL_INVALID_ARG);
            return -1;
        }

        private int CommonBufferPrintf(ulong options, ulong buffer, ulong bufferCount, ulong format, ulong argList, bool wide) {
            if (format == 0 || (bufferCount != 0 && buffer == 0))
                return (int)PrintfInvalidParameter();

            PrintfSink sink = buffer == 0 ? new CountingSink() : new GuestBufferSink(this, buffer, bufferCount, wide);
            long result = FormatPrintf(sink, format, wide, options, argList);

            if (result < 0)
                return -1;

            if (result > int.MaxValue) {
                SetErrno(EOVERFLOW);
                return -1;
            }

            // Only counting, or a buffer with no room at all.
            if (buffer == 0 || bufferCount == 0)
                return (options & _CRT_INTERNAL_PRINTF_STANDARD_SNPRINTF_BEHAVIOR) != 0 || buffer == 0 || result == 0 ? (int)result : -1;

            if ((ulong)result < bufferCount) {
                WriteUnit(buffer, (ulong)result, 0, wide);
                return (int)result;
            }

            // It doesn't fit with its terminator.
            if ((options & _CRT_INTERNAL_PRINTF_STANDARD_SNPRINTF_BEHAVIOR) != 0) {
                WriteUnit(buffer, bufferCount - 1, 0, wide);
                return (int)result;
            }

            if ((options & _CRT_INTERNAL_PRINTF_LEGACY_VSPRINTF_NULL_TERMINATION) != 0 && (ulong)result == bufferCount)
                return (int)result;

            WriteUnit(buffer, bufferCount - 1, 0, wide);
            return -1;
        }

        private int CommonSecureBufferPrintf(ulong options, ulong buffer, ulong bufferCount, ulong format, ulong argList, bool wide) {
            if (format == 0 || buffer == 0 || bufferCount == 0) {
                if (buffer != 0 && bufferCount != 0)
                    WriteUnit(buffer, 0, 0, wide);

                return (int)PrintfInvalidParameter();
            }

            GuestBufferSink sink = new(this, buffer, bufferCount, wide);
            long result = FormatPrintf(sink, format, wide, options, argList);

            if (result >= 0 && (ulong)result < bufferCount) {
                WriteUnit(buffer, (ulong)result, 0, wide);
                return (int)result;
            }

            WriteUnit(buffer, 0, 0, wide);

            if (result < 0)
                return -1;

            // The buffer is too small: the invalid parameter handler, with ERANGE.
            SetErrno(ERANGE);
            CrtFailFast(FAST_FAIL_INVALID_ARG);
            return -1;
        }

        private int CommonFilePrintf(ulong options, ulong stream, ulong format, ulong argList, bool wide) {
            if (format == 0)
                return (int)PrintfInvalidParameter();

            if (!TryGetCrtStream(stream, out CrtStream? crtStream))
                return -1;

            CrtStreamSink sink = new(this, crtStream, wide);
            long result = FormatPrintf(sink, format, wide, options, argList);

            if (result > int.MaxValue) {
                SetErrno(EOVERFLOW);
                return -1;
            }

            return (int)result;
        }

        /// <summary>
        /// Writes a terminated string to a stream.
        /// </summary>
        /// <returns>Whether it all got written.</returns>
        private bool PutString(CrtStream stream, ulong str, bool wide) {
            CrtStreamSink sink = new(this, stream, wide);
            ulong unitSize = wide ? 2UL : 1UL;

            for (ulong i = 0; !sink.Failed; i++) {
                ushort unit = ReadUnit(str + (i * unitSize), wide);

                if (unit == 0)
                    break;

                sink.Put(unit);
            }

            sink.Finish();
            return !sink.Failed;
        }

        /// <summary>
        /// Finds the stream a FILE stands for. NULL, or a pointer that isn't a FILE, calls
        /// the invalid parameter handler, which fails fast.
        /// </summary>
        private bool TryGetCrtStream(ulong stream, [NotNullWhen(true)] out CrtStream? crtStream) {
            if (stream != 0 && crtStreams.TryGetValue(stream, out crtStream))
                return true;

            crtStream = null;
            PrintfInvalidParameter();
            return false;
        }

        /// <summary>
        /// Creates stdin, stdout and stderr, on the standard handles, if they aren't yet.
        /// </summary>
        /// <returns>Whether they exist.</returns>
        private bool TryCreateStandardStreams() {
            if (crtStandardStreams != 0)
                return true;

            if (!heaps.TryAllocate(processHeap, CrtFileSize * 3, zero: true, out ulong block))
                return false;

            crtStandardStreams = block;
            EnsureStandardDescriptors();
            crtStreams.Add(block, new CrtStream(0, stdInputHandle, canRead: true, canWrite: false, text: true, append: false, standard: true));
            crtStreams.Add(block + CrtFileSize, new CrtStream(1, stdOutputHandle, canRead: false, canWrite: true, text: true, append: false, standard: true));
            crtStreams.Add(block + (CrtFileSize * 2), new CrtStream(2, stdErrorHandle, canRead: false, canWrite: true, text: true, append: false, standard: true));
            return true;
        }

        /// <summary>
        /// Parses an fopen mode.
        /// </summary>
        /// <returns>Whether it's valid.</returns>
        private static bool TryParseOpenMode(string mode, out uint access, out uint disposition, out bool append, out bool? binary, out bool encoding) {
            access = 0;
            disposition = 0;
            append = false;
            binary = null;
            encoding = false;

            if (mode.Length == 0)
                return false;

            switch (mode[0]) {
                case 'r':
                    access = GENERIC_READ;
                    disposition = OPEN_EXISTING;
                    break;
                case 'w':
                    access = GENERIC_WRITE;
                    disposition = CREATE_ALWAYS;
                    break;
                case 'a':
                    access = GENERIC_WRITE;
                    disposition = OPEN_ALWAYS;
                    append = true;
                    break;
                default:
                    return false;
            }

            bool plus = false;

            for (int i = 1; i < mode.Length; i++) {
                switch (mode[i]) {
                    case '+':
                        if (plus)
                            return false;

                        plus = true;
                        access = GENERIC_READ | GENERIC_WRITE;
                        break;
                    case 'b':
                    case 't':
                        if (binary.HasValue)
                            return false;

                        binary = mode[i] == 'b';
                        break;
                    case 'x':
                        if (mode[0] != 'w')
                            return false;

                        disposition = CREATE_NEW;
                        break;
                    case 'c':
                    case 'n':
                    case 'N':
                    case 'S':
                    case 'R':
                    case 'T':
                    case 'D':
                    case ' ':
                        break;
                    case ',':
                        encoding = true;
                        return true;
                    default:
                        return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Maps a Win32 error to errno, as the UCRT does.
        /// </summary>
        private static int MapWin32ErrorToErrno(uint error) {
            switch (error) {
                case ERROR_FILE_NOT_FOUND:
                case ERROR_PATH_NOT_FOUND:
                case ERROR_FILENAME_EXCED_RANGE:
                    return ENOENT;
                case ERROR_TOO_MANY_OPEN_FILES:
                    return EMFILE;
                case ERROR_ACCESS_DENIED:
                case ERROR_SHARING_VIOLATION:
                    return EACCES;
                case ERROR_INVALID_HANDLE:
                    return EBADF;
                case ERROR_NOT_ENOUGH_MEMORY:
                    return ENOMEM;
                case ERROR_FILE_EXISTS:
                case ERROR_ALREADY_EXISTS:
                    return EEXIST;
                case ERROR_DISK_FULL:
                    return ENOSPC;
                default:
                    return EINVAL;
            }
        }

        /// <summary>
        /// Writes bytes to a stream's handle.
        /// </summary>
        /// <returns>Whether it worked; otherwise errno is set and the stream has its error flag.</returns>
        private bool TryWriteCrtStream(CrtStream stream, ReadOnlySpan<byte> bytes) {
            if (stream.Closed || !stream.CanWrite || !handles.TryGet(stream.Handle, out KernelObject? target, out HandleAccess access) || (access & HandleAccess.Write) == 0)
                return FailCrtStream(stream, EBADF);

            if (target is ConsoleObject consoleObject) {
                console.Write(consoleObject.Stream, bytes);
                return true;
            }

            if (target is not FileObject file)
                return FailCrtStream(stream, EBADF); // Pipes aren't supported yet.

            // Anything read ahead or pushed back goes: writing continues where reading was.
            DropReadState(stream, file);

            if (stream.Append)
                file.Stream.Seek(0, SeekOrigin.End);

            long oldLength = file.Stream.Length;
            long end = file.Stream.Position + bytes.Length;
            bool grows = end > oldLength;

            // As WriteFile does: the disk quota is charged first.
            if (grows && !disk.TryResize(oldLength, end))
                return FailCrtStream(stream, ENOSPC);

            try {
                file.Stream.Write(bytes);
            } catch (IOException) {
                if (grows)
                    _ = disk.TryResize(end, oldLength); // Shrinking always succeeds.

                return FailCrtStream(stream, EIO);
            }

            return true;
        }

        private bool FailCrtStream(CrtStream stream, int errno) {
            stream.Error = true;
            SetErrno(errno);
            return false;
        }

        /// <summary>
        /// A stream a FILE stands for.
        /// </summary>
        private sealed class CrtStream {
            public CrtStream(int descriptor, ulong handle, bool canRead, bool canWrite, bool text, bool append, bool standard) {
                Descriptor = descriptor;
                Handle = handle;
                CanRead = canRead;
                CanWrite = canWrite;
                Text = text;
                Append = append;
                Standard = standard;
            }

            /// <summary>
            /// Its file descriptor (_fileno): 0 to 2 for stdin, stdout and stderr.
            /// </summary>
            public int Descriptor { get; }

            /// <summary>
            /// The handle it reads and writes: its descriptor's.
            /// </summary>
            public ulong Handle { get; }

            public bool CanRead { get; }

            public bool CanWrite { get; }

            /// <summary>
            /// Whether it's in text mode, writing "\n" as "\r\n": its descriptor's mode, which _setmode changes.
            /// </summary>
            public bool Text { get; set; }

            /// <summary>
            /// Whether every write goes to the end of the file.
            /// </summary>
            public bool Append { get; }

            /// <summary>
            /// Whether it's stdin, stdout or stderr.
            /// </summary>
            public bool Standard { get; }

            /// <summary>
            /// Whether fclose closed it.
            /// </summary>
            public bool Closed { get; set; }

            /// <summary>
            /// The error flag (ferror).
            /// </summary>
            public bool Error { get; set; }

            /// <summary>
            /// The end-of-file flag (feof).
            /// </summary>
            public bool Eof { get; set; }

            /// <summary>
            /// What ungetc pushed back, read again first: the last pushed is read first.
            /// </summary>
            public List<byte> Pushback { get; } = new();

            /// <summary>
            /// A byte text mode read ahead of the file pointer, to see whether a '\r' starts
            /// a "\r\n"; -1 for none.
            /// </summary>
            public int Lookahead { get; set; } = -1;
        }

        /// <summary>
        /// printf output to a stream: units become bytes as the stream's mode says, and go
        /// out in small chunks.
        /// </summary>
        private sealed class CrtStreamSink : PrintfSink {
            private readonly WindowsMethods owner;
            private readonly CrtStream stream;
            private readonly bool wide;
            private readonly byte[] pending = new byte[512];
            private int used;

            public CrtStreamSink(WindowsMethods owner, CrtStream stream, bool wide) {
                this.owner = owner;
                this.stream = stream;
                this.wide = wide;
            }

            public override void Finish() => Flush();

            protected override void Write(ushort unit, long index) {
                if (wide && !stream.Text) {
                    Add((byte)unit);
                    Add((byte)(unit >> 8));
                    return;
                }

                // The C locale's wctomb: only characters up to 0xFF are chars.
                if (wide && unit > 0xFF) {
                    owner.SetErrno(EILSEQ);
                    stream.Error = true;
                    Failed = true;
                    return;
                }

                if (stream.Text && unit == '\n')
                    Add((byte)'\r');

                Add((byte)unit);
            }

            private void Add(byte value) {
                if (used == pending.Length)
                    Flush();

                if (!Failed)
                    pending[used++] = value;
            }

            private void Flush() {
                if (used != 0 && !Failed && !owner.TryWriteCrtStream(stream, pending.AsSpan(0, used)))
                    Failed = true;

                used = 0;
            }
        }
    }
}
