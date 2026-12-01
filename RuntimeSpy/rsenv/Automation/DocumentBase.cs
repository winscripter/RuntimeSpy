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

namespace RuntimeSpy.Automation {
    class DocumentBase : Document {
        public void Activate() => throw new System.NotImplementedException();
        public void Close(vsSaveChanges Save = vsSaveChanges.vsSaveChangesPrompt) => throw new System.NotImplementedException();
        public Window NewWindow() => throw new System.NotImplementedException();
        public bool Redo() => throw new System.NotImplementedException();
        public bool Undo() => throw new System.NotImplementedException();
        public vsSaveStatus Save(string FileName = "") => throw new System.NotImplementedException();
        public object Object(string ModelKind = "") => throw new System.NotImplementedException();
        public void PrintOut() => throw new System.NotImplementedException();
        public void ClearBookmarks() => throw new System.NotImplementedException();
        public bool MarkText(string Pattern, int Flags = 0) => throw new System.NotImplementedException();
        public bool ReplaceText(string FindText, string ReplaceText, int Flags = 0) => throw new System.NotImplementedException();
        public object get_Extender(string ExtenderName) => throw new System.NotImplementedException();

        public DTE DTE => throw new System.NotImplementedException();

        public string Kind => throw new System.NotImplementedException();

        public Documents Collection => throw new System.NotImplementedException();

        public Window ActiveWindow => throw new System.NotImplementedException();

        public string FullName => throw new System.NotImplementedException();

        public string Name => throw new System.NotImplementedException();

        public string Path => throw new System.NotImplementedException();

        public bool ReadOnly { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public bool Saved { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }

        public EnvDTE.Windows Windows => throw new System.NotImplementedException();

        public ProjectItem ProjectItem => throw new System.NotImplementedException();

        public object Selection => throw new System.NotImplementedException();

        public object ExtenderNames => throw new System.NotImplementedException();

        public string ExtenderCATID => throw new System.NotImplementedException();

        public int IndentSize => throw new System.NotImplementedException();

        public string Language { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }

        public int TabSize => throw new System.NotImplementedException();

        public string Type => throw new System.NotImplementedException();
    }
}
