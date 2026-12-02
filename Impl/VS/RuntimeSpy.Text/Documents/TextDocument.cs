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
using System.IO;
using System.Text;
using Zio;

namespace RuntimeSpy.Text.Documents {
    /// <summary>
    /// A text buffer tied to a file: it knows where to save, its encoding, and whether it has unsaved changes.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The document is dirty when the buffer's text differs from the last load or save. Undo and redo
    /// set a version's reiterated version number when they restore earlier text, so undoing back
    /// to the saved text makes the document clean again.
    /// </para>
    /// <para>
    /// Saving encodes the whole text first, so a failure (an encoding error, or a write refused by
    /// <see cref="TextDocumentFactoryOptions.BeforeWrite"/>) leaves the file unchanged.
    /// </para>
    /// </remarks>
    public sealed class TextDocument : ITextDocument {
        /// <summary>
        /// The edit tag of the edit <see cref="Reload(EditOptions)"/> makes, so that listeners can tell a reload from typing.
        /// </summary>
        public static readonly object ReloadEditTag = new();

        readonly TextDocumentFactoryService factory;
        readonly ITextBuffer buffer;
        Encoding encoding;
        int cleanReiteratedVersionNumber;
        bool forcedDirty;
        bool reportedDirty;
        int raisingEvents;
        bool disposed;

        internal TextDocument(TextDocumentFactoryService factory, ITextBuffer buffer, string filePath, Encoding encoding, DateTime lastSavedTime) {
            this.factory = factory;
            this.buffer = buffer;
            FilePath = filePath;
            this.encoding = encoding;
            LastSavedTime = lastSavedTime;
            LastContentModifiedTime = lastSavedTime;
            cleanReiteratedVersionNumber = buffer.CurrentSnapshot.Version.ReiteratedVersionNumber;
            buffer.Properties.AddProperty(typeof(ITextDocument), this);
            buffer.ChangedHighPriority += OnBufferChanged;
        }

        /// <summary>
        /// Raised when <see cref="Encoding"/> changes.
        /// </summary>
        public event EventHandler<EncodingChangedEventArgs>? EncodingChanged;

        /// <summary>
        /// Raised after the document was loaded, saved or renamed.
        /// </summary>
        /// <remarks>Handlers may not load, save or rename the document.</remarks>
        public event EventHandler<TextDocumentFileActionEventArgs>? FileActionOccurred;

        /// <summary>
        /// Raised when <see cref="IsDirty"/> changes.
        /// </summary>
        public event EventHandler? DirtyStateChanged;

        /// <summary>
        /// Gets the path of the file, as given (for example <c>C:\Project\Program.cs</c>).
        /// </summary>
        public string FilePath { get; private set; }

        /// <summary>
        /// Gets the buffer holding the document's text.
        /// </summary>
        public ITextBuffer TextBuffer => buffer;

        /// <summary>
        /// Gets whether the text differs from the last load or save, or was marked dirty by <see cref="UpdateDirtyState"/>.
        /// </summary>
        public bool IsDirty => forcedDirty || buffer.CurrentSnapshot.Version.ReiteratedVersionNumber != cleanReiteratedVersionNumber;

        /// <summary>
        /// Gets when the document was last loaded or saved, in UTC; <see cref="DateTime.MinValue"/> if never.
        /// </summary>
        public DateTime LastSavedTime { get; private set; }

        /// <summary>
        /// Gets when the text last changed, in UTC.
        /// </summary>
        public DateTime LastContentModifiedTime { get; private set; }

        /// <summary>
        /// Gets whether <see cref="Reload(EditOptions)"/> is replacing the text.
        /// </summary>
        public bool IsReloading { get; private set; }

        /// <summary>
        /// Gets or sets the encoding used to save the document. Its preamble decides whether a byte order mark is written.
        /// </summary>
        public Encoding Encoding {
            get => encoding;
            set {
                Requires.NotNull(value, nameof(value));
                CheckUsable();
                Encoding old = encoding;
                encoding = value;
                if (!old.Equals(value)) {
                    RaiseEvent(EncodingChanged, new EncodingChangedEventArgs(old, value));
                }
            }
        }

        /// <summary>
        /// Changes what happens to characters the encoding cannot write, such as throwing instead of writing <c>?</c>.
        /// </summary>
        /// <param name="fallback">The new encoder fallback.</param>
        public void SetEncoderFallback(EncoderFallback fallback) {
            Requires.NotNull(fallback, nameof(fallback));
            CheckUsable();
            Encoding clone = (Encoding)encoding.Clone();
            clone.EncoderFallback = fallback;
            encoding = clone;
        }

        /// <summary>
        /// Changes the file path, without touching any file.
        /// </summary>
        /// <param name="newFilePath">The new path.</param>
        public void Rename(string newFilePath) {
            Requires.NotNullOrEmpty(newFilePath, nameof(newFilePath));
            CheckUsable();
            string old = FilePath;
            FilePath = newFilePath;
            RaiseEvent(FileActionOccurred, new TextDocumentFileActionEventArgs(old, newFilePath, DateTime.UtcNow, FileActionTypes.DocumentRenamed));
        }

