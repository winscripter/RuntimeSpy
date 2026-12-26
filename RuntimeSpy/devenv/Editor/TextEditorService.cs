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

using devenv.Explorer;
using Microsoft.VisualStudio.Text;
using RuntimeSpy;
using RuntimeSpy.Contracts.Application.Menus;
using RuntimeSpy.Text.Commanding;
using RuntimeSpy.Text.Composition;
using RuntimeSpy.Text.Documents;
using RuntimeSpy.Text.Razor;
using RuntimeSpy.UI.Razor.Iron;
using RuntimeSpy.UI.Razor.Menus;
using RuntimeSpy.VirtualMachine;
using System.ComponentModel.Composition;
using Zio;

namespace devenv.Editor {
    /// <summary>
    /// Opens files of the VM disk in document tabs: text in the Visual Studio editor on CodeMirror, and
    /// anything else in the read-only preview.
    /// </summary>
    public sealed class TextEditorService {
        const string CAPTION = "RuntimeSpy";

        /// <summary>
        /// Larger files open in the preview, which shows only their beginning.
        /// </summary>
        const long MAX_TEXT_BYTES = 4 * 1024 * 1024;

        readonly IronRuntime iron;
        readonly List<TextEditorDocument> documents = new();
        readonly SemaphoreSlim opening = new(1, 1);
        Task<TextEditorHost>? host;
        TextEditorDocument? lastFocused;
        int lastId;

        public TextEditorService(IronRuntime iron) {
            this.iron = iron;
        }

        static IFileSystem FileSystem => VM.Instance.Disk.FileSystem;

        /// <summary>
        /// Gets the editor host, making it the first time: discovering the editor's parts takes a moment.
        /// </summary>
        /// <returns>The host.</returns>
        public Task<TextEditorHost> GetHostAsync() {
            if (host is null || host.IsFaulted) {
                host = CreateHostAsync();
            }
            return host;
        }

        /// <summary>
        /// Makes Save, Save All, Undo, Redo and Select All of the menu bar work on the documents of this service.
        /// Call it once, after the built-in menus are registered.
        /// </summary>
        public void HookMenus() {
            Hook(BuiltInMenus.Save, document => SaveAsync(document));
            Hook(BuiltInMenus.Undo, document => PressAsync(document, "z"));
            Hook(BuiltInMenus.Redo, document => PressAsync(document, "y"));
            Hook(BuiltInMenus.SelectAll, document => PressAsync(document, "a"));
            if (BuiltInMenus.SaveAll is IMenuItem saveAll) {
                saveAll.Clicked += _ => SaveAllAsync();
            }

            void Hook(IMenuItem? item, Func<TextEditorDocument, Task> action) {
                if (item is null) {
                    return;
                }
                item.Clicked += async _ => {
                    if (await GetActiveAsync() is TextEditorDocument document) {
                        await action(document);
                    }
                };
            }
        }

        /// <summary>
        /// Opens a file for editing, or selects its tab if it is open. A file that is not text, or is very large,
        /// opens in the preview instead.
        /// </summary>
        /// <param name="path">The path of the file on the VM disk.</param>
        /// <returns>A task that completes when the tab is shown.</returns>
        /// <exception cref="IOException">The file could not be read.</exception>
        public async Task OpenFileAsync(UPath path) {
            // One at a time: a second double-click during a slow first open must not open the file twice.
            await opening.WaitAsync();
            try {
                if (documents.Find(x => IsSame(x.Path, path)) is TextEditorDocument open) {
                    if (!open.File.IsDirty && open.IsChangedOnDisk) {
                        open.File.Reload(EditOptions.DefaultMinimalChange);
                    }
                    await open.Tab.SelectAsync();
                    return;
                }

                TextEditorHost editorHost = await GetHostAsync();
                if (!TryLoad(editorHost, path, out ITextDocument? file)) {
                    await OpenPreviewAsync(path);
                    return;
                }
                CodeMirrorTextView view = editorHost.CreateTextView(file.TextBuffer);
                view.FallbackMode = ModeFor(path.GetName());
                TextEditorDocument document = new(this, view, file);
                try {
                    IronDocumentTab tab = await iron.Documents.OpenAsync<TextEditorView>("text-editor:" + ++lastId, document.Title, new Dictionary<string, object?> {
                        [nameof(TextEditorView.Document)] = document
                    });
                    documents.Add(document);
                    document.Attach(tab);
                } catch {
                    document.Release();
                    throw;
                }
            } finally {
                opening.Release();
            }
        }

