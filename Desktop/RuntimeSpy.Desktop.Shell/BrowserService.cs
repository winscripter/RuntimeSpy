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

using System.ComponentModel.Composition;
using System.Runtime.InteropServices;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.System.Com;
using Windows.Win32.System.Ole;
using Windows.Win32.System.Variant;
using Windows.Win32.UI.Controls;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.Shell.Common;
using Windows.Win32.UI.WindowsAndMessaging;

namespace RuntimeSpy.Desktop.Shell {
    /// <summary>
    /// This interface is deprecated and Windows no longer uses it. Microsoft explicitly warns not to use it.
    /// </summary>
    [Obsolete("Windows no longer supports this interface. Its final version, IBrowserService4, came with Windows Vista.")]
    [Export(typeof(IBrowserService))]
    [Export(typeof(IBrowserService2))]
    [Export(typeof(IBrowserService3))]
    [Export(typeof(IBrowserService4))]
    public class BrowserService : IBrowserService, IBrowserService2, IBrowserService3, IBrowserService4 {
        const string DeprecationMessage =
        """
        An application is trying to use IBrowserService and/or one of its newer generations.

        This interface is DEPRECATED and Windows no longer officially implements it.
        """;

        public void GetParentSite(out IOleInPlaceSite ppipsite) => throw new Exception(DeprecationMessage);

        public void SetTitle(IShellView psv, PCWSTR pszName) => throw new Exception(DeprecationMessage);

        public void GetTitle(IShellView psv, PWSTR pszName, uint cchName) => throw new Exception(DeprecationMessage);

        public void GetOleObject(out IOleObject ppobjv) => throw new Exception(DeprecationMessage);

        public void GetTravelLog(out ITravelLog pptl) => throw new Exception(DeprecationMessage);

        public void ShowControlWindow(uint id, BOOL fShow) => throw new Exception(DeprecationMessage);

        public unsafe void IsControlWindowShown(uint id, BOOL* pfShown) => throw new Exception(DeprecationMessage);

        public unsafe void IEGetDisplayName(ITEMIDLIST* pidl, PWSTR pwszName, uint uFlags) => throw new Exception(DeprecationMessage);

        public unsafe void IEParseDisplayName(uint uiCP, PCWSTR pwszPath, ITEMIDLIST** ppidlOut) => throw new Exception(DeprecationMessage);

        public void DisplayParseError(HRESULT hres, PCWSTR pwszPath) => throw new Exception(DeprecationMessage);

        public unsafe void NavigateToPidl(ITEMIDLIST* pidl, uint grfHLNF) => throw new Exception(DeprecationMessage);

        public void SetNavigateState(BNSTATE bnstate) => throw new Exception(DeprecationMessage);

        public unsafe void GetNavigateState(BNSTATE* pbnstate) => throw new Exception(DeprecationMessage);

        public unsafe void NotifyRedirect(IShellView psv, ITEMIDLIST* pidl, BOOL* pfDidBrowse) => throw new Exception(DeprecationMessage);

        public void UpdateWindowList() => throw new Exception(DeprecationMessage);

        public void UpdateBackForwardState() => throw new Exception(DeprecationMessage);

        public void SetFlags(uint dwFlags, uint dwFlagMask) => throw new Exception(DeprecationMessage);

        public void GetFlags(out uint pdwFlags) => throw new Exception(DeprecationMessage);

        public void CanNavigateNow() => throw new Exception(DeprecationMessage);

        public unsafe void GetPidl(ITEMIDLIST** ppidl) => throw new Exception(DeprecationMessage);

        public unsafe void SetReferrer(ITEMIDLIST* pidl) => throw new Exception(DeprecationMessage);

        public uint GetBrowserIndex() => throw new Exception(DeprecationMessage);

        public void GetBrowserByIndex(uint dwID, [MarshalAs(UnmanagedType.IUnknown)] out object ppunk) => throw new Exception(DeprecationMessage);

        public void GetHistoryObject(out IOleObject ppole, out IStream pstm, out IBindCtx ppbc) => throw new Exception(DeprecationMessage);

        public void SetHistoryObject(IOleObject pole, BOOL fIsLocalAnchor) => throw new Exception(DeprecationMessage);

        public void CacheOLEServer(IOleObject pole) => throw new Exception(DeprecationMessage);

