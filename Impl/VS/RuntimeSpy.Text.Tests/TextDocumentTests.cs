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
using RuntimeSpy.Text.Documents;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using Zio;
using Zio.FileSystems;

namespace RuntimeSpy.Text.Tests {
    public class TextDocumentTests {
        readonly TestServices services = new();
        readonly MemoryFileSystem fileSystem = new();
        readonly List<UPath> written = new();
        readonly TextDocumentFactoryService documents;

        public TextDocumentTests() {
            fileSystem.CreateDirectory("/C/Project");
            TextDocumentFactoryOptions options = new(fileSystem) {
                ErrorHandler = services.ErrorHandler,
                AfterWrite = path => written.Add(path),
            };
            documents = new TextDocumentFactoryService(services.BufferFactory, options);
        }

        [Fact]
        public void LoadsWindowsPathsCaseInsensitivelyAndKeepsTheByteOrderMark() {
            byte[] bom = { 0xEF, 0xBB, 0xBF };
            fileSystem.WriteAllBytes("/C/Project/File.txt", bom.Concat(Encoding.UTF8.GetBytes("a\r\nb")).ToArray());
            ITextDocument document = Load(@"c:\project\FILE.TXT");
            Assert.Equal("a\r\nb", document.TextBuffer.CurrentSnapshot.GetText());
            Assert.Equal(3, document.Encoding.GetPreamble().Length);
            Assert.False(document.IsDirty);
            Assert.True(documents.TryGetTextDocument(document.TextBuffer, out ITextDocument? found));
            Assert.Same(document, found);

            document.TextBuffer.Insert(0, "x");
            document.Save();
            byte[] saved = fileSystem.ReadAllBytes("/C/Project/File.txt");
            Assert.Equal(bom, saved.Take(3));
            Assert.Equal("xa\r\nb", Encoding.UTF8.GetString(saved, 3, saved.Length - 3));
            Assert.Equal(new UPath("/C/Project/File.txt"), Assert.Single(written));
        }

        [Fact]
        public void DetectsUtf16AndInvalidUtf8() {
            fileSystem.WriteAllBytes("/C/Project/Wide.txt", new UnicodeEncoding(false, true).GetPreamble().Concat(Encoding.Unicode.GetBytes("wide")).ToArray());
            Assert.Equal("wide", Load(@"C:\Project\Wide.txt").TextBuffer.CurrentSnapshot.GetText());

            fileSystem.WriteAllBytes("/C/Project/Bad.txt", new byte[] { 0x61, 0xFF, 0x62 });
            documents.CreateAndLoadTextDocument(@"C:\Project\Bad.txt", services.BufferFactory.TextContentType, true, out bool substituted);
            Assert.True(substituted);
            Assert.Throws<InvalidDataException>(() =>
                documents.CreateAndLoadTextDocument(@"C:\Project\Bad.txt", services.BufferFactory.TextContentType, true, false, true, out _));
        }

        [Fact]
        public void DirtyStateFollowsEditsSavesAndUndo() {
            fileSystem.WriteAllText("/C/Project/A.txt", "abc");
            ITextDocument document = Load(@"C:\Project\A.txt");
            int changes = 0;
            document.DirtyStateChanged += (s, e) => changes++;
            ITextSnapshot clean = document.TextBuffer.CurrentSnapshot;

            document.TextBuffer.Insert(3, "d");
            Assert.True(document.IsDirty);
            document.TextBuffer.Insert(4, "e");
            Assert.Equal(1, changes);

            // An undo back to the loaded text restores its reiterated version number.
            using (ITextEdit undo = document.TextBuffer.CreateEdit(EditOptions.None, clean.Version.ReiteratedVersionNumber, null)) {
                undo.Delete(3, 2);
                undo.Apply();
            }
            Assert.False(document.IsDirty);
            Assert.Equal(2, changes);

            document.UpdateDirtyState(true, DateTime.UtcNow);
            Assert.True(document.IsDirty);
            document.Save();
            Assert.False(document.IsDirty);
            Assert.Equal(4, changes);
        }

        [Fact]
        public void SaveAsRenamesAndCreatesFolders() {
            fileSystem.WriteAllText("/C/Project/A.txt", "abc");
            ITextDocument document = Load(@"C:\Project\A.txt");
            List<TextDocumentFileActionEventArgs> actions = new();
            document.FileActionOccurred += (s, e) => actions.Add(e);
            Assert.Throws<DirectoryNotFoundException>(() => document.SaveAs(@"C:\New\B.txt", false));
            document.SaveAs(@"C:\New\B.txt", false, true);
            Assert.True(fileSystem.FileExists("/C/New/B.txt"));
            Assert.Equal(@"C:\New\B.txt", document.FilePath);
            TextDocumentFileActionEventArgs action = Assert.Single(actions);
            Assert.Equal(FileActionTypes.ContentSavedToDisk | FileActionTypes.DocumentRenamed, action.FileActionType);
            Assert.Equal(@"C:\Project\A.txt", action.OldFilePath);
            Assert.Throws<IOException>(() => document.SaveAs(@"C:\Project\A.txt", false));

            document.SaveCopy(@"C:\Project\Copy.txt", false);
            Assert.True(fileSystem.FileExists("/C/Project/Copy.txt"));
            Assert.Single(actions);
        }

        [Fact]
        public void ReloadReplacesTextUnlessReadOnly() {
            fileSystem.WriteAllText("/C/Project/A.txt", "old");
            ITextDocument document = Load(@"C:\Project\A.txt");
            fileSystem.WriteAllText("/C/Project/A.txt", "new");
            Assert.Equal(ReloadResult.Succeeded, document.Reload());
            Assert.Equal("new", document.TextBuffer.CurrentSnapshot.GetText());
            Assert.False(document.IsDirty);

            using (IReadOnlyRegionEdit edit = document.TextBuffer.CreateReadOnlyRegionEdit()) {
                edit.CreateReadOnlyRegion(new Span(0, 3));
                edit.Apply();
            }
            fileSystem.WriteAllText("/C/Project/A.txt", "newer");
            Assert.Equal(ReloadResult.Aborted, document.Reload());
            Assert.Equal("new", document.TextBuffer.CurrentSnapshot.GetText());
        }

        [Fact]
        public void FileActionsAreRefusedWhileRaisingEvents() {
            fileSystem.WriteAllText("/C/Project/A.txt", "abc");
            ITextDocument document = Load(@"C:\Project\A.txt");
            document.FileActionOccurred += (s, e) => document.Save();
            document.Rename(@"C:\Project\B.txt");
            Assert.IsType<InvalidOperationException>(Assert.Single(services.Errors));
        }

        [Fact]
        public void DisposeDetachesFromTheBuffer() {
            fileSystem.WriteAllText("/C/Project/A.txt", "abc");
            ITextDocument document = Load(@"C:\Project\A.txt");
            ITextDocument? disposed = null;
            documents.TextDocumentDisposed += (s, e) => disposed = e.TextDocument;
            document.Dispose();
            Assert.Same(document, disposed);
            Assert.False(documents.TryGetTextDocument(document.TextBuffer, out _));
            Assert.Throws<ObjectDisposedException>(() => document.Save());
            Assert.NotNull(documents.CreateTextDocument(document.TextBuffer, @"C:\Project\A.txt"));
        }

        ITextDocument Load(string path) => documents.CreateAndLoadTextDocument(path, services.BufferFactory.PlaintextContentType);
    }
}
