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
using System;
using BOOL = System.UInt32;
using DWORD = System.UInt32;
using HRESULT = System.Int32;
using LONG = System.Int32;
using REFIID = System.Guid;
using UINT = System.UInt32;
using ULONG64 = System.UInt64;
using LPVOID = System.IntPtr;
using HANDLE = System.IntPtr;
using HMODULE = System.IntPtr;
using INT32 = System.Int32;
using REFCLSID = System.Guid;

namespace DebugServer.COM {
    [ComImport]
    [Guid("D332DB9E-B9B3-4125-8207-A14884F53216")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICLRMetaHost {
        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>     ** Returns installed runtime with the specific version. Fails if not found.     **</para>
        /// <para>     ** NULL or any other wildcard is not accepted as pwzVersion                     **</para>
        /// <para>     ** Supersedes: CorBindToRuntimeEx with STARTUP_LOADER_SAFEMODE                  **</para>
        /// <para>     *********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT GetRuntime(
            [MarshalAs(UnmanagedType.LPWStr)] string pwzVersion,
            REFIID riid,
            out LPVOID ppRuntime);

        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>     ** Returns runtime version burned into a file's metadata.                       **</para>
        /// <para>     ** Supersedes: GetFileVersion                                                   **</para>
        /// <para>     *********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT GetVersionFromFile(
            [MarshalAs(UnmanagedType.LPWStr)] string pwzFilePath,
            [MarshalAs(UnmanagedType.LPWStr)] string pwzBuffer,
            ref DWORD pcchBuffer);

        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>     ** Returns an enumerator of runtimes installed on the machine.                  **</para>
        /// <para>     ** Supersedes: (none)                                                           **</para>
        /// <para>     *********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT EnumerateInstalledRuntimes(
            [Out] out IntPtr ppEnumerator);

        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>     ** Provides an enumerator of runtimes loaded into the given process.            **</para>
        /// <para>     ** Supersedes: GetVersionFromProcess                                            **</para>
        /// <para>     *********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT EnumerateLoadedRuntimes(
            HANDLE hndProcess,
            [Out] out IntPtr ppEnumerator);

        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>     ** Provides a callback when a new runtime version has just been loaded, but not **</para>
        /// <para>     ** started.                                                                     **</para>
        /// <para>     **                                                                              **</para>
        /// <para>     ** The callback works in the following way:                                     **</para>
        /// <para>     **   - the callback is invoked only when a runtime is loaded for the first time **</para>
        /// <para>     **   - the callback will not be invoked for reentrant loads of the same runtime **</para>
        /// <para>     **   - the callback will be for reentrant loads of other runtimes               **</para>
        /// <para>     **   - it is guaranteed that no other thread may load the runtime until the     **</para>
        /// <para>     **     callback returns; any thread that does so blocks until this time.        **</para>
        /// <para>     **   - for non-reentrant multi-threaded runtime loads, callbacks are serialized **</para>
        /// <para>     **   - if the host intends to load (or cause to be loaded) another runtime in a **</para>
        /// <para>     **     reentrant fashion, or intends to perform any operations on the runtime   **</para>
        /// <para>     **     corresponding to the callback instance, the pfnCallbackThreadSet and     **</para>
        /// <para>     **     pfnCallbackThreadUnset arguments provided in the callback must be used   **</para>
        /// <para>     **     in the following way:                                                    **</para>
        /// <para>     **     - pfnCallbackThreadSet must be called by the thread that might cause a   **</para>
        /// <para>     **       runtime load before such a load is attempted                           **</para>
        /// <para>     **     - pfnCallbackThreadUnset must be called when the thread will no longer   **</para>
        /// <para>     **       cause such a runtime load (and before returning from the initial       **</para>
        /// <para>     **       callback)                                                              **</para>
        /// <para>     **     - pfnCallbackThreadSet and pfnCallbackThreadUnset are non-reentrant.     **</para>
        /// <para>     **                                                                              **</para>
        /// <para>     **   pCallbackFunction: This function is invoked when a new runtime has just    **</para>
        /// <para>     **                      been loaded. A value of NULL results in a failure       **</para>
        /// <para>     **                      return value of E_POINTER.                              **</para>
        /// <para>     **                                                                              **</para>
        /// <para>     ** Supersedes: LockClrVersion                                                   **</para>
        /// <para>     *********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT RequestRuntimeLoadedNotification(
            RuntimeLoadedCallbackFnPtr pCallbackFunction);

        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>     ** Returns interface representing the runtime to which the legacy activation    **</para>
        /// <para>     ** policy has been bound (for example, by a useLegacyV2RuntimeActivationPolicy  **</para>
        /// <para>     ** config entry or by a call to ICLRRuntimeInfo::BindAsLegacyV2Runtime).        **</para>
        /// <para>     *********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT QueryLegacyV2RuntimeBinding(
            REFIID riid,
            out LPVOID ppUnk);

        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>     ** Shuts down the current process.                                              **</para>
        /// <para>     ** Supersedes: CorExitProcess                                                   **</para>
        /// <para>     *********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT ExitProcess(
            INT32 iExitCode);


    }
    /// <summary>
    /// <para>*************************************************************************************</para>
    /// <para> ** ICLRDebuggingLibraryProvider                                                     **</para>
    /// <para> ** Implemented by API user                                                          **</para>
    /// <para> ** This interface allows the debugger to provide modules which are needed for       **</para>
    /// <para> ** debugging a particular CLR such as mscordbi and mscordacwks. The module handles  **</para>
    /// <para> ** need to remain valid until a call to ICLRDebugging::CanUnloadNow indicates they  **</para>
    /// <para> ** may be freed, at which point it is the caller's responsibility to free the       **</para>
    /// <para> ** handles.                                                                         **</para>
    /// <para> *************************************************************************************</para>
    /// </summary>
    [ComImport]
    [Guid("3151C08D-4D09-4f9b-8838-2880BF18FE51")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICLRDebuggingLibraryProvider {
        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>    ** The goal of this method is to allow the debugger to provide a handle to a     **</para>
        /// <para>    ** module which is needed for debugging. The debugger may use any available means**</para>
        /// <para>    ** to locate and/or procure the module. See the security note below for important**</para>
        /// <para>    ** information about implementing this method securely.                          **</para>
        /// <para>    ** Arguments:                                                                    **</para>
        /// <para>    ** pwzFileName - The name of the module being requested                          **</para>
        /// <para>    ** dwTimeStamp - The date time stamp stored in the COFF file header of PE files  **</para>
        /// <para>    ** dwSizeOfImage - The SizeOfImage field stored in the COFF optional file header **</para>
        /// <para>    **                 of PE files                                                   **</para>
        /// <para>    ** phModule - Set this to the handle to the requested module on success. On      **</para>
        /// <para>    **            failure leave it untouched. See security note below!               **</para>
        /// <para>    **                                                                               **</para>
        /// <para>    ** Return value - S_OK if the module was provided, or any other convenient       **</para>
        /// <para>    **                error HRESULT if the module could not be provided              **</para>
        /// <para>    **                                                                               **</para>
        /// <para>    **                                                                               **</para>
        /// <para>    **                               !!!!!!!!!!!!!!                                  **</para>
        /// <para>    ** SECURITY NOTE: Anything the caller would not be willing to execute itself, it **</para>
        /// <para>    ** should not provide to the this API call                                       **</para>
        /// <para>    **********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT ProvideLibrary(
            [MarshalAs(UnmanagedType.LPWStr)] string pwszFileName,
            DWORD dwTimestamp,
            DWORD dwSizeOfImage,
            out HMODULE phModule);


    }
    /// <summary>
    /// <para>*************************************************************************************</para>
    /// <para> ** ICLRDebuggingLibraryProvider2                                                     **</para>
    /// <para> ** Implemented by API user                                                           **</para>
    /// <para> ** This interface allows the debugger to provide module paths which are needed for   **</para>
    /// <para> ** debugging a particular CLR such as mscordbi and mscordacwks.                      **</para>
    /// <para> *************************************************************************************</para>
    /// </summary>
    [ComImport]
    [Guid("E04E2FF1-DCFD-45D5-BCD1-16FFF2FAF7BA")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICLRDebuggingLibraryProvider2 {
        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>    ** The goal of this method is to allow the debugger to provide a module path     **</para>
        /// <para>    ** which is needed for debugging. The debugger may use any available means to    **</para>
        /// <para>    ** locate and/or procure the module. See the security note below for important   **</para>
        /// <para>    ** information about implementing this method securely.                          **</para>
        /// <para>    ** Arguments:                                                                    **</para>
        /// <para>    ** pwzFileName - The name of the module being requested                          **</para>
        /// <para>    ** dwTimeStamp - The date time stamp stored in the COFF file header of PE files  **</para>
        /// <para>    ** dwSizeOfImage - The SizeOfImage field stored in the COFF optional file header **</para>
        /// <para>    **                 of PE files                                                   **</para>
        /// <para>    ** ppResolvedModulePath - Where *ppResolvedModulePath is a null terminated       **</para>
        /// <para>    **                        path to the module dll. On Windows it should be        **</para>
        /// <para>    **                        allocated with CoTaskMemAlloc. On Unix it should be    **</para>
        /// <para>    **                        allocated with malloc. Failure leave it untouched. See **</para>
        /// <para>    **                        security note below!                                   **</para>
        /// <para>    **                                                                               **</para>
        /// <para>    ** Return value - S_OK if the module was provided, or any other convenient       **</para>
        /// <para>    **                error HRESULT if the module could not be provided              **</para>
        /// <para>    **                                                                               **</para>
        /// <para>    **                               !!!!!!!!!!!!!!                                  **</para>
        /// <para>    ** SECURITY NOTE: Anything the caller would not be willing to execute itself, it **</para>
        /// <para>    ** should not provide to the this API call                                       **</para>
        /// <para>    **********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT ProvideLibrary2(
            [MarshalAs(UnmanagedType.LPWStr)] string pwszFileName,
            DWORD dwTimestamp,
            DWORD dwSizeOfImage,
            [MarshalAs(UnmanagedType.LPWStr)] string ppResolvedModulePath);


    }
    /// <summary>
    /// <para>*************************************************************************************</para>
    /// <para> ** ICLRDebuggingLibraryProvider3                                                     **</para>
    /// <para> ** Implemented by API user                                                           **</para>
    /// <para> ** This interface allows the debugger to provide module paths which are needed for   **</para>
    /// <para> ** debugging a particular CLR such as mscordbi and mscordacwks.                      **</para>
    /// <para> *************************************************************************************</para>
    /// </summary>
    [ComImport]
    [Guid("DE3AAB18-46A0-48B4-BF0D-2C336E69EA1B")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICLRDebuggingLibraryProvider3 {
        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>    ** The goal of this method is to allow the debugger to provide a module path     **</para>
        /// <para>    ** which is needed for debugging. The debugger may use any available means to    **</para>
        /// <para>    ** locate and/or procure the module. See the security note below for important   **</para>
        /// <para>    ** information about implementing this method securely.                          **</para>
        /// <para>    ** Arguments:                                                                    **</para>
        /// <para>    ** pwzFileName - The name of the module being requested                          **</para>
        /// <para>    **                                                                               **</para>
        /// <para>    ** pwszRuntimeModule - The runtime module path or the module path of the         **</para>
        /// <para>    **                     single-file app. NULL when called from the                **</para>
        /// <para>    **                     OpenVirtualProcess API.                                   **</para>
        /// <para>    **                                                                               **</para>
        /// <para>    ** indexType - The type of time stamp/file size is either the identity of the    **</para>
        /// <para>    **             requested module or the runtime (coreclr) module's.               **</para>
        /// <para>    **                                                                               **</para>
        /// <para>    ** dwTimeStamp - The date time stamp stored in the COFF file header of PE files  **</para>
        /// <para>    **                                                                               **</para>
        /// <para>    ** dwSizeOfImage - The SizeOfImage field stored in the COFF optional file header **</para>
        /// <para>    **                 of PE files                                                   **</para>
        /// <para>    **                                                                               **</para>
        /// <para>    ** ppResolvedModulePath - Where *ppResolvedModulePath is a null terminated       **</para>
        /// <para>    **                        path to the module dll. On Windows it should be        **</para>
        /// <para>    **                        allocated with CoTaskMemAlloc. On Unix it should be    **</para>
        /// <para>    **                        allocated with malloc. Failure leave it untouched. See **</para>
        /// <para>    **                        security note below!                                   **</para>
        /// <para>    **                                                                               **</para>
        /// <para>    ** Return value - S_OK if the module was provided, or any other convenient       **</para>
        /// <para>    **                error HRESULT if the module could not be provided              **</para>
        /// <para>    **                                                                               **</para>
        /// <para>    **                               !!!!!!!!!!!!!!                                  **</para>
        /// <para>    ** SECURITY NOTE: Anything the caller would not be willing to execute itself, it **</para>
        /// <para>    ** should not provide to the this API call                                       **</para>
        /// <para>    **********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT ProvideWindowsLibrary(
            [MarshalAs(UnmanagedType.LPWStr)] string pwszFileName,
            [MarshalAs(UnmanagedType.LPWStr)] string pwszRuntimeModule,
            LIBRARY_PROVIDER_INDEX_TYPE indexType,
            DWORD dwTimestamp,
            DWORD dwSizeOfImage,
            [MarshalAs(UnmanagedType.LPWStr)] string ppResolvedModulePath);

        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>    ** The goal of this method is to allow the debugger to provide a module path     **</para>
        /// <para>    ** which is needed for debugging. The debugger may use any available means to    **</para>
        /// <para>    ** locate and/or procure the module. See the security note below for important   **</para>
        /// <para>    ** information about implementing this method securely.                          **</para>
        /// <para>    ** Arguments:                                                                    **</para>
        /// <para>    ** pwszFileName - The name of the module being requested                         **</para>
        /// <para>    **                                                                               **</para>
        /// <para>    ** pwszRuntimeModule - The runtime module path or the module path of the         **</para>
        /// <para>    **                     single-file app. NULL when called from the                **</para>
        /// <para>    **                     OpenVirtualProcess API.                                   **</para>
        /// <para>    **                                                                               **</para>
        /// <para>    ** indexType - The type of the build id either the identity of the requested     **</para>
        /// <para>    **             module or the runtime (coreclr) module's. Normally it will        **</para>
        /// <para>    **             be the identity index type and the runtime index for Linux        **</para>
        /// <para>    **             cross-DAC on Windows or for non-singlefile apps on Linux/MacOS.   **</para>
        /// <para>    **                                                                               **</para>
        /// <para>    ** pbBuildId - The Linux or MacOS module build id                                **</para>
        /// <para>    **                                                                               **</para>
        /// <para>    ** iBuildIdSize - The number of bytes in the build id                            **</para>
        /// <para>    **                                                                               **</para>
        /// <para>    ** ppResolvedModulePath - Where *ppResolvedModulePath is a null terminated       **</para>
        /// <para>    **                        path to the module dll. On Windows it should be        **</para>
        /// <para>    **                        allocated with CoTaskMemAlloc. On Unix it should be    **</para>
        /// <para>    **                        allocated with malloc. Failure leave it untouched. See **</para>
        /// <para>    **                        security note below!                                   **</para>
        /// <para>    **                                                                               **</para>
        /// <para>    ** Return value - S_OK if the module was provided, or any other convenient       **</para>
        /// <para>    **                error HRESULT if the module could not be provided              **</para>
        /// <para>    **                                                                               **</para>
        /// <para>    **                               !!!!!!!!!!!!!!                                  **</para>
        /// <para>    ** SECURITY NOTE: Anything the caller would not be willing to execute itself, it **</para>
        /// <para>    ** should not provide to the this API call                                       **</para>
        /// <para>    **********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT ProvideUnixLibrary(
            [MarshalAs(UnmanagedType.LPWStr)] string pwszFileName,
            [MarshalAs(UnmanagedType.LPWStr)] string pwszRuntimeModule,
            LIBRARY_PROVIDER_INDEX_TYPE indexType,
            IntPtr pbBuildId,
            int iBuildIdSize,
            [MarshalAs(UnmanagedType.LPWStr)] string ppResolvedModulePath);


    }
    /// <summary>
    /// <para>*************************************************************************************</para>
    /// <para> ** ICLRDebugging                                                                    **</para>
    /// <para> ** Activated using mscoree!CLRCreateInstance.                                       **</para>
    /// <para> *************************************************************************************</para>
    /// </summary>
    [ComImport]
    [Guid("D28F3C5A-9634-4206-A509-477552EEFB10")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICLRDebugging {
        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>    ** Get the ICorDebugProcess and other information corresponding to a clr module  **</para>
        /// <para>    ** loaded in the process                                                         **</para>
        /// <para>    ** Arguments:                                                                    **</para>
        /// <para>    ** moduleBaseAddress - The base address of a module in the target process.       **</para>
        /// <para>    **                     COR_E_NOT_CLR will be returned if the indicated module is **</para>
        /// <para>    **                     not a clr.                                                **</para>
        /// <para>    ** pDataTarget       - A data target abstraction which allows the managed        **</para>
        /// <para>    **                     debugger to inspect process state. It must implement      **</para>
        /// <para>    **                     at least ICorDebugDataTarget.                             **</para>
        /// <para>    ** pLibraryProvider  - A library provider callback interface that allows version **</para>
        /// <para>    **                     specific debugging libraries to be located and loaded on  **</para>
        /// <para>    **                     demand. This parameter is only required if ppProcess or   **</para>
        /// <para>    **                     pFlags is non-NULL.                                       **</para>
        /// <para>    ** pMaxDebuggerSupportedVersion - The version of the CLR this debugger is        **</para>
        /// <para>    **                     designed to support.  The debugger should specify the     **</para>
        /// <para>    **                     major and minor versions from the newest CLR version this **</para>
        /// <para>    **                     debugger supports.  The function may still succeed with   **</para>
        /// <para>    **                     a newer version of the CLR than this if the CLR           **</para>
        /// <para>    **                     determines that it should be compatible.  The build and   **</para>
        /// <para>    **                     revision values are currently ignored.                    **</para>
        /// <para>    ** riidProcess       - The interface ID of the desired ICorDebugProcess          **</para>
        /// <para>    **                     interface. Currently the only legal values are            **</para>
        /// <para>    **                     IID_CORDEBUGPROCESS3, IID_CORDEBUGPROCESS2, and           **</para>
        /// <para>    **                     IID_CORDEBUGPROCESS.                                      **</para>
        /// <para>    ** ppProcess         - Returns a pointer to a COM interface identified by        **</para>
        /// <para>    **                     riidProcess. Future versions of the runtime may implement **</para>
        /// <para>    **                     other interfaces.                                         **</para>
        /// <para>    ** pwszVersion       - On input this is either null, or points to a              **</para>
        /// <para>    **                     CLR_DEBUGGING_VERSION structure. The wStructVersion field **</para>
        /// <para>    **                     must be initialized to 0. On output the structure will be **</para>
        /// <para>    **                     filled in with the CLR version information.               **</para>
        /// <para>    ** pFlags            - Informational flags about the specified runtime, see      **</para>
        /// <para>    **                     CLR_DEBUGGING_PROCESS_FLAGS for a description of the      **</para>
        /// <para>    **                     flags.                                                    **</para>
        /// <para>    **                                                                               **</para>
        /// <para>    ** The return value is S_OK if succeeded or:                                     **</para>
        /// <para>    **   E_POINTER                       if pDataTarget is NULL                      **</para>
        /// <para>    **   CORDBG_E_LIBRARY_PROVIDER_ERROR if the ICLRDebuggingLibraryProvider callback**</para>
        /// <para>    **                                   returns an error or does not provide a valid**</para>
        /// <para>    **                                   handle                                      **</para>
        /// <para>    **    CORDBG_E_MISSING_DATA_TARGET_INTERFACE if the pDataTarget argument does not**</para>
        /// <para>    **                                   implement the required data target          **</para>
        /// <para>    **                                   interfaces for this version of the runtime. **</para>
        /// <para>    **    CORDBG_E_NOT_CLR               if the indicated module is not a clr. It is **</para>
        /// <para>    **                                   possible that modules which do represent a  **</para>
        /// <para>    **                                   CLR will not be detected if memory has been **</para>
        /// <para>    **                                   corrupted, is not available, or the CLR is  **</para>
        /// <para>    **                                   of a newer version than the shim.           **</para>
        /// <para>    **    CORDBG_E_UNSUPPORTED_DEBUGGING_MODEL if this runtime version does not      **</para>
        /// <para>    **                                   support this debugging model. Currently v4  **</para>
        /// <para>    **                                   supports this model and no previous version **</para>
        /// <para>    **                                   does. The pVersion output argument will     **</para>
        /// <para>    **                                   still be set to the correct value after     **</para>
        /// <para>    **                                   receiving this error.                       **</para>
        /// <para>    **    CORDBG_E_UNSUPPORTED_FORWARD_COMPAT if the version of the CLR is not       **</para>
        /// <para>    **                                   compatible with the version this debugger   **</para>
        /// <para>    **                                   claims to support. The pVersion output      **</para>
        /// <para>    **                                   argument will still be set to the correct   **</para>
        /// <para>    **                                   value after receiving this error.           **</para>
        /// <para>    **    E_NO_INTERFACE                 if the riidProcess interface is not         **</para>
        /// <para>    **                                   available.                                  **</para>
        /// <para>    **    CORDBG_E_UNSUPPORTED_VERSION_STRUCT if the version struct does not have a  **</para>
        /// <para>    **                                   recognized value for wStructVersion. The    **</para>
        /// <para>    **                                   only accepted value at this time is 0.      **</para>
        /// <para>    **    Any other convenient HRESULT error, depending on the execution.            **</para>
        /// <para>    *********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT OpenVirtualProcess(
            ULONG64 moduleBaseAddress,
            IntPtr pDataTarget,
            ICLRDebuggingLibraryProvider pLibraryProvider,
            IntPtr pMaxDebuggerSupportedVersion,
            REFIID riidProcess,
            [Out] out IntPtr ppProcess,
            ref CLR_DEBUGGING_VERSION pVersion,
            out CLR_DEBUGGING_PROCESS_FLAGS pdwFlags);

        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>    ** Determines if a library provided via an ICLRDebuggingLibraryProvider is still **</para>
        /// <para>    ** in use. Functionally this checks to see if all instances of ICorDebug*        **</para>
        /// <para>    ** interfaces have been released and no thread is currently within a call to     **</para>
        /// <para>    ** OpenVirtualProcess.                                                           **</para>
        /// <para>    ** Arguments:                                                                    **</para>
        /// <para>    **   hModule - A module handle previously provided by the                        **</para>
        /// <para>    **             ICLRDebuggingLibraryProvider used in OpenVirtualProcess           **</para>
        /// <para>    ** Returns:                                                                      **</para>
        /// <para>    **   S_OK if the module can be unloaded now                                      **</para>
        /// <para>    **   S_FALSE if the module is still in use                                       **</para>
        /// <para>    **   Any other error HRESULT if a failure occurs                                 **</para>
        /// <para>    **                                                                               **</para>
        /// <para>    ** Notes: As of the V4.0 implementation unloading is still not fully supported   **</para>
        /// <para>    **   and all calls to this method will return S_FALSE.                           **</para>
        /// <para>    *********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT CanUnloadNow(
            HMODULE hModule);


    }
    /// <summary>
    /// <para>*************************************************************************************</para>
    /// <para> ** ICLRRuntimeInfo                                                                  **</para>
    /// <para> ** Represents a runtime - installed on the machine and/or loaded into a process.    **</para>
    /// <para> ** Includes functionality for obtaining various properties and for loading the      **</para>
    /// <para> ** runtime into the current process. The same installed runtime can be loaded       **</para>
    /// <para> ** multiple times in the same process (may not be supported in Dev10).              **</para>
    /// <para> *************************************************************************************</para>
    /// </summary>
    [ComImport]
    [Guid("BD39D1D2-BA2F-486a-89B0-B4B0CB466891")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICLRRuntimeInfo {
        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>     ** Returns the version of this runtime in the usual v-prefixed dotted form.     **</para>
        /// <para>     ** Supersedes: GetRequestedRuntimeInfo, GetRequestedRuntimeVersion,             **</para>
        /// <para>     **     GetCORVersion                                                            **</para>
        /// <para>     *********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT GetVersionString(
            [MarshalAs(UnmanagedType.LPWStr)] string pwzBuffer,
            ref DWORD pcchBuffer);

        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>     ** Returns the directory where this runtime is installed.                       **</para>
        /// <para>     ** Supersedes: GetCORSystemDirectory                                            **</para>
        /// <para>     *********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT GetRuntimeDirectory(
            [MarshalAs(UnmanagedType.LPWStr)] string pwzBuffer,
            ref DWORD pcchBuffer);

        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>     ** Returns TRUE if this runtime is loaded into the specified process.           **</para>
        /// <para>     ** Supersedes: GetCORSystemDirectory                                            **</para>
        /// <para>     *********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT IsLoaded(
            HANDLE hndProcess,
            out BOOL pbLoaded);

        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>     ** Translates an HRESULT value into an error message. Use iLocaleID -1 for the  **</para>
        /// <para>     ** default culture of the current thread.                                       **</para>
        /// <para>     ** Supersedes: LoadStringRC, LoadStringRCEx                                     **</para>
        /// <para>     *********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT LoadErrorString(
            UINT iResourceID,
            [MarshalAs(UnmanagedType.LPWStr)] string pwzBuffer,
            ref DWORD pcchBuffer,
            LONG iLocaleID);

        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>     ** Loads a library located alongside this runtime.                              **</para>
        /// <para>     ** Supersedes: LoadLibraryShim                                                  **</para>
        /// <para>     *********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT LoadLibrary(
            [MarshalAs(UnmanagedType.LPWStr)] string pwzDllName,
            out HMODULE phndModule);

        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>     ** Gets the address of the specified function exported from this runtime.       **</para>
        /// <para>     ** It should NOT be documented what module the function lives in. We may want   **</para>
        /// <para>     ** to implement some forwarding policy here. The reason for exposing            **</para>
        /// <para>     ** GetProcAddress are functions like mscorwks!GetCLRIdentityManager.            **</para>
        /// <para>     ** Supersedes: GetRealProcAddress                                               **</para>
        /// <para>     *********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT GetProcAddress(
            [MarshalAs(UnmanagedType.LPWStr)] string pszProcName,
            out LPVOID ppProc);

        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>     ** Loads the runtime into the current process and returns an interface through  **</para>
        /// <para>     ** which runtime functionality is provided.                                     **</para>
        /// <para>     **                                                                              **</para>
        /// <para>     ** Supported CLSIDs/IIDs:                                                       **</para>
        /// <para>     ** CLSID_CorMetaDataDispenser   IID_IMetaDataDispenser,IID_IMetaDataDispenserEx **</para>
        /// <para>     ** CLSID_CorMetaDataDispenserRuntime  dtto                                      **</para>
        /// <para>     ** CLSID_CorRuntimeHost         IID_ICorRuntimeHost                             **</para>
        /// <para>     ** CLSID_CLRRuntimeHost         IID_ICLRRuntimeHost                             **</para>
        /// <para>     ** CLSID_TypeNameFactory        IID_ITypeNameFactory                            **</para>
        /// <para>     ** CLSID_CLRStrongName          IID_ICLRStrongName                              **</para>
        /// <para>     ** CLSID_CLRDebuggingLegacy     IID_ICorDebug                                   **</para>
        /// <para>     **                                                                              **</para>
        /// <para>     ** Supersedes: CorBindTo* and others                                            **</para>
        /// <para>     *********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT GetInterface(
            REFCLSID rclsid,
            REFIID riid,
            out LPVOID ppUnk);

        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>     ** Returns TRUE if this runtime could be loaded into the current process. Note  **</para>
        /// <para>     ** that this method is side-effect free, and thus does not represent a			 **</para>
        /// <para>     ** commitment to be able to load this runtime if it sets *pbLoadable to be TRUE.**</para>
        /// <para>     ** Supersedes: none                                                             **</para>
        /// <para>     *********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT IsLoadable(
            out BOOL pbLoadable);

        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>     ** Sets startup flags and host config file that will be used at startup.        **</para>
        /// <para>     ** Supersedes: The startupFlags parameter in CorBindToRuntimeEx/Host            **</para>
        /// <para>     *********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT SetDefaultStartupFlags(
            DWORD dwStartupFlags,
            [MarshalAs(UnmanagedType.LPWStr)] string pwzHostConfigFile);

        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>     ** Gets startup flags and host config file that will be used at startup.        **</para>
        /// <para>     ** Supersedes: GetStartupFlags, GetHostConfigurationFile                        **</para>
        /// <para>     *********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT GetDefaultStartupFlags(
            out DWORD pdwStartupFlags,
            [MarshalAs(UnmanagedType.LPWStr)] string pwzHostConfigFile,
            ref DWORD pcchHostConfigFile);

        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>     ** If not already bound (for example, with a useLegacyV2RuntimeActivationPolicy **</para>
        /// <para>     ** config setting), binds this runtime for all legacy V2 activation policy      **</para>
        /// <para>     ** decisions. If a different runtime was already bound to the legacy V2         **</para>
        /// <para>     ** activation policy, returns CLR_E_SHIM_LEGACYRUNTIMEALREADYBOUND. If this     **</para>
        /// <para>     ** runtime was already bound as the legacy V2 activation policy runtime,        **</para>
        /// <para>     ** returns S_OK.                                                                **</para>
        /// <para>     *********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT BindAsLegacyV2Runtime(
            );

        /// <summary>
        /// <para>*********************************************************************************</para>
        /// <para>     ** Returns TRUE if the runtime has been started, i.e. Start() has been called.  **</para>
        /// <para>     ** If it has been started, its STARTUP_FLAGS are returned.                      **</para>
        /// <para>     **                                                                              **</para>
        /// <para>     ** IMPORTANT: This method is valid only for v4+ runtimes. This method will      **</para>
        /// <para>     ** return E_NOTIMPL for all pre-v4 runtimes.                                    **</para>
        /// <para>     *********************************************************************************</para>
        /// </summary>
        [PreserveSig]
        HRESULT IsStarted(
            out BOOL pbStarted,
            out DWORD pdwStartupFlags);


    }
}