        /// <summary>
        /// Replaces the text with the file's contents, read with the current <see cref="Encoding"/>.
        /// </summary>
        /// <returns>Whether the text was replaced, and whether some bytes could not be decoded.</returns>
        public ReloadResult Reload() => Reload(EditOptions.None);

        /// <summary>
        /// Replaces the text with the file's contents, read with the current <see cref="Encoding"/>.
        /// </summary>
        /// <param name="options">
        /// The options of the replacing edit. <see cref="EditOptions.DefaultMinimalChange"/> keeps the
        /// tracking points, markers and undo history of the text that did not change.
        /// </param>
        /// <returns>
        /// <see cref="ReloadResult.Aborted"/> if a read-only region or a Changing handler prevented the edit;
        /// otherwise whether some bytes could not be decoded.
        /// </returns>
        public ReloadResult Reload(EditOptions options) {
            CheckUsable();
            byte[] bytes = factory.ReadFile(FilePath, out UPath path);
            string text = TextFileCodec.Decode(bytes, TextFileCodec.GetPreambleLength(bytes, encoding), encoding, out bool substitutions);
            IsReloading = true;
            try {
                using ITextEdit edit = buffer.CreateEdit(options, null, ReloadEditTag);
                if (!edit.Replace(0, buffer.CurrentSnapshot.Length, text)) {
                    edit.Cancel();
                    return ReloadResult.Aborted;
                }
                edit.Apply();
                if (edit.Canceled) {
                    return ReloadResult.Aborted;
                }
            } finally {
                IsReloading = false;
            }
            DateTime time = factory.GetLastWriteTime(path);
            MarkClean(time);
            RaiseEvent(FileActionOccurred, new TextDocumentFileActionEventArgs(FilePath, time, FileActionTypes.ContentLoadedFromDisk));
            return substitutions ? ReloadResult.SucceededWithCharacterSubstitutions : ReloadResult.Succeeded;
        }

        /// <summary>
        /// Saves the text to <see cref="FilePath"/>.
        /// </summary>
        public void Save() {
            CheckUsable();
            DateTime time = Write(FilePath, overwrite: true, createFolder: false);
            MarkClean(time);
            RaiseEvent(FileActionOccurred, new TextDocumentFileActionEventArgs(FilePath, time, FileActionTypes.ContentSavedToDisk));
        }

        /// <summary>
        /// Saves the text to another file, which becomes the document's file.
        /// </summary>
        /// <param name="filePath">The new path.</param>
        /// <param name="overwrite">Whether to replace the file if it exists.</param>
        public void SaveAs(string filePath, bool overwrite) => SaveAs(filePath, overwrite, false, null);

        /// <summary>
        /// Saves the text to another file, which becomes the document's file.
        /// </summary>
        /// <param name="filePath">The new path.</param>
        /// <param name="overwrite">Whether to replace the file if it exists.</param>
        /// <param name="createFolder">Whether to create the file's folder if it does not exist.</param>
        public void SaveAs(string filePath, bool overwrite, bool createFolder) => SaveAs(filePath, overwrite, createFolder, null);

        /// <summary>
        /// Saves the text to another file, which becomes the document's file, and changes the content type.
        /// </summary>
        /// <param name="filePath">The new path.</param>
        /// <param name="overwrite">Whether to replace the file if it exists.</param>
        /// <param name="newContentType">The new content type of the buffer.</param>
        public void SaveAs(string filePath, bool overwrite, IContentType newContentType) => SaveAs(filePath, overwrite, false, newContentType);

        /// <summary>
        /// Saves the text to another file, which becomes the document's file, and optionally changes the content type.
        /// </summary>
        /// <param name="filePath">The new path.</param>
        /// <param name="overwrite">Whether to replace the file if it exists.</param>
        /// <param name="createFolder">Whether to create the file's folder if it does not exist.</param>
        /// <param name="newContentType">The new content type of the buffer, or <see langword="null"/> to keep it.</param>
        public void SaveAs(string filePath, bool overwrite, bool createFolder, IContentType? newContentType) {
            Requires.NotNullOrEmpty(filePath, nameof(filePath));
            CheckUsable();
            DateTime time = Write(filePath, overwrite, createFolder);
            string old = FilePath;
            bool renamed = !string.Equals(old, filePath, StringComparison.Ordinal);
            FilePath = filePath;
            if (newContentType != null) {
                buffer.ChangeContentType(newContentType, null);
            }
            MarkClean(time);
            FileActionTypes action = renamed ? FileActionTypes.ContentSavedToDisk | FileActionTypes.DocumentRenamed : FileActionTypes.ContentSavedToDisk;
            RaiseEvent(FileActionOccurred, new TextDocumentFileActionEventArgs(old, filePath, time, action));
        }

