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
using System.Linq;
using System.Text;

namespace RuntimeSpy.Extensions.HelpViewer.Core.Hlp {
    /// <summary>
    /// Builds a WinHelp 3.1 (<c>.hlp</c>) file with LZ77 compressed topics, fonts, a context map,
    /// a title index and a keyword index.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Topics are written from <see cref="HlpTopic"/>: title, context strings, keywords, entry macros and
    /// paragraphs of runs. A run can use any font of <see cref="Fonts"/> and can be a jump or popup to a
    /// context string, or a macro hotspot. Phrase compression and pictures are not written.
    /// </para>
    /// </remarks>
    public sealed class HlpWriter {
        const int BlockSize = 4096;
        const int BlockScale = 0x4000;
        const int BlockHeader = HlpTopicParser.TopicBlockHeaderLength;
        const int BlockCapacity = BlockScale - BlockHeader;
        const int TopicLinkHeaderLength = 21;

        public string Title { get; set; } = string.Empty;

        public string? Copyright { get; set; }

        /// <summary>
        /// Gets or sets the ANSI code page of the text.
        /// </summary>
        public int CodePage { get; set; } = 1252;

        /// <summary>
        /// Gets or sets the context string of the contents topic. The first topic is used when this is <see langword="null"/>.
        /// </summary>
        public string? ContentsContext { get; set; }

        /// <summary>
        /// Gets the macros that run when the file opens.
        /// </summary>
        public List<string> StartupMacros { get; } = new();

        /// <summary>
        /// Gets the font table that runs refer to by index. It starts with a body font, bold, italic,
        /// a heading font and a fixed-pitch font.
        /// </summary>
        public List<HlpFont> Fonts { get; } = new() {
            new HlpFont("Arial", 20),
            new HlpFont("Arial", 20, bold: true),
            new HlpFont("Arial", 20, italic: true),
            new HlpFont("Arial", 28, bold: true),
            new HlpFont("Courier New", 20) { Family = 1 }
        };

        public List<HlpTopic> Topics { get; } = new();

        sealed class Record {
            public int Type;
            public int TopicIndex;
            public byte[] LinkData1 = Array.Empty<byte>();
            public byte[] LinkData2 = Array.Empty<byte>();
            public int TopicLength;
            public int Start;
            public int Size => TopicLinkHeaderLength + LinkData1.Length + LinkData2.Length;
        }

        /// <summary>
        /// Writes the help file.
        /// </summary>
        /// <param name="output">The destination stream.</param>
        /// <exception cref="InvalidOperationException">There are no topics, two context strings share a hash, a link targets an unknown context string, a run uses an unknown font, or a paragraph holds more than 32767 bytes of text.</exception>
        public void Save(Stream output) {
            if (Topics.Count == 0) {
                throw new InvalidOperationException("A help file needs at least one topic.");
            }
            Encoding encoding = HelpEncodings.GetAnsiEncoding(CodePage);

            Dictionary<int, (string Name, int Topic)> contexts = new();
            for (int i = 0; i < Topics.Count; i++) {
                foreach (string name in Topics[i].ContextNames) {
                    int hash = HlpContextHash.Compute(name);
                    if (contexts.TryGetValue(hash, out (string Name, int Topic) existing) && !existing.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) {
                        throw new InvalidOperationException($"The context strings '{existing.Name}' and '{name}' have the same hash.");
                    }
                    contexts[hash] = (name, i);
                }
            }

            List<Record> records = BuildRecords(encoding, contexts);
            int linear = 0;
            foreach (Record record in records) {
                record.Start = linear;
                linear += record.Size;
            }

            // Positions inside the records depend on where blocks end, which depends on how well each
            // block compresses. Iterate until the block layout is stable; fall back to literal-only
            // compression, whose layout is known in advance, if it does not settle.
            List<int> blockStarts = new() { 0 };
            byte[] topicFile = Array.Empty<byte>();
            bool settled = false;
            for (int attempt = 0; (attempt < 12) && !settled; attempt++) {
                byte[] stream = Serialize(records, blockStarts);
                topicFile = CompressBlocks(stream, records, blockStarts, literalsOnly: false, out List<int> layout);
                settled = layout.SequenceEqual(blockStarts);
                blockStarts = layout;
            }
            if (!settled) {
                byte[] stream = Serialize(records, blockStarts);
                topicFile = CompressBlocks(stream, records, blockStarts, literalsOnly: true, out List<int> layout);
                blockStarts = layout;
                topicFile = CompressBlocks(Serialize(records, blockStarts), records, blockStarts, literalsOnly: true, out _);
            }

            int[] topicOffsets = ComputeTopicOffsets(records, blockStarts);
            SortedDictionary<string, byte[]> files = new(StringComparer.Ordinal) {
                ["|TOPIC"] = topicFile,
                ["|SYSTEM"] = BuildSystem(encoding, contexts, topicOffsets),
                ["|FONT"] = BuildFonts(encoding),
                ["|CONTEXT"] = BuildContextTree(contexts, topicOffsets),
                ["|TTLBTREE"] = BuildTitleTree(encoding, topicOffsets)
            };
            BuildKeywords(encoding, topicOffsets, out byte[] keywordTree, out byte[] keywordData);
            files["|KWBTREE"] = keywordTree;
            files["|KWDATA"] = keywordData;

            WriteContainer(output, files);
        }

