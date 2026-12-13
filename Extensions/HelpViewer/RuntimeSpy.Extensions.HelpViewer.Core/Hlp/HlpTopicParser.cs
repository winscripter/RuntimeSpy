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
    /// Turns the <c>|TOPIC</c> file into topics.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The file is a sequence of blocks, each a 12-byte header and (usually LZ77 compressed) data. Records
    /// ("topic links") run through the data and may continue from one block into the next. A position
    /// (TOPICPOS) is the block number times the decompressed block size plus the offset in the block,
    /// counting the header. Text records are parsed into paragraphs; a record that cannot be parsed
    /// falls back to its plain text, so one odd record never loses a topic.
    /// </para>
    /// </remarks>
    sealed class HlpTopicParser {
        public const int RecordTopicHeader = 0x02;
        public const int RecordDisplay30 = 0x01;
        public const int RecordDisplay = 0x20;
        public const int RecordTable = 0x23;
        public const int TopicBlockHeaderLength = 12;
        const int TopicLinkHeaderLength = 21;

        readonly HlpSystemInfo system;
        readonly Encoding encoding;
        readonly HlpPhraseTable? phrases;
        readonly List<byte[]> blocks = new();
        readonly int scale;

        public HlpTopicParser(HlpSystemInfo system, Encoding encoding, HlpPhraseTable? phrases, byte[] topicFile) {
            this.system = system;
            this.encoding = encoding;
            this.phrases = phrases;

            int blockSize = system.TopicBlockSize;
            bool compressed = system.IsCompressed;
            scale = compressed ? 0x4000 : blockSize;
            for (int start = 0; (start + TopicBlockHeaderLength) <= topicFile.Length; start += blockSize) {
                int length = Math.Min(blockSize, topicFile.Length - start);
                byte[] block;
                if (compressed) {
                    byte[] data = HlpLz77.Decompress(topicFile, start + TopicBlockHeaderLength, length - TopicBlockHeaderLength, scale - TopicBlockHeaderLength);
                    block = new byte[TopicBlockHeaderLength + data.Length];
                    Buffer.BlockCopy(topicFile, start, block, 0, TopicBlockHeaderLength);
                    data.CopyTo(block, TopicBlockHeaderLength);
                } else {
                    block = topicFile.AsSpan(start, length).ToArray();
                }
                blocks.Add(block);
            }
        }

        /// <summary>
        /// Gets the number of records whose formatting could not be parsed and fell back to plain text.
        /// </summary>
        public int FallbackCount { get; private set; }

        struct Cursor {
            public int Block;
            public int Offset;
        }

        public List<HlpTopic> Parse() {
            List<HlpTopic> topics = new();
            if (blocks.Count == 0) {
                return topics;
            }

            Cursor cursor = system.MinorVersion > 16
                ? FromPosition(HlpData.ReadInt32(blocks[0], 4))
                : new Cursor { Block = 0, Offset = TopicBlockHeaderLength };
            HlpTopic? topic = null;
            int scrollPosition = -1;
            bool hasNonScrollingRegion = false;
            int lastBlock = -1;
            int characterCount = 0;
            byte[] header = new byte[TopicLinkHeaderLength];

            for (int guard = 0; guard < 10_000_000; guard++) {
                Normalize(ref cursor);
                if (cursor.Block >= blocks.Count) {
                    break;
                }
                int position = ToPosition(cursor);
                Cursor start = cursor;
                if (!Read(ref cursor, header)) {
                    break;
                }
                int blockSize = HlpData.ReadInt32(header, 0);
                int dataLength2 = HlpData.ReadInt32(header, 4);
                int nextBlock = HlpData.ReadInt32(header, 12);
                int dataLength1 = HlpData.ReadInt32(header, 16);
                int recordType = header[20];
                if ((dataLength1 < TopicLinkHeaderLength) || (blockSize < dataLength1) || (blockSize > (64 << 20)) || (dataLength2 < 0)) {
                    break;
                }
                byte[] linkData1 = new byte[dataLength1 - TopicLinkHeaderLength];
                byte[] linkData2Stored = new byte[blockSize - dataLength1];
                if (!Read(ref cursor, linkData1) || !Read(ref cursor, linkData2Stored)) {
                    break;
                }
                byte[] linkData2 = ExpandText(linkData2Stored, dataLength2);

                if (start.Block != lastBlock) {
                    lastBlock = start.Block;
                    characterCount = 0;
                }
                int topicOffset = (start.Block * 0x8000) + characterCount;

                if (recordType == RecordTopicHeader) {
                    topic = new HlpTopic { Index = topics.Count, TopicOffset = topicOffset };
                    topics.Add(topic);
                    ParseTopicHeader(topic, linkData1, linkData2, out scrollPosition, out hasNonScrollingRegion);
                } else if ((recordType == RecordDisplay) || (recordType == RecordTable) || (recordType == RecordDisplay30)) {
                    if (topic == null) {
                        topic = new HlpTopic { Index = topics.Count, TopicOffset = topicOffset };
                        topics.Add(topic);
                    }
                    bool nonScrolling = hasNonScrollingRegion && (scrollPosition >= 0) && (position < scrollPosition);
                    characterCount += ParseText(topic, recordType, linkData1, linkData2, nonScrolling);
                }

                if ((system.MinorVersion > 16) && (nextBlock > position)) {
                    cursor = FromPosition(nextBlock);
                } else if ((system.MinorVersion > 16) && (nextBlock <= 0)) {
                    break;
                }
            }
            return topics;
        }

        Cursor FromPosition(int position) => new() { Block = position / scale, Offset = position % scale };

        int ToPosition(Cursor cursor) => (cursor.Block * scale) + cursor.Offset;

        void Normalize(ref Cursor cursor) {
            while ((cursor.Block < blocks.Count) && (cursor.Offset >= blocks[cursor.Block].Length)) {
                cursor.Block++;
                cursor.Offset = TopicBlockHeaderLength;
            }
            if (cursor.Offset < TopicBlockHeaderLength) {
                cursor.Offset = TopicBlockHeaderLength;
            }
        }

        bool Read(ref Cursor cursor, byte[] destination) {
            int done = 0;
            while (done < destination.Length) {
                Normalize(ref cursor);
                if (cursor.Block >= blocks.Count) {
                    return false;
                }
                byte[] block = blocks[cursor.Block];
                int take = Math.Min(destination.Length - done, block.Length - cursor.Offset);
                Buffer.BlockCopy(block, cursor.Offset, destination, done, take);
                done += take;
                cursor.Offset += take;
            }
            return true;
        }

        byte[] ExpandText(byte[] stored, int expectedLength) {
            if ((expectedLength > stored.Length) && (phrases != null)) {
                return phrases.Expand(stored, expectedLength);
            }
            return expectedLength < stored.Length ? stored.AsSpan(0, expectedLength).ToArray() : stored;
        }

        void ParseTopicHeader(HlpTopic topic, byte[] linkData1, byte[] linkData2, out int scrollPosition, out bool hasNonScrollingRegion) {
            scrollPosition = -1;
            hasNonScrollingRegion = false;
            if ((system.MinorVersion > 16) && (linkData1.Length >= 28)) {
                hasNonScrollingRegion = HlpData.ReadInt32(linkData1, 16) != -1;
                scrollPosition = HlpData.ReadInt32(linkData1, 20);
            }
            int position = 0;
            topic.Title = HlpData.ReadString(linkData2, ref position, linkData2.Length, encoding);
            while (position < linkData2.Length) {
                string macro = HlpData.ReadString(linkData2, ref position, linkData2.Length, encoding);
                if (macro.Length > 0) {
                    topic.Macros.Add(macro);
                }
            }
        }

        /// <summary>
        /// Parses a text record and returns its character count, which advances the topic offset.
        /// </summary>
        int ParseText(HlpTopic topic, int recordType, byte[] linkData1, byte[] linkData2, bool nonScrolling) {
            int topicLength = linkData2.Length;
            int paragraphCount = topic.Paragraphs.Count;
            try {
                int position = 0;
                HlpData.ReadCompressedInt32(linkData1, ref position);
                if (recordType != RecordDisplay30) {
                    topicLength = HlpData.ReadCompressedUInt16(linkData1, ref position);
                }
                ParseFormattedText(topic, recordType, linkData1, linkData2, position, nonScrolling);
            } catch (Exception ex) when ((ex is InvalidDataException) || (ex is IndexOutOfRangeException) || (ex is ArgumentException)) {
                FallbackCount++;
                topic.Paragraphs.RemoveRange(paragraphCount, topic.Paragraphs.Count - paragraphCount);
                string text = encoding.GetString(linkData2).Replace('\0', ' ').Trim();
                if (text.Length > 0) {
                    topic.Paragraphs.Add(new HlpParagraph(new HlpRun(text)) { IsNonScrolling = nonScrolling });
                }
            }
            return topicLength;
        }

        void ParseFormattedText(HlpTopic topic, int recordType, byte[] d1, byte[] d2, int p, bool nonScrolling) {
            if (recordType == RecordTable) {
                int columns = HlpData.ReadByte(d1, ref p);
                int tableType = HlpData.ReadByte(d1, ref p);
                if ((tableType == 0) || (tableType == 2)) {
                    p += 2;
                }
                p += 4 * columns;
            }

            int t = 0;
            bool endOfRecord = false;
            while (!endOfRecord) {
                int? column = null;
                if (recordType == RecordTable) {
                    short value = HlpData.ReadInt16(d1, ref p);
                    if (value == -1) {
                        break;
                    }
                    column = value;
                    p += 3;
                }

                p += 4;
                int bits = HlpData.ReadUInt16(d1, ref p);
                if ((bits & 0x0001) != 0) {
                    HlpData.ReadCompressedInt32(d1, ref p);
                }
                for (int flag = 0x0002; flag <= 0x0040; flag <<= 1) {
                    if ((bits & flag) != 0) {
                        HlpData.ReadCompressedInt16(d1, ref p);
                    }
                }
                if ((bits & 0x0100) != 0) {
                    p += 3;
                }
                if ((bits & 0x0200) != 0) {
                    int tabs = HlpData.ReadCompressedInt16(d1, ref p);
                    for (int i = 0; i < tabs; i++) {
                        int stop = HlpData.ReadCompressedUInt16(d1, ref p);
                        if ((stop & 0x4000) != 0) {
                            HlpData.ReadCompressedUInt16(d1, ref p);
                        }
                    }
                }
                HlpAlignment alignment = (bits & 0x0800) != 0 ? HlpAlignment.Center
                    : (bits & 0x0400) != 0 ? HlpAlignment.Right
                    : HlpAlignment.Left;

                ParagraphBuilder builder = new(topic, alignment, column, nonScrolling);
                while (true) {
                    int start = t;
                    while ((t < d2.Length) && (d2[t] != 0)) {
                        t++;
                    }
                    builder.Append(encoding.GetString(d2, start, t - start));
                    if (t < d2.Length) {
                        t++;
                    }
                    if (p >= d1.Length) {
                        endOfRecord = true;
                        break;
                    }
                    int command = d1[p++];
                    if (command == 0xFF) {
                        break;
                    }
                    ExecuteCommand(command, d1, ref p, builder);
                }
                builder.EndParagraph(force: false);
                if (recordType != RecordTable) {
                    break;
                }
            }
        }

        void ExecuteCommand(int command, byte[] d1, ref int p, ParagraphBuilder builder) {
            switch (command) {
                case 0x20:
                    p += 4;
                    break;
                case 0x21:
                    p += 2;
                    break;
                case 0x80:
                    builder.Font = HlpData.ReadInt16(d1, ref p);
                    break;
                case 0x81:
                    builder.Append("\n");
                    break;
                case 0x82:
                    builder.EndParagraph(force: true);
                    break;
                case 0x83:
                    builder.Append("\t");
                    break;
                case 0x86:
                case 0x87:
                case 0x88: {
                    int type = HlpData.ReadByte(d1, ref p);
                    int size = HlpData.ReadCompressedInt32(d1, ref p);
                    if (type == 0x22) {
                        HlpData.ReadCompressedUInt16(d1, ref p);
                    }
                    if ((size < 0) || ((p + size) > d1.Length)) {
                        throw new InvalidDataException("A picture reference is truncated.");
                    }
                    int? picture = null;
                    if ((size >= 4) && ((type == 0x03) || (type == 0x22))) {
                        short embedded = HlpData.ReadInt16(d1, p);
                        if (embedded == 0) {
                            picture = HlpData.ReadInt16(d1, p + 2);
                        }
                    }
                    p += size;
                    builder.AppendPicture(picture);
                    break;
                }
                case 0x89:
                    builder.Link = null;
                    break;
                case 0x8B:
                    builder.Append(" ");
                    break;
                case 0x8C:
                    builder.Append("‑");
                    break;
                case 0xC8:
                case 0xCC: {
                    int length = HlpData.ReadInt16(d1, ref p);
                    HlpData.Check(d1, p, length);
                    string macro = encoding.GetString(d1, p, length).TrimEnd('\0');
                    p += length;
                    builder.Link = new HlpLink(HlpLinkKind.Macro) { Macro = macro };
                    break;
                }
                case 0xE0:
                case 0xE1:
                    builder.Link = new HlpLink(command == 0xE0 ? HlpLinkKind.Popup : HlpLinkKind.Jump) { TopicOffset = HlpData.ReadInt32(d1, ref p) };
                    break;
                case 0xE2:
                case 0xE3:
                case 0xE6:
                case 0xE7:
                    builder.Link = new HlpLink((command & 1) == 0 ? HlpLinkKind.Popup : HlpLinkKind.Jump) { ContextHash = HlpData.ReadInt32(d1, ref p) };
                    break;
                case 0xEA:
                case 0xEB:
                case 0xEE:
                case 0xEF: {
                    int size = HlpData.ReadInt16(d1, ref p);
                    int end = p + size;
                    HlpData.Check(d1, p, size);
                    int type = HlpData.ReadByte(d1, ref p);
                    HlpLink link = new((command & 1) == 0 ? HlpLinkKind.Popup : HlpLinkKind.Jump) { ContextHash = HlpData.ReadInt32(d1, ref p) };
                    if (type == 1) {
                        link.WindowName = "#" + HlpData.ReadByte(d1, ref p);
                    } else if (type == 4) {
                        link.ExternalFile = HlpData.ReadString(d1, ref p, end, encoding);
                    } else if (type == 6) {
                        link.WindowName = HlpData.ReadString(d1, ref p, end, encoding);
                        link.ExternalFile = HlpData.ReadString(d1, ref p, end, encoding);
                    }
                    if (string.IsNullOrEmpty(link.ExternalFile)) {
                        link.ExternalFile = null;
                    }
                    p = end;
                    builder.Link = link;
                    break;
                }
                default:
                    throw new InvalidDataException($"Unknown formatting command 0x{command:X2}.");
            }
        }

        /// <summary>
        /// Collects runs into paragraphs, merging text that shares a font and hotspot.
        /// </summary>
        sealed class ParagraphBuilder {
            readonly HlpTopic topic;
            readonly HlpAlignment alignment;
            readonly int? column;
            readonly bool nonScrolling;
            HlpParagraph paragraph;

            public ParagraphBuilder(HlpTopic topic, HlpAlignment alignment, int? column, bool nonScrolling) {
                this.topic = topic;
                this.alignment = alignment;
                this.column = column;
                this.nonScrolling = nonScrolling;
                paragraph = NewParagraph();
            }

            public int Font { get; set; }

            public HlpLink? Link { get; set; }

            HlpParagraph NewParagraph() => new() { Alignment = alignment, TableColumn = column, IsNonScrolling = nonScrolling };

            public void Append(string text) {
                if (text.Length == 0) {
                    return;
                }
                HlpRun? last = paragraph.Runs.Count > 0 ? paragraph.Runs[paragraph.Runs.Count - 1] : null;
                if ((last != null) && (last.FontIndex == Font) && ReferenceEquals(last.Link, Link) && (last.PictureNumber == null)) {
                    last.Text += text;
                } else {
                    paragraph.Runs.Add(new HlpRun(text, Font, Link));
                }
            }

            public void AppendPicture(int? number) =>
                paragraph.Runs.Add(new HlpRun(string.Empty, Font, Link) { PictureNumber = number ?? -1 });

            public void EndParagraph(bool force) {
                if (force || (paragraph.Runs.Count > 0)) {
                    topic.Paragraphs.Add(paragraph);
                }
                paragraph = NewParagraph();
            }
        }
    }
}
