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
    /// The <c>|SYSTEM</c> file: version, compression flags, title and the other project settings.
    /// </summary>
    public sealed class HlpSystemInfo {
        public const ushort Magic = 0x036C;
        public const int RecordTitle = 1;
        public const int RecordCopyright = 2;
        public const int RecordContents = 3;
        public const int RecordConfig = 4;
        public const int RecordIcon = 5;
        public const int RecordWindow = 6;
        public const int RecordCitation = 8;
        public const int RecordLcid = 9;
        public const int RecordCnt = 10;
        public const int RecordCharset = 11;
        public const int RecordDefaultFont = 12;

        /// <summary>
        /// Gets the minor version: 15 for WinHelp 3.0, 21 for 3.1, 27 and 33 for WinHelp 4.
        /// </summary>
        public int MinorVersion { get; private set; }

        public int MajorVersion { get; private set; }

        /// <summary>
        /// Gets when the file was compiled.
        /// </summary>
        public DateTime GeneratedAt { get; private set; }

        /// <summary>
        /// Gets the flags: 0 for no compression, 4 for LZ77 compressed 4 KiB topic blocks, 8 for 2 KiB blocks.
        /// </summary>
        public int Flags { get; private set; }

        /// <summary>
        /// Gets the raw records, in file order.
        /// </summary>
        public List<KeyValuePair<int, byte[]>> Records { get; } = new();

        /// <summary>
        /// Gets the WinHelp 3.0 title, which is not a record.
        /// </summary>
        public byte[]? LegacyTitle { get; private set; }

        /// <summary>
        /// Gets whether topic blocks are LZ77 compressed.
        /// </summary>
        public bool IsCompressed => (MinorVersion > 16) && ((Flags == 4) || (Flags == 8));

        /// <summary>
        /// Gets the size of a <c>|TOPIC</c> block in the file.
        /// </summary>
        public int TopicBlockSize => (MinorVersion <= 16) || (Flags == 8) ? 2048 : 4096;

        /// <summary>
        /// Gets the topic offset of the contents topic, or <see langword="null"/>.
        /// </summary>
        public int? ContentsOffset {
            get {
                byte[]? data = GetRecord(RecordContents);
                return (data != null) && (data.Length >= 4) ? HlpData.ReadInt32(data, 0) : null;
            }
        }

        /// <summary>
        /// Gets the character set from the CHARSET or DEFFONT record, or <see langword="null"/>.
        /// </summary>
        public int? Charset {
            get {
                byte[]? data = GetRecord(RecordCharset);
                if ((data != null) && (data.Length >= 1)) {
                    return data[0];
                }
                data = GetRecord(RecordDefaultFont);
                return (data != null) && (data.Length >= 2) && (data[1] != 0) && (data[1] != 1) ? data[1] : null;
            }
        }

        /// <summary>
        /// Gets the locale from the LCID record, or <see langword="null"/>.
        /// </summary>
        public int? Lcid {
            get {
                byte[]? data = GetRecord(RecordLcid);
                return (data != null) && (data.Length >= 10) ? HlpData.ReadUInt16(data, 8) : null;
            }
        }

        public byte[]? GetRecord(int type) {
            foreach (KeyValuePair<int, byte[]> record in Records) {
                if (record.Key == type) {
                    return record.Value;
                }
            }
            return null;
        }

        /// <summary>
        /// Gets a string record.
        /// </summary>
        /// <param name="type">The record type.</param>
        /// <param name="encoding">The encoding of the file.</param>
        /// <returns>The string, or <see langword="null"/> if the record is missing.</returns>
        public string? GetString(int type, Encoding encoding) {
            byte[]? data = type == RecordTitle && LegacyTitle != null ? LegacyTitle : GetRecord(type);
            if (data == null) {
                return null;
            }
            int position = 0;
            return HlpData.ReadString(data, ref position, data.Length, encoding);
        }

        /// <summary>
        /// Gets every string of a record type that can repeat, such as the startup macros.
        /// </summary>
        /// <param name="type">The record type.</param>
        /// <param name="encoding">The encoding of the file.</param>
        /// <returns>The strings.</returns>
        public List<string> GetStrings(int type, Encoding encoding) {
            List<string> values = new();
            foreach (KeyValuePair<int, byte[]> record in Records) {
                if (record.Key == type) {
                    int position = 0;
                    values.Add(HlpData.ReadString(record.Value, ref position, record.Value.Length, encoding));
                }
            }
            return values;
        }

        /// <summary>
        /// Parses a <c>|SYSTEM</c> file.
        /// </summary>
        /// <param name="data">The file contents.</param>
        /// <returns>The parsed file.</returns>
        /// <exception cref="InvalidDataException">The magic number is wrong.</exception>
        public static HlpSystemInfo Parse(byte[] data) {
            int position = 0;
            if (HlpData.ReadUInt16(data, ref position) != Magic) {
                throw new InvalidDataException("The |SYSTEM file has an invalid magic number.");
            }
            HlpSystemInfo info = new() {
                MinorVersion = HlpData.ReadUInt16(data, ref position),
                MajorVersion = HlpData.ReadUInt16(data, ref position),
                GeneratedAt = DateTimeOffset.FromUnixTimeSeconds((uint)HlpData.ReadInt32(data, ref position)).UtcDateTime,
                Flags = HlpData.ReadUInt16(data, ref position)
            };
            if (info.MinorVersion <= 16) {
                info.LegacyTitle = data.AsSpan(position).ToArray();
                return info;
            }
            while ((position + 4) <= data.Length) {
                int type = HlpData.ReadUInt16(data, ref position);
                int size = HlpData.ReadUInt16(data, ref position);
                if ((position + size) > data.Length) {
                    break;
                }
                info.Records.Add(new KeyValuePair<int, byte[]>(type, data.AsSpan(position, size).ToArray()));
                position += size;
            }
            return info;
        }

        /// <summary>
        /// Builds a WinHelp 3.1 <c>|SYSTEM</c> file with LZ77 compressed 4 KiB topic blocks.
        /// </summary>
        /// <param name="records">The records.</param>
        /// <returns>The file contents.</returns>
        public static byte[] Build(IEnumerable<KeyValuePair<int, byte[]>> records) {
            using (MemoryStream stream = new()) {
                HlpData.WriteInt16(stream, Magic);
                HlpData.WriteInt16(stream, 21);
                HlpData.WriteInt16(stream, 1);
                HlpData.WriteInt32(stream, (int)DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                HlpData.WriteInt16(stream, 4);
                foreach (KeyValuePair<int, byte[]> record in records) {
                    HlpData.WriteInt16(stream, record.Key);
                    HlpData.WriteInt16(stream, record.Value.Length);
                    stream.Write(record.Value);
                }
                return stream.ToArray();
            }
        }
    }
}