        List<Record> BuildRecords(Encoding encoding, Dictionary<int, (string Name, int Topic)> contexts) {
            List<Record> records = new();
            for (int i = 0; i < Topics.Count; i++) {
                HlpTopic topic = Topics[i];
                MemoryStream title = new();
                title.Write(encoding.GetBytes(topic.Title));
                foreach (string macro in topic.Macros) {
                    title.WriteByte(0);
                    title.Write(encoding.GetBytes(macro));
                }
                records.Add(new Record {
                    Type = HlpTopicParser.RecordTopicHeader,
                    TopicIndex = i,
                    LinkData1 = new byte[28],
                    LinkData2 = title.ToArray()
                });
                foreach (HlpParagraph paragraph in topic.Paragraphs) {
                    records.Add(BuildParagraph(paragraph, i, encoding, contexts));
                }
                if (topic.Paragraphs.Count == 0) {
                    // Topic offsets count text characters, so a topic without text would share its
                    // offset with the next topic. An empty paragraph keeps them apart.
                    records.Add(BuildParagraph(new HlpParagraph(), i, encoding, contexts));
                }
            }
            return records;
        }

        Record BuildParagraph(HlpParagraph paragraph, int topicIndex, Encoding encoding, Dictionary<int, (string Name, int Topic)> contexts) {
            MemoryStream commands = new();
            MemoryStream text = new();
            void Command(params byte[] bytes) {
                text.WriteByte(0);
                commands.Write(bytes);
            }

            commands.Write(new byte[] { 0x00, 0x80, 0x00, 0x00 });
            int bits = paragraph.Alignment == HlpAlignment.Center ? 0x0800 : paragraph.Alignment == HlpAlignment.Right ? 0x0400 : 0;
            HlpData.WriteInt16(commands, bits);

            int font = -1;
            foreach (HlpRun run in paragraph.Runs) {
                if ((run.FontIndex < 0) || (run.FontIndex >= Fonts.Count)) {
                    throw new InvalidOperationException($"A run uses font {run.FontIndex}, but there are only {Fonts.Count} fonts.");
                }
                if (run.FontIndex != font) {
                    font = run.FontIndex;
                    Command(0x80, (byte)font, (byte)(font >> 8));
                }
                if (run.Link != null) {
                    Command(EncodeLink(run.Link, encoding, contexts));
                }
                string[] lines = run.Text.Split('\n');
                for (int l = 0; l < lines.Length; l++) {
                    if (l > 0) {
                        Command(0x81);
                    }
                    string[] cells = lines[l].Split('\t');
                    for (int c = 0; c < cells.Length; c++) {
                        if (c > 0) {
                            Command(0x83);
                        }
                        text.Write(encoding.GetBytes(cells[c].Replace("\r", string.Empty)));
                    }
                }
                if (run.Link != null) {
                    Command(0x89);
                }
            }
            if (font == -1) {
                Command(0x80, 0, 0);
            }
            Command(0x82);
            Command(0xFF);

            byte[] linkData2 = text.ToArray();
            if (linkData2.Length > 0x7FFF) {
                throw new InvalidOperationException($"A paragraph of topic {topicIndex} holds {linkData2.Length} bytes of text; WinHelp allows at most 32767. Split it into several paragraphs.");
            }
            MemoryStream linkData1 = new();
            HlpData.WriteCompressedInt32(linkData1, linkData2.Length);
            HlpData.WriteCompressedUInt16(linkData1, linkData2.Length);
            commands.Position = 0;
            commands.CopyTo(linkData1);
            return new Record {
                Type = HlpTopicParser.RecordDisplay,
                TopicIndex = topicIndex,
                LinkData1 = linkData1.ToArray(),
                LinkData2 = linkData2,
                TopicLength = linkData2.Length
            };
        }

