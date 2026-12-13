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

using RuntimeSpy.Extensions.HelpViewer.Core.Chm;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Text;

namespace RuntimeSpy.Extensions.HelpViewer.Core.Hlp {
    /// <summary>
    /// Reads a WinHelp (<c>.hlp</c>) file: its internal file system, settings, fonts, topics,
    /// context map and keyword index.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The whole file is read into memory when it is loaded; WinHelp files are small. Bitmaps
    /// (<c>|bm</c> files) are listed but not decoded.
    /// </para>
    /// </remarks>
    public sealed class HlpFile {
        public const int Magic = 0x00035F3F;
        const int FileHeaderLength = 9;

        readonly byte[] data;
        readonly Dictionary<string, int> internalFiles;
        readonly Dictionary<int, int> topicsByContextHash = new();
        readonly List<(int Offset, int Index)> topicOffsets = new();

        HlpFile(byte[] data, Dictionary<string, int> internalFiles, Encoding? encoding) {
            this.data = data;
            this.internalFiles = internalFiles;

            SystemInfo = HlpSystemInfo.Parse(ReadInternalFile("|SYSTEM"));
            int codePage = SystemInfo.Charset is int charset ? HelpEncodings.GetCodePageFromCharset(charset)
                : SystemInfo.Lcid is int lcid ? ChmFormat.GetAnsiCodePage(lcid)
                : 1252;
            Encoding = encoding ?? HelpEncodings.GetAnsiEncoding(codePage);
            Title = SystemInfo.GetString(HlpSystemInfo.RecordTitle, Encoding) ?? string.Empty;
            Copyright = SystemInfo.GetString(HlpSystemInfo.RecordCopyright, Encoding);
            StartupMacros = SystemInfo.GetStrings(HlpSystemInfo.RecordConfig, Encoding);

            Fonts = TryReadFonts();
            HlpPhraseTable? phrases = TryLoadPhrases();
            if (TryReadInternalFile("|TOPIC", out byte[]? topicFile)) {
                HlpTopicParser parser = new(SystemInfo, Encoding, phrases, topicFile);
                Topics = parser.Parse();
                UnparsedRecordCount = parser.FallbackCount;
            } else {
                Topics = new List<HlpTopic>();
            }

            foreach (HlpTopic topic in Topics) {
                topicOffsets.Add((topic.TopicOffset, topic.Index));
            }
            topicOffsets.Sort((a, b) => a.Offset.CompareTo(b.Offset));

            ReadTitles();
            ReadContexts();
            Keywords = ReadKeywords();
            ResolveLinks();
        }

        /// <summary>
        /// Gets the settings from the <c>|SYSTEM</c> file.
        /// </summary>
        public HlpSystemInfo SystemInfo { get; }

        /// <summary>
        /// Gets the encoding of the text.
        /// </summary>
        public Encoding Encoding { get; }

        public string Title { get; }

        public string? Copyright { get; }

        /// <summary>
        /// Gets the macros that run when the file opens.
        /// </summary>
        public IReadOnlyList<string> StartupMacros { get; }

        public IReadOnlyList<HlpFont> Fonts { get; }

        public IReadOnlyList<HlpTopic> Topics { get; }

        /// <summary>
        /// Gets the keyword index, sorted as in the file.
        /// </summary>
        public IReadOnlyList<HlpKeyword> Keywords { get; }

        /// <summary>
        /// Gets the number of text records whose formatting could not be decoded; their plain text was kept.
        /// </summary>
        public int UnparsedRecordCount { get; }

        /// <summary>
        /// Gets the names of the internal files, such as <c>|SYSTEM</c>, <c>|TOPIC</c> and <c>|bm0</c>.
        /// </summary>
        public IReadOnlyCollection<string> InternalFileNames => internalFiles.Keys;

