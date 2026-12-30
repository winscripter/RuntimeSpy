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
using EnvDTE80;

namespace RuntimeSpy.IDECore.Windows {
    public class Window : EnvDTE.Window, Window2 {
        public void SetFocus() => throw new System.NotImplementedException();
        public void SetKind(vsWindowType eKind) => throw new System.NotImplementedException();
        public void Detach() => throw new System.NotImplementedException();
        public void Attach(nint lWindowHandle) => throw new System.NotImplementedException();
        public void Activate() => throw new System.NotImplementedException();
        public void Close(vsSaveChanges SaveChanges = vsSaveChanges.vsSaveChangesNo) => throw new System.NotImplementedException();
        public void SetSelectionContainer(ref object[] Objects) => throw new System.NotImplementedException();
        public void SetTabPicture(object Picture) => throw new System.NotImplementedException();
        public object get_DocumentData(string bstrWhichData = "") => throw new System.NotImplementedException();

        public EnvDTE.Windows Collection => throw new System.NotImplementedException();

        public bool Visible { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public int Left { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public int Top { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public int Width { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public int Height { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public vsWindowState WindowState { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }

        public vsWindowType Type => throw new System.NotImplementedException();

        public LinkedWindows LinkedWindows => throw new System.NotImplementedException();

        public EnvDTE.Window LinkedWindowFrame => throw new System.NotImplementedException();

        public nint HWnd => throw new System.NotImplementedException();

        public string Kind => throw new System.NotImplementedException();

        public string ObjectKind => throw new System.NotImplementedException();

        public object Object => throw new System.NotImplementedException();

        public ProjectItem ProjectItem => throw new System.NotImplementedException();

        public Project Project => throw new System.NotImplementedException();

        public DTE DTE => throw new System.NotImplementedException();

        public Document Document => throw new System.NotImplementedException();

        public object Selection => throw new System.NotImplementedException();

        public bool Linkable { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public string Caption { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public bool IsFloating { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public bool AutoHides { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }

        public ContextAttributes ContextAttributes => throw new System.NotImplementedException();

        public object CommandBars => throw new System.NotImplementedException();
    }
}