        public void GetSetCodePage([MarshalAs(UnmanagedType.Struct)] in object pvarIn, [MarshalAs(UnmanagedType.Struct)] out object pvarOut) => throw new Exception(DeprecationMessage);
        
        public void OnHttpEquiv(IShellView psv, BOOL fDone, [MarshalAs(UnmanagedType.Struct)] in object pvarargIn, [MarshalAs(UnmanagedType.Struct)] out object pvarargOut) => throw new Exception(DeprecationMessage);
        
        public unsafe void GetPalette(HPALETTE* hpal) => throw new Exception(DeprecationMessage);
        
        public void RegisterWindow(BOOL fForceRegister, ShellWindowTypeConstants swc) => throw new Exception(DeprecationMessage);
        
        public LRESULT WndProcBS(HWND hwnd, uint uMsg, WPARAM wParam, LPARAM lParam) => throw new Exception(DeprecationMessage);
        
        public void SetAsDefFolderSettings() => throw new Exception(DeprecationMessage);

        public unsafe void GetViewRect(RECT* prc) => throw new Exception(DeprecationMessage);

        public void OnSize(WPARAM wParam) => throw new Exception(DeprecationMessage);

        public unsafe void OnCreate(CREATESTRUCTW* pcs) => throw new Exception(DeprecationMessage);

        public LRESULT OnCommand(WPARAM wParam, LPARAM lParam) => throw new Exception(DeprecationMessage);

        public void OnDestroy() => throw new Exception(DeprecationMessage);

        public unsafe LRESULT OnNotify(NMHDR* pnm) => throw new Exception(DeprecationMessage);

        public void OnSetFocus() => throw new Exception(DeprecationMessage);

        public void OnFrameWindowActivateBS(BOOL fActive) => throw new Exception(DeprecationMessage);

        public void ReleaseShellView() => throw new Exception(DeprecationMessage);

        public void ActivatePendingView() => throw new Exception(DeprecationMessage);

        public unsafe void CreateViewWindow(IShellView psvNew, IShellView psvOld, RECT* prcView, HWND* phwnd) => throw new Exception(DeprecationMessage);

        public unsafe void CreateBrowserPropSheetExt(Guid* riid, out void* ppv) => throw new Exception(DeprecationMessage);

        public unsafe void GetViewWindow(HWND* phwndView) => throw new Exception(DeprecationMessage);

        public unsafe void GetBaseBrowserData(out BASEBROWSERDATALH_unmanaged* pbbd) => throw new Exception(DeprecationMessage);

        public BASEBROWSERDATALH[] PutBaseBrowserData() => throw new Exception(DeprecationMessage);

        public void InitializeTravelLog(ITravelLog ptl, uint dw) => throw new Exception(DeprecationMessage);

        public void SetTopBrowser() => throw new Exception(DeprecationMessage);

        public void Offline(int iCmd) => throw new Exception(DeprecationMessage);

        public void AllowViewResize(BOOL f) => throw new Exception(DeprecationMessage);

        public void SetActivateState(uint u) => throw new Exception(DeprecationMessage);

        public void UpdateSecureLockIcon(int eSecureLock) => throw new Exception(DeprecationMessage);

        public void InitializeDownloadManager() => throw new Exception(DeprecationMessage);

        public void InitializeTransitionSite() => throw new Exception(DeprecationMessage);

        public void _Initialize(HWND hwnd, [MarshalAs(UnmanagedType.IUnknown)] object pauto) => throw new Exception(DeprecationMessage);

        public void _CancelPendingNavigationAsync() => throw new Exception(DeprecationMessage);

        public void _CancelPendingView() => throw new Exception(DeprecationMessage);

        public void _MaySaveChanges() => throw new Exception(DeprecationMessage);

        public void _PauseOrResumeView(BOOL fPaused) => throw new Exception(DeprecationMessage);

        public void _DisableModeless() => throw new Exception(DeprecationMessage);

        public unsafe void _NavigateToPidl2(ITEMIDLIST* pidl, uint grfHLNF, uint dwFlags) => throw new Exception(DeprecationMessage);

        public unsafe void _TryShell2Rename(IShellView psv, ITEMIDLIST* pidlNew) => throw new Exception(DeprecationMessage);

        public void _SwitchActivationNow() => throw new Exception(DeprecationMessage);

