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
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Operations;
using RuntimeSpy.Text.Buffers;
using System;
using System.ComponentModel.Composition;
using System.IO;
using Zio;

namespace RuntimeSpy.Text.Editor {
    /// <summary>
    /// Gives each text view its editor operations.
    /// </summary>
    /// <remarks>
    /// The operations of a view are made once and kept in its properties. They undo through the buffer's undo
    /// manager when there is an <see cref="ITextBufferUndoManagerProvider"/>, cut and paste with the exported
    /// <see cref="IEditorClipboard"/> or else <see cref="InMemoryEditorClipboard.Shared"/>, and insert files
    /// from the file system of the buffer's factory.
    /// </remarks>
    [Export(typeof(IEditorOperationsFactoryService))]
    public sealed class EditorOperationsFactoryService : IEditorOperationsFactoryService {
        readonly ITextBufferUndoManagerProvider? undoProvider;

        /// <summary>
        /// Creates the service.
        /// </summary>
        /// <param name="navigatorSelector">Gives the word navigation of buffers.</param>
        /// <param name="undoProvider">Gives the undo histories of buffers; with none, edits are not undoable.</param>
        /// <param name="smartIndentation">Gives the smart indentation of lines; with none, new lines copy the indentation of the line before.</param>
        /// <param name="searchService">Finds the matches of <see cref="IEditorOperations.ReplaceAllMatches"/>; with none, nothing is replaced.</param>
        /// <param name="clipboard">The clipboard; <see cref="InMemoryEditorClipboard.Shared"/> when <see langword="null"/>.</param>
        [ImportingConstructor]
        public EditorOperationsFactoryService(
            ITextStructureNavigatorSelectorService navigatorSelector,
            [Import(AllowDefault = true)] ITextBufferUndoManagerProvider? undoProvider = null,
            [Import(AllowDefault = true)] ISmartIndentationService? smartIndentation = null,
            [Import(AllowDefault = true)] ITextSearchService2? searchService = null,
            [Import(AllowDefault = true)] IEditorClipboard? clipboard = null) {
            NavigatorSelector = navigatorSelector ?? throw new ArgumentNullException(nameof(navigatorSelector));
            this.undoProvider = undoProvider;
            SmartIndentation = smartIndentation;
            SearchService = searchService;
            Clipboard = clipboard ?? InMemoryEditorClipboard.Shared;
        }

        /// <summary>
        /// Gets the clipboard the operations use.
        /// </summary>
        public IEditorClipboard Clipboard { get; }

        internal ITextStructureNavigatorSelectorService NavigatorSelector { get; }

        internal ISmartIndentationService? SmartIndentation { get; }

        internal ITextSearchService2? SearchService { get; }

        /// <summary>
        /// Gets the operations of a view.
        /// </summary>
        /// <param name="textView">The view.</param>
        /// <returns>The operations, made the first time.</returns>
        public IEditorOperations GetEditorOperations(ITextView textView) {
            Requires.NotNull(textView, nameof(textView));
            return textView.Properties.GetOrCreateSingletonProperty(typeof(EditorOperations), () => new EditorOperations(textView, this));
        }

        internal ITextUndoHistory? GetUndoHistory(ITextBuffer buffer) => undoProvider?.GetTextBufferUndoManager(buffer).TextBufferUndoHistory;

        internal static string ReadFile(ITextBuffer buffer, string filePath) {
            IFileSystem fileSystem = (buffer as BaseBuffer)?.FileSystem
                ?? throw new NotSupportedException("This text buffer was created without a file system, so files cannot be inserted into it.");
            UPath path = UPath.Combine(UPath.Root, filePath);
            if (!fileSystem.FileExists(path)) {
                throw new FileNotFoundException("The file '" + filePath + "' does not exist.", filePath);
            }
            using Stream stream = fileSystem.OpenFile(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using StreamReader reader = new(stream, detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd();
        }
    }
}
