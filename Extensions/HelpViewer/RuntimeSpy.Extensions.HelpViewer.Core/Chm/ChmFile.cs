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

using RuntimeSpy.Extensions.HelpViewer.Core.Chm.Sitemap;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Text;

namespace RuntimeSpy.Extensions.HelpViewer.Core.Chm {
    /// <summary>
    /// Reads a Compiled HTML Help (<c>.chm</c>) file: an ITSF container of HTML pages, images,
    /// a table of contents and an index, most of it LZX compressed.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Only the given stream is used; nothing is read from the host file system. The stream must be
    /// seekable and is read on demand, so it must stay open while the file is in use.
    /// </para>
    /// </remarks>
    public sealed class ChmFile : IDisposable {
        readonly Stream stream;
        readonly bool leaveOpen;
        readonly object streamLock = new();
        readonly Dictionary<string, ChmDirectoryEntry> entriesByName;
        readonly long contentSection0Offset;
        ChmLzxSection? lzxSection;
        bool lzxSectionLoaded;

        ChmFile(Stream stream, bool leaveOpen, int version, int lcid, List<ChmDirectoryEntry> entries, long contentSection0Offset) {
            this.stream = stream;
            this.leaveOpen = leaveOpen;
            Version = version;
            Lcid = lcid;
            Entries = entries;
            this.contentSection0Offset = contentSection0Offset;
            entriesByName = new Dictionary<string, ChmDirectoryEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (ChmDirectoryEntry entry in entries) {
                entriesByName[entry.Name] = entry;
            }

            Encoding = HelpEncodings.GetAnsiEncoding(ChmFormat.GetAnsiCodePage(lcid));
            SystemInfo = new ChmSystemInfo { Encoding = Encoding };
            if (TryGetEntry(ChmFormat.SystemPath, out ChmDirectoryEntry? systemEntry)) {
                try {
                    SystemInfo = ChmSystemInfo.Parse(ReadAllBytes(systemEntry), Encoding);
                } catch (InvalidDataException) {
                    // A broken #SYSTEM file only loses metadata; the pages can still be read.
                }
            }
        }

        /// <summary>
        /// Gets the ITSF version: 2 or 3.
        /// </summary>
        public int Version { get; }

        /// <summary>
        /// Gets the locale stored in the file header.
        /// </summary>
        public int Lcid { get; }

        /// <summary>
        /// Gets the ANSI encoding of the file's locale. Metadata and most pages use it.
        /// </summary>
        public Encoding Encoding { get; }

        /// <summary>
        /// Gets every entry of the directory, in the order they are stored.
        /// </summary>
        public IReadOnlyList<ChmDirectoryEntry> Entries { get; }

        /// <summary>
        /// Gets the settings from the <c>#SYSTEM</c> file. Empty if the file has none.
        /// </summary>
        public ChmSystemInfo SystemInfo { get; }

        /// <summary>
        /// Gets the title of the help file.
        /// </summary>
        public string? Title => SystemInfo.Title;

        /// <summary>
        /// Gets the path of the page shown first, with a leading slash.
        /// </summary>
        public string? DefaultTopic => SystemInfo.DefaultTopic is { Length: > 0 } topic ? NormalizePath(topic) : null;

