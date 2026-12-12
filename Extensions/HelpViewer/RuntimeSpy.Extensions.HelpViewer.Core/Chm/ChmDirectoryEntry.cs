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

namespace RuntimeSpy.Extensions.HelpViewer.Core.Chm {
    /// <summary>
    /// A file or folder in the directory of a CHM file.
    /// </summary>
    public sealed class ChmDirectoryEntry {
        public ChmDirectoryEntry(string name, int section, long offset, long length) {
            Name = name;
            Section = section;
            Offset = offset;
            Length = length;
        }

        /// <summary>
        /// Gets the full path, such as <c>/html/intro.htm</c> or <c>::DataSpace/NameList</c>. Folders end with a slash.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Gets the content section: 0 for uncompressed, 1 for LZX compressed.
        /// </summary>
        public int Section { get; }

        /// <summary>
        /// Gets the offset of the file in its content section.
        /// </summary>
        public long Offset { get; }

        /// <summary>
        /// Gets the length of the file, uncompressed.
        /// </summary>
        public long Length { get; }

        /// <summary>
        /// Gets whether this entry is a folder.
        /// </summary>
        public bool IsDirectory => Name.EndsWith("/", StringComparison.Ordinal);

        /// <summary>
        /// Gets whether this entry is internal to the format (<c>::DataSpace</c> storage, <c>#SYSTEM</c>,
        /// <c>$FIftiMain</c> and so on) rather than content written by the help author.
        /// </summary>
        public bool IsInternal =>
            Name.StartsWith("::", StringComparison.Ordinal)
            || Name.StartsWith("/#", StringComparison.Ordinal)
            || Name.StartsWith("/$", StringComparison.Ordinal);

        public override string ToString() => $"{Name} (section {Section}, offset {Offset}, {Length} bytes)";
    }
}