        static byte[] EncodeLink(HlpLink link, Encoding encoding, Dictionary<int, (string Name, int Topic)> contexts) {
            MemoryStream stream = new();
            if (link.Kind == HlpLinkKind.Macro) {
                byte[] macro = encoding.GetBytes((link.Macro ?? string.Empty) + "\0");
                stream.WriteByte(0xC8);
                HlpData.WriteInt16(stream, macro.Length);
                stream.Write(macro);
                return stream.ToArray();
            }

            int hash = link.ContextName != null ? HlpContextHash.Compute(link.ContextName)
                : link.ContextHash ?? throw new InvalidOperationException("A jump or popup needs a context string.");
            if (link.ExternalFile == null && link.WindowName == null) {
                if (!contexts.ContainsKey(hash)) {
                    throw new InvalidOperationException($"A link targets the unknown context string '{link.ContextName}'.");
                }
                stream.WriteByte(link.Kind == HlpLinkKind.Popup ? (byte)0xE2 : (byte)0xE3);
                HlpData.WriteInt32(stream, hash);
                return stream.ToArray();
            }

            MemoryStream body = new();
            int type = link.ExternalFile == null ? 6 : link.WindowName == null ? 4 : 6;
            body.WriteByte((byte)type);
            HlpData.WriteInt32(body, hash);
            if (type == 6) {
                HlpData.WriteString(body, link.WindowName ?? string.Empty, encoding);
            }
            HlpData.WriteString(body, link.ExternalFile ?? string.Empty, encoding);
            stream.WriteByte(link.Kind == HlpLinkKind.Popup ? (byte)0xEA : (byte)0xEB);
            HlpData.WriteInt16(stream, (int)body.Length);
            body.Position = 0;
            body.CopyTo(stream);
            return stream.ToArray();
        }

        static int ToPosition(int linear, List<int> blockStarts) {
            int block = 0;
            while (((block + 1) < blockStarts.Count) && (blockStarts[block + 1] <= linear)) {
                block++;
            }
            return (block * BlockScale) + BlockHeader + (linear - blockStarts[block]);
        }

        byte[] Serialize(List<Record> records, List<int> blockStarts) {
            MemoryStream stream = new();
            for (int r = 0; r < records.Count; r++) {
                Record record = records[r];
                int previous = r > 0 ? ToPosition(records[r - 1].Start, blockStarts) : -1;
                int next = (r + 1) < records.Count ? ToPosition(records[r + 1].Start, blockStarts) : -1;

                if (record.Type == HlpTopicParser.RecordTopicHeader) {
                    int end = r + 1;
                    while ((end < records.Count) && (records[end].Type != HlpTopicParser.RecordTopicHeader)) {
                        end++;
                    }
                    int topicSize = 0;
                    for (int i = r; i < end; i++) {
                        topicSize += records[i].Size;
                    }
                    MemoryStream header = new();
                    HlpData.WriteInt32(header, topicSize);
                    HlpData.WriteInt32(header, -1); // browse back
                    HlpData.WriteInt32(header, -1); // browse forward
                    HlpData.WriteInt32(header, record.TopicIndex);
                    HlpData.WriteInt32(header, -1); // no non-scrolling region
                    HlpData.WriteInt32(header, (r + 1) < end ? ToPosition(records[r + 1].Start, blockStarts) : -1);
                    HlpData.WriteInt32(header, end < records.Count ? ToPosition(records[end].Start, blockStarts) : -1);
                    record.LinkData1 = header.ToArray();
                }

                HlpData.WriteInt32(stream, record.Size);
                HlpData.WriteInt32(stream, record.LinkData2.Length);
                HlpData.WriteInt32(stream, previous);
                HlpData.WriteInt32(stream, next);
                HlpData.WriteInt32(stream, TopicLinkHeaderLength + record.LinkData1.Length);
                stream.WriteByte((byte)record.Type);
                stream.Write(record.LinkData1);
                stream.Write(record.LinkData2);
            }
            return stream.ToArray();
        }