        /// <summary>
        /// Gets the contents topic: the one named in <c>|SYSTEM</c>, or else the first topic.
        /// </summary>
        public HlpTopic? ContentsTopic =>
            SystemInfo.ContentsOffset is int offset && FindTopicByOffset(offset) is HlpTopic topic
                ? topic
                : Topics.FirstOrDefault();

        /// <summary>
        /// Loads a WinHelp file.
        /// </summary>
        /// <param name="stream">The stream to read from its current position to its end.</param>
        /// <param name="encoding">The text encoding, or <see langword="null"/> to use the one the file declares.</param>
        /// <returns>The loaded file.</returns>
        /// <exception cref="InvalidDataException">The data is not a WinHelp file.</exception>
        public static HlpFile Load(Stream stream, Encoding? encoding = null) {
            byte[] data;
            using (MemoryStream buffer = new()) {
                stream.CopyTo(buffer);
                data = buffer.ToArray();
            }
            return Load(data, encoding);
        }

        /// <summary>
        /// Loads a WinHelp file.
        /// </summary>
        /// <param name="data">The file contents.</param>
        /// <param name="encoding">The text encoding, or <see langword="null"/> to use the one the file declares.</param>
        /// <returns>The loaded file.</returns>
        /// <exception cref="InvalidDataException">The data is not a WinHelp file.</exception>
        public static HlpFile Load(byte[] data, Encoding? encoding = null) {
            if ((data.Length < 16) || (HlpData.ReadInt32(data, 0) != Magic)) {
                throw new InvalidDataException("The file is not a WinHelp file.");
            }
            int directoryStart = HlpData.ReadInt32(data, 4);
            byte[] directory = ReadInternalFileAt(data, directoryStart);

            Dictionary<string, int> files = new(StringComparer.Ordinal);
            HlpBTree.ReadLeaves(directory, (tree, position) => {
                string name = HlpData.ReadString(tree, ref position, tree.Length, Encoding.Latin1);
                int offset = HlpData.ReadInt32(tree, ref position);
                files[name] = offset;
                return position;
            });
            return new HlpFile(data, files, encoding);
        }

        static byte[] ReadInternalFileAt(byte[] data, int offset) {
            HlpData.Check(data, offset, FileHeaderLength);
            int usedSpace = HlpData.ReadInt32(data, offset + 4);
            HlpData.Check(data, offset + FileHeaderLength, usedSpace);
            return data.AsSpan(offset + FileHeaderLength, usedSpace).ToArray();
        }

        /// <summary>
        /// Reads an internal file.
        /// </summary>
        /// <param name="name">The name, such as <c>|SYSTEM</c>.</param>
        /// <returns>The file contents.</returns>
        /// <exception cref="FileNotFoundException">There is no such file.</exception>
        public byte[] ReadInternalFile(string name) =>
            TryReadInternalFile(name, out byte[]? file) ? file : throw new FileNotFoundException($"The help file has no '{name}' file.", name);

        /// <summary>
        /// Reads an internal file if it exists.
        /// </summary>
        /// <param name="name">The name, such as <c>|SYSTEM</c>.</param>
        /// <param name="file">The file contents.</param>
        /// <returns>Whether the file exists.</returns>
        public bool TryReadInternalFile(string name, [NotNullWhen(true)] out byte[]? file) {
            if (internalFiles.TryGetValue(name, out int offset)) {
                file = ReadInternalFileAt(data, offset);
                return true;
            }
            file = null;
            return false;
        }

        /// <summary>
        /// Finds the topic that contains a topic offset.
        /// </summary>
        /// <param name="topicOffset">The topic offset.</param>
        /// <returns>The topic, or <see langword="null"/>.</returns>
        public HlpTopic? FindTopicByOffset(int topicOffset) {
            int low = 0;
            int high = topicOffsets.Count - 1;
            int found = -1;
            while (low <= high) {
                int middle = (low + high) / 2;
                if (topicOffsets[middle].Offset <= topicOffset) {
                    found = middle;
                    low = middle + 1;
                } else {
                    high = middle - 1;
                }
            }
            return found < 0 ? null : Topics[topicOffsets[found].Index];
        }

