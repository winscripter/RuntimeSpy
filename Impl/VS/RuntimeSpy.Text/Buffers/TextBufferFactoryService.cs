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

using Microsoft;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Utilities;
using RuntimeSpy.Text.Images;
using RuntimeSpy.Text.Storage;
using System;
using System.ComponentModel.Composition;
using System.IO;
using System.Linq;
using Zio;

namespace RuntimeSpy.Text.Buffers {
    /// <summary>
    /// Creates text buffers.
    /// </summary>
    [Export(typeof(ITextBufferFactoryService))]
    [Export(typeof(ITextBufferFactoryService2))]
    [Export(typeof(ITextBufferFactoryService3))]
    [Export(typeof(TextBufferFactoryService))]
    public sealed class TextBufferFactoryService : ITextBufferFactoryService2, ITextBufferFactoryService3 {
        /// <summary>
        /// The name of the content type of all text, <c>text</c>.
        /// </summary>
        public const string TextContentTypeName = "text";

        /// <summary>
        /// The name of the content type of text without a language, <c>plaintext</c>.
        /// </summary>
        public const string PlaintextContentTypeName = "plaintext";

        /// <summary>
        /// The name of the content type of text that no extension should handle, <c>inert</c>.
        /// </summary>
        public const string InertContentTypeName = "inert";

        readonly IExtensionErrorHandler errorHandler;
        readonly IFileSystem? fileSystem;

        /// <summary>
        /// Creates the factory.
        /// </summary>
        /// <param name="contentTypeRegistry">The registry to take the <c>text</c>, <c>plaintext</c> and <c>inert</c> content types from. They are added to it if missing.</param>
        /// <param name="errorHandler">Receives the exceptions thrown by event handlers of the buffers. <see cref="ExtensionErrorHandler.Default"/> when <see langword="null"/>.</param>
        /// <param name="fileSystem">
        /// The file system that <see cref="ITextSnapshot2.SaveToFile"/> writes to, or <see langword="null"/> to not support it.
        /// It should enforce a storage quota, such as the virtual machine's disk.
        /// </param>
        [ImportingConstructor]
        public TextBufferFactoryService(
            IContentTypeRegistryService contentTypeRegistry,
            [Import(AllowDefault = true)] IExtensionErrorHandler? errorHandler = null,
            [Import(AllowDefault = true)] IFileSystem? fileSystem = null) {
            Requires.NotNull(contentTypeRegistry, nameof(contentTypeRegistry));
            this.errorHandler = errorHandler ?? ExtensionErrorHandler.Default;
            this.fileSystem = fileSystem;
            TextContentType = GetOrAddContentType(contentTypeRegistry, TextContentTypeName);
            PlaintextContentType = GetOrAddContentType(contentTypeRegistry, PlaintextContentTypeName, TextContentTypeName);
            InertContentType = GetOrAddContentType(contentTypeRegistry, InertContentTypeName);
        }

        internal IExtensionErrorHandler ErrorHandler => errorHandler;

        internal IFileSystem? FileSystem => fileSystem;

        /// <summary>
        /// Raised after a buffer was created.
        /// </summary>
        public event EventHandler<TextBufferCreatedEventArgs>? TextBufferCreated;

        /// <summary>
        /// Gets the <c>text</c> content type, the base of all text content types.
        /// </summary>
        public IContentType TextContentType { get; }

        /// <summary>
        /// Gets the <c>plaintext</c> content type, for text without a language.
        /// </summary>
        public IContentType PlaintextContentType { get; }

        /// <summary>
        /// Gets the <c>inert</c> content type, for text that no extension should handle.
        /// </summary>
        public IContentType InertContentType { get; }

        /// <summary>
        /// Creates an empty <c>text</c> buffer.
        /// </summary>
        /// <returns>The buffer.</returns>
        public ITextBuffer CreateTextBuffer() => CreateTextBuffer(TextRope.Empty, TextContentType);

        /// <summary>
        /// Creates an empty buffer.
        /// </summary>
        /// <param name="contentType">The content type.</param>
        /// <returns>The buffer.</returns>
        public ITextBuffer CreateTextBuffer(IContentType contentType) => CreateTextBuffer(TextRope.Empty, contentType);

        /// <summary>
        /// Creates a buffer holding a text.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="contentType">The content type.</param>
        /// <returns>The buffer.</returns>
        public ITextBuffer CreateTextBuffer(string text, IContentType contentType) {
            Requires.NotNull(text, nameof(text));
            return CreateTextBuffer(TextRope.Create(text), contentType);
        }