        /// <summary>
        /// Opens the read-only preview of a file (text, or a hex dump), or selects its tab if it is open.
        /// </summary>
        /// <param name="path">The path of the file on the VM disk.</param>
        /// <returns>A task that completes when the tab is shown.</returns>
        public Task OpenPreviewAsync(UPath path) {
            return iron.Documents.OpenAsync<FilePreviewView>("file:" + path.FullName, path.GetName() + " [Preview]", new Dictionary<string, object?> {
                [nameof(FilePreviewView.FileSystem)] = FileSystem,
                [nameof(FilePreviewView.Path)] = path
            });
        }

        /// <summary>
        /// Saves a document to its file. The user is told if that fails, and asked first if something else
        /// changed the file in the meantime, such as a program in the VM.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <returns>Whether it was saved.</returns>
        public async Task<bool> SaveAsync(TextEditorDocument document) {
            try {
                if (document.IsChangedOnDisk) {
                    IronDialogResult answer = await IronMessageBox.ShowAsync(
                        $"'{ExplorerPaths.ToDisplay(document.Path)}' was changed outside the editor.\n\nReplace it with the text in the editor?",
                        CAPTION, IronMessageBoxButtons.YesNo, IronMessageBoxIcon.Warning);
                    // The box is not modal, so the tab may be gone by now.
                    if (answer != IronDialogResult.Yes || document.Tab.IsClosed) {
                        return false;
                    }
                }
                document.File.Save();
                await iron.StatusBar.SetTextAsync("Saved " + document.Title);
                return true;
            } catch (Exception ex) {
                Console.WriteLine(ex);
                await IronMessageBox.ShowAsync($"'{document.Title}' could not be saved.\n\n{ex.Message}", CAPTION, IronMessageBoxButtons.OK, IronMessageBoxIcon.Error);
                return false;
            }
        }

        /// <summary>
        /// Saves every document with unsaved changes.
        /// </summary>
        /// <returns>A task that completes when they were saved, or the user was told why not.</returns>
        public async Task SaveAllAsync() {
            foreach (TextEditorDocument document in documents.Where(x => x.File.IsDirty).ToArray()) {
                await SaveAsync(document);
            }
        }

        /// <summary>
        /// Keeps open documents on their files after a file, or a folder they are in, was renamed or moved.
        /// </summary>
        /// <param name="oldPath">The path before.</param>
        /// <param name="newPath">The path now.</param>
        public void OnMoved(UPath oldPath, UPath newPath) {
            foreach (TextEditorDocument document in documents) {
                string path = document.Path.FullName;
                if (IsSame(document.Path, oldPath)) {
                    document.Rename(newPath);
                } else if (path.StartsWith(oldPath.FullName + "/", StringComparison.OrdinalIgnoreCase)) {
                    document.Rename(newPath.FullName + path.Substring(oldPath.FullName.Length));
                }
            }
        }

        internal void OnFocused(TextEditorDocument document) => lastFocused = document;

        internal void OnClosed(TextEditorDocument document) {
            documents.Remove(document);
            if (lastFocused == document) {
                lastFocused = null;
            }
        }

        async Task<TextEditorDocument?> GetActiveAsync() {
            string? id = await iron.Documents.GetActiveIdAsync(lastFocused?.Tab?.Id);
            return documents.Find(x => x.Tab.Id == id);
        }

        static Task PressAsync(TextEditorDocument document, string key) {
            document.View.Router.HandleKey(new EditorKey(key, EditorModifiers.Control));
            document.View.Focus();
            return Task.CompletedTask;
        }

        static bool IsSame(UPath a, UPath b) => string.Equals(a.FullName, b.FullName, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Loads a file, unless editing it could damage it: saving would replace bytes that are not text.
        /// </summary>
        static bool TryLoad(TextEditorHost editorHost, UPath path, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out ITextDocument? file) {
            file = null;
            if (FileSystem.GetFileLength(path) > MAX_TEXT_BYTES) {
                return false;
            }
            ITextBufferFactoryService buffers = editorHost.Composition.GetService<ITextBufferFactoryService>();
            ITextDocumentFactoryService files = editorHost.Composition.GetService<ITextDocumentFactoryService>();
            ITextDocument loaded = files.CreateAndLoadTextDocument(path.FullName, buffers.TextContentType, true, out bool substitutions);
            if (substitutions || loaded.TextBuffer.CurrentSnapshot.GetText().Contains('\0')) {
                loaded.Dispose();
                return false;
            }
            file = loaded;
            return true;
        }

        static async Task<TextEditorHost> CreateHostAsync() {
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
                ".cs" or ".csx" => "text/x-csharp",
                ".js" => "javascript",
                ".json" => "application/json",
                ".html" or ".htm" or ".razor" => "htmlmixed",
                ".xml" or ".xaml" or ".csproj" or ".slnx" or ".resx" or ".props" or ".targets" or ".config" => "xml",
                ".css" => "css",
                _ => "text/plain"
            };
        }
    }