        /// <summary>
        /// Finds a topic by context string, such as <c>IDH_CONTENTS</c>.
        /// </summary>
        /// <param name="contextName">The context string.</param>
        /// <returns>The topic, or <see langword="null"/>.</returns>
        public HlpTopic? FindTopicByContext(string contextName) => FindTopicByContextHash(HlpContextHash.Compute(contextName));

        /// <summary>
        /// Finds a topic by the hash of its context string.
        /// </summary>
        /// <param name="hash">The hash.</param>
        /// <returns>The topic, or <see langword="null"/>.</returns>
        public HlpTopic? FindTopicByContextHash(int hash) =>
            topicsByContextHash.TryGetValue(hash, out int index) ? Topics[index] : null;

        List<HlpFont> TryReadFonts() {
            List<HlpFont> fonts = new();
            if (!TryReadInternalFile("|FONT", out byte[]? file) || (file.Length < 8)) {
                return fonts;
            }
            try {
                int faceCount = HlpData.ReadUInt16(file, 0);
                int descriptorCount = HlpData.ReadUInt16(file, 2);
                int facesOffset = HlpData.ReadUInt16(file, 4);
                int descriptorsOffset = HlpData.ReadUInt16(file, 6);
                int faceLength = faceCount > 0 ? (descriptorsOffset - facesOffset) / faceCount : 0;
                List<string> faces = new();
                for (int i = 0; i < faceCount; i++) {
                    int position = facesOffset + (i * faceLength);
                    faces.Add(HlpData.ReadString(file, ref position, facesOffset + ((i + 1) * faceLength), Encoding));
                }

                int descriptorsEnd = file.Length;
                if (facesOffset >= 12) {
                    int stylesOffset = HlpData.ReadUInt16(file, 10);
                    if (stylesOffset > descriptorsOffset) {
                        descriptorsEnd = stylesOffset;
                    }
                }
                int descriptorLength = descriptorCount > 0 ? (descriptorsEnd - descriptorsOffset) / descriptorCount : 0;
                for (int i = 0; i < descriptorCount; i++) {
                    int position = descriptorsOffset + (i * descriptorLength);
                    fonts.Add(descriptorLength >= 42 ? ReadNewFont(file, position, faces) : ReadOldFont(file, position, faces));
                }
            } catch (InvalidDataException) {
                // Fonts only affect rendering.
            }
            return fonts;
        }

        static HlpFont ReadOldFont(byte[] file, int position, List<string> faces) {
            int attributes = file[position];
            int face = HlpData.ReadInt16(file, position + 3);
            return new HlpFont {
                Bold = (attributes & 0x01) != 0,
                Italic = (attributes & 0x02) != 0,
                Underline = (attributes & 0x04) != 0,
                StrikeOut = (attributes & 0x08) != 0,
                SmallCaps = (attributes & 0x20) != 0,
                HalfPoints = file[position + 1],
                Family = file[position + 2],
                FaceName = (face >= 0) && (face < faces.Count) ? faces[face] : "Arial",
                Color = (file[position + 5] << 16) | (file[position + 6] << 8) | file[position + 7]
            };
        }

        static HlpFont ReadNewFont(byte[] file, int position, List<string> faces) {
            int face = HlpData.ReadInt16(file, position + 1);
            int height = Math.Abs(HlpData.ReadInt32(file, position + 14));
            int weight = HlpData.ReadInt16(file, position + 30);
            return new HlpFont {
                FaceName = (face >= 0) && (face < faces.Count) ? faces[face] : "Arial",
                Color = (file[position + 3] << 16) | (file[position + 4] << 8) | file[position + 5],
                HalfPoints = (height > 0) && (height < 400) ? height : 20,
                Bold = weight >= 600,
                Italic = file[position + 34] != 0,
                Underline = file[position + 35] != 0,
                StrikeOut = file[position + 36] != 0,
                SmallCaps = file[position + 38] != 0
            };
        }

