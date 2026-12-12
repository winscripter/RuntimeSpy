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

using Microsoft.VisualStudio.Shell.Interop;
using System;
using System.Collections.Generic;
using OLEServiceProvider = Microsoft.VisualStudio.OLE.Interop.IServiceProvider;

namespace RuntimeSpy.ProjectSystem.Core {
    public class VSHierarchyDeleteHandler : IVsHierarchyDeleteHandler, IVsHierarchyDeleteHandler2, IVsHierarchyDeleteHandler3 {
        public int QueryDeleteItem(uint dwDelItemOp, uint itemid, out int pfCanDelete) => throw new NotImplementedException();
        public int DeleteItem(uint dwDelItemOp, uint itemid) => throw new NotImplementedException();
        public int ShowSpecificDeleteRemoveMessage(uint dwDelItemOps, uint cDelItems, uint[] rgDelItems, out int pfShowStandardMessage, out uint pdwDelItemOp) => throw new NotImplementedException();
        public int ShowMultiSelDeleteOrRemoveMessage(uint dwDelItemOp, uint cDelItems, uint[] rgDelItems, out int pfCancelOperation) => throw new NotImplementedException();
        public int QueryDeleteItems(uint cItems, uint dwDelItemOp, uint[] itemid, bool[] pfCanDelete) => throw new NotImplementedException();
        public int DeleteItems(uint cItems, uint dwDelItemOp, uint[] itemid, uint dwFlags) => throw new NotImplementedException();
    }

    public class VSHierarchyEvents : IVsHierarchyEvents {
        public int OnItemAdded(uint itemidParent, uint itemidSiblingPrev, uint itemidAdded) => throw new NotImplementedException();
        public int OnItemsAppended(uint itemidParent) => throw new NotImplementedException();
        public int OnItemDeleted(uint itemid) => throw new NotImplementedException();
        public int OnPropertyChanged(uint itemid, int propid, uint flags) => throw new NotImplementedException();
        public int OnInvalidateItems(uint itemidParent) => throw new NotImplementedException();
        public int OnInvalidateIcon(nint hicon) => throw new NotImplementedException();
    }

    /// <summary>
    /// Implements the <see cref="IVsHierarchy"/>.
    /// </summary>
    public abstract class VSHierarchy : IVsHierarchy, IVsHierarchy2 {
        protected OLEServiceProvider? psp;
        protected readonly List<IVsHierarchyEvents?> advisedHierarchyEvents = new();

        protected abstract bool CanClose { get; }
        protected abstract void CloseCore();

        protected abstract bool TryGetProperty(uint itemID, int propertyID, out object? value);
        protected abstract bool TrySetProperty(uint itemID, int propertyID, object? value);

        public int SetSite(OLEServiceProvider psp) {
            this.psp = psp;
            return 0;
        }

        public int GetSite(out OLEServiceProvider ppSP) {
            ppSP = psp!;
            return 0;
        }

        public int QueryClose(out int pfCanClose) {
            pfCanClose = CanClose ? 1 : 0;
            return 0;
        }

        public int Close() {
            if (!CanClose)
                return unchecked((int)0x80004005);
            CloseCore();
            return 0;
        }

        public int GetGuidProperty(uint itemid, int propid, out Guid pguid) {
            pguid = default;
            if (!TryGetProperty(itemid, propid, out object? value)) {
                return unchecked((int)0x80004005);
            }
            if (value is Guid guid) {
                pguid = guid;
                return 0;
            }
            return unchecked((int)0x80004005);
        }

        public int SetGuidProperty(uint itemid, int propid, ref Guid rguid) {
            if (!TrySetProperty(itemid, propid, rguid))
                return unchecked((int)0x80004005);
            return 0;
        }

        public int GetProperty(uint itemid, int propid, out object pvar) {
            pvar = null!;
            if (!TryGetProperty(itemid, propid, out object? value)) {
                return unchecked((int)0x80004005);
            }
            pvar = value!;
            return unchecked((int)0x80004005);
        }

        public int SetProperty(uint itemid, int propid, object var) {
            if (!TrySetProperty(itemid, propid, var))
                return unchecked((int)0x80004005);
            return 0;
        }

        public int GetNestedHierarchy(uint itemid, ref Guid iidHierarchyNested, out nint ppHierarchyNested, out uint pitemidNested) => throw new NotImplementedException();
        public int GetCanonicalName(uint itemid, out string pbstrName) => throw new NotImplementedException();
        public int ParseCanonicalName(string pszName, out uint pitemid) => throw new NotImplementedException();

        public void GetGuidProperties(uint itemid, int count, int[] propids, Guid[] rgGuids, int[] results) => throw new NotImplementedException();
        public void GetProperties(uint itemid, int count, int[] propids, object[] vars, int[] results) => throw new NotImplementedException();

        #region Hierarchy events

        public int AdviseHierarchyEvents(IVsHierarchyEvents pEventSink, out uint pdwCookie) {
            pdwCookie = (uint)advisedHierarchyEvents.Count;
            advisedHierarchyEvents.Add(pEventSink);
            return 0;
        }

        public int UnadviseHierarchyEvents(uint dwCookie) {
            advisedHierarchyEvents[(int)dwCookie] = null;
            return 0;
        }

        #endregion

        #region Unused Members

        public int Unused0() => 0;
        public int Unused1() => 0;
        public int Unused2() => 0;
        public int Unused3() => 0;
        public int Unused4() => 0;
        
        #endregion
    }
}
