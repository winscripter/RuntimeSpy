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

using EnvDTE;
using RuntimeSpy.Contracts.Application.SaveChanges;
using RuntimeSpy.UI.Razor.Iron;
using System.ComponentModel.Composition;

namespace devenv.EnvDTE {
    public class DocumentImpl : Document {
        string tabID;
        readonly IronRuntime runtime;
        readonly IronDocumentWell documentWell;

        [Import]
        public ISaveChangesService SaveChangesService { get; set; } = null!;

        /// <summary>
        /// Makes the tab of this document the current tab.
        /// </summary>
        public void Activate() {
            // First we have to make sure the tab is open so we can focus on it.
            if (documentWell.TryGet(tabID, out IronDocumentTab? tab)) {
                // If we have the tab then we can focus on it
                _ = tab.SelectAsync();
            }
        }

        public void Close(vsSaveChanges Save = vsSaveChanges.vsSaveChangesPrompt) {
            throw new NotImplementedException();
        }

        public Window NewWindow() => throw new NotImplementedException();
        public bool Redo() => throw new NotImplementedException();
        public bool Undo() => throw new NotImplementedException();
        public vsSaveStatus Save(string FileName = "") => throw new NotImplementedException();
        public object Object(string ModelKind = "") => throw new NotImplementedException();
        public void PrintOut() => throw new NotImplementedException();
        public void ClearBookmarks() => throw new NotImplementedException();
        public bool MarkText(string Pattern, int Flags = 0) => throw new NotImplementedException();
        public bool ReplaceText(string FindText, string ReplaceText, int Flags = 0) => throw new NotImplementedException();
        public object get_Extender(string ExtenderName) => throw new NotImplementedException();

        public DTE DTE => throw new NotImplementedException();

        public string Kind => throw new NotImplementedException();

        public Documents Collection => throw new NotImplementedException();

        public Window ActiveWindow => throw new NotImplementedException();

        public string FullName => throw new NotImplementedException();

        public string Name => throw new NotImplementedException();

        public string Path => throw new NotImplementedException();

        public bool ReadOnly { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
        public bool Saved { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

        public global::EnvDTE.Windows Windows => throw new NotImplementedException();

        public ProjectItem ProjectItem => throw new NotImplementedException();

        public object Selection => throw new NotImplementedException();

        public object ExtenderNames => throw new NotImplementedException();

        public string ExtenderCATID => throw new NotImplementedException();

        public int IndentSize => throw new NotImplementedException();

        public string Language { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

        public int TabSize => throw new NotImplementedException();

        public string Type => throw new NotImplementedException();
    }
}
