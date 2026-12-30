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
using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text;
using Zio;

namespace RuntimeSpy.Text.Documents {
    /// <summary>
    /// Creates text documents: buffers loaded from, and saved to, files of a Zio file system.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Files never come from the host's file system: <see cref="TextDocumentFactoryOptions.FileSystem"/>
    /// is usually the virtual machine's disk. That disk does not charge writes made from outside the
    /// virtual machine against its quota, so give the factory
    /// <see cref="TextDocumentFactoryOptions.BeforeWrite"/> and <see cref="TextDocumentFactoryOptions.AfterWrite"/>
    /// hooks that check and recompute it.
    /// </para>
    /// <para>
    /// The encoding of a file is found from its byte order mark, then by the encoding detectors, then by
    /// checking whether it is valid UTF-8 (when asked to), and is otherwise the default encoding.
    /// </para>
    /// </remarks>
    [System.ComponentModel.Composition.Export(typeof(ITextDocumentFactoryService))]
    [System.ComponentModel.Composition.Export(typeof(ITextDocumentFactoryService2))]
    public sealed class TextDocumentFactoryService : ITextDocumentFactoryService2 {
        readonly ITextBufferFactoryService bufferFactory;
        readonly TextDocumentFactoryOptions options;
        readonly IFileSystem fileSystem;
        readonly Encoding defaultEncoding;

        /// <summary>
        /// Creates the factory.
        /// </summary>
        /// <param name="bufferFactory">Creates the buffers of the documents.</param>
        /// <param name="options">The file system and how to use it.</param>
        [System.ComponentModel.Composition.ImportingConstructor]
        public TextDocumentFactoryService(ITextBufferFactoryService bufferFactory, TextDocumentFactoryOptions options) {
            this.bufferFactory = bufferFactory ?? throw new ArgumentNullException(nameof(bufferFactory));
            this.options = options ?? throw new ArgumentNullException(nameof(options));
            fileSystem = options.FileSystem;
            defaultEncoding = options.DefaultEncoding ?? new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
            ErrorHandler = options.ErrorHandler ?? ExtensionErrorHandler.Default;
        }

        /// <summary>
        /// Raised after a document was created.
        /// </summary>
        public event EventHandler<TextDocumentEventArgs>? TextDocumentCreated;

        /// <summary>
        /// Raised after a document was disposed.
        /// </summary>
        public event EventHandler<TextDocumentEventArgs>? TextDocumentDisposed;

        internal IExtensionErrorHandler ErrorHandler { get; }

        /// <summary>
        /// Loads a file into a new document, detecting its encoding (UTF-8 included).
        /// </summary>
        /// <param name="filePath">The path of the file.</param>
        /// <param name="contentType">The content type of the buffer.</param>
        /// <returns>The document.</returns>
        public ITextDocument CreateAndLoadTextDocument(string filePath, IContentType contentType) {
            return Load(filePath, contentType, null, true, false, out _);
        }

        /// <summary>
        /// Loads a file into a new document, with a given encoding.
        /// </summary>
        /// <param name="filePath">The path of the file.</param>
        /// <param name="contentType">The content type of the buffer.</param>
        /// <param name="encoding">The encoding. A byte order mark of this encoding at the start of the file is skipped.</param>
        /// <param name="characterSubstitutionsOccurred">Set to whether some bytes could not be decoded.</param>
        /// <returns>The document.</returns>
        public ITextDocument CreateAndLoadTextDocument(string filePath, IContentType contentType, Encoding encoding, out bool characterSubstitutionsOccurred) {
            Requires.NotNull(encoding, nameof(encoding));
            return Load(filePath, contentType, encoding, false, false, out characterSubstitutionsOccurred);
        }

