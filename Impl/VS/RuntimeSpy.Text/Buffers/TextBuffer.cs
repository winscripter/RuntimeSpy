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
using Microsoft.VisualStudio.Utilities;
using RuntimeSpy.Text.Storage;
using Zio;

namespace RuntimeSpy.Text.Buffers {
    /// <summary>
    /// A mutable text with a history of immutable snapshots. Create one with <see cref="TextBufferFactoryService"/>.
    /// </summary>
    /// <remarks>See <see cref="BaseBuffer"/> for how edits and events work.</remarks>
    public sealed class TextBuffer : BaseBuffer {
        internal TextBuffer(IContentType contentType, TextRope text, IExtensionErrorHandler errorHandler, IFileSystem? fileSystem)
            : base(errorHandler, fileSystem) {
            Initialize(v => new TextSnapshot(this, v, contentType, text), text.Length);
        }

        private protected override TextSnapshot CreateSnapshot(TextVersion version, IContentType contentType, TextRope text) {
            return new TextSnapshot(this, version, contentType, text);
        }
    }
}
