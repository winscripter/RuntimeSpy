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
using Microsoft.VisualStudio.OLE.Interop;
using RuntimeSpy.OLE.Enumeration;
using System.Collections.Generic;
using System.ComponentModel.Composition;

namespace RuntimeSpy.OLE {
    class BindCtx : IBindCtx {
        readonly Dictionary<string, object> paramObjects = new();
        readonly LinkedList<object> boundObjects = new();
        BIND_OPTS2 bindOpts;
        readonly IRunningObjectTable rot;

        [ImportingConstructor]
        public BindCtx(IRunningObjectTable rot) => this.rot = rot;

        public void RegisterObjectBound(object punk) {
            Assumes.NotNull(punk);
            boundObjects.AddLast(punk);
        }

        public void RevokeObjectBound(object punk) {
            Assumes.NotNull(punk);
            boundObjects.Remove(punk);
        }

        public void ReleaseBoundObjects() {
            boundObjects.Clear();
        }

        public void SetBindOptions(BIND_OPTS2[] pbindopts) {
            bindOpts = pbindopts[0];
        }

        public void GetBindOptions(BIND_OPTS2[] pbindopts) {
            pbindopts[0] = bindOpts;
        }

        public void GetRunningObjectTable(out IRunningObjectTable pprot) {
            pprot = rot;
        }

        public void RegisterObjectParam(string pszKey, object punk) {
            paramObjects[pszKey] = punk;
        }

        public void GetObjectParam(string pszKey, out object ppunk) {
            if (paramObjects.TryGetValue(pszKey, out ppunk!))
                return;
            ppunk = null!;
        }

        public void EnumObjectParam(out IEnumString ppEnum) {
            EnumBase<string> enumBase = new(
                paramObjects.Keys.GetEnumerator(),
                () => paramObjects.Keys.GetEnumerator());
            EnumString enumString = new(enumBase);
            ppEnum = enumString;
        }

        public void RevokeObjectParam(string pszKey) {
            paramObjects.Remove(pszKey);
        }
    }
}
