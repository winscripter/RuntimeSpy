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

namespace RuntimeSpy.OLE {
    public class DataObject : IDataObject {
        public void GetData(FORMATETC[] pformatetcIn, STGMEDIUM[] pRemoteMedium) => throw new System.NotImplementedException();
        public void GetDataHere(FORMATETC[] pFormatetc, STGMEDIUM[] pRemoteMedium) => throw new System.NotImplementedException();
        public int QueryGetData(FORMATETC[] pFormatetc) => throw new System.NotImplementedException();
        public int GetCanonicalFormatEtc(FORMATETC[] pformatectIn, FORMATETC[] pformatetcOut) => throw new System.NotImplementedException();
        public void SetData(FORMATETC[] pFormatetc, STGMEDIUM[] pmedium, int fRelease) => throw new System.NotImplementedException();
        public int EnumFormatEtc(uint dwDirection, out IEnumFORMATETC ppenumFormatEtc) => throw new System.NotImplementedException();
        public int DAdvise(FORMATETC[] pFormatetc, uint ADVF, IAdviseSink pAdvSink, out uint pdwConnection) => throw new System.NotImplementedException();
        public void DUnadvise(uint dwConnection) => throw new System.NotImplementedException();
        public int EnumDAdvise(out IEnumSTATDATA ppenumAdvise) => throw new System.NotImplementedException();
    }
}
