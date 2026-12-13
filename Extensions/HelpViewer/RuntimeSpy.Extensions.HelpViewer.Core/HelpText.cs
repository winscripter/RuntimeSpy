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
using System.Text;
using System.Text.RegularExpressions;

namespace RuntimeSpy.Extensions.HelpViewer.Core {
    /// <summary>
    /// Decodes the text files found in help files, whose encoding is rarely declared reliably.
    /// </summary>
    public static class HelpText {
        static readonly Regex CharsetPattern = new(@"charset\s*=\s*[""']?\s*([A-Za-z0-9_.:\-]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>
        /// Decodes text: a byte order mark wins, then a <c>charset</c> declaration near the start of the text,
        /// then <paramref name="fallback"/>.
        /// </summary>
        /// <param name="data">The encoded text.</param>
        /// <param name="fallback">The encoding to use when nothing else is known.</param>
        /// <returns>The decoded text.</returns>
        public static string Decode(byte[] data, Encoding fallback) {
            if ((data.Length >= 3) && (data[0] == 0xEF) && (data[1] == 0xBB) && (data[2] == 0xBF)) {
                return Encoding.UTF8.GetString(data, 3, data.Length - 3);
            }
            if ((data.Length >= 2) && (data[0] == 0xFF) && (data[1] == 0xFE)) {
                return Encoding.Unicode.GetString(data, 2, data.Length - 2);
            }
            if ((data.Length >= 2) && (data[0] == 0xFE) && (data[1] == 0xFF)) {
                return Encoding.BigEndianUnicode.GetString(data, 2, data.Length - 2);
            }
            Encoding? declared = DetectDeclaredEncoding(data);
            return (declared ?? fallback).GetString(data);
        }

        /// <summary>
        /// Looks for a <c>charset=</c> declaration, as in an HTML <c>meta</c> element, in the first 4 KiB.
        /// </summary>
        /// <param name="data">The encoded text.</param>
        /// <returns>The declared encoding, or <see langword="null"/> if none is declared or it is unknown.</returns>
        public static Encoding? DetectDeclaredEncoding(byte[] data) {
            string head = Encoding.ASCII.GetString(data, 0, Math.Min(data.Length, 4096));
            Match match = CharsetPattern.Match(head);
            if (!match.Success) {
                return null;
            }
            HelpEncodings.EnsureRegistered();
            try {
                Encoding encoding = Encoding.GetEncoding(match.Groups[1].Value);
                // A page that claims to be UTF-16 but has no BOM is almost always ANSI saved by a confused editor.
                return encoding is UnicodeEncoding ? null : encoding;
            } catch (ArgumentException) {
                return null;
            }
        }
    }
}