        /// <summary>
        /// Loads a file into a new document, detecting its encoding.
        /// </summary>
        /// <param name="filePath">The path of the file.</param>
        /// <param name="contentType">The content type of the buffer.</param>
        /// <param name="attemptUtf8Detection">Whether to read the file as UTF-8 when it is valid UTF-8.</param>
        /// <param name="characterSubstitutionsOccurred">Set to whether some bytes could not be decoded.</param>
        /// <returns>The document.</returns>
        public ITextDocument CreateAndLoadTextDocument(string filePath, IContentType contentType, bool attemptUtf8Detection, out bool characterSubstitutionsOccurred) {
            return Load(filePath, contentType, null, attemptUtf8Detection, false, out characterSubstitutionsOccurred);
        }

        /// <summary>
        /// Loads a file into a new document, detecting its encoding.
        /// </summary>
        /// <param name="filePath">The path of the file.</param>
        /// <param name="contentType">The content type of the buffer.</param>
        /// <param name="attemptUtf8Detection">Whether to read the file as UTF-8 when it is valid UTF-8.</param>
        /// <param name="allowCompressedStorage">Ignored, as in Visual Studio.</param>
        /// <param name="throwOnInvalidCharactersIfUnknownEncoding">
        /// Whether to throw when the encoding could not be detected and the file has bytes that
        /// could not be decoded, or null characters (which suggest a binary file).
        /// </param>
        /// <param name="characterSubstitutionsOccurred">Set to whether some bytes could not be decoded.</param>
        /// <returns>The document.</returns>
        public ITextDocument CreateAndLoadTextDocument(
            string filePath,
            IContentType contentType,
            bool attemptUtf8Detection,
            bool allowCompressedStorage,
            bool throwOnInvalidCharactersIfUnknownEncoding,
            out bool characterSubstitutionsOccurred) {
            return Load(filePath, contentType, null, attemptUtf8Detection, throwOnInvalidCharactersIfUnknownEncoding, out characterSubstitutionsOccurred);
        }

        /// <summary>
        /// Ties an existing buffer to a file, without saving it. The document starts clean.
        /// </summary>
        /// <param name="textBuffer">The buffer.</param>
        /// <param name="filePath">The path to save to.</param>
        /// <returns>The document.</returns>
        /// <exception cref="InvalidOperationException">The buffer already has a document.</exception>
        public ITextDocument CreateTextDocument(ITextBuffer textBuffer, string filePath) {
            Requires.NotNull(textBuffer, nameof(textBuffer));
            Requires.NotNullOrEmpty(filePath, nameof(filePath));
            if (TryGetTextDocument(textBuffer, out _)) {
                throw new InvalidOperationException("The text buffer already has a text document.");
            }
            UPath path = Resolve(filePath);
            DateTime saved = fileSystem.FileExists(path) ? GetLastWriteTime(path) : DateTime.MinValue;
            return Created(new TextDocument(this, textBuffer, filePath, defaultEncoding, saved));
        }

        /// <summary>
        /// Gets the document of a buffer.
        /// </summary>
        /// <param name="textBuffer">The buffer.</param>
        /// <param name="textDocument">Set to the document, if the buffer has one.</param>
        /// <returns>Whether the buffer has a document.</returns>
        public bool TryGetTextDocument(ITextBuffer textBuffer, [NotNullWhen(true)] out ITextDocument? textDocument) {
            Requires.NotNull(textBuffer, nameof(textBuffer));
            return textBuffer.Properties.TryGetProperty(typeof(ITextDocument), out textDocument);
        }

        internal byte[] ReadFile(string filePath, out UPath path) {
            path = Resolve(filePath);
            if (!fileSystem.FileExists(path)) {
                throw new FileNotFoundException("The file '" + filePath + "' does not exist.", filePath);
            }
            return fileSystem.ReadAllBytes(path);
        }

        internal DateTime WriteFile(string filePath, byte[] bytes, bool overwrite, bool createFolder) {
            UPath path = Resolve(filePath);
            if (!overwrite && fileSystem.FileExists(path)) {
                throw new IOException("The file '" + filePath + "' already exists.");
            }
            UPath folder = path.GetDirectory();
            if (!fileSystem.DirectoryExists(folder)) {
                if (!createFolder) {
                    throw new DirectoryNotFoundException("The folder of '" + filePath + "' does not exist.");
                }
                fileSystem.CreateDirectory(folder);
            }
            options.BeforeWrite?.Invoke(path, bytes.Length);
            fileSystem.WriteAllBytes(path, bytes);
            options.AfterWrite?.Invoke(path);
            return GetLastWriteTime(path);
        }