        static byte[] CompressBlocks(byte[] stream, List<Record> records, List<int> blockStarts, bool literalsOnly, out List<int> layout) {
            List<byte[]> compressedBlocks = new();
            layout = new List<int>();
            int position = 0;
            do {
                layout.Add(position);
                MemoryStream block = new();
                int consumed = HlpLz77.CompressBlock(stream, position, BlockCapacity, BlockSize - BlockHeader, literalsOnly, block);
                compressedBlocks.Add(block.ToArray());
                position += consumed;
            } while (position < stream.Length);

            MemoryStream file = new();
            for (int b = 0; b < compressedBlocks.Count; b++) {
                int blockStart = layout[b];
                int blockEnd = (b + 1) < layout.Count ? layout[b + 1] : int.MaxValue;
                int lastLink = -1;
                int firstLink = -1;
                int lastHeader = -1;
                foreach (Record record in records) {
                    if (record.Start < blockStart) {
                        lastLink = ToPosition(record.Start, blockStarts);
                        if (record.Type == HlpTopicParser.RecordTopicHeader) {
                            lastHeader = lastLink;
                        }
                    } else if ((record.Start < blockEnd) && (firstLink == -1)) {
                        firstLink = ToPosition(record.Start, blockStarts);
                    }
                }
                HlpData.WriteInt32(file, lastLink);
                HlpData.WriteInt32(file, firstLink);
                HlpData.WriteInt32(file, lastHeader);
                file.Write(compressedBlocks[b]);
                if ((b + 1) < compressedBlocks.Count) {
                    file.Write(new byte[BlockSize - BlockHeader - compressedBlocks[b].Length]);
                }
            }
            return file.ToArray();
        }

        static int[] ComputeTopicOffsets(List<Record> records, List<int> blockStarts) {
            int topicCount = records.Count(r => r.Type == HlpTopicParser.RecordTopicHeader);
            int[] offsets = new int[topicCount];
            int lastBlock = -1;
            int characters = 0;
            foreach (Record record in records) {
                int block = ToPosition(record.Start, blockStarts) / BlockScale;
                if (block != lastBlock) {
                    lastBlock = block;
                    characters = 0;
                }
                if (record.Type == HlpTopicParser.RecordTopicHeader) {
                    offsets[record.TopicIndex] = (block * 0x8000) + characters;
                } else {
                    characters += record.TopicLength;
                }
            }
            return offsets;
        }

        byte[] BuildSystem(Encoding encoding, Dictionary<int, (string Name, int Topic)> contexts, int[] topicOffsets) {
            List<KeyValuePair<int, byte[]>> records = new();
            byte[] Text(string value) => encoding.GetBytes(value + "\0");
            records.Add(new(HlpSystemInfo.RecordTitle, Text(Title)));
            if (Copyright != null) {
                records.Add(new(HlpSystemInfo.RecordCopyright, Text(Copyright)));
            }
            int contentsTopic = 0;
            if (ContentsContext != null) {
                if (!contexts.TryGetValue(HlpContextHash.Compute(ContentsContext), out (string Name, int Topic) contents)) {
                    throw new InvalidOperationException($"The contents context string '{ContentsContext}' does not exist.");
                }
                contentsTopic = contents.Topic;
            }
            records.Add(new(HlpSystemInfo.RecordContents, BitConverter.GetBytes(topicOffsets[contentsTopic])));
            foreach (string macro in StartupMacros) {
                records.Add(new(HlpSystemInfo.RecordConfig, Text(macro)));
            }
            int charset = CodePage switch {
                932 => 128,
                949 => 129,
                936 => 134,
                950 => 136,
                1253 => 161,
                1254 => 162,
                1255 => 177,
                1256 => 178,
                1257 => 186,
                1251 => 204,
                874 => 222,
                1250 => 238,
                _ => 0
            };
            if (charset != 0) {
                records.Add(new(HlpSystemInfo.RecordCharset, new[] { (byte)charset }));
            }
            return HlpSystemInfo.Build(records);
        }

        byte[] BuildFonts(Encoding encoding) {
            const int faceLength = 20;
            List<string> faces = Fonts.Select(f => f.FaceName).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            MemoryStream stream = new();
            HlpData.WriteInt16(stream, faces.Count);
            HlpData.WriteInt16(stream, Fonts.Count);
            HlpData.WriteInt16(stream, 8);
            HlpData.WriteInt16(stream, 8 + (faces.Count * faceLength));
            foreach (string face in faces) {
                byte[] name = new byte[faceLength];
                byte[] bytes = encoding.GetBytes(face);
                Array.Copy(bytes, name, Math.Min(bytes.Length, faceLength - 1));
                stream.Write(name);
            }
            foreach (HlpFont font in Fonts) {
                int attributes = (font.Bold ? 0x01 : 0) | (font.Italic ? 0x02 : 0) | (font.Underline ? 0x04 : 0)
                    | (font.StrikeOut ? 0x08 : 0) | (font.SmallCaps ? 0x20 : 0);
                stream.WriteByte((byte)attributes);
                stream.WriteByte((byte)font.HalfPoints);
                stream.WriteByte((byte)font.Family);
                HlpData.WriteInt16(stream, faces.FindIndex(f => f.Equals(font.FaceName, StringComparison.OrdinalIgnoreCase)));
                stream.WriteByte((byte)(font.Color >> 16));
                stream.WriteByte((byte)(font.Color >> 8));
                stream.WriteByte((byte)font.Color);
                stream.Write(new byte[] { 0xFF, 0xFF, 0xFF });
            }
            return stream.ToArray();
        }

