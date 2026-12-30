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
using System;
using System.Collections;

namespace RuntimeSpy.IDECore.Windows {
    class Windows : EnvDTE.Windows, Windows2 {
        public EnvDTE.Window Item(object index) => throw new NotImplementedException();
        public IEnumerator GetEnumerator() => throw new NotImplementedException();
        public EnvDTE.Window CreateToolWindow(AddIn AddInInst, string ProgID, string Caption, string GuidPosition, ref object DocObj) => throw new NotImplementedException();
        public EnvDTE.Window CreateLinkedWindowFrame(EnvDTE.Window Window1, EnvDTE.Window Window2, vsLinkedWindowType Link) => throw new NotImplementedException();

        public int Count => throw new NotImplementedException();

        public DTE DTE => throw new NotImplementedException();

        public DTE Parent => throw new NotImplementedException();

        public EnvDTE.Window CreateToolWindow2(AddIn Addin, string Assembly, string Class, string Caption, string GuidPosition, ref object ControlObject) => throw new NotImplementedException();
    }
}
