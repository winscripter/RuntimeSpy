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

using ICSharpCode.Decompiler.Documentation;
using ICSharpCode.Decompiler.TypeSystem;
using System.Net;
using System.Text;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    /// <summary>
    /// The XML documentation of an assembly. ILSpy's own <see cref="XmlDocumentationProvider"/> parses all of the XML
    /// to find out where each member is, which takes seconds in the browser for a file like System.Runtime.xml. This
    /// just searches the bytes for the member elements, and leaves their content alone until it is needed.
    /// </summary>
    sealed class XmlDocs : IDocumentationProvider {
        readonly byte[] xml;
        readonly Dictionary<string, int> members = [];      // where the content of each one starts

        XmlDocs(byte[] xml) {
            this.xml = xml;
            ReadOnlySpan<byte> all = xml;
            int position = 0;
            while (true) {
                int next = all[position..].IndexOf("<member "u8);
                if (next < 0) {
                    return;
                }
                position += next + "<member ".Length;
                int length = all[position..].IndexOf((byte)'>');
                if (length < 0) {
                    return;
                }
                ReadOnlySpan<byte> attributes = all.Slice(position, length);
                position += length + 1;
                if (ReadName(attributes) is string name && !attributes.EndsWith("/"u8)) {
                    members.TryAdd(name, position);
                }
            }
        }

        /// <summary>
        /// Opens a documentation file.
        /// </summary>
        /// <param name="xml">The content of the file.</param>
        /// <returns>The documentation, or null if this class cannot read the file: it is not UTF-8, or refers to another one.</returns>
        public static XmlDocs? TryOpen(byte[] xml) {
            string start = Encoding.UTF8.GetString(xml.AsSpan(0, Math.Min(xml.Length, 512)));
            int encoding = start.IndexOf("encoding=", StringComparison.OrdinalIgnoreCase);
            bool isUtf8 = !start.Contains('\0')
                && (encoding < 0 || start.AsSpan(encoding + "encoding=".Length + 1).StartsWith("utf-8", StringComparison.OrdinalIgnoreCase));
            return isUtf8 && !start.Contains("redirect=", StringComparison.Ordinal) ? new XmlDocs(xml) : null;
        }

        public string? GetDocumentation(IEntity entity) => GetDocumentation(entity.GetIdString());

        /// <param name="id">The ID of a type or member, such as "T:System.String".</param>
        /// <returns>The XML inside its element, or null if it has no documentation.</returns>
        public string? GetDocumentation(string id) {
            if (!members.TryGetValue(id, out int start)) {
                return null;
            }
            ReadOnlySpan<byte> content = xml.AsSpan(start);
            int end = content.IndexOf("</member>"u8);
            return end < 0 ? null : Encoding.UTF8.GetString(content[..end]);
        }

        static string? ReadName(ReadOnlySpan<byte> attributes) {
            int start = attributes.IndexOf("name="u8) + "name=".Length;
            if (start < "name=".Length || start >= attributes.Length) {
                return null;
            }
            ReadOnlySpan<byte> value = attributes[(start + 1)..];
            int length = value.IndexOf(attributes[start]);      // the same quote
            if (length < 0) {
                return null;
            }
            string name = Encoding.UTF8.GetString(value[..length]);
            return name.Contains('&') ? WebUtility.HtmlDecode(name) : name;
        }
    }
}