        /// <summary>
        /// Opens a CHM file.
        /// </summary>
        /// <param name="stream">A seekable stream positioned anywhere; the file is read from offset 0.</param>
        /// <param name="leaveOpen">Whether to leave <paramref name="stream"/> open when the <see cref="ChmFile"/> is disposed.</param>
        /// <returns>The opened file.</returns>
        /// <exception cref="ArgumentException"><paramref name="stream"/> cannot seek.</exception>
        /// <exception cref="InvalidDataException">The stream is not a CHM file.</exception>
        public static ChmFile Open(Stream stream, bool leaveOpen = false) {
            if (!stream.CanSeek || !stream.CanRead) {
                throw new ArgumentException("The stream must be readable and seekable.", nameof(stream));
            }

            byte[] header = ReadAt(stream, 0, ChmFormat.ItsfHeaderLengthV3, allowShort: true);
            if ((header.Length < ChmFormat.ItsfHeaderLengthV2) || (Encoding.ASCII.GetString(header, 0, 4) != "ITSF")) {
                throw new InvalidDataException("The file is not a CHM (ITSF) file.");
            }
            int version = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4));
            int lcid = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(20));
            long directoryOffset = BinaryPrimitives.ReadInt64LittleEndian(header.AsSpan(72));
            long directoryLength = BinaryPrimitives.ReadInt64LittleEndian(header.AsSpan(80));
            long contentOffset = (version >= 3) && (header.Length >= ChmFormat.ItsfHeaderLengthV3)
                ? BinaryPrimitives.ReadInt64LittleEndian(header.AsSpan(88))
                : directoryOffset + directoryLength;

            byte[] itsp = ReadAt(stream, directoryOffset, ChmFormat.ItspHeaderLength);
            if (Encoding.ASCII.GetString(itsp, 0, 4) != "ITSP") {
                throw new InvalidDataException("The CHM directory header is missing.");
            }
            int itspLength = BinaryPrimitives.ReadInt32LittleEndian(itsp.AsSpan(8));
            int chunkSize = BinaryPrimitives.ReadInt32LittleEndian(itsp.AsSpan(16));
            int chunkCount = BinaryPrimitives.ReadInt32LittleEndian(itsp.AsSpan(44));
            if ((chunkSize < 0x20) || (chunkSize > (1 << 20)) || (chunkCount < 0) || ((long)chunkCount * chunkSize > stream.Length)) {
                throw new InvalidDataException("The CHM directory header is invalid.");
            }

            List<ChmDirectoryEntry> entries = new();
            for (int i = 0; i < chunkCount; i++) {
                byte[] chunk = ReadAt(stream, directoryOffset + itspLength + ((long)i * chunkSize), chunkSize);
                if ((chunk[0] == (byte)'P') && (chunk[1] == (byte)'M') && (chunk[2] == (byte)'G') && (chunk[3] == (byte)'L')) {
                    ReadListingChunk(chunk, entries);
                }
            }

            return new ChmFile(stream, leaveOpen, version, lcid, entries, contentOffset);
        }

        static void ReadListingChunk(byte[] chunk, List<ChmDirectoryEntry> entries) {
            int freeSpace = BinaryPrimitives.ReadInt32LittleEndian(chunk.AsSpan(4));
            int limit = chunk.Length - freeSpace;
            if ((limit < ChmFormat.PmglHeaderLength) || (limit > chunk.Length)) {
                limit = chunk.Length - 2;
            }
            int position = ChmFormat.PmglHeaderLength;
            while (position < limit) {
                int nameLength = (int)ChmFormat.ReadEncInt(chunk, ref position);
                if ((nameLength <= 0) || ((position + nameLength) > chunk.Length)) {
                    break;
                }
                string name = Encoding.UTF8.GetString(chunk, position, nameLength);
                position += nameLength;
                int section = (int)ChmFormat.ReadEncInt(chunk, ref position);
                long offset = ChmFormat.ReadEncInt(chunk, ref position);
                long length = ChmFormat.ReadEncInt(chunk, ref position);
                entries.Add(new ChmDirectoryEntry(name, section, offset, length));
            }
        }

        /// <summary>
        /// Normalizes a path to the form used by the directory: forward slashes and a leading slash.
        /// <c>::</c> storage paths are kept as they are.
        /// </summary>
        /// <param name="path">The path.</param>
        /// <returns>The normalized path.</returns>
        public static string NormalizePath(string path) {
            path = path.Replace('\\', '/');
            if (path.StartsWith("::", StringComparison.Ordinal) || path.StartsWith("/", StringComparison.Ordinal)) {
                return path;
            }
            return "/" + path;
        }

        /// <summary>
        /// Finds an entry by path. The search is case-insensitive, as in HTML Help.
        /// </summary>
        /// <param name="path">The path, with or without a leading slash.</param>
        /// <param name="entry">The entry, if found.</param>
        /// <returns>Whether the entry exists.</returns>
        public bool TryGetEntry(string path, [NotNullWhen(true)] out ChmDirectoryEntry? entry) =>
            entriesByName.TryGetValue(NormalizePath(path), out entry);

        /// <summary>
        /// Gets whether a file exists.
        /// </summary>
        /// <param name="path">The path, with or without a leading slash.</param>
        /// <returns>Whether the file exists.</returns>
        public bool Contains(string path) => TryGetEntry(path, out ChmDirectoryEntry? entry) && !entry.IsDirectory;

        /// <summary>
        /// Reads a whole file.
        /// </summary>
        /// <param name="path">The path, with or without a leading slash.</param>
        /// <returns>The file contents.</returns>
        /// <exception cref="FileNotFoundException">There is no such file.</exception>
        public byte[] ReadAllBytes(string path) {
            if (!TryGetEntry(path, out ChmDirectoryEntry? entry)) {
                throw new FileNotFoundException($"'{path}' does not exist in the help file.", path);
            }
            return ReadAllBytes(entry);
        }

        /// <summary>
        /// Reads a whole file.
        /// </summary>
        /// <param name="entry">The directory entry.</param>
        /// <returns>The file contents.</returns>
        /// <exception cref="InvalidDataException">The entry is too large or lies in an unknown section.</exception>
        public byte[] ReadAllBytes(ChmDirectoryEntry entry) {
            if (entry.Length == 0) {
                return Array.Empty<byte>();
            }
            if (entry.Length > int.MaxValue) {
                throw new InvalidDataException($"'{entry.Name}' is too large.");
            }
            lock (streamLock) {
                if (entry.Section == 0) {
                    return ReadAt(stream, contentSection0Offset + entry.Offset, (int)entry.Length);
                }
                if (entry.Section == 1) {
                    return GetLzxSection().Read(entry.Offset, (int)entry.Length);
                }
            }
            throw new InvalidDataException($"'{entry.Name}' is stored in unknown content section {entry.Section}.");
        }

        /// <summary>
        /// Opens a file as a read-only stream.
        /// </summary>
        /// <param name="path">The path, with or without a leading slash.</param>
        /// <returns>A stream over the file contents.</returns>
        public Stream OpenRead(string path) => new MemoryStream(ReadAllBytes(path), writable: false);

        /// <summary>
        /// Reads a text file, honoring a byte order mark and otherwise using the file's ANSI encoding.
        /// </summary>
        /// <param name="path">The path, with or without a leading slash.</param>
        /// <returns>The text.</returns>
        public string ReadAllText(string path) => HelpText.Decode(ReadAllBytes(path), Encoding);

        /// <summary>
        /// Gets the path of the table of contents (<c>.hhc</c>) file, if there is one.
        /// </summary>
        /// <returns>The path, or <see langword="null"/>.</returns>
        public string? FindContentsFile() => FindSitemapFile(SystemInfo.ContentsFile, ".hhc");

        /// <summary>
        /// Gets the path of the index (<c>.hhk</c>) file, if there is one.
        /// </summary>
        /// <returns>The path, or <see langword="null"/>.</returns>
        public string? FindIndexFile() => FindSitemapFile(SystemInfo.IndexFile, ".hhk");

        /// <summary>
        /// Reads the table of contents.
        /// </summary>
        /// <returns>The table of contents, or <see langword="null"/> if the file has none.</returns>
        public ChmSitemapDocument? ReadTableOfContents() {
            string? path = FindContentsFile();
            return path == null ? null : ChmSitemapReader.Parse(ReadAllText(path));
        }

        /// <summary>
        /// Reads the keyword index.
        /// </summary>
        /// <returns>The index, or <see langword="null"/> if the file has none.</returns>
        public ChmSitemapDocument? ReadIndex() {
            string? path = FindIndexFile();
            return path == null ? null : ChmSitemapReader.Parse(ReadAllText(path));
        }

        string? FindSitemapFile(string? declared, string extension) {
            if (!string.IsNullOrEmpty(declared) && Contains(declared)) {
                return NormalizePath(declared);
            }
            ChmDirectoryEntry? found = Entries.FirstOrDefault(e => !e.IsDirectory && e.Name.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
            return found?.Name;
        }

        ChmLzxSection GetLzxSection() {
            if (!lzxSectionLoaded) {
                lzxSectionLoaded = true;
                if (TryGetEntry(ChmFormat.ControlDataPath, out ChmDirectoryEntry? control)
                    && TryGetEntry(ChmFormat.ResetTablePath, out ChmDirectoryEntry? resetTable)
                    && TryGetEntry(ChmFormat.ContentPath, out ChmDirectoryEntry? content)) {
                    long contentStart = contentSection0Offset + content.Offset;
                    lzxSection = ChmLzxSection.Open(
                        ReadAt(stream, contentSection0Offset + control.Offset, (int)control.Length),
                        ReadAt(stream, contentSection0Offset + resetTable.Offset, (int)resetTable.Length),
                        content.Length,
                        (offset, count) => ReadAt(stream, contentStart + offset, (int)Math.Min(count, content.Length - offset)));
                }
            }
            return lzxSection ?? throw new InvalidDataException("The CHM file has no MSCompressed section.");
        }

        static byte[] ReadAt(Stream stream, long offset, int count, bool allowShort = false) {
            if ((offset < 0) || (count < 0) || (offset > stream.Length)) {
                throw new InvalidDataException("A CHM structure lies outside the file.");
            }
            stream.Position = offset;
            byte[] buffer = new byte[count];
            int read = 0;
            while (read < count) {
                int n = stream.Read(buffer, read, count - read);
                if (n == 0) {
                    break;
                }
                read += n;
            }
            if (read < count) {
                if (!allowShort) {
                    throw new InvalidDataException("The CHM file is truncated.");
                }
                Array.Resize(ref buffer, read);
            }
            return buffer;
        }

        public void Dispose() {
            if (!leaveOpen) {
                stream.Dispose();
            }
        }
    }
}