    /// <summary>
    /// A text file open in a document tab.
    /// </summary>
    public sealed class TextEditorDocument {
        readonly TextEditorService service;
        bool asking;

        internal TextEditorDocument(TextEditorService service, CodeMirrorTextView view, ITextDocument file) {
            this.service = service;
            View = view;
            File = file;
        }

        public CodeMirrorTextView View { get; }

        /// <summary>
        /// Gets the file: its path, its encoding, and whether the text has unsaved changes.
        /// </summary>
        public ITextDocument File { get; }

        /// <summary>
        /// Gets the tab. The view may get the focus just before it is set.
        /// </summary>
        public IronDocumentTab Tab { get; private set; } = null!;

        public UPath Path => File.FilePath;

        /// <summary>
        /// Gets the title of the tab, without the mark of unsaved changes.
        /// </summary>
        public string Title => Path.GetName();

        /// <summary>
        /// Gets whether something else wrote the file since the editor loaded or saved it. A deleted file does
        /// not count: saving makes it again.
        /// </summary>
        public bool IsChangedOnDisk {
            get {
                IFileSystem fileSystem = VM.Instance.Disk.FileSystem;
                return fileSystem.FileExists(Path) && fileSystem.GetLastWriteTime(Path).ToUniversalTime() != File.LastSavedTime;
            }
        }

        /// <summary>
        /// Saves the document to its file.
        /// </summary>
        /// <returns>Whether it was saved.</returns>
        public Task<bool> SaveAsync() => service.SaveAsync(this);

        internal void OnFocused() => service.OnFocused(this);

        internal void Attach(IronDocumentTab tab) {
            Tab = tab;
            tab.CloseRequested += (sender, e) => _ = AskAndCloseAsync();
            tab.Closed += (sender, e) => Release();
            File.DirtyStateChanged += (sender, e) => UpdateTab();
            if (tab.IsClosed) {
                Release();
            } else {
                UpdateTab();
            }
        }

        internal void Rename(UPath path) {
            File.Rename(path.FullName);
            UpdateTab();
        }

        internal void Release() {
            service.OnClosed(this);
            if (!View.IsClosed) {
                View.Close();
            }
            File.Dispose();
        }

        void UpdateTab() {
            _ = Tab.SetTitleAsync(File.IsDirty ? Title + " *" : Title);
            _ = Tab.SetCloseGuardAsync(File.IsDirty);
        }

        async Task AskAndCloseAsync() {
            if (asking) {
                return;
            }
            asking = true;
            try {
                IronDialogResult answer = await IronMessageBox.ShowAsync(
                    $"Save changes to '{Title}'?", "RuntimeSpy", IronMessageBoxButtons.YesNoCancel, IronMessageBoxIcon.Warning);
                if (answer == IronDialogResult.No || (answer == IronDialogResult.Yes && await SaveAsync())) {
                    await Tab.CloseAsync();
                }
            } finally {
                asking = false;
            }
        }
    }

    /// <summary>
    /// Lets the text documents of devenv be <see cref="ITextDocument"/>s of the VM disk, within its quota.
    /// </summary>
    public sealed class TextEditorHostParts {
        [Export(typeof(TextDocumentFactoryOptions))]
        public TextDocumentFactoryOptions DocumentOptions => new(VM.Instance.Disk.FileSystem) {
            BeforeWrite = EnsureSpace,
            AfterWrite = _ => {
                VM.Instance.Disk.RecalculateUsage();
                ExplorerOperations.NotifyDiskChanged();
            }
        };

        static void EnsureSpace(UPath path, long length) {
            VMDisk disk = VM.Instance.Disk;
            disk.RecalculateUsage();
            long freed = disk.FileSystem.FileExists(path) ? VMDisk.GetChargedBytes(disk.FileSystem.GetFileLength(path)) : 0;
            if (disk.UsedBytes - freed + VMDisk.GetChargedBytes(length) > disk.QuotaBytes) {
                throw new IOException("There is not enough space on Local Disk (C:).");
            }
        }
    }
}
