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
using RuntimeSpy.Text.Composition;
using RuntimeSpy.Text.Documents;
using RuntimeSpy.Text.Razor;
using RuntimeSpy.UI.Razor.Iron;
using RuntimeSpy;
using System.ComponentModel.Composition;
using System.Text;
using Zio;

namespace devenv.Editor {
    /// <summary>
    /// Opens text documents in document tabs, shown by the Visual Studio editor on CodeMirror.
    /// </summary>
    /// <remarks>
    /// The editor's composition is made the first time a document opens, since discovering its parts takes a
    /// moment. A document of a file on the VM disk saves back to it with Ctrl+S; an untitled one has nowhere
    /// to save to.
    /// </remarks>
    public sealed class TextEditorService {
        readonly IronRuntime iron;
        Task<TextEditorHost>? host;
        int untitled;

        public TextEditorService(IronRuntime iron) {
            this.iron = iron;
        }

        /// <summary>
        /// Gets the editor host, making it the first time.
        /// </summary>
        public Task<TextEditorHost> GetHostAsync() => host ??= CreateHostAsync();

        /// <summary>
        /// Opens a file of a file system in a document tab, or selects its tab if it is open.
        /// </summary>
        /// <param name="fileSystem">The file system, usually the VM disk.</param>
        /// <param name="path">The path of the file.</param>
        public async Task OpenFileAsync(IFileSystem fileSystem, UPath path) {
            string id = "text-editor:" + path.FullName;
            if (iron.Documents.TryGet(id, out IronDocumentTab? open)) {
                await open.SelectAsync();
                return;
            }
            string text;
            using (Stream stream = fileSystem.OpenFile(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (StreamReader reader = new(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true)) {
                text = await reader.ReadToEndAsync();
            }
            await OpenAsync(id, path.GetName(), text, fileSystem, path);
        }

        /// <summary>
        /// Opens an empty, untitled document.
        /// </summary>
        public Task NewDocumentAsync() {
            untitled++;
            string title = "Untitled" + untitled + ".txt";
            return OpenAsync("text-editor:untitled:" + untitled, title, string.Empty, null, null);
        }

        /// <summary>
        /// Saves a document to its file.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <returns>Whether it was saved: an untitled document has no file.</returns>
        public async Task<bool> SaveAsync(TextEditorDocument document) {
            if (document.FileSystem == null || document.Path is not UPath path) {
                await iron.StatusBar.SetTextAsync(document.Title + " has no file to save to");
                return false;
            }
            string text = document.View.TextBuffer.CurrentSnapshot.GetText();
            using (Stream stream = document.FileSystem.OpenFile(path, FileMode.Create, FileAccess.Write, FileShare.Read)) {
                byte[] bytes = new UTF8Encoding(false).GetBytes(text);
                await stream.WriteAsync(bytes);
            }
            document.MarkSaved();
            await iron.StatusBar.SetTextAsync("Saved " + document.Title);
            return true;
        }

        async Task OpenAsync(string id, string title, string text, IFileSystem? fileSystem, UPath? path) {
            TextEditorHost editorHost = await GetHostAsync();
            ITextBufferFactoryService buffers = editorHost.Composition.GetService<ITextBufferFactoryService>();
            ITextBuffer buffer = buffers.CreateTextBuffer(text, buffers.TextContentType);
            CodeMirrorTextView view = editorHost.CreateTextView(buffer);
            view.FallbackMode = ModeFor(title);
            TextEditorDocument document = new(this, view, title, fileSystem, path);
            IronDocumentTab tab = await iron.Documents.OpenAsync<TextEditorView>(id, title, new Dictionary<string, object?> {
                [nameof(TextEditorView.Document)] = document,
            });
            document.Attach(tab);
        }

        async Task<TextEditorHost> CreateHostAsync() {
            TextEditorComposition composition = await TextEditorComposition.CreateAsync(new[] { typeof(TextEditorService).Assembly });
            foreach (string error in composition.Errors) {
                Console.WriteLine("Text editor composition: " + error);
            }
            return new TextEditorHost(composition);
        }

        /// <summary>
        /// Picks the CodeMirror mode that colors a file, for want of classifiers.
        /// </summary>
        static string ModeFor(string name) {
            return System.IO.Path.GetExtension(name).ToLowerInvariant() switch {
                ".js" => "javascript",
                ".json" => "application/json",
                ".html" or ".htm" => "htmlmixed",
                ".xml" or ".xaml" or ".csproj" or ".props" or ".targets" or ".config" => "xml",
                ".css" => "css",
                _ => "text/plain",
            };
        }
    }

    /// <summary>
    /// A text document open in a document tab.
    /// </summary>
    public sealed class TextEditorDocument {
        readonly TextEditorService service;
        IronDocumentTab? tab;
        bool dirty;

        internal TextEditorDocument(TextEditorService service, CodeMirrorTextView view, string title, IFileSystem? fileSystem, UPath? path) {
            this.service = service;
            View = view;
            Title = title;
            FileSystem = fileSystem;
            Path = path;
            view.TextBuffer.Changed += OnChanged;
            view.Closed += (sender, e) => view.TextBuffer.Changed -= OnChanged;
        }

        /// <summary>
        /// Gets the view of the document.
        /// </summary>
        public CodeMirrorTextView View { get; }

        /// <summary>
        /// Gets the title of its tab, without the mark of unsaved changes.
        /// </summary>
        public string Title { get; }

        /// <summary>
        /// Gets the file system of its file, if it has one.
        /// </summary>
        public IFileSystem? FileSystem { get; }

        /// <summary>
        /// Gets the path of its file, if it has one.
        /// </summary>
        public UPath? Path { get; }

        /// <summary>
        /// Saves the document to its file.
        /// </summary>
        public Task<bool> SaveAsync() => service.SaveAsync(this);

        internal void Attach(IronDocumentTab documentTab) {
            tab = documentTab;
            // The view lives as long as its tab.
            documentTab.Closed += (sender, e) => {
                if (!View.IsClosed) {
                    View.Close();
                }
            };
        }

        internal void MarkSaved() {
            dirty = false;
            _ = tab?.SetTitleAsync(Title);
        }

        void OnChanged(object? sender, TextContentChangedEventArgs e) {
            if (!dirty) {
                dirty = true;
                _ = tab?.SetTitleAsync(Title + " *");
            }
        }
    }

    /// <summary>
    /// Lets the text documents of devenv be <see cref="ITextDocument"/>s of the VM disk.
    /// </summary>
    public sealed class TextEditorHostParts {
        [Export(typeof(TextDocumentFactoryOptions))]
        public TextDocumentFactoryOptions DocumentOptions => new(VM.Instance.Disk.FileSystem);
    }
}