        /// <summary>
        /// Creates a buffer holding the rest of a reader.
        /// </summary>
        /// <param name="reader">The reader. It is read to its end but not disposed.</param>
        /// <param name="contentType">The content type.</param>
        /// <returns>The buffer.</returns>
        public ITextBuffer CreateTextBuffer(TextReader reader, IContentType contentType) => CreateTextBuffer(reader, contentType, -1, null, false);

        /// <summary>
        /// Creates a buffer holding the rest of a reader.
        /// </summary>
        /// <param name="reader">The reader. It is read to its end but not disposed.</param>
        /// <param name="contentType">The content type.</param>
        /// <param name="length">The expected length, used only as a hint.</param>
        /// <param name="traceId">A name for diagnostics, such as the file path. Not used.</param>
        /// <returns>The buffer.</returns>
        public ITextBuffer CreateTextBuffer(TextReader reader, IContentType contentType, long length, string? traceId) {
            return CreateTextBuffer(reader, contentType, length, traceId, false);
        }

        /// <summary>
        /// Creates a buffer holding the rest of a reader.
        /// </summary>
        /// <param name="reader">The reader. It is read to its end but not disposed.</param>
        /// <param name="contentType">The content type.</param>
        /// <param name="length">The expected length, used only as a hint.</param>
        /// <param name="traceId">A name for diagnostics, such as the file path. Not used.</param>
        /// <param name="throwOnInvalidCharacters">Whether to throw when the text contains a null character, a sign of binary content.</param>
        /// <returns>The buffer.</returns>
        /// <exception cref="InvalidDataException"><paramref name="throwOnInvalidCharacters"/> is <see langword="true"/> and the text contains a null character.</exception>
        public ITextBuffer CreateTextBuffer(TextReader reader, IContentType contentType, long length, string? traceId, bool throwOnInvalidCharacters) {
            Requires.NotNull(reader, nameof(reader));
            TextRope text = TextRope.Create(reader, out bool containsNull);
            if (containsNull && throwOnInvalidCharacters) {
                throw new InvalidDataException("The text contains a null character" + (traceId == null ? "." : " (" + traceId + ")."));
            }
            return CreateTextBuffer(text, contentType);
        }

        /// <summary>
        /// Creates a buffer holding a copy of a span of a snapshot.
        /// </summary>
        /// <param name="span">The span. Its text is shared, not copied, when it comes from a <see cref="TextBuffer"/>.</param>
        /// <param name="contentType">The content type.</param>
        /// <returns>The buffer.</returns>
        public ITextBuffer CreateTextBuffer(SnapshotSpan span, IContentType contentType) {
            Requires.Argument(span.Snapshot != null, nameof(span), "The span has no snapshot.");
            TextRope text = span.Snapshot is TextSnapshot snapshot
                ? snapshot.Rope.Substring(span.Start, span.Length)
                : TextRope.Create(span.GetText());
            return CreateTextBuffer(text, contentType);
        }

        /// <summary>
        /// Creates a buffer holding a text image.
        /// </summary>
        /// <param name="image">The image. Its text is shared, not copied, when it is a <see cref="TextImage"/>.</param>
        /// <param name="contentType">The content type.</param>
        /// <returns>The buffer.</returns>
        public ITextBuffer CreateTextBuffer(ITextImage image, IContentType contentType) {
            Requires.NotNull(image, nameof(image));
            TextRope text = image is TextImage ours ? ours.Rope : TextRope.Create(image.GetText(new Span(0, image.Length)));
            return CreateTextBuffer(text, contentType);
        }

        ITextBuffer CreateTextBuffer(TextRope text, IContentType contentType) {
            Requires.NotNull(contentType, nameof(contentType));
            TextBuffer buffer = new(contentType, text, errorHandler, fileSystem);
            EventHandler<TextBufferCreatedEventArgs>? created = TextBufferCreated;
            if (created != null) {
                TextBufferCreatedEventArgs args = new(buffer);
                foreach (EventHandler<TextBufferCreatedEventArgs> handler in created.GetInvocationList()) {
                    try {
                        handler(this, args);
                    } catch (Exception e) {
                        errorHandler.HandleError(handler, e);
                    }
                }
            }
            return buffer;
        }

        internal static IContentType GetOrAddContentType(IContentTypeRegistryService registry, string name, params string[] baseTypes) {
            // Content type names are case-insensitive in Visual Studio.
            IContentType? existing = registry.ContentTypes.FirstOrDefault(t => string.Equals(t.TypeName, name, StringComparison.OrdinalIgnoreCase));
            return existing ?? registry.AddContentType(name, baseTypes);
        }
    }
}
