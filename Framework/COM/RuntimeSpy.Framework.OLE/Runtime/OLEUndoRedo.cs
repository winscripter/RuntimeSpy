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

using Microsoft.VisualStudio.OLE.Interop;
using System;

namespace RuntimeSpy.OLE.Runtime {
    public abstract class OLEParentUndoUnit : OLEUndoUnit {
        public void Open(IOleParentUndoUnit pPUU) => throw new NotImplementedException();
        public int Close(IOleParentUndoUnit pPUU, int fCommit) => throw new NotImplementedException();
        public void Add(IOleUndoUnit pUU) => throw new NotImplementedException();
        public int FindUnit(IOleUndoUnit pUU) => throw new NotImplementedException();
        public void GetParentState(out uint pdwState) => throw new NotImplementedException();
    }

    public abstract class OLEUndoUnit : IOleUndoUnit {
        public void Do(IOleUndoManager pUndoManager) => throw new NotImplementedException();
        public void GetDescription(out string pBstr) => throw new NotImplementedException();
        public void GetUnitType(out Guid pClsid, out int plID) => throw new NotImplementedException();
        public void OnNextAdd() => throw new NotImplementedException();
    }

    public class OLEUndoManager : IOleUndoManager {
        public void Open(IOleParentUndoUnit pPUU) => throw new System.NotImplementedException();
        public int Close(IOleParentUndoUnit pPUU, int fCommit) => throw new System.NotImplementedException();
        public void Add(IOleUndoUnit pUU) => throw new System.NotImplementedException();
        public int GetOpenParentState(out uint pdwState) => throw new System.NotImplementedException();
        public void DiscardFrom(IOleUndoUnit pUU) => throw new System.NotImplementedException();
        public void UndoTo(IOleUndoUnit pUU) => throw new System.NotImplementedException();
        public void RedoTo(IOleUndoUnit pUU) => throw new System.NotImplementedException();
        public void EnumUndoable(out IEnumOleUndoUnits ppEnum) => throw new System.NotImplementedException();
        public void EnumRedoable(out IEnumOleUndoUnits ppEnum) => throw new System.NotImplementedException();
        public void GetLastUndoDescription(out string pBstr) => throw new System.NotImplementedException();
        public void GetLastRedoDescription(out string pBstr) => throw new System.NotImplementedException();
        public void Enable(int fEnable) => throw new System.NotImplementedException();
    }
}