        public unsafe void _ExecChildren([MarshalAs(UnmanagedType.IUnknown)] object punkBar, BOOL fBroadcast, [Optional] Guid* pguidCmdGroup, uint nCmdID, uint nCmdexecopt, [Optional] VARIANT_unmanaged* pvarargIn, [Optional] VARIANT_unmanaged* pvarargOut) => throw new Exception(DeprecationMessage);

        public void _SendChildren(HWND hwndBar, BOOL fBroadcast, uint uMsg, WPARAM wParam, LPARAM lParam) => throw new Exception(DeprecationMessage);

        public unsafe void GetFolderSetData(FOLDERSETDATA* pfsd) => throw new Exception(DeprecationMessage);

        public void _OnFocusChange(uint itb) => throw new Exception(DeprecationMessage);

        public void v_ShowHideChildWindows(BOOL fChildOnly) => throw new Exception(DeprecationMessage);

        public uint _get_itbLastFocus() => throw new Exception(DeprecationMessage);

        public void _put_itbLastFocus(uint itbLastFocus) => throw new Exception(DeprecationMessage);

        public void _UIActivateView(uint uState) => throw new Exception(DeprecationMessage);

        public unsafe void _GetViewBorderRect(RECT* prc) => throw new Exception(DeprecationMessage);

        public void _UpdateViewRectSize() => throw new Exception(DeprecationMessage);

        public void _ResizeNextBorder(uint itb) => throw new Exception(DeprecationMessage);

        public void _ResizeView() => throw new Exception(DeprecationMessage);

        public unsafe void _GetEffectiveClientArea(RECT* lprectBorder, HMONITOR hmon) => throw new Exception(DeprecationMessage);

        public unsafe IStream v_GetViewStream(ITEMIDLIST* pidl, uint grfMode, PCWSTR pwszName) => throw new Exception(DeprecationMessage);

        public LRESULT ForwardViewMsg(uint uMsg, WPARAM wParam, LPARAM lParam) => throw new Exception(DeprecationMessage);

        public void SetAcceleratorMenu(HACCEL hacc) => throw new Exception(DeprecationMessage);

        public int _GetToolbarCount() => throw new Exception(DeprecationMessage);

        public TOOLBARITEM[] _GetToolbarItem(int itb) => throw new Exception(DeprecationMessage);

        public void _SaveToolbars(IStream pstm) => throw new Exception(DeprecationMessage);

        public void _LoadToolbars(IStream pstm) => throw new Exception(DeprecationMessage);

        public void _CloseAndReleaseToolbars(BOOL fClose) => throw new Exception(DeprecationMessage);

        public unsafe void v_MayGetNextToolbarFocus(MSG* lpMsg, uint itbNext, int citb, out TOOLBARITEM_unmanaged* pptbi, HWND* phwnd) => throw new Exception(DeprecationMessage);

        public void _ResizeNextBorderHelper(uint itb, BOOL bUseHmonitor) => throw new Exception(DeprecationMessage);

        public uint _FindTBar([MarshalAs(UnmanagedType.IUnknown)] object punkSrc) => throw new Exception(DeprecationMessage);

        public unsafe void _SetFocus(in TOOLBARITEM ptbi, HWND hwnd, MSG* lpMsg) => throw new Exception(DeprecationMessage);

        public unsafe void v_MayTranslateAccelerator(MSG* pmsg) => throw new Exception(DeprecationMessage);

        public unsafe void _GetBorderDWHelper([MarshalAs(UnmanagedType.IUnknown)] object punkSrc, RECT* lprectBorder, BOOL bUseHmonitor) => throw new Exception(DeprecationMessage);

        public unsafe void v_CheckZoneCrossing(ITEMIDLIST* pidl) => throw new Exception(DeprecationMessage);

        public unsafe void _PositionViewWindow(HWND hwnd, RECT* prc) => throw new Exception(DeprecationMessage);

        public unsafe void IEParseDisplayNameEx(uint uiCP, PCWSTR pwszPath, uint dwFlags, ITEMIDLIST** ppidlOut) => throw new Exception(DeprecationMessage);

        public void ActivateView(BOOL fPendingView) => throw new Exception(DeprecationMessage);

        public void SaveViewState() => throw new Exception(DeprecationMessage);

        public void _ResizeAllBorders() => throw new Exception(DeprecationMessage);
    }
}
