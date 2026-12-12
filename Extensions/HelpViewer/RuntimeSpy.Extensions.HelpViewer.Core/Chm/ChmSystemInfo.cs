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
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace RuntimeSpy.Extensions.HelpViewer.Core.Chm {
    /// <summary>
    /// The project settings that the HTML Help compiler stores in the <c>#SYSTEM</c> file.
    /// </summary>
    public sealed class ChmSystemInfo {
        public const int CodeContentsFile = 0;
        public const int CodeIndexFile = 1;
        public const int CodeDefaultTopic = 2;
        public const int CodeTitle = 3;
        public const int CodeLocale = 4;
        public const int CodeDefaultWindow = 5;
        public const int CodeCompiledFile = 6;
        public const int CodeCompilerVersion = 9;
        public const int CodeTimestamp = 10;
        public const int CodeDefaultFont = 16;

        readonly SortedDictionary<int, byte[]> records = new();

        /// <summary>
        /// Gets or sets the version of the <c>#SYSTEM</c> file: 2 or 3.
        /// </summary>
        public int Version { get; set; } = 3;

        /// <summary>
        /// Gets the raw records, by code.
        /// </summary>
        public IReadOnlyDictionary<int, byte[]> Records => records;

        /// <summary>
        /// Gets or sets the encoding of the strings in the records.
        /// </summary>
        public Encoding Encoding { get; set; } = Encoding.Latin1;

        public string? ContentsFile {
            get => GetString(CodeContentsFile);
            set => SetString(CodeContentsFile, value);
        }

        public string? IndexFile {
            get => GetString(CodeIndexFile);
            set => SetString(CodeIndexFile, value);
        }

        public string? DefaultTopic {
            get => GetString(CodeDefaultTopic);
            set => SetString(CodeDefaultTopic, value);
        }

        public string? Title {
            get => GetString(CodeTitle);
            set => SetString(CodeTitle, value);
        }

        public string? DefaultWindow {
            get => GetString(CodeDefaultWindow);
            set => SetString(CodeDefaultWindow, value);
        }

        public string? CompiledFile {
            get => GetString(CodeCompiledFile);
            set => SetString(CodeCompiledFile, value);
        }

        public string? CompilerVersion {
            get => GetString(CodeCompilerVersion);
            set => SetString(CodeCompilerVersion, value);
        }

        public string? DefaultFont {
            get => GetString(CodeDefaultFont);
            set => SetString(CodeDefaultFont, value);
        }

        /// <summary>
        /// Gets the locale from record 4, or <see langword="null"/> if there is none.
        /// </summary>
        public int? Lcid =>
            records.TryGetValue(CodeLocale, out byte[]? data) && (data.Length >= 4)
                ? BinaryPrimitives.ReadInt32LittleEndian(data)
                : null;

        /// <summary>
        /// Gets a string record.
        /// </summary>
        /// <param name="code">The record code.</param>
        /// <returns>The string without its terminating NUL, or <see langword="null"/> if the record is missing.</returns>
        public string? GetString(int code) {
            if (!records.TryGetValue(code, out byte[]? data)) {
                return null;
            }
            int length = Array.IndexOf(data, (byte)0);
            return Encoding.GetString(data, 0, length < 0 ? data.Length : length);
        }

        /// <summary>
        /// Sets a string record, or removes it.
        /// </summary>
        /// <param name="code">The record code.</param>
        /// <param name="value">The string, or <see langword="null"/> to remove the record.</param>
        public void SetString(int code, string? value) {
            if (value == null) {
                records.Remove(code);
                return;
            }
            byte[] text = Encoding.GetBytes(value);
            byte[] data = new byte[text.Length + 1];
            text.CopyTo(data, 0);
            records[code] = data;
        }

        /// <summary>
        /// Sets a raw record.
        /// </summary>
        /// <param name="code">The record code.</param>
        /// <param name="data">The record data.</param>
        public void SetRecord(int code, byte[] data) => records[code] = data;

        /// <summary>
        /// Writes the locale record (code 4) that the HTML Help compiler emits.
        /// </summary>
        /// <param name="lcid">The locale.</param>
        /// <param name="fullTextSearch">Whether the file has a full-text search index.</param>
        public void SetLocale(int lcid, bool fullTextSearch) {
            byte[] data = new byte[36];
            BinaryPrimitives.WriteInt32LittleEndian(data, lcid);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(8), fullTextSearch ? 1 : 0);
            BinaryPrimitives.WriteInt64LittleEndian(data.AsSpan(20), DateTime.UtcNow.ToFileTimeUtc());
            records[CodeLocale] = data;
        }

        /// <summary>
        /// Parses a <c>#SYSTEM</c> file.
        /// </summary>
        /// <param name="data">The file contents.</param>
        /// <param name="encoding">The encoding of the strings.</param>
        /// <returns>The parsed records.</returns>
        /// <exception cref="InvalidDataException">The file is too short.</exception>
        public static ChmSystemInfo Parse(byte[] data, Encoding encoding) {
            if (data.Length < 4) {
                throw new InvalidDataException("The #SYSTEM file is too short.");
            }
            ChmSystemInfo info = new() {
                Version = BinaryPrimitives.ReadInt32LittleEndian(data),
                Encoding = encoding
            };
            int position = 4;
            while ((position + 4) <= data.Length) {
                int code = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(position));
                int length = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(position + 2));
                position += 4;
                if ((position + length) > data.Length) {
                    break;
                }
                info.records[code] = data.AsSpan(position, length).ToArray();
                position += length;
            }
            return info;
        }

        /// <summary>
        /// Serializes the records into a <c>#SYSTEM</c> file.
        /// </summary>
        /// <returns>The file contents.</returns>
        public byte[] ToArray() {
            using (MemoryStream stream = new()) {
                using (BinaryWriter writer = new(stream)) {
                    writer.Write(Version);
                    foreach (KeyValuePair<int, byte[]> record in records) {
                        writer.Write((ushort)record.Key);
                        writer.Write((ushort)record.Value.Length);
                        writer.Write(record.Value);
                    }
                }
                return stream.ToArray();
            }
        }
    }
}
