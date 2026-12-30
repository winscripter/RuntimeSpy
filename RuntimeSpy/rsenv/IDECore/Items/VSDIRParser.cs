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

using System.Collections.Generic;
using System.IO;
using System.Text;

namespace RuntimeSpy.IDECore.Items {
    /// <summary>
    /// Parses vsdir files.
    /// </summary>
    static class VSDIRParser {
        public static IEnumerable<VSDIREntry> Parse(string text) {
            using var sr = new StringReader(text);
            return Parse(sr);
        }

        public static IEnumerable<VSDIREntry> Parse(Stream stream, Encoding? encoding = null) {
            using var sr = new StreamReader(stream);
            return Parse(sr);
        }

        public static IEnumerable<VSDIREntry> Parse(StreamReader streamReader) {
            return Parse(textReader: streamReader);
        }

        public static IEnumerable<VSDIREntry> Parse(TextReader textReader) {
            string? line;
            while ((line = textReader.ReadLine()) is not null) {
                if (string.IsNullOrWhiteSpace(line))
                    continue;
                var entry = VSDIREntry.Parse(line);
                yield return entry;
            }
        }
    }
}
