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
using RuntimeSpy.COM;
using RuntimeSpy.OLE.Enumeration;
using System;
using System.Collections.Generic;

namespace RuntimeSpy.OLE {
    public abstract class Moniker : IMoniker {
        bool dirty;
        bool saveFunctionShouldNeverChangeDirtyFlag;
        bool isSystem;
        bool haveCLSID;
        Guid classID;
        ULARGE_INTEGER maxSize;
        protected readonly List<IMoniker> children = new();

        public Moniker() {
            maxSize.QuadPart = ulong.MaxValue;
        }

        #region Protected Methods

        protected void SaveMethodShouldNeverChangeDirtyFlag() {
            saveFunctionShouldNeverChangeDirtyFlag = true;
        }

        protected void MarkDirty() {
            dirty = true;
        }

        protected void UnmarkDirty() {
            dirty = false;
        }

        protected void MarkAsSystemMoniker() {
            isSystem = true;
        }

        protected void SetCLSID(Guid classId) {
            haveCLSID = true;
            classID = classId;
        }

        protected void SetMaxSize(ulong maxSize) {
            this.maxSize.QuadPart = maxSize;
        }

        #endregion

        #region Implementations

        public int IsDirty() => dirty.ToHRESULT();

        public void IsSystemMoniker(out uint pdwMksys) {
            pdwMksys = (uint)isSystem.ToHRESULT();
        }

        public int GetClassID(out Guid pClassID) {
            if (haveCLSID) {
                pClassID = classID;
                return HRESULT.S_OK;
            }
            pClassID = Guid.Empty;
            return HRESULT.S_FALSE;
        }

        public void GetSizeMax(ULARGE_INTEGER[] pcbSize) {
            pcbSize[0] = maxSize;
        }

        public void Enum(int fForward, out IEnumMoniker ppenumMoniker) {
            IEnumerator<IMoniker> enumerator;
            if (fForward != HRESULT.S_OK) {
                // Backward
                enumerator = new ReverseListEnumerator<IMoniker>(this.children);
            } else {
                enumerator = this.children.GetEnumerator();
            }

            // We don't need a resetter.
            EnumBase<IMoniker> enumBase = new(enumerator, () => null);
            EnumMoniker enumMoniker = new(enumBase);
            ppenumMoniker = enumMoniker;
        }

        #endregion

        #region Abstract

        public void BindToObject(IBindCtx pbc, IMoniker pmkToLeft, ref Guid riidResult, out object ppvResult) => throw new NotImplementedException();
        public void BindToStorage(IBindCtx pbc, IMoniker pmkToLeft, ref Guid riid, out object ppvObj) => throw new NotImplementedException();
        public void Reduce(IBindCtx pbc, uint dwReduceHowFar, ref IMoniker ppmkToLeft, out IMoniker ppmkReduced) => throw new NotImplementedException();
        public void ComposeWith(IMoniker pmkRight, int fOnlyIfNotGeneric, out IMoniker ppmkComposite) => throw new NotImplementedException();
        public void Hash(out uint pdwHash) => throw new NotImplementedException();
        public int IsRunning(IBindCtx pbc, IMoniker pmkToLeft, IMoniker pmkNewlyRunning) => throw new NotImplementedException();
        public void GetTimeOfLastChange(IBindCtx pbc, IMoniker pmkToLeft, FILETIME[] pFileTime) => throw new NotImplementedException();
        public void Inverse(out IMoniker ppmk) => throw new NotImplementedException();
        public void CommonPrefixWith(IMoniker pmkOther, out IMoniker ppmkPrefix) => throw new NotImplementedException();
        public void RelativePathTo(IMoniker pmkOther, out IMoniker ppmkRelPath) => throw new NotImplementedException();
        public void GetDisplayName(IBindCtx pbc, IMoniker pmkToLeft, out string ppszDisplayName) => throw new NotImplementedException();
        public void ParseDisplayName(IBindCtx pbc, IMoniker pmkToLeft, string pszDisplayName, out uint pchEaten, out IMoniker ppmkOut) => throw new NotImplementedException();

        public void IsEqual(IMoniker pmkOtherMoniker) {
        }

        #endregion

        #region Virtual

        protected virtual void SaveCore(IStream pstm) {
        }

        public virtual void Load(IStream pstm) {
        }

        public virtual void Save(IStream pstm, int fClearDirty) {
            SaveCore(pstm);
            if (fClearDirty == HRESULT.S_OK && !saveFunctionShouldNeverChangeDirtyFlag) {
                UnmarkDirty();
            }
        }

        #endregion
    }
}