        static byte[] BuildContextTree(Dictionary<int, (string Name, int Topic)> contexts, int[] topicOffsets) {
            List<(byte[] Key, byte[] Record)> entries = new();
            foreach (KeyValuePair<int, (string Name, int Topic)> context in contexts.OrderBy(c => c.Key)) {
                byte[] key = BitConverter.GetBytes(context.Key);
                byte[] record = new byte[8];
                key.CopyTo(record, 0);
                BitConverter.GetBytes(topicOffsets[context.Value.Topic]).CopyTo(record, 4);
                entries.Add((key, record));
            }
            return HlpBTree.Build(entries, 2048, "L4", isDirectory: false);
        }

        byte[] BuildTitleTree(Encoding encoding, int[] topicOffsets) {
            List<(byte[] Key, byte[] Record)> entries = new();
            for (int i = 0; i < Topics.Count; i++) {
                MemoryStream record = new();
                HlpData.WriteInt32(record, topicOffsets[i]);
                HlpData.WriteString(record, Topics[i].Title, encoding);
                entries.Add((BitConverter.GetBytes(topicOffsets[i]), record.ToArray()));
            }
            entries.Sort((a, b) => BitConverter.ToInt32(a.Key, 0).CompareTo(BitConverter.ToInt32(b.Key, 0)));
            return HlpBTree.Build(entries, 2048, "Lz", isDirectory: false);
        }

        void BuildKeywords(Encoding encoding, int[] topicOffsets, out byte[] tree, out byte[] data) {
            SortedDictionary<string, List<int>> keywords = new(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Topics.Count; i++) {
                foreach (string keyword in Topics[i].Keywords) {
                    if (!keywords.TryGetValue(keyword, out List<int>? topics)) {
                        topics = new List<int>();
                        keywords.Add(keyword, topics);
                    }
                    if (!topics.Contains(topicOffsets[i])) {
                        topics.Add(topicOffsets[i]);
                    }
                }
            }

            MemoryStream dataStream = new();
            List<(byte[] Key, byte[] Record)> entries = new();
            foreach (KeyValuePair<string, List<int>> keyword in keywords) {
                MemoryStream key = new();
                HlpData.WriteString(key, keyword.Key, encoding);
                MemoryStream record = new();
                HlpData.WriteString(record, keyword.Key, encoding);
                HlpData.WriteInt16(record, keyword.Value.Count);
                HlpData.WriteInt32(record, (int)dataStream.Length);
                entries.Add((key.ToArray(), record.ToArray()));
                foreach (int offset in keyword.Value) {
                    HlpData.WriteInt32(dataStream, offset);
                }
            }
            tree = HlpBTree.Build(entries, 2048, "z4", isDirectory: false);
            data = dataStream.ToArray();
        }

        static void WriteContainer(Stream output, SortedDictionary<string, byte[]> files) {
            MemoryStream body = new();
            body.Write(new byte[16]);
            List<(byte[] Key, byte[] Record)> directoryEntries = new();
            foreach (KeyValuePair<string, byte[]> file in files) {
                int offset = (int)body.Length;
                WriteInternalFile(body, file.Value);
                MemoryStream key = new();
                HlpData.WriteString(key, file.Key, Encoding.ASCII);
                byte[] keyBytes = key.ToArray();
                byte[] record = new byte[keyBytes.Length + 4];
                keyBytes.CopyTo(record, 0);
                BitConverter.GetBytes(offset).CopyTo(record, keyBytes.Length);
                directoryEntries.Add((keyBytes, record));
            }
            int directoryStart = (int)body.Length;
            WriteInternalFile(body, HlpBTree.Build(directoryEntries, 1024, "z4", isDirectory: true));

            byte[] result = body.ToArray();
            BitConverter.GetBytes(HlpFile.Magic).CopyTo(result, 0);
            BitConverter.GetBytes(directoryStart).CopyTo(result, 4);
            BitConverter.GetBytes(-1).CopyTo(result, 8);
            BitConverter.GetBytes(result.Length).CopyTo(result, 12);
            output.Write(result);
        }

        static void WriteInternalFile(Stream stream, byte[] contents) {
            HlpData.WriteInt32(stream, contents.Length);
            HlpData.WriteInt32(stream, contents.Length);
            stream.WriteByte(0x04);
            stream.Write(contents);
        }
    }
}
