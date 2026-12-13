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
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace RuntimeSpy.Extensions.HelpViewer.Core.Hlp {
    /// <summary>
    /// The B+ trees that WinHelp uses for its directory, context map, titles and keywords.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A tree is a 38-byte header followed by fixed-size pages. Leaf pages are chained from left to right;
    /// an index page stores its leftmost child in the header, then one key and child page per further child.
    /// </para>
    /// </remarks>
    static class HlpBTree {
        public const ushort Magic = 0x293B;
        public const int HeaderLength = 38;
        const int LeafHeaderLength = 8;
        const int IndexHeaderLength = 6;

        /// <summary>
        /// Visits every leaf entry in key order.
        /// </summary>
        /// <param name="tree">The tree file.</param>
        /// <param name="readEntry">Reads one entry at a position and returns the position after it.</param>
        /// <exception cref="InvalidDataException">The data is not a valid B+ tree.</exception>
        public static void ReadLeaves(byte[] tree, Func<byte[], int, int> readEntry) {
            if ((tree.Length < HeaderLength) || (HlpData.ReadUInt16(tree, 0) != Magic)) {
                throw new InvalidDataException("A WinHelp B+ tree has an invalid header.");
            }
            int pageSize = HlpData.ReadUInt16(tree, 4);
            int rootPage = HlpData.ReadInt16(tree, 26);
            int totalPages = HlpData.ReadInt16(tree, 30);
            int levels = HlpData.ReadInt16(tree, 32);
            if ((pageSize < 16) || (totalPages <= 0) || (levels <= 0)) {
                return;
            }

            int page = rootPage;
            for (int level = 1; level < levels; level++) {
                page = HlpData.ReadInt16(tree, PageOffset(page, pageSize) + 4);
            }

            int visited = 0;
            while ((page >= 0) && (visited++ < totalPages)) {
                int pageStart = PageOffset(page, pageSize);
                HlpData.Check(tree, pageStart, LeafHeaderLength);
                int count = HlpData.ReadInt16(tree, pageStart + 2);
                int next = HlpData.ReadInt16(tree, pageStart + 6);
                int position = pageStart + LeafHeaderLength;
                for (int i = 0; i < count; i++) {
                    position = readEntry(tree, position);
                }
                page = next;
            }
        }

        static int PageOffset(int page, int pageSize) => HeaderLength + (page * pageSize);

        /// <summary>
        /// Builds a tree from entries already sorted by key.
        /// </summary>
        /// <param name="entries">The key of each entry (as stored in index pages) and its full leaf record.</param>
        /// <param name="pageSize">The page size, such as 1024 or 2048.</param>
        /// <param name="structure">The structure string describing the record layout, such as <c>z4</c>.</param>
        /// <param name="isDirectory">Whether this is the file system directory.</param>
        /// <returns>The tree file.</returns>
        /// <exception cref="ArgumentException">A record does not fit in a page.</exception>
        public static byte[] Build(IReadOnlyList<(byte[] Key, byte[] Record)> entries, int pageSize, string structure, bool isDirectory) {
            List<byte[]> pages = new();
            List<(byte[] FirstKey, int Page)> level = new();

            // Leaves.
            int index = 0;
            do {
                byte[] page = new byte[pageSize];
                int used = LeafHeaderLength;
                int count = 0;
                int first = index;
                while ((index < entries.Count) && ((used + entries[index].Record.Length) <= pageSize)) {
                    entries[index].Record.CopyTo(page, used);
                    used += entries[index].Record.Length;
                    count++;
                    index++;
                }
                if ((count == 0) && (index < entries.Count)) {
                    throw new ArgumentException("A B+ tree record is larger than a page.", nameof(entries));
                }
                Write16(page, 0, pageSize - used);
                Write16(page, 2, count);
                level.Add((first < entries.Count ? entries[first].Key : Array.Empty<byte>(), pages.Count));
                pages.Add(page);
            } while (index < entries.Count);

            for (int i = 0; i < pages.Count; i++) {
                Write16(pages[i], 4, i - 1);
                Write16(pages[i], 6, i + 1 < pages.Count ? i + 1 : -1);
            }

            int levels = 1;
            while (level.Count > 1) {
                List<(byte[] FirstKey, int Page)> next = new();
                int position = 0;
                while (position < level.Count) {
                    byte[] page = new byte[pageSize];
                    int first = position;
                    Write16(page, 4, level[position].Page);
                    position++;
                    int used = IndexHeaderLength;
                    int count = 0;
                    while ((position < level.Count) && ((used + level[position].FirstKey.Length + 2) <= pageSize)) {
                        level[position].FirstKey.CopyTo(page, used);
                        used += level[position].FirstKey.Length;
                        Write16(page, used, level[position].Page);
                        used += 2;
                        count++;
                        position++;
                    }
                    Write16(page, 0, pageSize - used);
                    Write16(page, 2, count);
                    next.Add((level[first].FirstKey, pages.Count));
                    pages.Add(page);
                }
                level = next;
                levels++;
            }

            byte[] tree = new byte[HeaderLength + (pages.Count * pageSize)];
            Write16(tree, 0, Magic);
            Write16(tree, 2, 0x0002 | (isDirectory ? 0x0400 : 0));
            Write16(tree, 4, pageSize);
            Encoding.ASCII.GetBytes(structure).CopyTo(tree, 6);
            Write16(tree, 22, 0);
            Write16(tree, 24, 0);
            Write16(tree, 26, level[0].Page);
            Write16(tree, 28, -1);
            Write16(tree, 30, pages.Count);
            Write16(tree, 32, levels);
            tree[34] = (byte)entries.Count;
            tree[35] = (byte)(entries.Count >> 8);
            tree[36] = (byte)(entries.Count >> 16);
            tree[37] = (byte)(entries.Count >> 24);
            for (int i = 0; i < pages.Count; i++) {
                pages[i].CopyTo(tree, HeaderLength + (i * pageSize));
            }
            return tree;
        }

        static void Write16(byte[] buffer, int position, int value) {
            buffer[position] = (byte)value;
            buffer[position + 1] = (byte)(value >> 8);
        }
    }
}