        HlpPhraseTable? TryLoadPhrases() {
            try {
                if (TryReadInternalFile("|PhrIndex", out byte[]? index) && TryReadInternalFile("|PhrImage", out byte[]? image)) {
                    return HlpPhraseTable.LoadHall(index, image);
                }
                if (TryReadInternalFile("|Phrases", out byte[]? phrases)) {
                    return HlpPhraseTable.LoadClassic(phrases, SystemInfo.MinorVersion);
                }
            } catch (InvalidDataException) {
                // Without phrases, compressed text shows as gibberish but the file still opens.
            }
            return null;
        }

        void ReadTitles() {
            if (!TryReadInternalFile("|TTLBTREE", out byte[]? tree)) {
                return;
            }
            try {
                HlpBTree.ReadLeaves(tree, (file, position) => {
                    int offset = HlpData.ReadInt32(file, ref position);
                    string title = HlpData.ReadString(file, ref position, file.Length, Encoding);
                    HlpTopic? topic = FindTopicByOffset(offset);
                    if ((topic != null) && (topic.Title.Length == 0)) {
                        topic.Title = title;
                    }
                    return position;
                });
            } catch (InvalidDataException) {
                // Titles are a convenience.
            }
        }

        void ReadContexts() {
            if (!TryReadInternalFile("|CONTEXT", out byte[]? tree)) {
                return;
            }
            try {
                HlpBTree.ReadLeaves(tree, (file, position) => {
                    int hash = HlpData.ReadInt32(file, ref position);
                    int offset = HlpData.ReadInt32(file, ref position);
                    HlpTopic? topic = FindTopicByOffset(offset);
                    if (topic != null) {
                        topicsByContextHash[hash] = topic.Index;
                        topic.ContextHashes.Add(hash);
                    }
                    return position;
                });
            } catch (InvalidDataException) {
                // Links will stay unresolved.
            }
        }

        List<HlpKeyword> ReadKeywords() {
            List<HlpKeyword> keywords = new();
            if (!TryReadInternalFile("|KWBTREE", out byte[]? tree) || !TryReadInternalFile("|KWDATA", out byte[]? keywordData)) {
                return keywords;
            }
            try {
                HlpBTree.ReadLeaves(tree, (file, position) => {
                    string text = HlpData.ReadString(file, ref position, file.Length, Encoding);
                    int count = HlpData.ReadInt16(file, ref position);
                    int dataOffset = HlpData.ReadInt32(file, ref position);
                    HlpKeyword keyword = new(text);
                    for (int i = 0; i < count; i++) {
                        int at = dataOffset + (i * 4);
                        if ((at + 4) > keywordData.Length) {
                            break;
                        }
                        HlpTopic? topic = FindTopicByOffset(HlpData.ReadInt32(keywordData, at));
                        if ((topic != null) && !keyword.TopicIndexes.Contains(topic.Index)) {
                            keyword.TopicIndexes.Add(topic.Index);
                        }
                    }
                    keywords.Add(keyword);
                    return position;
                });
            } catch (InvalidDataException) {
                // Keep the keywords read so far.
            }
            return keywords;
        }

        void ResolveLinks() {
            foreach (HlpTopic topic in Topics) {
                foreach (HlpParagraph paragraph in topic.Paragraphs) {
                    foreach (HlpRun run in paragraph.Runs) {
                        HlpLink? link = run.Link;
                        if ((link == null) || (link.ExternalFile != null) || link.TargetTopicIndex.HasValue) {
                            continue;
                        }
                        HlpTopic? target = link.ContextHash is int hash ? FindTopicByContextHash(hash)
                            : link.TopicOffset is int offset ? FindTopicByOffset(offset)
                            : null;
                        link.TargetTopicIndex = target?.Index;
                    }
                }
            }
        }
    }
}
