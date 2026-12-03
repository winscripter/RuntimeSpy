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
using System;
using System.Collections.Generic;
using System.Text;

namespace RuntimeSpy.Automation {
    class WindowBase : Window {
        public void SetFocus() => throw new NotImplementedException();
        public void SetKind(vsWindowType eKind) => throw new NotImplementedException();
        public void Detach() => throw new NotImplementedException();
        public void Attach(nint lWindowHandle) => throw new NotImplementedException();
        public void Activate() => throw new NotImplementedException();
        public void Close(vsSaveChanges SaveChanges = vsSaveChanges.vsSaveChangesNo) => throw new NotImplementedException();
        public void SetSelectionContainer(ref object[] Objects) => throw new NotImplementedException();
        public void SetTabPicture(object Picture) => throw new NotImplementedException();
        public object get_DocumentData(string bstrWhichData = "") => throw new NotImplementedException();

        public EnvDTE.Windows Collection => throw new NotImplementedException();

        public bool Visible { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
        public int Left { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
        public int Top { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
        public int Width { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
        public int Height { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
        public vsWindowState WindowState { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

        public vsWindowType Type => throw new NotImplementedException();

        public LinkedWindows LinkedWindows => throw new NotImplementedException();

        public Window LinkedWindowFrame => throw new NotImplementedException();

        public nint HWnd => throw new NotImplementedException();

        public string Kind => throw new NotImplementedException();

        public string ObjectKind => throw new NotImplementedException();

        public object Object => throw new NotImplementedException();

        public ProjectItem ProjectItem => throw new NotImplementedException();

        public Project Project => throw new NotImplementedException();

        public DTE DTE => throw new NotImplementedException();

        public Document Document => throw new NotImplementedException();

        public object Selection => throw new NotImplementedException();

        public bool Linkable { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
        public string Caption { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
        public bool IsFloating { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
        public bool AutoHides { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

        public ContextAttributes ContextAttributes => throw new NotImplementedException();
    }
}