        /// <summary>
        /// Saves the text to another file, leaving the document's file, dirty state and times unchanged.
        /// </summary>
        /// <param name="filePath">The path of the copy.</param>
        /// <param name="overwrite">Whether to replace the file if it exists.</param>
        public void SaveCopy(string filePath, bool overwrite) => SaveCopy(filePath, overwrite, false);

        /// <summary>
        /// Saves the text to another file, leaving the document's file, dirty state and times unchanged.
        /// </summary>
        /// <param name="filePath">The path of the copy.</param>
        /// <param name="overwrite">Whether to replace the file if it exists.</param>
        /// <param name="createFolder">Whether to create the file's folder if it does not exist.</param>
        public void SaveCopy(string filePath, bool overwrite, bool createFolder) {
            Requires.NotNullOrEmpty(filePath, nameof(filePath));
            if (disposed) {
                throw new ObjectDisposedException(nameof(TextDocument));
            }
            Write(filePath, overwrite, createFolder);
        }

        /// <summary>
        /// Sets the dirty state and the last modification time, for example after saving the text some other way.
        /// </summary>
        /// <param name="isDirty">Whether the document has unsaved changes.</param>
        /// <param name="lastContentModifiedTime">When the text last changed.</param>
        public void UpdateDirtyState(bool isDirty, DateTime lastContentModifiedTime) {
            CheckUsable();
            if (isDirty) {
                forcedDirty = true;
            } else {
                forcedDirty = false;
                cleanReiteratedVersionNumber = buffer.CurrentSnapshot.Version.ReiteratedVersionNumber;
            }
            LastContentModifiedTime = lastContentModifiedTime;
            ReportDirtyState();
        }

        /// <summary>
        /// Detaches the document from its buffer. The buffer keeps its text.
        /// </summary>
        public void Dispose() {
            if (disposed) {
                return;
            }
            disposed = true;
            buffer.ChangedHighPriority -= OnBufferChanged;
            buffer.Properties.RemoveProperty(typeof(ITextDocument));
            factory.OnDisposed(this);
        }

        /// <summary>
        /// Gets the file path, for the debugger.
        /// </summary>
        /// <returns>The file path.</returns>
        public override string ToString() => FilePath + (IsDirty ? " *" : string.Empty);

        void OnBufferChanged(object? sender, TextContentChangedEventArgs e) {
            LastContentModifiedTime = DateTime.UtcNow;
            // A reload ends clean; reporting the dirty state in between would only flicker.
            if (!IsReloading) {
                ReportDirtyState();
            }
        }

        /// <summary>
        /// Raises <see cref="DirtyStateChanged"/> if <see cref="IsDirty"/> differs from what was last reported.
        /// </summary>
        void ReportDirtyState() {
            bool dirty = IsDirty;
            if (dirty != reportedDirty) {
                reportedDirty = dirty;
                RaiseEvent(DirtyStateChanged, EventArgs.Empty);
            }
        }

        DateTime Write(string filePath, bool overwrite, bool createFolder) {
            if (raisingEvents > 0) {
                throw new InvalidOperationException("The document cannot be saved while it is raising events.");
            }
            byte[] bytes = Encode(buffer.CurrentSnapshot, encoding);
            return factory.WriteFile(filePath, bytes, overwrite, createFolder);
        }

        static byte[] Encode(ITextSnapshot snapshot, Encoding encoding) {
            using MemoryStream stream = new();
            using (StreamWriter writer = new(stream, encoding, 4096, leaveOpen: true)) {
                snapshot.Write(writer);
            }
            return stream.ToArray();
        }

        void MarkClean(DateTime time) {
            forcedDirty = false;
            cleanReiteratedVersionNumber = buffer.CurrentSnapshot.Version.ReiteratedVersionNumber;
            LastSavedTime = time;
            ReportDirtyState();
        }

        void CheckUsable() {
            if (disposed) {
                throw new ObjectDisposedException(nameof(TextDocument));
            }
            if (raisingEvents > 0) {
                throw new InvalidOperationException("The document cannot change while it is raising events.");
            }
        }

        void RaiseEvent<TArgs>(EventHandler<TArgs>? handlers, TArgs args) {
            if (handlers == null) {
                return;
            }
            raisingEvents++;
            try {
                foreach (EventHandler<TArgs> handler in handlers.GetInvocationList()) {
                    try {
                        handler(this, args);
                    } catch (Exception e) {
                        factory.ErrorHandler.HandleError(handler, e);
                    }
                }
            } finally {
                raisingEvents--;
            }
        }

        void RaiseEvent(EventHandler? handlers, EventArgs args) {
            if (handlers == null) {
                return;
            }
            raisingEvents++;
            try {
                foreach (EventHandler handler in handlers.GetInvocationList()) {
                    try {
                        handler(this, args);
                    } catch (Exception e) {
                        factory.ErrorHandler.HandleError(handler, e);
                    }
                }
            } finally {
                raisingEvents--;
            }
        }
    }
}
