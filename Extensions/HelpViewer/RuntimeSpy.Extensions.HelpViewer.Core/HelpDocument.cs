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
using RuntimeSpy.Extensions.HelpViewer.Core.Hlp;
using System;
using System.Collections.Generic;
using System.IO;

namespace RuntimeSpy.Extensions.HelpViewer.Core {
    /// <summary>
    /// A help file of any supported format, seen the way a viewer needs it: a title, a table of contents,
    /// an index, and pages rendered as HTML.
    /// </summary>
    public abstract class HelpDocument : IDisposable {
        public abstract HelpFormat Format { get; }

        public abstract string Title { get; }

        /// <summary>
        /// Gets the page shown when the file opens.
        /// </summary>
        public abstract string? HomePath { get; }

        public abstract IReadOnlyList<HelpContentsNode> Contents { get; }

        public abstract IReadOnlyList<HelpIndexEntry> Index { get; }

        /// <summary>
        /// Renders a page.
        /// </summary>
        /// <param name="path">The page path, without a <c>#fragment</c>.</param>
        /// <returns>The page, or <see langword="null"/> if it does not exist.</returns>
        public abstract HelpPage? GetPage(string path);

        /// <summary>
        /// Resolves a link found on a page.
        /// </summary>
        /// <param name="currentPath">The path of the page that holds the link.</param>
        /// <param name="href">The link exactly as written in the page.</param>
        /// <returns>The target path, possibly with a <c>#fragment</c>, or <see langword="null"/> if the link leaves the help file.</returns>
        public abstract string? ResolveLink(string currentPath, string href);

        /// <summary>
        /// Opens a help file, telling the format apart by its signature.
        /// </summary>
        /// <param name="stream">A readable, seekable stream. A CHM file keeps reading from it, so it must stay open.</param>
        /// <returns>The help document. Dispose it to close the stream.</returns>
        /// <exception cref="InvalidDataException">The stream is neither a CHM nor a WinHelp file.</exception>
        public static HelpDocument Open(Stream stream) {
            byte[] signature = new byte[4];
            stream.Position = 0;
            int read = stream.Read(signature, 0, 4);
            stream.Position = 0;
            if ((read == 4) && (signature[0] == (byte)'I') && (signature[1] == (byte)'T') && (signature[2] == (byte)'S') && (signature[3] == (byte)'F')) {
                return new ChmHelpDocument(ChmFile.Open(stream));
            }
            if ((read == 4) && (BitConverter.ToInt32(signature, 0) == HlpFile.Magic)) {
                HlpFile file = HlpFile.Load(stream);
                stream.Dispose();
                return new HlpHelpDocument(file);
            }
            throw new InvalidDataException("The file is neither a Compiled HTML Help (.chm) file nor a WinHelp (.hlp) file.");
        }

        /// <summary>
        /// Splits a path into the page and its <c>#fragment</c>.
        /// </summary>
        /// <param name="path">The path, possibly with a fragment.</param>
        /// <param name="fragment">The fragment without the <c>#</c>, or <see langword="null"/>.</param>
        /// <returns>The page path.</returns>
        public static string SplitFragment(string path, out string? fragment) {
            int hash = path.IndexOf('#');
            if (hash < 0) {
                fragment = null;
                return path;
            }
            fragment = path.Substring(hash + 1);
            return path.Substring(0, hash);
        }

        public virtual void Dispose() {
        }
    }
}
