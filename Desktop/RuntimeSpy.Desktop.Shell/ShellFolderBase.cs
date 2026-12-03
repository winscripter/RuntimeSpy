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

using System.Runtime.InteropServices;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.Shell.Common;

namespace RuntimeSpy.Desktop.Shell {
    class ShellFolderBase : IShellFolder, IShellFolder2 {
        public unsafe void ParseDisplayName(HWND hwnd, IBindCtx pbc, PWSTR pszDisplayName, [Optional] uint* pchEaten, ITEMIDLIST** ppidl, ref uint pdwAttributes) => throw new NotImplementedException();
        public HRESULT EnumObjects(HWND hwnd, uint grfFlags, out IEnumIDList ppenumIDList) => throw new NotImplementedException();
        public unsafe void BindToObject(ITEMIDLIST* pidl, IBindCtx pbc, Guid* riid, out void* ppv) => throw new NotImplementedException();
        public unsafe void BindToStorage(ITEMIDLIST* pidl, IBindCtx pbc, Guid* riid, out void* ppv) => throw new NotImplementedException();
        public unsafe HRESULT CompareIDs(LPARAM lParam, ITEMIDLIST* pidl1, ITEMIDLIST* pidl2) => throw new NotImplementedException();
        public unsafe void CreateViewObject(HWND hwndOwner, Guid* riid, out void* ppv) => throw new NotImplementedException();
        public unsafe void GetAttributesOf(uint cidl, ITEMIDLIST** apidl, ref uint rgfInOut) => throw new NotImplementedException();
        public unsafe void GetUIObjectOf(HWND hwndOwner, uint cidl, ITEMIDLIST** apidl, Guid* riid, [Optional] uint* rgfReserved, [MarshalAs(UnmanagedType.IUnknown)] out object ppv) => throw new NotImplementedException();
        public unsafe void GetDisplayNameOf(ITEMIDLIST* pidl, SHGDNF uFlags, STRRET* pName) => throw new NotImplementedException();
        public unsafe void SetNameOf([Optional] HWND hwnd, ITEMIDLIST* pidl, PCWSTR pszName, SHGDNF uFlags, [Optional] ITEMIDLIST** ppidlOut) => throw new NotImplementedException();
        public unsafe void GetDefaultSearchGUID(Guid* pguid) => throw new NotImplementedException();
        public void EnumSearches(out IEnumExtraSearch ppenum) => throw new NotImplementedException();
        public void GetDefaultColumn(uint dwRes, out uint pSort, out uint pDisplay) => throw new NotImplementedException();
        public unsafe void GetDefaultColumnState(uint iColumn, SHCOLSTATE* pcsFlags) => throw new NotImplementedException();
        public unsafe void GetDetailsEx(ITEMIDLIST* pidl, PROPERTYKEY* pscid, [MarshalAs(UnmanagedType.Struct)] out object pv) => throw new NotImplementedException();
        public unsafe void GetDetailsOf(ITEMIDLIST* pidl, uint iColumn, SHELLDETAILS* psd) => throw new NotImplementedException();
        public unsafe void MapColumnToSCID(uint iColumn, PROPERTYKEY* pscid) => throw new NotImplementedException();
    }
}