        internal DateTime GetLastWriteTime(UPath path) => fileSystem.GetLastWriteTime(path).ToUniversalTime();

        internal void OnDisposed(TextDocument document) => Raise(TextDocumentDisposed, new TextDocumentEventArgs(document));

        ITextDocument Load(string filePath, IContentType contentType, Encoding? encoding, bool attemptUtf8Detection, bool throwOnInvalid, out bool substitutions) {
            Requires.NotNullOrEmpty(filePath, nameof(filePath));
            Requires.NotNull(contentType, nameof(contentType));
            byte[] bytes = ReadFile(filePath, out UPath path);
            int preamble;
            bool wellDefined = true;
            if (encoding != null) {
                preamble = TextFileCodec.GetPreambleLength(bytes, encoding);
            } else {
                encoding = TextFileCodec.Detect(bytes, options.EncodingDetectors, attemptUtf8Detection, defaultEncoding, out preamble, out wellDefined);
            }
            string text = TextFileCodec.Decode(bytes, preamble, encoding, out substitutions);
            if (throwOnInvalid && !wellDefined && (substitutions || text.IndexOf('\0') >= 0)) {
                throw new InvalidDataException("The file '" + filePath + "' does not look like text in a known encoding.");
            }
            ITextBuffer buffer = bufferFactory.CreateTextBuffer(text, contentType);
            return Created(new TextDocument(this, buffer, filePath, encoding, GetLastWriteTime(path)));
        }

        TextDocument Created(TextDocument document) {
            Raise(TextDocumentCreated, new TextDocumentEventArgs(document));
            return document;
        }

        void Raise(EventHandler<TextDocumentEventArgs>? handlers, TextDocumentEventArgs args) {
            if (handlers == null) {
                return;
            }
            foreach (EventHandler<TextDocumentEventArgs> handler in handlers.GetInvocationList()) {
                try {
                    handler(this, args);
                } catch (Exception e) {
                    ErrorHandler.HandleError(handler, e);
                }
            }
        }

        UPath Resolve(string filePath) => options.ResolvePath != null ? options.ResolvePath(filePath) : ResolveDefault(filePath);

        /// <summary>
        /// Maps <c>C:\Dir\File.txt</c> to <c>/C/Dir/File.txt</c>, matching existing names case-insensitively.
        /// </summary>
        UPath ResolveDefault(string filePath) {
            string path = filePath.Replace('\\', '/');
            if (path.Length >= 2 && char.IsLetter(path[0]) && path[1] == ':') {
                path = "/" + char.ToUpperInvariant(path[0]).ToString() + "/" + path.Substring(2).TrimStart('/');
            } else if (!path.StartsWith("/", StringComparison.Ordinal)) {
                path = "/" + path;
            }
            UPath logical = new UPath(path).ToAbsolute();
            UPath current = UPath.Root;
            foreach (string segment in logical.FullName.Split('/', StringSplitOptions.RemoveEmptyEntries)) {
                current = FindEntry(current, segment);
            }
            return current;
        }

        UPath FindEntry(UPath directory, string name) {
            UPath exact = UPath.Combine(directory, name);
            if (fileSystem.FileExists(exact) || fileSystem.DirectoryExists(exact) || !fileSystem.DirectoryExists(directory)) {
                return exact;
            }
            foreach (UPath entry in fileSystem.EnumeratePaths(directory, "*", SearchOption.TopDirectoryOnly, SearchTarget.Both)) {
                if (string.Equals(entry.GetName(), name, StringComparison.OrdinalIgnoreCase)) {
                    return entry;
                }
            }
            return exact;
        }
    }
}
