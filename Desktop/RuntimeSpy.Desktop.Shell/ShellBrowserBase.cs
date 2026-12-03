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
using Windows.Win32.System.Ole;
using Windows.Win32.UI.Controls;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.Shell.Common;
using Windows.Win32.UI.WindowsAndMessaging;

namespace RuntimeSpy.Desktop.Shell {
    class ShellBrowserBase : IShellBrowser {
        public unsafe void GetWindow(HWND* phwnd) => throw new NotImplementedException();
        public void ContextSensitiveHelp(BOOL fEnterMode) => throw new NotImplementedException();
        public unsafe void InsertMenusSB(HMENU hmenuShared, OLEMENUGROUPWIDTHS* lpMenuWidths) => throw new NotImplementedException();
        public void SetMenuSB(HMENU hmenuShared, nint holemenuRes, HWND hwndActiveObject) => throw new NotImplementedException();
        public void RemoveMenusSB(HMENU hmenuShared) => throw new NotImplementedException();
        public void SetStatusTextSB(PCWSTR pszStatusText) => throw new NotImplementedException();
        public void EnableModelessSB(BOOL fEnable) => throw new NotImplementedException();
        public unsafe void TranslateAcceleratorSB(MSG* pmsg, ushort wID) => throw new NotImplementedException();
        public unsafe void BrowseObject(ITEMIDLIST* pidl, uint wFlags) => throw new NotImplementedException();
        public void GetViewStateStream(uint grfMode, out IStream ppStrm) => throw new NotImplementedException();
        public unsafe void GetControlWindow(uint id, HWND* phwnd) => throw new NotImplementedException();
        public unsafe void SendControlMsg(uint id, uint uMsg, WPARAM wParam, LPARAM lParam, [Optional] LRESULT* pret) => throw new NotImplementedException();
        public void QueryActiveShellView(out IShellView ppshv) => throw new NotImplementedException();
        public void OnViewWindowActive(IShellView pshv) => throw new NotImplementedException();
        public unsafe void SetToolbarItems([Optional] TBBUTTON* lpButtons, uint nButtons, uint uFlags) => throw new NotImplementedException();
    }
}
