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

using Microsoft.VisualStudio.Text;
using System;
using System.Collections.Generic;
using System.Text;
using Zio;

namespace RuntimeSpy.Text.Documents {
    /// <summary>
    /// How a <see cref="TextDocumentFactoryService"/> reaches files.
    /// </summary>
    public sealed class TextDocumentFactoryOptions {
        /// <summary>
        /// Creates options for a file system.
        /// </summary>
        /// <param name="fileSystem">The file system documents are loaded from and saved to.</param>
        public TextDocumentFactoryOptions(IFileSystem fileSystem) {
            FileSystem = fileSystem ?? throw new ArgumentNullException(nameof(fileSystem));
        }

        /// <summary>
        /// Gets the file system documents are loaded from and saved to. Never the host's file system.
        /// </summary>
        public IFileSystem FileSystem { get; }

        /// <summary>
        /// Gets or sets how a document's file path is found in <see cref="FileSystem"/>.
        /// </summary>
        /// <remarks>
        /// When <see langword="null"/>, a Windows path such as <c>C:\Dir\File.txt</c> maps to
        /// <c>/C/Dir/File.txt</c>, the layout of the virtual machine's disk, and names match
        /// case-insensitively, as on Windows. A path starting with <c>/</c> is used as is.
        /// </remarks>
        public Func<string, UPath>? ResolvePath { get; set; }

        /// <summary>
        /// Gets or sets a check run before a document writes a file, with the path and the number of bytes.
        /// Throw from it, usually an <see cref="System.IO.IOException"/>, to refuse the write, such as when it
        /// would exceed the disk quota.
        /// </summary>
        public Action<UPath, long>? BeforeWrite { get; set; }

        /// <summary>
        /// Gets or sets a callback run after a document wrote a file, such as to recompute the disk usage.
        /// </summary>
        public Action<UPath>? AfterWrite { get; set; }

        /// <summary>
        /// Gets or sets the encoding of files that have no byte order mark, are not valid UTF-8 (or UTF-8
        /// detection is off), and that no encoding detector recognized. UTF-8 without a byte order mark
        /// when <see langword="null"/>.
        /// </summary>
        public Encoding? DefaultEncoding { get; set; }

        /// <summary>
        /// Gets the extensions that recognize encodings, asked in order after the byte order mark is checked.
        /// </summary>
        public IList<IEncodingDetector> EncodingDetectors { get; } = new List<IEncodingDetector>();

        /// <summary>
        /// Gets or sets the handler of exceptions thrown by document event handlers;
        /// <see cref="ExtensionErrorHandler.Default"/> when <see langword="null"/>.
        /// </summary>
        public IExtensionErrorHandler? ErrorHandler { get; set; }
    }
}
