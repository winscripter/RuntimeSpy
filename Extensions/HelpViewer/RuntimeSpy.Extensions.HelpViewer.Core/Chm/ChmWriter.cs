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

using RuntimeSpy.Extensions.HelpViewer.Core.Chm.Lzx;
using RuntimeSpy.Extensions.HelpViewer.Core.Chm.Sitemap;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace RuntimeSpy.Extensions.HelpViewer.Core.Chm {
    /// <summary>
    /// Builds a Compiled HTML Help (<c>.chm</c>) file from pages, images and a table of contents.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Files are LZX compressed in content section 1 unless added with <c>compress: false</c>. The writer
    /// produces the <c>#SYSTEM</c> settings, the sitemap files and the <c>::DataSpace</c> storage; it does
    /// not produce a full-text search index or the binary table of contents, which HTML Help treats as optional.
    /// </para>
    /// </remarks>
    public sealed class ChmWriter {
        readonly Dictionary<string, (byte[] Data, bool Compress)> files = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Gets or sets the locale. It also selects the ANSI encoding of the metadata and sitemaps.
        /// </summary>
        public int Lcid { get; set; } = 0x0409;

        /// <summary>
        /// Gets or sets the title shown in the viewer's caption.
        /// </summary>
        public string? Title { get; set; }

        /// <summary>
        /// Gets or sets the page shown first, such as <c>index.htm</c>.
        /// </summary>
        public string? DefaultTopic { get; set; }

        /// <summary>
        /// Gets or sets the table of contents. It is stored as <see cref="ContentsFileName"/>.
        /// </summary>
        public ChmSitemapDocument? TableOfContents { get; set; }

        /// <summary>
        /// Gets or sets the keyword index. It is stored as <see cref="IndexFileName"/>.
        /// </summary>
        public ChmSitemapDocument? Index { get; set; }

        public string ContentsFileName { get; set; } = "Table of Contents.hhc";

        public string IndexFileName { get; set; } = "Index.hhk";

        /// <summary>
        /// Gets or sets the base name the file is compiled as, which HTML Help uses to resolve links between help files.
        /// </summary>
        public string? CompiledFileName { get; set; }

        /// <summary>
        /// Gets or sets the base-2 logarithm of the LZX window, between 15 and 21.
        /// </summary>
        public int WindowBits { get; set; } = 16;

        /// <summary>
        /// Gets or sets how many 32 KiB frames lie between LZX resets. Readers decompress from the last reset,
        /// so smaller values make random access cheaper at some cost in compression.
        /// </summary>
        public int ResetIntervalFrames { get; set; } = 2;

        /// <summary>
        /// Gets the paths of the files added so far.
        /// </summary>
        public IReadOnlyCollection<string> Files => files.Keys;

        /// <summary>
        /// Gets the encoding of the metadata and sitemaps, derived from <see cref="Lcid"/>.
        /// </summary>
        public Encoding Encoding => HelpEncodings.GetAnsiEncoding(ChmFormat.GetAnsiCodePage(Lcid));

        /// <summary>
        /// Adds or replaces a file.
        /// </summary>
        /// <param name="path">The path, such as <c>html/intro.htm</c>.</param>
        /// <param name="data">The contents.</param>
        /// <param name="compress">Whether to LZX compress the file.</param>
        /// <exception cref="ArgumentException"><paramref name="path"/> is empty, a folder, or reserved.</exception>
        public void AddFile(string path, byte[] data, bool compress = true) {
            string normalized = ChmFile.NormalizePath(path);
            if ((normalized.Length < 2) || normalized.EndsWith("/", StringComparison.Ordinal) || normalized.StartsWith("::", StringComparison.Ordinal)) {
                throw new ArgumentException($"'{path}' is not a valid file path.", nameof(path));
            }
            files[normalized] = (data, compress);
        }

        /// <summary>
        /// Adds or replaces a text file, encoded as UTF-8 with no byte order mark.
        /// </summary>
        /// <param name="path">The path, such as <c>html/intro.htm</c>.</param>
        /// <param name="text">The contents.</param>
        public void AddTextFile(string path, string text) => AddFile(path, new UTF8Encoding(false).GetBytes(text));

        /// <summary>
        /// Removes a file.
        /// </summary>
        /// <param name="path">The path.</param>
        /// <returns>Whether the file existed.</returns>
        public bool RemoveFile(string path) => files.Remove(ChmFile.NormalizePath(path));

        /// <summary>
        /// Writes the CHM file.
        /// </summary>
        /// <param name="output">The destination stream.</param>
        public void Save(Stream output) {
            Encoding encoding = Encoding;
            Dictionary<string, (byte[] Data, bool Compress)> all = new(files, StringComparer.OrdinalIgnoreCase);
            if (TableOfContents != null) {
                all[ChmFile.NormalizePath(ContentsFileName)] = (encoding.GetBytes(ChmSitemapWriter.Write(TableOfContents)), true);
            }
            if (Index != null) {
                all[ChmFile.NormalizePath(IndexFileName)] = (encoding.GetBytes(ChmSitemapWriter.Write(Index)), true);
            }
            all[ChmFormat.SystemPath] = (BuildSystemFile(encoding, all), false);

            // Content section 1: the compressed files, back to back.
            List<ChmDirectoryEntry> entries = new();
            MemoryStream section1 = new();
            foreach (KeyValuePair<string, (byte[] Data, bool Compress)> file in all.Where(f => f.Value.Compress).OrderBy(f => f.Key, ChmNameComparer.Instance)) {
                entries.Add(new ChmDirectoryEntry(file.Key, 1, section1.Length, file.Value.Data.Length));
                section1.Write(file.Value.Data);
            }
            byte[] uncompressed = section1.ToArray();
            LzxCompressedData compressed = LzxEncoder.Compress(uncompressed, WindowBits, ResetIntervalFrames);

            // Content section 0: uncompressed files and the storage that describes section 1.
            List<(string Name, byte[] Data)> section0Files = new();
            foreach (KeyValuePair<string, (byte[] Data, bool Compress)> file in all.Where(f => !f.Value.Compress)) {
                section0Files.Add((file.Key, file.Value.Data));
            }
            section0Files.Add((ChmFormat.ContentPath, compressed.Data));
            section0Files.Add((ChmFormat.ControlDataPath, BuildControlData()));
            section0Files.Add((ChmFormat.SpanInfoPath, BuildSpanInfo(uncompressed.Length)));
            section0Files.Add((ChmFormat.ResetTablePath, BuildResetTable(uncompressed.Length, compressed)));
            section0Files.Add((ChmFormat.TransformListPath, Encoding.Unicode.GetBytes(ChmFormat.LzxTransformGuid)));
            section0Files.Add((ChmFormat.NameListPath, BuildNameList()));

            MemoryStream section0 = new();
            foreach ((string name, byte[] data) in section0Files.OrderBy(f => f.Name, ChmNameComparer.Instance)) {
                entries.Add(new ChmDirectoryEntry(name, 0, section0.Length, data.Length));
                section0.Write(data);
            }

            AddFolderEntries(entries);
            entries.Sort((a, b) => ChmNameComparer.Instance.Compare(a.Name, b.Name));
            byte[] directory = BuildDirectory(entries, out int chunkCount, out int listingCount, out int indexDepth, out int indexRoot);

            long directoryOffset = ChmFormat.ItsfHeaderLengthV3 + ChmFormat.HeaderSection0Length;
            long directoryLength = ChmFormat.ItspHeaderLength + directory.Length;
            long contentOffset = directoryOffset + directoryLength;
            long totalLength = contentOffset + section0.Length;

            byte[] header = new byte[ChmFormat.ItsfHeaderLengthV3];
            Encoding.ASCII.GetBytes("ITSF").CopyTo(header, 0);
            BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(4), 3);
            BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(8), ChmFormat.ItsfHeaderLengthV3);
            BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(12), 1);
            BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(16), (uint)DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(20), Lcid);
            ChmFormat.ItsfGuid1.TryWriteBytes(header.AsSpan(24));
            ChmFormat.ItsfGuid2.TryWriteBytes(header.AsSpan(40));
            BinaryPrimitives.WriteInt64LittleEndian(header.AsSpan(56), ChmFormat.ItsfHeaderLengthV3);
            BinaryPrimitives.WriteInt64LittleEndian(header.AsSpan(64), ChmFormat.HeaderSection0Length);
            BinaryPrimitives.WriteInt64LittleEndian(header.AsSpan(72), directoryOffset);
            BinaryPrimitives.WriteInt64LittleEndian(header.AsSpan(80), directoryLength);
            BinaryPrimitives.WriteInt64LittleEndian(header.AsSpan(88), contentOffset);

            byte[] headerSection0 = new byte[ChmFormat.HeaderSection0Length];
            BinaryPrimitives.WriteInt32LittleEndian(headerSection0, 0x01FE);
            BinaryPrimitives.WriteInt64LittleEndian(headerSection0.AsSpan(8), totalLength);

            byte[] itsp = new byte[ChmFormat.ItspHeaderLength];
            Encoding.ASCII.GetBytes("ITSP").CopyTo(itsp, 0);
            BinaryPrimitives.WriteInt32LittleEndian(itsp.AsSpan(4), 1);
            BinaryPrimitives.WriteInt32LittleEndian(itsp.AsSpan(8), ChmFormat.ItspHeaderLength);
            BinaryPrimitives.WriteInt32LittleEndian(itsp.AsSpan(12), 0x0A);
            BinaryPrimitives.WriteInt32LittleEndian(itsp.AsSpan(16), ChmFormat.DirectoryChunkSize);
            BinaryPrimitives.WriteInt32LittleEndian(itsp.AsSpan(20), ChmFormat.QuickRefDensity);
            BinaryPrimitives.WriteInt32LittleEndian(itsp.AsSpan(24), indexDepth);
            BinaryPrimitives.WriteInt32LittleEndian(itsp.AsSpan(28), indexRoot);
            BinaryPrimitives.WriteInt32LittleEndian(itsp.AsSpan(32), 0);
            BinaryPrimitives.WriteInt32LittleEndian(itsp.AsSpan(36), listingCount - 1);
            BinaryPrimitives.WriteInt32LittleEndian(itsp.AsSpan(40), -1);
            BinaryPrimitives.WriteInt32LittleEndian(itsp.AsSpan(44), chunkCount);
            BinaryPrimitives.WriteInt32LittleEndian(itsp.AsSpan(48), Lcid);
            ChmFormat.ItspGuid.TryWriteBytes(itsp.AsSpan(52));
            BinaryPrimitives.WriteInt32LittleEndian(itsp.AsSpan(68), ChmFormat.ItspHeaderLength);
            BinaryPrimitives.WriteInt32LittleEndian(itsp.AsSpan(72), -1);
            BinaryPrimitives.WriteInt32LittleEndian(itsp.AsSpan(76), -1);
            BinaryPrimitives.WriteInt32LittleEndian(itsp.AsSpan(80), -1);

            output.Write(header);
            output.Write(headerSection0);
            output.Write(itsp);
            output.Write(directory);
            section0.Position = 0;
            section0.CopyTo(output);
        }

        byte[] BuildSystemFile(Encoding encoding, Dictionary<string, (byte[] Data, bool Compress)> all) {
            ChmSystemInfo system = new() { Version = 3, Encoding = encoding };
            system.SetLocale(Lcid, fullTextSearch: false);
            system.CompilerVersion = "RuntimeSpy Help Viewer 1.0";
            if ((TableOfContents != null) || all.ContainsKey(ChmFile.NormalizePath(ContentsFileName))) {
                system.ContentsFile = ContentsFileName.TrimStart('/');
            }
            if ((Index != null) || all.ContainsKey(ChmFile.NormalizePath(IndexFileName))) {
                system.IndexFile = IndexFileName.TrimStart('/');
            }
            if (DefaultTopic != null) {
                system.DefaultTopic = DefaultTopic.TrimStart('/');
            }
            if (Title != null) {
                system.Title = Title;
            }
            if (CompiledFileName != null) {
                system.CompiledFile = CompiledFileName;
            }
            return system.ToArray();
        }

        byte[] BuildControlData() {
            byte[] data = new byte[28];
            BinaryPrimitives.WriteInt32LittleEndian(data, 6);
            Encoding.ASCII.GetBytes("LZXC").CopyTo(data, 4);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(8), 2);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(12), ResetIntervalFrames);
            int windowUnits = Math.Max(1, (1 << WindowBits) / LzxConstants.FrameSize);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(16), windowUnits);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(20), windowUnits);
            return data;
        }

        static byte[] BuildSpanInfo(long uncompressedLength) {
            byte[] data = new byte[8];
            BinaryPrimitives.WriteInt64LittleEndian(data, uncompressedLength);
            return data;
        }

        static byte[] BuildResetTable(long uncompressedLength, LzxCompressedData compressed) {
            byte[] data = new byte[0x28 + (compressed.FrameOffsets.Length * 8)];
            BinaryPrimitives.WriteInt32LittleEndian(data, 2);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(4), compressed.FrameOffsets.Length);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(8), 8);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(12), 0x28);
            BinaryPrimitives.WriteInt64LittleEndian(data.AsSpan(16), uncompressedLength);
            BinaryPrimitives.WriteInt64LittleEndian(data.AsSpan(24), compressed.Data.Length);
            BinaryPrimitives.WriteInt64LittleEndian(data.AsSpan(32), LzxConstants.FrameSize);
            for (int i = 0; i < compressed.FrameOffsets.Length; i++) {
                BinaryPrimitives.WriteInt64LittleEndian(data.AsSpan(0x28 + (i * 8)), compressed.FrameOffsets[i]);
            }
            return data;
        }

        static byte[] BuildNameList() {
            string[] names = { "Uncompressed", "MSCompressed" };
            int words = 2 + names.Sum(n => n.Length + 2);
            byte[] data = new byte[words * 2];
            BinaryPrimitives.WriteUInt16LittleEndian(data, (ushort)words);
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(2), (ushort)names.Length);
            int position = 4;
            foreach (string name in names) {
                BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(position), (ushort)name.Length);
                position += 2;
                Encoding.Unicode.GetBytes(name).CopyTo(data, position);
                position += (name.Length * 2) + 2;
            }
            return data;
        }

        static void AddFolderEntries(List<ChmDirectoryEntry> entries) {
            HashSet<string> folders = new(StringComparer.OrdinalIgnoreCase) { "/" };
            foreach (ChmDirectoryEntry entry in entries) {
                if (!entry.Name.StartsWith("/", StringComparison.Ordinal)) {
                    continue;
                }
                for (int slash = entry.Name.IndexOf('/', 1); slash > 0; slash = entry.Name.IndexOf('/', slash + 1)) {
                    folders.Add(entry.Name.Substring(0, slash + 1));
                }
            }
            string transform = "::DataSpace/Storage/MSCompressed/Transform/" + ChmFormat.LzxTransformGuid + "/";
            folders.Add(transform);
            folders.Add(transform + "InstanceData/");
            foreach (string folder in folders) {
                entries.Add(new ChmDirectoryEntry(folder, 0, 0, 0));
            }
        }

        static byte[] BuildDirectory(List<ChmDirectoryEntry> entries, out int chunkCount, out int listingCount, out int indexDepth, out int indexRoot) {
            List<byte[]> chunks = new();
            List<(string FirstName, int Chunk)> level = new();

            // Listing chunks.
            List<byte[]> serialized = entries.Select(SerializeListingEntry).ToList();
            int index = 0;
            do {
                int start = index;
                int used = 0;
                while ((index < serialized.Count) && Fits(ChmFormat.PmglHeaderLength, used + serialized[index].Length, index - start + 1)) {
                    used += serialized[index].Length;
                    index++;
                }
                if ((index == start) && (index < serialized.Count)) {
                    throw new InvalidDataException($"The path '{entries[index].Name}' is too long for a CHM directory.");
                }
                level.Add((start < entries.Count ? entries[start].Name : string.Empty, chunks.Count));
                chunks.Add(BuildChunk("PMGL", ChmFormat.PmglHeaderLength, serialized.GetRange(start, index - start)));
            } while (index < serialized.Count);

            listingCount = chunks.Count;
            for (int i = 0; i < listingCount; i++) {
                BinaryPrimitives.WriteInt32LittleEndian(chunks[i].AsSpan(12), i - 1);
                BinaryPrimitives.WriteInt32LittleEndian(chunks[i].AsSpan(16), i + 1 < listingCount ? i + 1 : -1);
            }

            // Index chunks, one level at a time, until a single root remains.
            indexDepth = 1;
            indexRoot = -1;
            while (level.Count > 1) {
                List<(string FirstName, int Chunk)> next = new();
                int position = 0;
                while (position < level.Count) {
                    int start = position;
                    int used = 0;
                    List<byte[]> items = new();
                    while (position < level.Count) {
                        byte[] item = SerializeIndexEntry(level[position].FirstName, level[position].Chunk);
                        if (!Fits(ChmFormat.PmgiHeaderLength, used + item.Length, items.Count + 1)) {
                            break;
                        }
                        items.Add(item);
                        used += item.Length;
                        position++;
                    }
                    next.Add((level[start].FirstName, chunks.Count));
                    chunks.Add(BuildChunk("PMGI", ChmFormat.PmgiHeaderLength, items));
                }
                level = next;
                indexDepth++;
                indexRoot = level[0].Chunk;
            }

            chunkCount = chunks.Count;
            byte[] directory = new byte[chunks.Count * ChmFormat.DirectoryChunkSize];
            for (int i = 0; i < chunks.Count; i++) {
                chunks[i].CopyTo(directory, i * ChmFormat.DirectoryChunkSize);
            }
            return directory;
        }

        static int QuickRefCount(int entryCount) => entryCount <= 1 ? 0 : (entryCount - 1) / (1 + (1 << ChmFormat.QuickRefDensity));

        static bool Fits(int headerLength, int entryBytes, int entryCount) =>
            (headerLength + entryBytes + 2 + (2 * QuickRefCount(entryCount))) <= ChmFormat.DirectoryChunkSize;

        static byte[] BuildChunk(string signature, int headerLength, List<byte[]> items) {
            byte[] chunk = new byte[ChmFormat.DirectoryChunkSize];
            Encoding.ASCII.GetBytes(signature).CopyTo(chunk, 0);
            int position = headerLength;
            int density = 1 + (1 << ChmFormat.QuickRefDensity);
            for (int i = 0; i < items.Count; i++) {
                if ((i > 0) && ((i % density) == 0)) {
                    int slot = i / density;
                    BinaryPrimitives.WriteUInt16LittleEndian(chunk.AsSpan(ChmFormat.DirectoryChunkSize - 2 - (2 * slot)), (ushort)(position - headerLength));
                }
                items[i].CopyTo(chunk, position);
                position += items[i].Length;
            }
            BinaryPrimitives.WriteUInt16LittleEndian(chunk.AsSpan(ChmFormat.DirectoryChunkSize - 2), (ushort)items.Count);
            BinaryPrimitives.WriteInt32LittleEndian(chunk.AsSpan(4), ChmFormat.DirectoryChunkSize - position);
            return chunk;
        }

        static byte[] SerializeListingEntry(ChmDirectoryEntry entry) {
            using (MemoryStream stream = new()) {
                byte[] name = Encoding.UTF8.GetBytes(entry.Name);
                ChmFormat.WriteEncInt(stream, name.Length);
                stream.Write(name);
                ChmFormat.WriteEncInt(stream, entry.Section);
                ChmFormat.WriteEncInt(stream, entry.Offset);
                ChmFormat.WriteEncInt(stream, entry.Length);
                return stream.ToArray();
            }
        }

        static byte[] SerializeIndexEntry(string firstName, int chunk) {
            using (MemoryStream stream = new()) {
                byte[] name = Encoding.UTF8.GetBytes(firstName);
                ChmFormat.WriteEncInt(stream, name.Length);
                stream.Write(name);
                ChmFormat.WriteEncInt(stream, chunk);
                return stream.ToArray();
            }
        }
    }
}
