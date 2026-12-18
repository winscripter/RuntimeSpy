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
using System.Linq;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// Languages like C# do not support global variables, and this class can be used for that.
    /// </summary>
    public class EmptyGlobals : Globals {
        readonly DTE dte;
        readonly object parent;

        public EmptyGlobals(DTE dte, object parent) {
            this.dte = dte;
            this.parent = parent;
        }

        public object this[string VariableName] {
            get => null!;
            set { }
        }

        public bool get_VariablePersists(string VariableName) => false;
        public void set_VariablePersists(string VariableName, bool pVal) { }
        public bool get_VariableExists(string Name) => false;

        public DTE DTE => dte;

        public object Parent => parent;

        public object VariableNames => Enumerable.Empty<string>();
    }
}
