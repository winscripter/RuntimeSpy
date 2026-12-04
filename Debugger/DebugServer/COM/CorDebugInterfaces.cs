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

using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using BOOL = System.UInt32;
using BYTE = System.Byte;
using CONNID = System.Int32;
using CORDB_ADDRESS = System.UInt64;
using CORDB_CONTINUE_STATUS = System.UInt32;
using CORDB_REGISTER = System.UInt64;
using CorElementType = System.UInt64;
using DWORD = System.UInt32;
using GUID = System.Guid;
using HPROCESS = System.IntPtr;
using HRESULT = System.Int32;
using HTHREAD = System.IntPtr;
using LONG = System.Int32;
using LPCVOID = System.IntPtr;
using LPDEBUG_EVENT = System.IntPtr;
using mdFieldDef = System.UInt32;
using mdMemberRef = System.UInt32;
using mdMethodDef = System.UInt32;
using mdModule = System.UInt32;
using mdSignature = System.UInt32;
using mdToken = System.UInt32;
using mdTypeDef = System.UInt32;
using PCCOR_SIGNATURE = nuint;
using PVOID = System.IntPtr;
using REFIID = System.Guid;
using SIZE_T = nuint;
using TASKID = System.UInt64;
using UINT = System.UInt32;
using UINT_PTR = System.UIntPtr;
using ULONG = System.UInt64;
using ULONG32 = System.UInt32;
using ULONG64 = System.UInt64;
using USHORT = System.UInt16;
using WCHAR = System.Char;

namespace DebugServer.COM {
    /// <summary>
    /// <para></para>
    /// <para> * Callback interface for providing access to a particular target process. The</para>
    /// <para> * debugging services will call functions on this interface to access memory</para>
    /// <para> * and other data in the target process.  The debugger client must implement</para>
    /// <para> * this interface as appropriate for the particular target (for example, a live</para>
    /// <para> * process or a memory dump).  The DataTarget will only be invoked from within</para>
    /// <para> * the implementation of other ICorDebug APIs (i.e. the debugger client has</para>
    /// <para> * control over which thread it is invoked on, and when)</para>
    /// <para> *</para>
    /// <para> * Error HRESULTS returned by DataTarget APIs will propagate up and be returned</para>
    /// <para> * by the active ICorDebug API call.</para>
    /// <para> *</para>
    /// <para> * The DataTarget implementation must always return up-to-date information</para>
    /// <para> * about the target.  The target process should be stopped (not changing</para>
    /// <para> * in any way) while ICorDebug APIs (and hence DataTarget APIs) are being</para>
    /// <para> * called.  If the target is a live process and it's state changes,</para>
    /// <para> * OpenVirtualProcess needs to be called again to provide a replacement</para>
    /// <para> * ICorDebugProcess instance.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("FE06DC28-49FB-4636-A4A3-E80DB4AE116C")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugDataTarget {
        [PreserveSig]
        HRESULT GetPlatform(
            out CorDebugPlatform pTargetPlatform);

        /// <summary>
        /// <para></para>
        /// <para>     * ReadVirtual - Read virtual memory from the target process.</para>
        /// <para>     *</para>
        /// <para>     * Requests contiguous memory starting at the specified target address to</para>
        /// <para>     * be read from the target process into the supplied buffer.  If at least</para>
        /// <para>     * the first byte (at the specified start address) can be read, the call</para>
        /// <para>     * should return success (to support efficient reading of data structures</para>
        /// <para>     * with self-describing length, like null-terminated strings).</para>
        /// <para>     *</para>
        /// <para>     * On success, the actual number of bytes read must be stored into</para>
        /// <para>     * pBytesRead.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT ReadVirtual(
            CORDB_ADDRESS address,
            IntPtr pBuffer,
            ULONG32 bytesRequested,
            out ULONG32 pBytesRead);

        /// <summary>
        /// <para></para>
        /// <para>     * GetThreadContext - Get the thread context (register values) for a thread.</para>
        /// <para>     *</para>
        /// <para>     * Requests the current thread context for the specified (operating-system</para>
        /// <para>     * defined) thread identifier.  The size and format of the context record</para>
        /// <para>     * is platform dependant, and is determined by the result of the call to</para>
        /// <para>     * GetPlatform.</para>
        /// <para>     *</para>
        /// <para>     * The context flags specify, in a platform-dependent manor, which portions</para>
        /// <para>     * of the context should be read.  contextSize specifies the size of the</para>
        /// <para>     * supplied buffer, but the function is free to not fill the whole buffer</para>
        /// <para>     * if it is possible to determine the actual size from the context.</para>
        /// <para>     *</para>
        /// <para>     * On Windows platforms, the buffer must be a CONTEXT structure appropriate</para>
        /// <para>     * for the machine type specified by GetPlatform.  contextFlags has the</para>
        /// <para>     * same values as the ContextFlags field of CONTEXT.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetThreadContext(
            DWORD dwThreadID,
            ULONG32 contextFlags,
            ULONG32 contextSize,
            IntPtr pContext);


    }
    /// <summary>
    /// <para></para>
    /// <para> * Used to retrieve the debug-symbol information for a static field.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("CBF9DA63-F68D-4BBB-A21C-15A45EAADF5B")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugStaticFieldSymbol {
        /// <summary>
        /// <para></para>
        /// <para>     * GetName - gives the name of the static field</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetName(
            ULONG32 cchName,
            out ULONG32 pcchName,
            [Out] WCHAR[] szName);

        /// <summary>
        /// <para></para>
        /// <para>     * GetSize - gives the size of the static field</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetSize(
            out ULONG32 pcbSize);

        /// <summary>
        /// <para></para>
        /// <para>     * GetAddress - gives the RVA of the static field</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetAddress(
            out CORDB_ADDRESS pRVA);


    }
    /// <summary>
    /// <para></para>
    /// <para> * Used to retrieve the debug-symbol information for an instance field.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("A074096B-3ADC-4485-81DA-68C7A4EA52DB")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugInstanceFieldSymbol {
        /// <summary>
        /// <para></para>
        /// <para>     * GetName - gives the name of the instance field</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetName(
            ULONG32 cchName,
            out ULONG32 pcchName,
            [Out] WCHAR[] szName);

        /// <summary>
        /// <para></para>
        /// <para>     * GetSize - gives the size of the instance field</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetSize(
            out ULONG32 pcbSize);

        /// <summary>
        /// <para></para>
        /// <para>     * GetOffset - gives the offset of the instance field in its parent class</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetOffset(
            out ULONG32 pcbOffset);


    }
    /// <summary>
    /// <para></para>
    /// <para> * Used to retrieve the debug-symbol information for a variable.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("707E8932-1163-48D9-8A93-F5B1F480FBB7")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugVariableSymbol {
        /// <summary>
        /// <para></para>
        /// <para>     * GetName - gives the name of the variable</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetName(
            ULONG32 cchName,
            out ULONG32 pcchName,
            [Out] WCHAR[] szName);

        /// <summary>
        /// <para></para>
        /// <para>     * GetSize - gives the size of a variable</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetSize(
            out ULONG32 pcbValue);

        /// <summary>
        /// <para></para>
        /// <para>     * GetValue - Used to get the value of a variable as a byte array.</para>
        /// <para>     *</para>
        /// <para>     * offset: read the value starting at this offset in variable, this is used when reading member fields in an object</para>
        /// <para>     * context: thread context used to read the value</para>
        /// <para>     * cbContext: size of thread context</para>
        /// <para>     *</para>
        /// <para>     * cbValue: size of pValue buffer</para>
        /// <para>     * pcbValue: size of pValue buffer filled with value</para>
        /// <para>     * pValue: buffer used to hold the read value</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetValue(
            ULONG32 offset,
            ULONG32 cbContext,
            [Out] BYTE[] context,
            ULONG32 cbValue,
            out ULONG32 pcbValue,
            [Out] BYTE[] pValue);

        /// <summary>
        /// <para></para>
        /// <para>     * SetValue - Given a byte array, sets it as the value of the variable.</para>
        /// <para>     *</para>
        /// <para>     * offset: set the value starting at this offset in variable, this is used when writing member fields in an object</para>
        /// <para>     * threadID: thread id used to indentify the thread whose context must be updated to reflect the new value</para>
        /// <para>     * context: thread context used to write the value</para>
        /// <para>     * cbContext: size of thread context</para>
        /// <para>     *</para>
        /// <para>     * cbValue: size of pValue buffer</para>
        /// <para>     * pValue: buffer to hold the value to set</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetValue(
            ULONG32 offset,
            DWORD threadID,
            ULONG32 cbContext,
            [Out] BYTE[] context,
            ULONG32 cbValue,
            [Out] BYTE[] pValue);

        /// <summary>
        /// <para></para>
        /// <para>     * GetSlotIndex - Gives the managed slot-index of a local variable.</para>
        /// <para>     *                This slot-index can be used to retrieve the metadata information for this local.</para>
        /// <para>     *</para>
        /// <para>     *                Returns E_FAIL if the variable is a function argument.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetSlotIndex(
            out ULONG32 pSlotIndex);


    }
    /// <summary>
    /// <para></para>
    /// <para> * Represents an in-memory buffer.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("677888B3-D160-4B8C-A73B-D79E6AAA1D13")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugMemoryBuffer {
        /// <summary>
        /// <para></para>
        /// <para>     * GetStartAddress - Gives the address where buffer starts.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetStartAddress(
            out LPCVOID address);

        /// <summary>
        /// <para></para>
        /// <para>     * GetStartAddress - Gives the size of memory buffer.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetSize(
            out ULONG32 pcbBufferLength);


    }
    /// <summary>
    /// <para></para>
    /// <para> * Used to get information about a merged assembly.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("FAA8637B-3BBE-4671-8E26-3B59875B922A")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugMergedAssemblyRecord {
        /// <summary>
        /// <para></para>
        /// <para>     * GetSimpleName - Gives the simple name of the assembly (for example "System.Collections")</para>
        /// <para>     *                 These names do not include qualifiers such as file extensions, culture, version, or public key token</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetSimpleName(
            ULONG32 cchName,
            out ULONG32 pcchName,
            [Out] WCHAR[] szName);

        /// <summary>
        /// <para></para>
        /// <para>     * GetVersion - Gives the assembly version information</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetVersion(
            out USHORT pMajor,
            out USHORT pMinor,
            out USHORT pBuild,
            out USHORT pRevision);

        /// <summary>
        /// <para></para>
        /// <para>     * GetCulture - Gives culture string for the assembly (for example "neutral" or "en-US")</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetCulture(
            ULONG32 cchCulture,
            out ULONG32 pcchCulture,
            [Out] WCHAR[] szCulture);

        /// <summary>
        /// <para></para>
        /// <para>     * GetPublicKey - Gives the assembly public key</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetPublicKey(
            ULONG32 cbPublicKey,
            out ULONG32 pcbPublicKey,
            [Out] BYTE[] pbPublicKey);

        /// <summary>
        /// <para></para>
        /// <para>     * GetPublicKeyToken - Gives the assembly public key token (the last 8 bytes of a SHA1 hash of the public key)</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetPublicKeyToken(
            ULONG32 cbPublicKeyToken,
            out ULONG32 pcbPublicKeyToken,
            [Out] BYTE[] pbPublicKeyToken);

        /// <summary>
        /// <para></para>
        /// <para>     * GetIndex - Gives prefix index used to prevent name collisions in the merged metadata type names</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetIndex(
            out ULONG32 pIndex);


    }
    /// <summary>
    /// <para></para>
    /// <para> * Used to retrieve debug symbol information.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("3948A999-FD8A-4C38-A708-8A71E9B04DBB")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugSymbolProvider {
        /// <summary>
        /// <para></para>
        /// <para>     * GetStaticFieldSymbols - given a typespec signature, gives back its static field symbols</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetStaticFieldSymbols(
            ULONG32 cbSignature,
            [Out] BYTE[] typeSig,
            ULONG32 cRequestedSymbols,
            out ULONG32 pcFetchedSymbols,
            out ICorDebugStaticFieldSymbol[] pSymbols);

        /// <summary>
        /// <para></para>
        /// <para>     * GetInstanceFieldSymbols - given a typespec signature, gives back its instance field symbols</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetInstanceFieldSymbols(
            ULONG32 cbSignature,
            [Out] BYTE[] typeSig,
            ULONG32 cRequestedSymbols,
            out ULONG32 pcFetchedSymbols,
            out ICorDebugInstanceFieldSymbol[] pSymbols);

        /// <summary>
        /// <para></para>
        /// <para>     * GetMethodLocalSymbols - given rva in a method, gives back its local symbols</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetMethodLocalSymbols(
            ULONG32 nativeRVA,
            ULONG32 cRequestedSymbols,
            out ULONG32 pcFetchedSymbols,
            out ICorDebugVariableSymbol[] pSymbols);

        /// <summary>
        /// <para></para>
        /// <para>     * GetMethodParameterSymbols - given rva in a method, gives back its parameter symbols</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetMethodParameterSymbols(
            ULONG32 nativeRVA,
            ULONG32 cRequestedSymbols,
            out ULONG32 pcFetchedSymbols,
            out ICorDebugVariableSymbol[] pSymbols);

        /// <summary>
        /// <para></para>
        /// <para>     *  GetMergedAssemblyRecords - gets symbol records for all the merged assemblies</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetMergedAssemblyRecords(
            ULONG32 cRequestedRecords,
            out ULONG32 pcFetchedRecords,
            out ICorDebugMergedAssemblyRecord[] pRecords);

        /// <summary>
        /// <para></para>
        /// <para>     * GetMethodProps - given an rva in a method, gives back the</para>
        /// <para>     *                  pMethodToken - method's token</para>
        /// <para>     *                  pcGenericParams - number of generic parameters associated with this method</para>
        /// <para>     *                  cbSignature - size of signature array, set to 0 and pass signature as NULL to get the actual size in pcbSignature</para>
        /// <para>     *                  pcbSignature - returned size of signature</para>
        /// <para>     *                  signature - buffer to hold the type-spec signatures of all generic parameters</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetMethodProps(
            ULONG32 codeRva,
            out mdToken pMethodToken,
            out ULONG32 pcGenericParams,
            ULONG32 cbSignature,
            out ULONG32 pcbSignature,
            [Out] BYTE[] signature);

        /// <summary>
        /// <para></para>
        /// <para>     * GetTypeProps - given a vtable rva, gives back the</para>
        /// <para>     *                cbSignature - size of signature array, set to 0 and pass signature as NULL to get the actual size in pcbSignature</para>
        /// <para>     *                pcbSignature - returned size of signature</para>
        /// <para>     *                signature - buffer to hold the signature of type corresponding to input vtableRva</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetTypeProps(
            ULONG32 vtableRva,
            ULONG32 cbSignature,
            out ULONG32 pcbSignature,
            [Out] BYTE[] signature);

        /// <summary>
        /// <para></para>
        /// <para>     * GetCodeRange - given rva in a method, gives back the method start address and size.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetCodeRange(
            ULONG32 codeRva,
            out ULONG32 pCodeStartAddress,
            IntPtr pCodeSize);

        /// <summary>
        /// <para></para>
        /// <para>     * GetAssemblyImageBytes - given an RVA in the merged assembly and size, reads data from the merged assembly and gives it back as an ICorDebugMemoryBuffer</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetAssemblyImageBytes(
            CORDB_ADDRESS rva,
            ULONG32 length,
            [Out] out IntPtr ppMemoryBuffer);

        /// <summary>
        /// <para></para>
        /// <para>     * GetObjectSize - given a typespec signature, gives back its object size</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetObjectSize(
            ULONG32 cbSignature,
            [Out] BYTE[] typeSig,
            out ULONG32 pObjectSize);

        /// <summary>
        /// <para></para>
        /// <para>     * GetAssemblyImageMetadata - gives back the merged assembly metadata as an ICorDebugMemoryBuffer</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetAssemblyImageMetadata(
            [Out] out IntPtr ppMemoryBuffer);


    }
    /// <summary>
    /// <para></para>
    /// <para> * Used to retrieve debug symbol information.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("F9801807-4764-4330-9E67-4F685094165E")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugSymbolProvider2 {
        /// <summary>
        /// <para></para>
        /// <para>     * Gives back the generic dictionary map as an ICorDebugMemoryBuffer</para>
        /// <para>     *</para>
        /// <para>     * At the highest level, the map consists of two sections.</para>
        /// <para>     * The first section contains a "directory" of all dictionaries (RVA) covered by this map, the second section</para>
        /// <para>     * is a byte aligned heap with instantiation information starting right after the last directory entry.</para>
        /// <para>     * Each entry in the "directory" refers to an offset inside the "heap" (relative to the start of the heap).</para>
        /// <para>     * Please note that it is possible that multiple directory entries point to the same offset into the heap.</para>
        /// <para>     *</para>
        /// <para>     * Contents of the map:</para>
        /// <para>     *</para>
        /// <para>     *  - First 4 bytes: number of RVA/dictionary entries (N)</para>
        /// <para>     *    If the high bit is set, the following N entries are sorted by RVA in ascending order.</para>
        /// <para>     *</para>
        /// <para>     *  - N 8 byte wide entries, each entry consisting of 2 4-byte entries:</para>
        /// <para>     *    1st 4 byte entry - RVA:    the dictionary's RVA</para>
        /// <para>     *    2nd 4 byte entry - Offset: an offset relative to the start of the heap.</para>
        /// <para>     *</para>
        /// <para>     *  - Heap</para>
        /// <para>     *</para>
        /// <para>     * The heap's size can be computed be a stream reader by subtracting the directory size + 4.</para>
        /// <para>     *</para>
        /// <para>     * The format for each instantiation info in heap is as follows:</para>
        /// <para>     *  - Length of this instantiation info (in bytes, not including this length information) in compressed ECMA metadata format.</para>
        /// <para>     *  - Number of instantiation types (T, in compressed ECMA metadata format)</para>
        /// <para>     *  - T types, each expressed in ECMA type signature format</para>
        /// <para>     *</para>
        /// <para>     * The inclusion of the length for each heap element enables simple sorting of the directory section without affecting the heap.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetGenericDictionaryInfo(
            [Out] out IntPtr ppMemoryBuffer);

        /// <summary>
        /// <para></para>
        /// <para>     * GetFrameProps:</para>
        /// <para>     * For a given code-rva, gives the method start rva (pCodeStartRva) and parent</para>
        /// <para>     * frame's start rva (pParentFrameStartRva).</para>
        /// <para>     * If there is no parent frame, then pParentFrameStartRva is set to 0</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetFrameProps(
            ULONG32 codeRva,
            out ULONG32 pCodeStartRva,
            out ULONG32 pParentFrameStartRva);


    }
    /// <summary>
    /// <para></para>
    /// <para> * Implemented by the debugger and helps in stack unwinding.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("F69126B7-C787-4F6B-AE96-A569786FC670")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugVirtualUnwinder {
        /// <summary>
        /// <para></para>
        /// <para>     * Get the current context of this unwinder.</para>
        /// <para>     *</para>
        /// <para>     * contextBuf is passed in by ICorDebugStackWalk.  As unwinding may only restore a subset of the</para>
        /// <para>     * registers, such as only non-volatile registers, the context may not exactly match the register</para>
        /// <para>     * state at the time of the actual call.</para>
        /// <para>     *</para>
        /// <para>     * Any failing HRESULT received by mscordbi is considered fatal and will cause ICorDebug</para>
        /// <para>     * APIs to return CORDBG_E_DATA_TARGET_ERROR.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetContext(
            ULONG32 contextFlags,
            ULONG32 cbContextBuf,
            out ULONG32 contextSize,
            [Out] BYTE[] contextBuf);

        /// <summary>
        /// <para></para>
        /// <para>     * Advances to the callers context.</para>
        /// <para>     *</para>
        /// <para>     * If a failing HRESULT is returned ICorDebug APIs will return CORDBG_E_DATA_TARGET_ERROR.</para>
        /// <para>     * If the unwind can not be completed because there are no more frames the unwinder should</para>
        /// <para>     * return CORDBG_S_AT_END_OF_STACK.</para>
        /// <para>     * If the unwind occurred successfully return S_OK.</para>
        /// <para>     *</para>
        /// <para>     * The stackwalker should ensure forward progress is being made, so that eventually a call</para>
        /// <para>     * to Next() will return a failing HRESULT or CORDBG_S_AT_END_OF_STACK. Returning S_OK</para>
        /// <para>     * indefinitely may cause an infinite loop.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Next(
            );


    }
    [ComImport]
    [Guid("2eb364da-605b-4e8d-b333-3394c4828d41")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugDataTarget2 {
        /// <summary>
        /// <para></para>
        /// <para>     * GetImageFromPointer:</para>
        /// <para>     * Given address in a module, gives back the module base address and size.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetImageFromPointer(
            CORDB_ADDRESS addr,
            out CORDB_ADDRESS pImageBase,
            out ULONG32 pSize);

        /// <summary>
        /// <para></para>
        /// <para>     * GetImageLocation:</para>
        /// <para>     * Given module base address, gives back the module's path.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetImageLocation(
            CORDB_ADDRESS baseAddress,
            ULONG32 cchName,
            out ULONG32 pcchName,
            [Out] WCHAR[] szName);

        /// <summary>
        /// <para></para>
        /// <para>     * GetImageLocation:</para>
        /// <para>     * Given address in a module, gives back a symbol-provider for the module.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetSymbolProviderForImage(
            CORDB_ADDRESS imageBaseAddress,
            [Out] out IntPtr ppSymProvider);

        /// <summary>
        /// <para></para>
        /// <para>     * EnumerateThreadIDs:</para>
        /// <para>     * Gives back the list of active thread ids.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EnumerateThreadIDs(
            ULONG32 cThreadIds,
            out ULONG32 pcThreadIds,
            [Out] ULONG32[] pThreadIds);

        /// <summary>
        /// <para></para>
        /// <para>     * CreateVirtualUnwinder:</para>
        /// <para>     * Create a new stack unwinder that starts unwinding from initialContext (which isn't</para>
        /// <para>     * necessarily the leaf of a thread).</para>
        /// <para>     * Any failing HRESULT received by mscordbi is considered fatal and will cause ICorDebug</para>
        /// <para>     * APIs to return CORDBG_E_DATA_TARGET_ERROR.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CreateVirtualUnwinder(
            DWORD nativeThreadID,
            ULONG32 contextFlags,
            ULONG32 cbContext,
            [Out] BYTE[] initialContext,
            [Out] out IntPtr ppUnwinder);


    }
    /// <summary>
    /// <para></para>
    /// <para> * Provides the information about a loaded module.</para>
    /// <para> * Note that this interface is implemented by debugger and is used by DBI to get</para>
    /// <para> * the loaded module information from debugger.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("817F343A-6630-4578-96C5-D11BC0EC5EE2")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugLoadedModule {
        /// <summary>
        /// <para></para>
        /// <para>     * gives the base address</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetBaseAddress(
            out CORDB_ADDRESS pAddress);

        /// <summary>
        /// <para></para>
        /// <para>     * gives the module name</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetName(
            ULONG32 cchName,
            out ULONG32 pcchName,
            [Out] WCHAR[] szName);

        /// <summary>
        /// <para></para>
        /// <para>     * gives the module size</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetSize(
            out ULONG32 pcBytes);


    }
    [ComImport]
    [Guid("D05E60C3-848C-4E7D-894E-623320FF6AFA")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugDataTarget3 {
        /// <summary>
        /// <para></para>
        /// <para>     * gives back the list of modules loaded so far.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetLoadedModules(
            ULONG32 cRequestedModules,
            out ULONG32 pcFetchedModules,
            out ICorDebugLoadedModule[] pLoadedModules);


    }
    /// <summary>
    /// <para></para>
    /// <para> * Data target that knows how to obtain debugee's process id.</para>
    /// <para> * Debugee is not necessarily a living process at that time or on the same machine.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("E799DC06-E099-4713-BDD9-906D3CC02CF2")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugDataTarget4 {
        /// <summary>
        /// <para></para>
        /// <para>     * Unwinds one native stack frame in the target process/thread</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT VirtualUnwind(
            DWORD threadId,
            ULONG32 contextSize,
            IntPtr context);


    }
    /// <summary>
    /// <para></para>
    /// <para> * Mutable extension to the data target.  This version of ICorDebugDataTarget</para>
    /// <para> * can be implemented by targets that wish to support modification of the target</para>
    /// <para> * process (such as for live invasive debugging).</para>
    /// <para> *</para>
    /// <para> * All of these APIs are optional in the sense that no core inspection-based</para>
    /// <para> * debugging functionality will be lost by not implementing this interface or</para>
    /// <para> * by the failure of these methods.  Any failure HRESULT from these APIs will</para>
    /// <para> * propagate out as the HRESULT from the ICorDebug API call.</para>
    /// <para> *</para>
    /// <para> * Note that a single ICorDebug API call may result in multiple mutations,</para>
    /// <para> * and there is no mechanism for ensuring related mutations are applied</para>
    /// <para> * transactionally (all-or-none).  This means that if a mutation fails after</para>
    /// <para> * others (for the same ICorDebug call) have succeeded, the target process may</para>
    /// <para> * be left in an inconsistent state and debugging may become unreliable.</para>
    /// <para>  </para>
    /// </summary>
    [ComImport]
    [Guid("A1B8A756-3CB6-4CCB-979F-3DF999673A59")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugMutableDataTarget : ICorDebugDataTarget {
        /// <summary>
        /// <para></para>
        /// <para>     * WriteVirtual - write memory into the target process address space</para>
        /// <para>     *</para>
        /// <para>     * Write the specified buffer into the target process at the specified</para>
        /// <para>     * address.  If any bytes cannot be written, the call should fail without</para>
        /// <para>     * changing any bytes in the target (otherwise the target may be in an</para>
        /// <para>     * inconsistent state which makes further debugging unreliable).</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT WriteVirtual(
            CORDB_ADDRESS address,
            IntPtr pBuffer,
            ULONG32 bytesRequested);

        /// <summary>
        /// <para></para>
        /// <para>     * SetThreadContext - set the context (register values) for a thread.</para>
        /// <para>     *</para>
        /// <para>     * Updates the current context for the thread specified by the (OS-defined)</para>
        /// <para>     * dwThreadID.  The format of the context record is determined by the platform</para>
        /// <para>     * indicated by GetPlatform.  On Windows, this is a CONTEXT structure.</para>
        /// <para>     * contextSize specifies the size of the buffer being passed.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetThreadContext(
            DWORD dwThreadID,
            ULONG32 contextSize,
            IntPtr pContext);

        /// <summary>
        /// <para></para>
        /// <para>     * Invoke to change the continue-status for the outstanding debug-event on</para>
        /// <para>     * the specified thread.</para>
        /// <para>     *</para>
        /// <para>     * Arguments:</para>
        /// <para>     *        dwThreadId - OS Thread Id of the debug event</para>
        /// <para>     *    continueStatus - New continue status being requested.  See the</para>
        /// <para>     *                     definition of CORDB_CONTINUE_STATUS for details.</para>
        /// <para>     *</para>
        /// <para>     * This API is used when the Debugger makes an ICorDebug API request</para>
        /// <para>     * which requires the current debug event to be handled in a way that is</para>
        /// <para>     * potentially different from which it would be otherwise.  For example,</para>
        /// <para>     * if there is an outstanding exception, and the debugger requests an</para>
        /// <para>     * operation that would cancel the exception (such as SetIp or FuncEval),</para>
        /// <para>     * than this API is used to request the exception be cancelled.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT ContinueStatusChanged(
            DWORD dwThreadId,
            CORDB_CONTINUE_STATUS continueStatus);


    }
    /// <summary>
    /// <para></para>
    /// <para> * Interface used by the data access services layer to locate metadata</para>
    /// <para> * of assemblies in a target.</para>
    /// <para> *</para>
    /// <para> * The API client must implement this interface as appropriate for the</para>
    /// <para> * particular target (for example, a live process or a memory dump).</para>
    /// <para> *</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("7cef8ba9-2ef7-42bf-973f-4171474f87d9")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugMetaDataLocator {
        /// <summary>
        /// <para></para>
        /// <para>     * Ask the debugger to return the full path to a module whose metadata is</para>
        /// <para>     *  needed to complete an operation the debugger requested.</para>
        /// <para>     *</para>
        /// <para>     * Arguments:</para>
        /// <para>     *  wszImagePath - This buffer will always contain a NULL-terminated string</para>
        /// <para>     *      representing the full path to the file when available, and the</para>
        /// <para>     *      FileName.extension otherwise.</para>
        /// <para>     *  dwImageTimeStamp - The TimeStamp from the image's PE headers; can</para>
        /// <para>     *      potentially be used for a symsrv lookup.</para>
        /// <para>     *  dwImageSize - Size of the image from PE headers; potentially used for</para>
        /// <para>     *      a symsrv lookup.</para>
        /// <para>     *  cchPathBuffer - The count of WCHARs pointed to by wszPathBuffer.</para>
        /// <para>     *  pcchPathBuffer - When the callee returns E_NOT_SUFFICIENT_BUFFER, contains</para>
        /// <para>     *      the count of WCHARs needed to store the path.</para>
        /// <para>     *      For all other return values, pcchPathBuffer contains the count of</para>
        /// <para>     *      WCHARs written to wszPathBuffer.</para>
        /// <para>     *  wszPathBuffer - Pointer to a buffer into which the debugger will copy</para>
        /// <para>     *      the full path to the file containing the requested metadata.</para>
        /// <para>     *      CorOpenFlags.ofReadOnly access to the metadata in this file will</para>
        /// <para>     *      be requested.</para>
        /// <para>     *</para>
        /// <para>     * Assumptions:</para>
        /// <para>     *  The returned file represents a Windows module containing the metadata</para>
        /// <para>     *  needed to complete a request made by the debugger.</para>
        /// <para>     *</para>
        /// <para>     * Return Value:</para>
        /// <para>     *  S_OK on success.  wszPathBuffer contains the full path to the file and</para>
        /// <para>     *      is NULL-terminated.</para>
        /// <para>     *</para>
        /// <para>     *  E_NOT_SUFFICIENT_BUFFER if the current size of wszPathBuffer is not</para>
        /// <para>     *      sufficient to hold the full path.  pcchPathBuffer will contain the</para>
        /// <para>     *      needed count of WCHARs, including the terminating NULL.</para>
        /// <para>     *      In this case GetMetaData will be called a second time with the</para>
        /// <para>     *      requested buffer size.</para>
        /// <para>     *</para>
        /// <para>     *  All other failure HRESULTs are interpreted to mean that the file</para>
        /// <para>     *  is not retrievable.</para>
        /// <para>     *</para>
        /// <para>     * Notes:</para>
        /// <para>     *  If wszImagePath contains a full path for a module from a dump, that</para>
        /// <para>     *  path will be the path from the machine where the dump was collected.</para>
        /// <para>     *  The file may not exist at this location, or an incorrect file with the</para>
        /// <para>     *  same name may be stored on the path.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetMetaData(
            [MarshalAs(UnmanagedType.LPWStr)] string wszImagePath,
            DWORD dwImageTimeStamp,
            DWORD dwImageSize,
            ULONG32 cchPathBuffer,
            out ULONG32 pcchPathBuffer,
            [Out] WCHAR[] wszPathBuffer);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugManagedCallback is implemented by the user of the</para>
    /// <para> * ICorDebug interfaces in order to respond to events in managed code</para>
    /// <para> * in the debuggee process.</para>
    /// <para> * This interface handles manage debug events from v1.0/v1.1</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("3d6f5f60-7538-11d3-8d5b-00104b35e7ef")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugManagedCallback {
        /// <summary>
        /// <para></para>
        /// <para>     * Breakpoint is called when a breakpoint is hit.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Breakpoint(
            ICorDebugAppDomain pAppDomain,
            ICorDebugThread pThread,
            ICorDebugBreakpoint pBreakpoint);

        [PreserveSig]
        HRESULT StepComplete(
            ICorDebugAppDomain pAppDomain,
            ICorDebugThread pThread,
            ICorDebugStepper pStepper,
            CorDebugStepReason reason);

        /// <summary>
        /// <para></para>
        /// <para>     * Break is called when a break opcode in the code stream is</para>
        /// <para>     * executed.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Break(
            ICorDebugAppDomain pAppDomain,
            ICorDebugThread thread);

        /// <summary>
        /// <para></para>
        /// <para>     * Exception is called when an exception is thrown from managed</para>
        /// <para>     * code, The specific exception can be retrieved from the thread object.</para>
        /// <para>     *</para>
        /// <para>     * If unhandled is FALSE, this is a "first chance" exception that</para>
        /// <para>     * hasn't had a chance to be processed by the application.  If</para>
        /// <para>     * unhandled is TRUE, this is an unhandled exception which will</para>
        /// <para>     * terminate the process.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Exception(
            ICorDebugAppDomain pAppDomain,
            ICorDebugThread pThread,
            BOOL unhandled);

        /// <summary>
        /// <para></para>
        /// <para>     * EvalComplete is called when an evaluation is completed.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EvalComplete(
            ICorDebugAppDomain pAppDomain,
            ICorDebugThread pThread,
            ICorDebugEval pEval);

        /// <summary>
        /// <para></para>
        /// <para>     * EvalException is called when an evaluation terminates with</para>
        /// <para>     * an unhandled exception.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EvalException(
            ICorDebugAppDomain pAppDomain,
            ICorDebugThread pThread,
            ICorDebugEval pEval);

        /// <summary>
        /// <para></para>
        /// <para>     * CreateProcess is called when a process is first attached to or</para>
        /// <para>     * started.</para>
        /// <para>     *</para>
        /// <para>     * This entry point won't be called until the EE is initialized.</para>
        /// <para>     * Most of the ICorDebug API will return CORDBG_E_NOTREADY prior</para>
        /// <para>     * to the CreateProcess callback.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CreateProcess(
            ICorDebugProcess pProcess);

        /// <summary>
        /// <para></para>
        /// <para>     * ExitProcess is called when a process exits.</para>
        /// <para>     *</para>
        /// <para>     * Note: you don't Continue from an ExitProcess event, and this</para>
        /// <para>     * event may fire asynchronously to other events, while the</para>
        /// <para>     * process appears to be stopped. This can occur if the process</para>
        /// <para>     * dies while stopped, usually due to some external force.</para>
        /// <para>     *</para>
        /// <para>     * If the CLR is already dispatching a managed callback, this event</para>
        /// <para>     * will be delayed until after that callback has returned.</para>
        /// <para>     *</para>
        /// <para>     * This is the only exit/unload event that is guaranteed to get called</para>
        /// <para>     * on shutdown.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT ExitProcess(
            ICorDebugProcess pProcess);

        /// <summary>
        /// <para></para>
        /// <para>     * CreateThread is called when a thread first begins executing managed</para>
        /// <para>     * code. The thread will be positioned immediately at the first</para>
        /// <para>     * managed code to be executed.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CreateThread(
            ICorDebugAppDomain pAppDomain,
            ICorDebugThread thread);

        /// <summary>
        /// <para></para>
        /// <para>     * ExitThread is called when a thread which has run managed code exits.</para>
        /// <para>     * Once this callback is fired, the thread no longer will appear in thread enumerations.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT ExitThread(
            ICorDebugAppDomain pAppDomain,
            ICorDebugThread thread);

        /// <summary>
        /// <para></para>
        /// <para>     * LoadModule is called when a Common Language Runtime module is successfully</para>
        /// <para>     * loaded. This is an appropriate time to examine metadata for the</para>
        /// <para>     * module, set JIT compiler flags, or enable or disable</para>
        /// <para>     * class loading callbacks for the module.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT LoadModule(
            ICorDebugAppDomain pAppDomain,
            ICorDebugModule pModule);

        /// <summary>
        /// <para></para>
        /// <para>     * UnloadModule is called when a Common Language Runtime module (DLL) is unloaded. The module</para>
        /// <para>     * should not be used after this point.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT UnloadModule(
            ICorDebugAppDomain pAppDomain,
            ICorDebugModule pModule);

        /// <summary>
        /// <para></para>
        /// <para>     * LoadClass is called when a class finishes loading.  This callback only</para>
        /// <para>     * occurs if ClassLoading has been enabled for the class's module.</para>
        /// <para>     *</para>
        /// <para>     * ClassLoading is always enabled for dynamic modules. This is a good time</para>
        /// <para>     * to update symbols (ICorDebugModule3::CreateReaderForInMemorySymbols) and</para>
        /// <para>     * bind breakpoints to newly generated classes in dynamic modules.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT LoadClass(
            ICorDebugAppDomain pAppDomain,
            ICorDebugClass c);

        /// <summary>
        /// <para></para>
        /// <para>     * UnloadClass is called immediately before a class is unloaded. The class</para>
        /// <para>     * should not be referenced after this point. This callback only occurs if</para>
        /// <para>     * ClassLoading has been enabled for the class's module.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT UnloadClass(
            ICorDebugAppDomain pAppDomain,
            ICorDebugClass c);

        /// <summary>
        /// <para></para>
        /// <para>     * DebuggerError is called when an error occurs while attempting to</para>
        /// <para>     * handle an event from the Common Language Runtime. It is very strongly</para>
        /// <para>     * advised that debuggers log this message to the end user because</para>
        /// <para>     * this callback indicates the debugging services have been disabled due to</para>
        /// <para>     * an error.</para>
        /// <para>     *</para>
        /// <para>     * ICorDebugProcess::GetID() will be safe to call, but all other APIs should</para>
        /// <para>     * not be called and will fail if they are.</para>
        /// <para>     * This includes ICorDebugProcess::Terminate and ICorDebug  Process::Detach. The</para>
        /// <para>     * debugger should use OS facilities for terminating processes to shut down the process.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT DebuggerError(
            ICorDebugProcess pProcess,
            HRESULT errorHR,
            DWORD errorCode);

        /// <summary>
        /// <para></para>
        /// <para>     * LogMessage is called when a Common Language Runtime managed thread calls the Log</para>
        /// <para>     * class in the System.Diagnostics package to log an event.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT LogMessage(
            ICorDebugAppDomain pAppDomain,
            ICorDebugThread pThread,
            LONG lLevel,
            [MarshalAs(UnmanagedType.LPWStr)] string pLogSwitchName,
            [MarshalAs(UnmanagedType.LPWStr)] string pMessage);

        /// <summary>
        /// <para></para>
        /// <para>     * LogSwitch is called when a Common Language Runtime managed thread calls the LogSwitch</para>
        /// <para>     * class in the System.Diagnostics package to create/modify a LogSwitch.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT LogSwitch(
            ICorDebugAppDomain pAppDomain,
            ICorDebugThread pThread,
            LONG lLevel,
            ULONG ulReason,
            [MarshalAs(UnmanagedType.LPWStr)] string pLogSwitchName,
            [MarshalAs(UnmanagedType.LPWStr)] string pParentName);

        /// <summary>
        /// <para></para>
        /// <para>     * CreateAppDomain is called when an app domain is created.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CreateAppDomain(
            ICorDebugProcess pProcess,
            ICorDebugAppDomain pAppDomain);

        /// <summary>
        /// <para></para>
        /// <para>     * ExitAppDomain is called when an app domain exits.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT ExitAppDomain(
            ICorDebugProcess pProcess,
            ICorDebugAppDomain pAppDomain);

        /// <summary>
        /// <para></para>
        /// <para>     * LoadAssembly is called when a Common Language Runtime assembly is successfully</para>
        /// <para>     * loaded.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT LoadAssembly(
            ICorDebugAppDomain pAppDomain,
            ICorDebugAssembly pAssembly);

        /// <summary>
        /// <para></para>
        /// <para>     * UnloadAssembly is called when a Common Language Runtime assembly is unloaded. The assembly</para>
        /// <para>     * should not be used after this point.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT UnloadAssembly(
            ICorDebugAppDomain pAppDomain,
            ICorDebugAssembly pAssembly);

        /// <summary>
        /// <para></para>
        /// <para>     * ControlCTrap is called if a CTRL-C is trapped in the process being</para>
        /// <para>     * debugged. All appdomains within the process are stopped for</para>
        /// <para>     * this callback.</para>
        /// <para>     * Return values:</para>
        /// <para>     *      S_OK    : Debugger will handle the ControlC Trap</para>
        /// <para>     *      S_FALSE : Debugger won't handle the ControlC Trap</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT ControlCTrap(
            ICorDebugProcess pProcess);

        /// <summary>
        /// <para></para>
        /// <para>     * NameChange() is called if either an AppDomain's or</para>
        /// <para>     * Thread's name changes.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT NameChange(
            ICorDebugAppDomain pAppDomain,
            ICorDebugThread pThread);

        /// <summary>
        /// <para></para>
        /// <para>     * UpdateModuleSymbols is called when PDB debug symbols are available for an</para>
        /// <para>     * in-memory module. This is a debugger's chance to load the symbols</para>
        /// <para>     * (using ISymUnmanagedBinder::GetReaderForStream), and bind source-level</para>
        /// <para>     * breakpoints for the module.</para>
        /// <para>     *</para>
        /// <para>     * This callback is no longer dispatched for dynamic modules.  Instead,</para>
        /// <para>     * debuggers should call ICorDebugModule3::CreateReaderForInMemorySymbols</para>
        /// <para>     * to obtain a symbol reader for a dynamic module.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT UpdateModuleSymbols(
            ICorDebugAppDomain pAppDomain,
            ICorDebugModule pModule,
            IStream pSymbolStream);

        /// <summary>
        /// <para></para>
        /// <para>     * DEPRECATED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EditAndContinueRemap(
            ICorDebugAppDomain pAppDomain,
            ICorDebugThread pThread,
            ICorDebugFunction pFunction,
            BOOL fAccurate);

        /// <summary>
        /// <para></para>
        /// <para>     * BreakpointSetError is called if the CLR was unable to accuratley bind a breakpoint that</para>
        /// <para>     * was set before a function was JIT compiled. The given breakpoint will never be hit. The</para>
        /// <para>     * debugger should deactivate it and rebind it appropiatley.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT BreakpointSetError(
            ICorDebugAppDomain pAppDomain,
            ICorDebugThread pThread,
            ICorDebugBreakpoint pBreakpoint,
            DWORD dwError);


    }
    [ComImport]
    [Guid("264EA0FC-2591-49AA-868E-835E6515323F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugManagedCallback3 {
        /// <summary>
        /// <para> Callback indicating an enabled custom debugger notification has been</para>
        /// <para>     * raised. pThread points to the thread that issued the notification.</para>
        /// <para>     * A subsequent call to GetCurrentCustomDebuggerNotification will retrieve the object that was passed to</para>
        /// <para>     * System.Diagnostics.Debugger.CustomNotification, whose type will be one</para>
        /// <para>     * that has been enabled via SetEnableCustomNotification.</para>
        /// <para>     * Note that this will return non-null if and only if we are currently inside a CustomNotification</para>
        /// <para>     * callback.</para>
        /// <para>     * The debugger can read type-specific parameters from fields of the data</para>
        /// <para>     * object, and store responses into fields.</para>
        /// <para>     * ICorDebug imposes no policy on the types of notifications or their</para>
        /// <para>     * contents, and their semantics are strictly a contract between</para>
        /// <para>     * debuggers and applications/frameworks.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CustomNotification(
            ICorDebugThread pThread,
            ICorDebugAppDomain pAppDomain);


    }
    [ComImport]
    [Guid("322911AE-16A5-49BA-84A3-ED69678138A3")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugManagedCallback4 {
        [PreserveSig]
        HRESULT BeforeGarbageCollection(
            ICorDebugProcess pProcess);

        [PreserveSig]
        HRESULT AfterGarbageCollection(
            ICorDebugProcess pProcess);

        [PreserveSig]
        HRESULT DataBreakpoint(
            ICorDebugProcess pProcess,
            ICorDebugThread pThread,
            IntPtr pContext,
            ULONG32 contextSize);


    }
    /// <summary>
    /// <para></para>
    /// <para>  * ICorDebugManagedCallback2 is a logical extension to ICorDebugManagedCallback.</para>
    /// <para>  * This handles new debug events introduced in V2.0. A debugger's callback object</para>
    /// <para>  * to ICorDebug::SetManagedHandler must implement this interface if it is debugging v2.0 apps.</para>
    /// <para>  </para>
    /// </summary>
    [ComImport]
    [Guid("250E5EEA-DB5C-4C76-B6F3-8C46F12E3203")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugManagedCallback2 {
        /// <summary>
        /// <para></para>
        /// <para>     * FunctionRemapOpportunity is fired whenever execution reaches a sequence point in an older version</para>
        /// <para>     * of an edited function. This event gives the debugger an opportunity to remap the IP to its proper</para>
        /// <para>     * place in the new version by calling ICorDebugILFrame2::RemapFunction. If the debugger does not call</para>
        /// <para>     * RemapFunction before calling Continue, the runtime will continue executing the old code and will</para>
        /// <para>     * fire another FunctionRemapOpportunity callback at the next sequence point</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT FunctionRemapOpportunity(
            ICorDebugAppDomain pAppDomain,
            ICorDebugThread pThread,
            ICorDebugFunction pOldFunction,
            ICorDebugFunction pNewFunction,
            ULONG32 oldILOffset);

        /// <summary>
        /// <para></para>
        /// <para>     * CreateConnection is called when a new connection is created.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CreateConnection(
            ICorDebugProcess pProcess,
            CONNID dwConnectionId,
            [MarshalAs(UnmanagedType.LPWStr)] string pConnName);

        /// <summary>
        /// <para></para>
        /// <para>     * ChangeConnection is called when a connection's set of tasks changes.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT ChangeConnection(
            ICorDebugProcess pProcess,
            CONNID dwConnectionId);

        /// <summary>
        /// <para></para>
        /// <para>     * DestroyConnection is called when a connection is ended.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT DestroyConnection(
            ICorDebugProcess pProcess,
            CONNID dwConnectionId);

        /// <summary>
        /// <para></para>
        /// <para>     * Exception is called at various points during the search phase of the</para>
        /// <para>     * exception-handling process.  The exception being processed can be</para>
        /// <para>     * retrieved from the ICorDebugThread.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Exception(
            ICorDebugAppDomain pAppDomain,
            ICorDebugThread pThread,
            ICorDebugFrame pFrame,
            ULONG32 nOffset,
            CorDebugExceptionCallbackType dwEventType,
            DWORD dwFlags);

        /// <summary>
        /// <para></para>
        /// <para>     * For non-intercepted exceptions, ExceptionUnwind is called at the beginning of the second pass</para>
        /// <para>     * when we start to unwind the stack.  For intercepted exceptions, ExceptionUnwind is called when</para>
        /// <para>     * the interception is complete, conceptually at the end of the second pass.</para>
        /// <para>     *</para>
        /// <para>     * dwFlags is not currently used.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT ExceptionUnwind(
            ICorDebugAppDomain pAppDomain,
            ICorDebugThread pThread,
            CorDebugExceptionUnwindCallbackType dwEventType,
            DWORD dwFlags);

        /// <summary>
        /// <para></para>
        /// <para>     * FunctionRemapComplete is fired whenever execution has completed switching over to a</para>
        /// <para>     * new version of an edited function (as requested by a call to ICorDebugILFrame2::RemapFunction).</para>
        /// <para>     * At this point (and no sooner) steppers can be added to that new version of the function.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT FunctionRemapComplete(
            ICorDebugAppDomain pAppDomain,
            ICorDebugThread pThread,
            ICorDebugFunction pFunction);

        [PreserveSig]
        HRESULT MDANotification(
            ICorDebugController pController,
            ICorDebugThread pThread,
            ICorDebugMDA pMDA);


    }
    [ComImport]
    [Guid("5263E909-8CB5-11d3-BD2F-0000F80849BD")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugUnmanagedCallback {
        /// <summary>
        /// <para></para>
        /// <para>     * DebugEvent is called when a DEBUG_EVENT is received which is</para>
        /// <para>     * not directly related to the Common Language Runtime.</para>
        /// <para>     *</para>
        /// <para>     * DO NOT USE any parts of the debugging API from the Win32 Event</para>
        /// <para>     * Thread. Only ICorDebugController::Continue() can be called on</para>
        /// <para>     * the Win32 Event Thread, and only when continuing from an out-of-band</para>
        /// <para>     * event.</para>
        /// <para>     *</para>
        /// <para>     * This callback is an exception to the rules about callbacks.</para>
        /// <para>     * When this callback is called, the process will be in the "raw"</para>
        /// <para>     * OS debug stopped state. The process will not be synchronized.</para>
        /// <para>     * The process will automatically enter the synchronized state when</para>
        /// <para>     * necessary to satisfy certain requests for information about</para>
        /// <para>     * managed code. (Note that this may result in other nested</para>
        /// <para>     * DebugEvent callbacks.)</para>
        /// <para>     *</para>
        /// <para>     * Call ClearCurrentException on the process to ignore an</para>
        /// <para>     * exception event before continuing the process. (Causes</para>
        /// <para>     * DBG_CONTINUE to be sent on continue rather than</para>
        /// <para>     * DBG_EXCEPTION_NOT_HANDLED)</para>
        /// <para>     * Out-of-band Breakpoint and single-step exceptions are automatically cleared.</para>
        /// <para>     *</para>
        /// <para>     * fOutOfBand will be FALSE if the debugging services support</para>
        /// <para>     * interaction with the process's managed state while the process</para>
        /// <para>     * is stopped due to this event. fOutOfBand will be TRUE if</para>
        /// <para>     * interaction with the process's managed state is impossible until</para>
        /// <para>     * the unmanaged event is continued from.</para>
        /// <para>     *</para>
        /// <para>     * Out-Of-Band events can come at anytime; even when there debuggee appears stopped</para>
        /// <para>     * and even when there's already an outstanding inband event.</para>
        /// <para>     *</para>
        /// <para>     * In v2.0, it is strongly recommended that the debugger just immediately</para>
        /// <para>     * continues OOB breakpoint events. The debugger should be using the ICorDebugProcess2</para>
        /// <para>     * SetUnmanagedBreakpoint and ClearUnmanagedBreakpoint APIs to add/remove breakpoints.</para>
        /// <para>     * Those APIs will already skip over any OOB breakpoints automatically. Thus the only</para>
        /// <para>     * oob breakpoints that get dispatched should be raw breakpoints already in the</para>
        /// <para>     * instruction stream (eg, like a call to kernel32!DebugBreak). In these cases,</para>
        /// <para>     * just continuing past the breakpoint is the correct thing to do. Do not try to use</para>
        /// <para>     * any other portion of the API like ClearCurrentException or Get/SetThreadContext.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT DebugEvent(
            LPDEBUG_EVENT pDebugEvent,
            BOOL fOutOfBand);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebug represents an event processing loop for a debugger process.</para>
    /// <para> *</para>
    /// <para> * The debugger must wait for the ExitProcess callback from all</para>
    /// <para> * processes being debugged before releasing this interface.</para>
    /// <para> *</para>
    /// <para> * The ICorDebug object is the initial object to control all further managed debugging.</para>
    /// <para> * In v1.0 + v1.1, this object was a CoClass created from COM.</para>
    /// <para> * In v2.0, this object is no longer a CoClass and must be created from the function:</para>
    /// <para> *      CreateDebuggingInterfaceFromVersion(</para>
    /// <para> *          int iDebuggerVersion, // <--- CorDebugVersion_2_0 if Debugger is V2.0</para>
    /// <para> *          LPCWSTR szDebuggeeVersion, // <--- version string of debuggee. Eg, "v1.1.4322"</para>
    /// <para> *          IUnknown ** ppCordb</para>
    /// <para> *      )</para>
    /// <para> * declared in mscoree.idl.</para>
    /// <para> * This new creation function is more version-aware. It allows clients to get a</para>
    /// <para> * specific implementation (as specified by szDebuggeeVersion) of ICorDebug, which</para>
    /// <para> * also emulates a specific version of the debugging API (as specified by iDebuggerVersion).</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("3d6f5f61-7538-11d3-8d5b-00104b35e7ef")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebug {
        /// <summary>
        /// <para></para>
        /// <para>     * The debugger calls this method at creation time to initialize the debugging</para>
        /// <para>     * services, and  must be called at creation time before any other method on</para>
        /// <para>     * ICorDebug is called.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Initialize(
            );

        /// <summary>
        /// <para></para>
        /// <para>     * Terminate must be called when the ICorDebug is no longer needed.</para>
        /// <para>     *</para>
        /// <para>     * NOTE: Terminate should not be called until an ExitProcess callback has</para>
        /// <para>     * been received for all processes being debugged.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Terminate(
            );

        /// <summary>
        /// <para></para>
        /// <para>     * SetManagedHandler should be called at creation time to specify the</para>
        /// <para>     * event handler object for managed events.</para>
        /// <para>     *</para>
        /// <para>     * Returns:</para>
        /// <para>     * S_OK on success.</para>
        /// <para>     * E_NOINTERFACE - if pCallback does not implement sufficient interfaces</para>
        /// <para>     *     to receive debug events for the version of the API it requested.</para>
        /// <para>     *     Eg, if debugging a V2.0 app, pCallback must implement ICorDebugManagedCallback2.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetManagedHandler(
            ICorDebugManagedCallback pCallback);

        /// <summary>
        /// <para></para>
        /// <para>     * SetUnmanagedHandler should be called at creation time to specify the</para>
        /// <para>     * event handler object for unmanaged events.</para>
        /// <para>     *</para>
        /// <para>     * This should be set after Initialize and before any calls to CreateProcess or DebugActiveProcess.</para>
        /// <para>     *</para>
        /// <para>     * However, for legacy purposes, it is not absolutely required to set this until</para>
        /// <para>     * before the first native debug event is fired. Specifically, if CreateProcess has the</para>
        /// <para>     * CREATE_SUSPENDED flag, native debug events will not be dispatched until the main thread</para>
        /// <para>     * is resumed.</para>
        /// <para>     * DebugActiveProcess will dispatch native debug events immediately, and so the unmanaged callback</para>
        /// <para>     * must be set before DebugActiveProcess is called.</para>
        /// <para>     *</para>
        /// <para>     * Returns:</para>
        /// <para>     *    S_OK if callback pointer is successfully updated.</para>
        /// <para>     *    failure on any failure.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetUnmanagedHandler(
            ICorDebugUnmanagedCallback pCallback);

        /// <summary>
        /// <para></para>
        /// <para>     * CreateProcess launches a process under the control of the debugger</para>
        /// <para>     * All parameters are the same as the win32 CreateProcess call.</para>
        /// <para>     *</para>
        /// <para>     * To enable unmanaged (mixed-mode) debugging, pass</para>
        /// <para>     * DEBUG_PROCESS | DEBUG_ONLY_THIS_PROCESS to dwCreationFlags. DEBUG_PROCESS</para>
        /// <para>     * alone is not supported. If only managed debugging is desired, do not set</para>
        /// <para>     * these flags.</para>
        /// <para>     *</para>
        /// <para>     * The debugger and debuggee share a single console, then it's possible for</para>
        /// <para>     * the debuggee to hold "console locks" and then get stopped at a debug event.</para>
        /// <para>     * The debugger will then block trying to use the console. This is only an issue</para>
        /// <para>     * when interop debugging and if debugger + debuggee share the console.</para>
        /// <para>     * It is recommended to use the CREATE_NEW_CONSOLE flag to avoid this problem.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CreateProcess(
            [MarshalAs(UnmanagedType.LPWStr)] string lpApplicationName,
            [MarshalAs(UnmanagedType.LPWStr)] string lpCommandLine,
            ref SECURITY_ATTRIBUTES lpProcessAttributes,
            ref SECURITY_ATTRIBUTES lpThreadAttributes,
            BOOL bInheritHandles,
            DWORD dwCreationFlags,
            PVOID lpEnvironment,
            [MarshalAs(UnmanagedType.LPWStr)] string lpCurrentDirectory,
            ref STARTUPINFO lpStartupInfo,
            out PROCESS_INFORMATION lpProcessInformation,
            CorDebugCreateProcessFlags debuggingFlags,
            [Out] out IntPtr ppProcess);

        /// <summary>
        /// <para></para>
        /// <para>     * DebugActiveProcess is used to attach to an existing process.</para>
        /// <para>     *</para>
        /// <para>     * If win32Attach is TRUE, then the debugger becomes the Win32</para>
        /// <para>     * debugger for the process and will begin dispatching the</para>
        /// <para>     * unmanaged callbacks.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT DebugActiveProcess(
            DWORD id,
            BOOL win32Attach,
            [Out] out IntPtr ppProcess);

        /// <summary>
        /// <para></para>
        /// <para>     * EnumerateProcesses returns an enum of processes being debugged.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EnumerateProcesses(
            [Out] out IntPtr ppProcess);

        /// <summary>
        /// <para></para>
        /// <para>     * GetProcess returns the ICorDebugProcess with the given OS Id.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetProcess(
            DWORD dwProcessId,
            [Out] out IntPtr ppProcess);

        /// <summary>
        /// <para></para>
        /// <para>     * CanLaunchOrAttach returns S_OK if the debugging services believe that</para>
        /// <para>     * launching a new process or attaching to the given process is possible</para>
        /// <para>     * given what it knows about the current machine and runtime configuration.</para>
        /// <para>     *</para>
        /// <para>     * If you plan to launch with win32 debugging enabled, or to attach with</para>
        /// <para>     * win32 debugging enabled then pass in TRUE for win32DebuggineEnabled.</para>
        /// <para>     * The answer may be different if this option will be used.</para>
        /// <para>     *</para>
        /// <para>     * Note: the rest of the API will not stop you from launching or attaching</para>
        /// <para>     * to a process anyway. This function is purely informational.</para>
        /// <para>     *</para>
        /// <para>     * Possible HRESULTs: S_OK, CORDBG_E_DEBUGGING_NOT_POSSIBLE,</para>
        /// <para>     * CORDBG_E_KERNEL_DEBUGGER_PRESENT, CORDBG_E_KERNEL_DEBUGGER_ENABLED</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CanLaunchOrAttach(
            DWORD dwProcessId,
            BOOL win32DebuggingEnabled);


    }
    /// <summary>
    /// <para></para>
    /// <para> * A debugger can implement this interface and pass it to ICorDebugRemote to specify the host name of the</para>
    /// <para> * target machine in Mac remote debugging scenarios.  This is only supported on Silverlight.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("C3ED8383-5A49-4cf5-B4B7-01864D9E582D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugRemoteTarget {
        /// <summary>
        /// <para></para>
        /// <para>     * Return the host name of the target machine.  The host name can either be a fully qualified domain name or</para>
        /// <para>     * an IPv4 address.  If cchHostName is 0 and szHostName is NULL, this function just returns the number of</para>
        /// <para>     * characters including the NULL character in the host name.</para>
        /// <para>     *</para>
        /// <para>     * cchHostName is the number of characters in the buffer szHostName.  If this is 0, then szHostName must</para>
        /// <para>     * be NULL.  If it is not 0, then szHostName must be non-NULL.</para>
        /// <para>     *</para>
        /// <para>     * pcchHostName returns the number of characters including the NULL character in the host name.  This can</para>
        /// <para>     * be NULL.</para>
        /// <para>     *</para>
        /// <para>     * szHostName is the buffer for returning the host name.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetHostName(
            ULONG32 cchHostName,
            out ULONG32 pcchHostName,
            [Out] WCHAR[] szHostName);


    }
    /// <summary>
    /// <para></para>
    /// <para> * A debugger can QI for this interface from an ICorDebug interface in order to specify a target machine in</para>
    /// <para> * Mac remote debugging scenarios.  This is only supported on Silverlight.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("D5EBB8E2-7BBE-4c1d-98A6-A3C04CBDEF64")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugRemote {
        [PreserveSig]
        HRESULT CreateProcessEx(
            ICorDebugRemoteTarget pRemoteTarget,
            [MarshalAs(UnmanagedType.LPWStr)] string lpApplicationName,
            [MarshalAs(UnmanagedType.LPWStr)] string lpCommandLine,
            ref SECURITY_ATTRIBUTES lpProcessAttributes,
            ref SECURITY_ATTRIBUTES lpThreadAttributes,
            BOOL bInheritHandles,
            DWORD dwCreationFlags,
            PVOID lpEnvironment,
            [MarshalAs(UnmanagedType.LPWStr)] string lpCurrentDirectory,
            ref STARTUPINFO lpStartupInfo,
            out PROCESS_INFORMATION lpProcessInformation,
            CorDebugCreateProcessFlags debuggingFlags,
            [Out] out IntPtr ppProcess);

        [PreserveSig]
        HRESULT DebugActiveProcessEx(
            ICorDebugRemoteTarget pRemoteTarget,
            DWORD dwProcessId,
            BOOL fWin32Attach,
            [Out] out IntPtr ppProcess);


    }
    /// <summary>
    /// <para></para>
    /// <para> * Sets the maximum version of the runtime supported by the debugger using this</para>
    /// <para> * object.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("ECCCCF2E-B286-4b3e-A983-860A8793D105")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebug2 {

    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugController represents a scope at which program execution context</para>
    /// <para> * can be controlled.  It represents either a process or an app domain.</para>
    /// <para> *</para>
    /// <para> * If this is the controller of a process, this controller affects all</para>
    /// <para> * threads in the process.  Otherwise it just affects the threads of</para>
    /// <para> * a particular app domain</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("3d6f5f62-7538-11d3-8d5b-00104b35e7ef")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugController {
        /// <summary>
        /// <para></para>
        /// <para>     * Stop performs a cooperative stop on all threads running managed</para>
        /// <para>     * code in the process. When managed-only debugging, unmanaged threads may continue</para>
        /// <para>     * to run (but will be blocked when trying to call managed code). When-interop debugging,</para>
        /// <para>     * unmanaged threads will also be stopped.</para>
        /// <para>     * The timeout value is currently ignored and treated as INFINTE (-1).</para>
        /// <para>     * If the cooperative stop fails due to a deadlock, all threads are suspended (and E_TIMEOUT is returned)</para>
        /// <para>     *</para>
        /// <para>     * NOTE: This function is the one function in the debugging API</para>
        /// <para>     * that is synchronous. When Stop returns with S_OK, the process</para>
        /// <para>     * is stopped. (No callback will be given to notify of the stop.)</para>
        /// <para>     * The debugger must call Continue when it wishes to allow</para>
        /// <para>     * the process to resume running.</para>
        /// <para>     *</para>
        /// <para>     * The debugger maintains a "stop-counter". When the counter goes to zero, the</para>
        /// <para>     * Controller is resumed. Each call to Stop() or each dispatched callback will increment</para>
        /// <para>     * the counter. Each call to continue will decrement the counter.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Stop(
            DWORD dwTimeoutIgnored);

        /// <summary>
        /// <para></para>
        /// <para>     * Continue continues the process after a call to Stop.</para>
        /// <para>     *</para>
        /// <para>     * Continue continues the process. fIsOutOfBand is set to TRUE</para>
        /// <para>     * if continuing from an unmanaged event that was sent with the</para>
        /// <para>     * fOutOfBand flag in the unmanaged callback and it is set to</para>
        /// <para>     * FALSE if continuing from a managed event or a normal</para>
        /// <para>     * unmanaged event.</para>
        /// <para>     *</para>
        /// <para>     * When doing mixed-mode debugging, Continue cannot be called on</para>
        /// <para>     * the Win32 Event Thread unless it is continuing from an</para>
        /// <para>     * out-of-band event.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Continue(
            BOOL fIsOutOfBand);

        /// <summary>
        /// <para></para>
        /// <para>     * IsRunning returns TRUE if the threads in the process are running freely.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT IsRunning(
            out BOOL pbRunning);

        /// <summary>
        /// <para></para>
        /// <para>     * HasQueuedCallbacks returns TRUE if there are currently managed</para>
        /// <para>     * callbacks which are queued up for the given thread.  These</para>
        /// <para>     * callbacks will be dispatched one at a time, each time Continue</para>
        /// <para>     * is called.</para>
        /// <para>     *</para>
        /// <para>     * The debugger can check this flag if it wishes to report multiple</para>
        /// <para>     * debugging events which occur simultaneously.</para>
        /// <para>     *</para>
        /// <para>     * If NULL is given for the pThread parameter, HasQueuedCallbacks</para>
        /// <para>     * will return TRUE if there are currently managed callbacks</para>
        /// <para>     * queued for any thread.</para>
        /// <para>     *</para>
        /// <para>     * Note that once debug events have been queued, they've already occurred,</para>
        /// <para>     * and so the debugger must drain the entire queue to be sure of the state</para>
        /// <para>     * of the debuggee. For example, if the queue contains 2 debug events on thread X,</para>
        /// <para>     * and the debugger suspends thread X after the 1st debug event and then calls continue,</para>
        /// <para>     * the 2nd debug event for thread X will still be dispatched even though the thread</para>
        /// <para>     * is suspended.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT HasQueuedCallbacks(
            ICorDebugThread pThread,
            out BOOL pbQueued);

        /// <summary>
        /// <para></para>
        /// <para>     * EnumerateThreads returns an enum of all managed threads active in the process.</para>
        /// <para>     * A thread is considered Managed threads after the CreateThread callback has been</para>
        /// <para>     * dispatched and before the ExitThread callback has been dispatched.</para>
        /// <para>     * A managed thread may not necessarily have any managed frames on its stack.</para>
        /// <para>     *</para>
        /// <para>     * Threads can be enumerated even before the CreateProcess callback. The enumeration</para>
        /// <para>     * will naturally be empty.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EnumerateThreads(
            [Out] out IntPtr ppThreads);

        /// <summary>
        /// <para></para>
        /// <para>     * SetAllThreadsDebugState sets the current debug state of each thread.</para>
        /// <para>     * See ICorDebugThread::SetDebugState for details.</para>
        /// <para>     *</para>
        /// <para>     * The pExceptThisThread parameter allows you to specify one</para>
        /// <para>     * thread which is exempted from the debug state change. Pass NULL</para>
        /// <para>     * if you want to affect all threads.</para>
        /// <para>     *</para>
        /// <para>     * This may affect threads not visible via EnumerateThreads, so threads suspended</para>
        /// <para>     * via this API will need to be resumed via this API too.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetAllThreadsDebugState(
            CorDebugThreadState state,
            ICorDebugThread pExceptThisThread);

        /// <summary>
        /// <para></para>
        /// <para>     * Detach detaches the debugger from the process.  The process</para>
        /// <para>     * continues execution normally. The ICorDebugProcess object is</para>
        /// <para>     * no longer valid and no further callbacks will occur.  This is</para>
        /// <para>     * not implemented for AppDomains (detaching is process-wide).</para>
        /// <para>     *</para>
        /// <para>     * Note that currently if unmanaged debugging is enabled this call will</para>
        /// <para>     * fail due to OS limitations.</para>
        /// <para>     *</para>
        /// <para>     * Returns S_OK on success.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Detach(
            );

        /// <summary>
        /// <para></para>
        /// <para>     * Terminate terminates the process (with extreme prejudice, I might add).</para>
        /// <para>     *</para>
        /// <para>     * NOTE: If the process or appdomain is stopped when Terminate is called,</para>
        /// <para>     * the process or appdomain should be continued using Continue so that the</para>
        /// <para>     * ExitProcess or ExitAppDomain callback is received.</para>
        /// <para>     *</para>
        /// <para>     * NOTE: This method is not implemented by an appdomain.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Terminate(
            UINT exitCode);

        /// <summary>
        /// <para></para>
        /// <para>     * DEPRECATED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CanCommitChanges(
            ULONG cSnapshots,
            out ICorDebugEditAndContinueSnapshot[] pSnapshots,
            [Out] out IntPtr pError);

        /// <summary>
        /// <para></para>
        /// <para>     * DEPRECATED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CommitChanges(
            ULONG cSnapshots,
            out ICorDebugEditAndContinueSnapshot[] pSnapshots,
            [Out] out IntPtr pError);


    }
    [ComImport]
    [Guid("3d6f5f63-7538-11d3-8d5b-00104b35e7ef")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugAppDomain : ICorDebugController {
        /// <summary>
        /// <para></para>
        /// <para>     * GetProcess returns the process containing the app domain</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetProcess(
            [Out] out IntPtr ppProcess);

        /// <summary>
        /// <para></para>
        /// <para>     * EnumerateAssemblies enumerates all assemblies in the app domain</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EnumerateAssemblies(
            [Out] out IntPtr ppAssemblies);

        /// <summary>
        /// <para></para>
        /// <para>     * GetModuleFromMetaDataInterface returns the ICorDebugModule with</para>
        /// <para>     * the given metadata interface.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetModuleFromMetaDataInterface(
            IntPtr pIMetaData,
            [Out] out IntPtr ppModule);

        /// <summary>
        /// <para></para>
        /// <para>     * EnumerateBreakpoints returns an enum (ICorDebugBreakpointEnum) of all active</para>
        /// <para>     * breakpoints in the app domain.  This includes all types of breakpoints :</para>
        /// <para>     * function breakpoints, data breakpoints, etc.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EnumerateBreakpoints(
            [Out] out IntPtr ppBreakpoints);

        /// <summary>
        /// <para></para>
        /// <para>     * EnumerateSteppers returns an enum of all active steppers in the app domain.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EnumerateSteppers(
            [Out] out IntPtr ppSteppers);

        /// <summary>
        /// <para></para>
        /// <para>     * DEPRECATED.  Always returns TRUE in V3 (attaching is process-wide).</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT IsAttached(
            out BOOL pbAttached);

        /// <summary>
        /// <para></para>
        /// <para>     * GetName returns the name of the app domain.</para>
        /// <para>     *</para>
        /// <para>     * Usage pattern:</para>
        /// <para>     * *pcchName is always set to the length of pInputString (including NULL) in characters. This lets</para>
        /// <para>     *   callers know the full size of buffer they'd need to allocate to get the full string.</para>
        /// <para>     *</para>
        /// <para>     * if (cchName == 0) then we're in "query" mode:</para>
        /// <para>     *     This fails if szName is non-null or pcchName is null</para>
        /// <para>     *     Else this function will set pcchName to let the caller know how large of a buffer to allocate</para>
        /// <para>     *     and return S_OK.</para>
        /// <para>     *</para>
        /// <para>     * if (cchName != 0) then</para>
        /// <para>     *     This fails if szName is null.</para>
        /// <para>     *     Else this copies as much as can fit into szName (it will always null terminate szName) and returns S_OK.</para>
        /// <para>     *     pcchName can be null. If it's non-null, we set it.</para>
        /// <para>     *</para>
        /// <para>     * The expected usage pattern is that a client will call once to get the size of a buffer needed for the name,</para>
        /// <para>     *  allocate the buffer, and then call a 2nd time to fill in the buffer.</para>
        /// <para>     *</para>
        /// <para>     * The rest of the GetName() functions have the same semantics for the parameters unless otherwise noted.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetName(
            ULONG32 cchName,
            out ULONG32 pcchName,
            [Out] WCHAR[] szName);

        /// <summary>
        /// <para></para>
        /// <para>     * GetObject returns a reference to the System.AppDomain object which represents this AppDomain</para>
        /// <para>     * from within the runtime.</para>
        /// <para>     *</para>
        /// <para>     * Note: this object is lazily initialized within the runtime and may return NULL if the object</para>
        /// <para>     *       does not yet exist. This case will return S_FALSE and is not considered a failure.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetObject(
            [Out] out IntPtr ppObject);

        /// <summary>
        /// <para></para>
        /// <para>     * DEPRECATED.  This does nothing in V3.  Attaching is process-wide.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Attach(
            );

        /// <summary>
        /// <para></para>
        /// <para>     * Get the ID of this app domain. The ID will be unique within the</para>
        /// <para>     * containing process.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetID(
            out ULONG32 pId);


    }
    [ComImport]
    [Guid("096E81D5-ECDA-4202-83F5-C65980A9EF75")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugAppDomain2 {
        /// <summary>
        /// <para></para>
        /// <para>     * GetArrayOrPointerType returns an array, pointer, byref or function pointer type.</para>
        /// <para>     * elementType indicated the kind of type to be created and</para>
        /// <para>     * must be one of ELEMENT_TYPE_PTR, ELEMENT_TYPE_BYREF,</para>
        /// <para>     * ELEMENT_TYPE_ARRAY or ELEMENT_TYPE_SZARRAY.  If used with</para>
        /// <para>     * ELEMENT_TYPE_PTR or ELEMENT_TYPE_BYREF then nRank must be zero.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetArrayOrPointerType(
            CorElementType elementType,
            ULONG32 nRank,
            ICorDebugType pTypeArg,
            [Out] out IntPtr ppType);

        /// <summary>
        /// <para></para>
        /// <para>     * GetFunctionPointerType returns a function pointer type.</para>
        /// <para>     * This corresponds to ELEMENT_TYPE_FNPTR.  The first type in the type arguments</para>
        /// <para>     * must be the return type and the remainder the argument types.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetFunctionPointerType(
            ULONG32 nTypeArgs,
            out ICorDebugType[] ppTypeArgs,
            [Out] out IntPtr ppType);


    }
    [ComImport]
    [Guid("6164D242-1015-4BD6-8CBE-D0DBD4B8275A")]
    public interface ICorDebugGuidToTypeEnum : ICorDebugEnum {
        /// <summary>
        /// <para></para>
        /// <para>     * Gets the next "celt" number of IID / Type pairs from the app domain cache.</para>
        /// <para>     * The actual number of frames retrieved is returned in "pceltFetched".</para>
        /// <para>     * Returns S_FALSE if the actual number of pairs retrieved is smaller</para>
        /// <para>     * than the number of pairs requested.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Next(
            ULONG celt,
            [Out] CorDebugGuidToTypeMapping[] values,
            out ULONG pceltFetched);


    }
    [ComImport]
    [Guid("8CB96A16-B588-42E2-B71C-DD849FC2ECCC")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugAppDomain3 {
        /// <summary>
        /// <para></para>
        /// <para>     * Returns an enumeration of types corresponding to the IIDs passed in</para>
        /// <para>     * guidsToResolve. The enumeration will have the same cReqTypes elements</para>
        /// <para>     * with NULL values corresponding to unknown IIDs.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetCachedWinRTTypesForIIDs(
            ULONG32 cReqTypes,
            IntPtr iidsToResolve,
            [Out] out IntPtr ppTypesEnum);

        /// <summary>
        /// <para></para>
        /// <para>     * Returns an enumeration of IID / Type pairs. This is the exhaustive</para>
        /// <para>     * list of pairs as they were cached in the current app domain.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetCachedWinRTTypes(
            [Out] out IntPtr ppGuidToTypeEnum);


    }
    [ComImport]
    [Guid("FB99CC40-83BE-4724-AB3B-768E796EBAC2")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugAppDomain4 {
        /// <summary>
        /// <para></para>
        /// <para>     * gives back the managed object for a given CCW pointer</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetObjectForCCW(
            CORDB_ADDRESS ccwPointer,
            [Out] out IntPtr ppManagedObject);


    }
    /// <summary>
    /// <para> ------------------------------------------------------------------------- *</para>
    /// <para> * Assembly interface</para>
    /// <para> * An ICorDebugAssembly instance corresponds to a managed assembly loaded</para>
    /// <para> * into a specific AppDomain in the CLR.  For assemblies shared between multiple</para>
    /// <para> * AppDomains (eg. CoreLib), there will be a separate ICorDebugAssembly instance</para>
    /// <para> * per AppDomain in which it is used.</para>
    /// <para> * ------------------------------------------------------------------------- </para>
    /// </summary>
    [ComImport]
    [Guid("df59507c-d47a-459e-bce2-6427eac8fd06")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugAssembly {
        /// <summary>
        /// <para></para>
        /// <para>     * GetProcess returns the process containing the assembly</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetProcess(
            [Out] out IntPtr ppProcess);

        /// <summary>
        /// <para></para>
        /// <para>     * GetAppDomain returns the app domain containing the assembly.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetAppDomain(
            [Out] out IntPtr ppAppDomain);

        /// <summary>
        /// <para></para>
        /// <para>     * EnumerateModules enumerates all modules in the assembly</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EnumerateModules(
            [Out] out IntPtr ppModules);

        /// <summary>
        /// <para></para>
        /// <para>     * NOT YET IMPLEMENTED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetCodeBase(
            ULONG32 cchName,
            out ULONG32 pcchName,
            [Out] WCHAR[] szName);

        /// <summary>
        /// <para></para>
        /// <para>     * GetName returns the full path and filename of the assembly.</para>
        /// <para>     * If the assembly has no filename (i.e. it is in-memory only),</para>
        /// <para>     * S_FALSE is returned, and a fabricated string is stored into szName.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetName(
            ULONG32 cchName,
            out ULONG32 pcchName,
            [Out] WCHAR[] szName);


    }
    [ComImport]
    [Guid("426d1f9e-6dd4-44c8-aec7-26cdbaf4e398")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugAssembly2 {
        /// <summary>
        /// <para></para>
        /// <para>     * IsFullyTrusted sets a flag indicating whether the assembly has</para>
        /// <para>     * been granted full trust by the runtime security system.</para>
        /// <para>     * This may return CORDBG_E_NOTREADY if the security policy for</para>
        /// <para>     * the assembly has not yet been resolved (eg. no code in the</para>
        /// <para>     * assembly has been run yet).</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT IsFullyTrusted(
            out BOOL pbFullyTrusted);


    }
    [ComImport]
    [Guid("76361AB2-8C86-4FE9-96F2-F73D8843570A")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugAssembly3 {
        /// <summary>
        /// <para></para>
        /// <para>     * If this assembly has been merged with others inside a single container assembly,</para>
        /// <para>     * this gives back the container. Otherwise *ppAssembly = NULL and the result is S_FALSE.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetContainerAssembly(
            ICorDebugAssembly ppAssembly);

        /// <summary>
        /// <para></para>
        /// <para>     * Gets an enumeration for all the assemblies contained within this assembly</para>
        /// <para>     * If the assembly isn't a container, the result is S_FALSE and the enumeration</para>
        /// <para>     * will be empty. Symbols are needed to compute this result; if they aren't</para>
        /// <para>     * present an error will be returned and no enumeration provided.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EnumerateContainedAssemblies(
            ICorDebugAssemblyEnum ppAssemblies);


    }
    [ComImport]
    [Guid("76D7DAB8-D044-11DF-9A15-7E29DFD72085")]
    public interface ICorDebugHeapEnum : ICorDebugEnum {
        /// <summary>
        /// <para></para>
        /// <para>     * Gets the next "celt" number of objects in the enumeration.</para>
        /// <para>     * The actual number of objects retrieved is returned in "pceltFetched".</para>
        /// <para>     * Returns S_FALSE if the actual number of objects retrieved is smaller</para>
        /// <para>     * than the number of objects requested.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Next(
            ULONG celt,
            [Out] COR_HEAPOBJECT[] objects,
            out ULONG pceltFetched);


    }
    [ComImport]
    [Guid("A2FA0F8E-D045-11DF-AC8E-CE2ADFD72085")]
    public interface ICorDebugHeapSegmentEnum : ICorDebugEnum {
        /// <summary>
        /// <para></para>
        /// <para>     * Gets the next "celt" number of objects in the enumeration.</para>
        /// <para>     * The actual number of objects retrieved is returned in "pceltFetched".</para>
        /// <para>     * Returns S_FALSE if the actual number of objects retrieved is smaller</para>
        /// <para>     * than the number of objects requested.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Next(
            ULONG celt,
            [Out] COR_SEGMENT[] segments,
            out ULONG pceltFetched);


    }
    [ComImport]
    [Guid("7F3C24D3-7E1D-4245-AC3A-F72F8859C80C")]
    public interface ICorDebugGCReferenceEnum : ICorDebugEnum {
        [PreserveSig]
        HRESULT Next(
            ULONG celt,
            [Out] COR_GC_REFERENCE[] roots,
            out ULONG pceltFetched);


    }
    [ComImport]
    [Guid("3d6f5f64-7538-11d3-8d5b-00104b35e7ef")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugProcess : ICorDebugController {
        /// <summary>
        /// <para></para>
        /// <para>     * GetID returns the OS ID of the process.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetID(
            out DWORD pdwProcessId);

        /// <summary>
        /// <para></para>
        /// <para>     * GetHandle returns a handle to the process. This handle is owned</para>
        /// <para>     * by the debugging API; the debugger should duplicate it before</para>
        /// <para>     * using it.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetHandle(
            out HPROCESS phProcessHandle);

        /// <summary>
        /// <para></para>
        /// <para>     * GetThread returns the ICorDebugThread with the given OS Id.</para>
        /// <para>     *</para>
        /// <para>     * Note that eventually there will not be a one to one correspondence</para>
        /// <para>     * between OS threads and runtime threads, so this entry point will</para>
        /// <para>     * go away.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetThread(
            DWORD dwThreadId,
            [Out] out IntPtr ppThread);

        /// <summary>
        /// <para></para>
        /// <para>     * NOT YET IMPLEMENTED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EnumerateObjects(
            [Out] out IntPtr ppObjects);

        /// <summary>
        /// <para></para>
        /// <para>     * IsTransitionStub tests whether an address is inside of a transition stub</para>
        /// <para>     * which will cause a transition to managed code.  This can be used by</para>
        /// <para>     * unmanaged stepping code to decide when to return stepping control to</para>
        /// <para>     * the managed stepper.</para>
        /// <para>     *</para>
        /// <para>     * Note that, tentatively, these stubs may also be able to be identified</para>
        /// <para>     * ahead of time by looking at information in the PE file.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT IsTransitionStub(
            CORDB_ADDRESS address,
            out BOOL pbTransitionStub);

        /// <summary>
        /// <para></para>
        /// <para>     * IsOSSuspended returns whether or not the thread has been</para>
        /// <para>     * suspended as part of the debugger logic of stopping the process.</para>
        /// <para>     * (that is, it has had its Win32 suspend count incremented by</para>
        /// <para>     * one.)  The debugger UI may want to take this into account if</para>
        /// <para>     * it shows the user the OS suspend count of the thread.</para>
        /// <para>     *</para>
        /// <para>     * This function only makes sense in the context of</para>
        /// <para>     * unmanaged debugging - during managed debugging threads are not</para>
        /// <para>     * OS suspended. (They are cooperatively suspended.)</para>
        /// <para> </para>
        /// </summary>
        [PreserveSig]
        HRESULT IsOSSuspended(
            DWORD threadID,
            out BOOL pbSuspended);

        /// <summary>
        /// <para></para>
        /// <para>     * GetThreadContext returns the context for the given thread.  The</para>
        /// <para>     * debugger should call this function rather than the Win32</para>
        /// <para>     * GetThreadContext, because the thread may actually be in a "hijacked"</para>
        /// <para>     * state where its context has been temporarily changed.</para>
        /// <para>     *</para>
        /// <para>     * This should only be used on when a thread is in native code. Use ICorDebugRegisterSet</para>
        /// <para>     * for threads in managed code.</para>
        /// <para>     *</para>
        /// <para>     * The data returned is a CONTEXT structure for the current platform.</para>
        /// <para>     * (CONTEXT is typically declared in winnt.h) Just as with a call</para>
        /// <para>     * to Win32's GetThreadContext, the caller should initialize the</para>
        /// <para>     * CONTEXT struct before calling.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetThreadContext(
            DWORD threadID,
            ULONG32 contextSize,
            [Out] BYTE[] context);

        /// <summary>
        /// <para></para>
        /// <para>     * SetThreadContext sets the context for the given thread.  The</para>
        /// <para>     * debugger should call this function rather than the Win32</para>
        /// <para>     * SetThreadContext, because the thread may actually be in a "hijacked"</para>
        /// <para>     * state where its context has been temporarily changed.</para>
        /// <para>     *</para>
        /// <para>     * This should only be used on when a thread is in native code. Use ICorDebugRegisterSet</para>
        /// <para>     * for threads in managed code.</para>
        /// <para>     *</para>
        /// <para>     * This should never be needed to modify the context of a thread during an oob-debug</para>
        /// <para>     * event.</para>
        /// <para>     *</para>
        /// <para>     * The data passed should be a CONTEXT structure for the current platform.</para>
        /// <para>     * (CONTEXT is typically declared in winnt.h)</para>
        /// <para>     *</para>
        /// <para>     * This is a dangerous call which can corrupt the runtime if used</para>
        /// <para>     * improperly.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetThreadContext(
            DWORD threadID,
            ULONG32 contextSize,
            [Out] BYTE[] context);

        /// <summary>
        /// <para></para>
        /// <para>     * ReadMemory reads memory from the process.</para>
        /// <para>     * This is primarily intended to be used by interop-debugging to inspect memory</para>
        /// <para>     * regions used by the unmanaged portion of the debuggee.</para>
        /// <para>     *</para>
        /// <para>     * This can also be used to read IL and native jitted code.</para>
        /// <para>     * Any managed breakpoints will be automatically stripped from the returned buffer.</para>
        /// <para>     * No adjustments will be made for Native breakpoints set by ICorDebugProcess2::SetUnmanagedBreakpoint</para>
        /// <para>     *</para>
        /// <para>     * No caching of process memory is performed.</para>
        /// <para>     * These parameters have the same semantics as kernel32!ReadProcessMemory.</para>
        /// <para>     * The entire range must be read for the function to return success.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT ReadMemory(
            CORDB_ADDRESS address,
            DWORD size,
            [Out] BYTE[] buffer,
            out SIZE_T read);

        /// <summary>
        /// <para></para>
        /// <para>     * WriteMemory writes memory in the process.</para>
        /// <para>     * In v2.0, Native debuggers should *not* use this to inject breakpoints</para>
        /// <para>     * into the instruction stream. Use ICorDebugProcess2::SetUnamangedBreakpoint</para>
        /// <para>     * instead.</para>
        /// <para>     *</para>
        /// <para>     * This is a dangerous call which can corrupt the runtime if used</para>
        /// <para>     * improperly. It is highly recommended that this is only used outside</para>
        /// <para>     * of managed code.</para>
        /// <para>     *</para>
        /// <para>     * These parameters have the same semantics as kernel32!WriteProcessMemory.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT WriteMemory(
            CORDB_ADDRESS address,
            DWORD size,
            [Out] BYTE[] buffer,
            out SIZE_T written);

        /// <summary>
        /// <para></para>
        /// <para>     * ClearCurrentException clears the current unmanaged exception on</para>
        /// <para>     * the given thread. Call this before calling Continue when a</para>
        /// <para>     * thread has reported an unmanaged exception that should be</para>
        /// <para>     * ignored by the debuggee.</para>
        /// <para>     *</para>
        /// <para>     * This will clear both the outstanding IB and OOB events on the given thread.</para>
        /// <para>     * Out-of-band Breakpoint and single-step exceptions are automatically cleared.</para>
        /// <para>     *</para>
        /// <para>     * See ICorDebugThread2::InterceptCurrentException for continuing managed exceptions.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT ClearCurrentException(
            DWORD threadID);

        /// <summary>
        /// <para></para>
        /// <para>     * EnableLogMessages enables/disables sending of log messages to the</para>
        /// <para>     * debugger for logging.</para>
        /// <para>     * This is only valid after the CreateProcess callback.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EnableLogMessages(
            BOOL fOnOff);

        /// <summary>
        /// <para></para>
        /// <para>     * ModifyLogSwitch modifies the specified switch's severity level.</para>
        /// <para>     * This is only valid after the CreateProcess callback.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT ModifyLogSwitch(
            [MarshalAs(UnmanagedType.LPWStr)] string pLogSwitchName,
            LONG lLevel);

        /// <summary>
        /// <para></para>
        /// <para>     * EnumerateAppDomains enumerates all app domains in the process.</para>
        /// <para>     * This can be used before the CreateProcess callback.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EnumerateAppDomains(
            [Out] out IntPtr ppAppDomains);

        /// <summary>
        /// <para></para>
        /// <para>     * NOT YET IMPLEMENTED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetObject(
            [Out] out IntPtr ppObject);

        /// <summary>
        /// <para></para>
        /// <para>     * DEPRECATED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT ThreadForFiberCookie(
            DWORD fiberCookie,
            [Out] out IntPtr ppThread);

        /// <summary>
        /// <para></para>
        /// <para>     * Returns the OS thread id of the debugger's internal helper thread.</para>
        /// <para>     * During managed/unmanaged debugging, it is the debugger's</para>
        /// <para>     * responsibility to ensure that the thread with this ID remains running</para>
        /// <para>     * if it hits a breakpoint placed by the debugger. A debugger may also</para>
        /// <para>     * wish to hide this thread from the user.</para>
        /// <para>     *</para>
        /// <para>     * If there is no helper thread in the process yet, then this method</para>
        /// <para>     * will return zero as the thread id.</para>
        /// <para>     *</para>
        /// <para>     * Note: you cannot cache this value. The ID of the helper thread may</para>
        /// <para>     * change over time, so this value must be re-queried at every stopping</para>
        /// <para>     * event.</para>
        /// <para>     *</para>
        /// <para>     * Note: this value will be correct on every unmanaged CreateThread event.</para>
        /// <para>     * This will allow a debugger to determine the TID of the helper thread</para>
        /// <para>     * and hide it from the user. A thread identified as a helper thread during</para>
        /// <para>     * an unmanaged CreateThread event will never run managed user code.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetHelperThreadID(
            out DWORD pThreadID);


    }
    [ComImport]
    [Guid("AD1B3588-0EF0-4744-A496-AA09A9F80371")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugProcess2 {
        /// <summary>
        /// <para></para>
        /// <para>      * Return a ICorDebugThread2 interface given a TASKID</para>
        /// <para>     * Host can set TASKID using ICLRTask::SetTaskIdentifier</para>
        /// <para>      </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetThreadForTaskID(
            TASKID taskid,
            [Out] out IntPtr ppThread);

        /// <summary>
        /// <para></para>
        /// <para>     * Returns the version of the runtime the debugee process is running.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetVersion(
            out COR_VERSION version);

        /// <summary>
        /// <para></para>
        /// <para>     * Set an unmanaged breakpoint at the given native address. If the address is within</para>
        /// <para>     * the runtime, the breakpoint will be ignored.</para>
        /// <para>     * This allows the CLR to avoid dispatching out-of-band breakpoints for breakpoints</para>
        /// <para>     * set by the debugger.</para>
        /// <para>     * buffer[] returns the opcode at the address that is replaced by the breakpoint.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetUnmanagedBreakpoint(
            CORDB_ADDRESS address,
            ULONG32 bufsize,
            [Out] BYTE[] buffer,
            out ULONG32 bufLen);

        /// <summary>
        /// <para></para>
        /// <para>     * Remove a breakpoint set by SetUnmanagedBreakpoint.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT ClearUnmanagedBreakpoint(
            CORDB_ADDRESS address);

        /// <summary>
        /// <para></para>
        /// <para>     * SetDesiredNGENCompilerFlags specifies the set of flags that must be set in a pre-JITted</para>
        /// <para>     * image in order for the runtime to load that image into this app domain. If no such image exists,</para>
        /// <para>     * the runtime will load the IL and JIT instead. The flags set by this function are just used to select the</para>
        /// <para>     * correct pre-JITted image; if no suitable image is found the debugger will still need to use</para>
        /// <para>     * ICorDebugModule2::SetJITCompilerFlags to set the flags as desired for JIT.</para>
        /// <para>     *</para>
        /// <para>     * This function must be called during the CreateProcess callback.</para>
        /// <para>     * Attempts to call it after this callback has been delivered will fail.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetDesiredNGENCompilerFlags(
            DWORD pdwFlags);

        /// <summary>
        /// <para></para>
        /// <para>     * GetDesiredNGENCompilerFlags gets the set of flags that must be set in a pre-JITted image in order</para>
        /// <para>     * for the runtime to load that image into this process.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetDesiredNGENCompilerFlags(
            out DWORD pdwFlags);

        /// <summary>
        /// <para></para>
        /// <para>    * Gets an ICorDebugReferenceValue object from a raw GC handle value.</para>
        /// <para>    *</para>
        /// <para>    * handle is the IntPtr within a GCHandle. Do not confuse</para>
        /// <para>    * this with a GC reference value. This is a potentially dangerous API and may</para>
        /// <para>    * corrupt both the debugger and debuggee if a bogus handle is passed in.</para>
        /// <para>    * This API does not necessarily validate that the handle is valid.</para>
        /// <para>    *</para>
        /// <para>    * The ICorDebugReferenceValue will behave much like a normal reference. It will</para>
        /// <para>    * be neutered on the next continue; the lifetime of the target object will</para>
        /// <para>    * not be affected by the existence of the ReferenceValue.</para>
        /// <para>    </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetReferenceValueFromGCHandle(
            UINT_PTR handle,
            [Out] out IntPtr pOutValue);


    }
    [ComImport]
    [Guid("2EE06488-C0D4-42B1-B26D-F3795EF606FB")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugProcess3 {
        /// <summary>
        /// <para>  Enables (or disables) custom debugger notifications of a specified</para>
        /// <para>     *  type (which implements ICustomDebuggerNotification).</para>
        /// <para>     *  When this has been enabled, calls to</para>
        /// <para>     *  System.Diagnostics.Debugger.CustomNotification with a data argument</para>
        /// <para>     *  of the specified class will trigger a CustomNotification callback.</para>
        /// <para>     *  Notifications are disabled by default and the debugger must opt-into</para>
        /// <para>     *  any notification types it knows of and wishes to handle.</para>
        /// <para>     *  Since ICorDebugClass is scoped by appdomains, the debugger needs to</para>
        /// <para>     *  call this API for every appdomain in the process if it's interested in</para>
        /// <para>     *  receiving the notification across the entire process.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetEnableCustomNotification(
            ICorDebugClass pClass,
            BOOL fEnable);


    }
    [ComImport]
    [Guid("21e9d9c0-fcb8-11df-8cff-0800200c9a66")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugProcess5 {
        [PreserveSig]
        HRESULT GetGCHeapInformation(
            out COR_HEAPINFO pHeapInfo);

        [PreserveSig]
        HRESULT EnumerateHeap(
            [Out] out IntPtr ppObjects);

        [PreserveSig]
        HRESULT EnumerateHeapRegions(
            [Out] out IntPtr ppRegions);

        [PreserveSig]
        HRESULT GetObject(
            CORDB_ADDRESS addr,
            [Out] out IntPtr pObject);

        [PreserveSig]
        HRESULT EnumerateGCReferences(
            BOOL enumerateWeakReferences,
            [Out] out IntPtr ppEnum);

        [PreserveSig]
        HRESULT EnumerateHandles(
            CorGCReferenceType types,
            [Out] out IntPtr ppEnum);

        [PreserveSig]
        HRESULT GetTypeID(
            CORDB_ADDRESS obj,
            out COR_TYPEID pId);

        [PreserveSig]
        HRESULT GetTypeForTypeID(
            COR_TYPEID id,
            [Out] out IntPtr ppType);

        [PreserveSig]
        HRESULT GetArrayLayout(
            COR_TYPEID id,
            out COR_ARRAY_LAYOUT pLayout);

        [PreserveSig]
        HRESULT GetTypeLayout(
            COR_TYPEID id,
            out COR_TYPE_LAYOUT pLayout);

        [PreserveSig]
        HRESULT GetTypeFields(
            COR_TYPEID id,
            ULONG32 celt,
            [Out] COR_FIELD[] fields,
            IntPtr pceltNeeded);

        /// <summary>
        /// <para></para>
        /// <para>     *  Enables the specified policy.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EnableNGENPolicy(
            CorDebugNGENPolicy ePolicy);


    }
    [ComImport]
    [Guid("41BD395D-DE99-48F1-BF7A-CC0F44A6D281")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugDebugEvent {
        /// <summary>
        /// <para></para>
        /// <para>     * Quickly determines what kind of event this is. Based on the answer you</para>
        /// <para>     * you can QI to get a more precise debug event interface with additional data</para>
        /// <para>     * available.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetEventKind(
            out CorDebugDebugEventKind pDebugEventKind);

        /// <summary>
        /// <para></para>
        /// <para>     * Gets the thread on which the event occurred</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetThread(
            [Out] out IntPtr ppThread);


    }
    [ComImport]
    [Guid("11588775-7205-4CEB-A41A-93753C3153E9")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugProcess6 {
        [PreserveSig]
        HRESULT DecodeEvent(
            [Out] BYTE[] pRecord,
            DWORD countBytes,
            CorDebugRecordFormat format,
            DWORD dwFlags,
            DWORD dwThreadId,
            [Out] out IntPtr ppEvent);

        [PreserveSig]
        HRESULT ProcessStateChanged(
            CorDebugStateChange change);

        [PreserveSig]
        HRESULT GetCode(
            CORDB_ADDRESS codeAddress,
            [Out] out IntPtr ppCode);

        [PreserveSig]
        HRESULT EnableVirtualModuleSplitting(
            BOOL enableSplitting);

        [PreserveSig]
        HRESULT MarkDebuggerAttached(
            BOOL fIsAttached);

        [PreserveSig]
        HRESULT GetExportStepInfo(
            [MarshalAs(UnmanagedType.LPWStr)] string pszExportName,
            out CorDebugCodeInvokeKind pInvokeKind,
            out CorDebugCodeInvokePurpose pInvokePurpose);


    }
    [ComImport]
    [Guid("9B2C54E4-119F-4D6F-B402-527603266D69")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugProcess7 {
        [PreserveSig]
        HRESULT SetWriteableMetadataUpdateMode(
            WriteableMetadataUpdateMode flags);


    }
    [ComImport]
    [Guid("2E6F28C1-85EB-4141-80AD-0A90944B9639")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugProcess8 {
        /// <summary>
        /// <para></para>
        /// <para>    * EnableExceptionCallbacksOutsideOfMyCode enables/disables certain types of exception callback to ICorDebugManagedCallback2.</para>
        /// <para>    * If the flag is FALSE:</para>
        /// <para>    * 1) DEBUG_EXCEPTION_FIRST_CHANCE callbacks won't called in the debugger.</para>
        /// <para>    * 2) DEBUG_EXCEPTION_CATCH_HANDLER_FOUND callbacks won't be called if an exception never escapes into user code.</para>
        /// <para>    * (i.e. a path from an exception origin to an exception handler has no methods marked as JMC)</para>
        /// <para>    *</para>
        /// <para>    * Default value of this flag is TRUE.</para>
        /// <para>    </para>
        /// </summary>
        [PreserveSig]
        HRESULT EnableExceptionCallbacksOutsideOfMyCode(
            BOOL enableExceptionsOutsideOfJMC);


    }
    [ComImport]
    [Guid("8F378F6F-1017-4461-9890-ECF64C54079F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugProcess10 {
        [PreserveSig]
        HRESULT EnableGCNotificationEvents(
            BOOL fEnable);


    }
    [ComImport]
    [Guid("D1A0BCFC-5865-4437-BE3F-36F022951F8A")]
    public interface ICorDebugMemoryRangeEnum : ICorDebugEnum {
        /// <summary>
        /// <para></para>
        /// <para>     * Gets the next "celt" number of objects in the enumeration.</para>
        /// <para>     * The actual number of objects retrieved is returned in "pceltFetched".</para>
        /// <para>     * Returns S_FALSE if the actual number of objects retrieved is smaller</para>
        /// <para>     * than the number of objects requested.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Next(
            ULONG celt,
            [Out] COR_MEMORY_RANGE[] objects,
            out ULONG pceltFetched);


    }
    [ComImport]
    [Guid("344B37AA-F2C0-4D3B-9909-91CCF787DA8C")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugProcess11 {
        [PreserveSig]
        HRESULT EnumerateLoaderHeapMemoryRegions(
            [Out] out IntPtr ppRanges);


    }
    [ComImport]
    [Guid("51A15E8D-9FFF-4864-9B87-F4FBDEA747A2")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugModuleDebugEvent : ICorDebugDebugEvent {
        /// <summary>
        /// <para></para>
        /// <para>     * Gets the merged module that was just loaded or unloaded. Use</para>
        /// <para>     * ICorDebugDebugEvent.GetEventType() to determine whether it was load/unload.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetModule(
            [Out] out IntPtr ppModule);


    }
    [ComImport]
    [Guid("AF79EC94-4752-419C-A626-5FB1CC1A5AB7")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugExceptionDebugEvent : ICorDebugDebugEvent {
        [PreserveSig]
        HRESULT GetStackPointer(
            out CORDB_ADDRESS pStackPointer);

        [PreserveSig]
        HRESULT GetNativeIP(
            out CORDB_ADDRESS pIP);

        [PreserveSig]
        HRESULT GetFlags(
            out CorDebugExceptionFlags pdwFlags);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugBreakpoint represents a breakpoint; either a breakpoint</para>
    /// <para> * set in a function, or a watchpoint set on a value.</para>
    /// <para> *</para>
    /// <para> * Note that breakpoints have no direct support for condition</para>
    /// <para> * expressions.  The debugger must implement this functionality on top of</para>
    /// <para> * this interface if desired.</para>
    /// <para> *</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("CC7BCAE8-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugBreakpoint {
        /// <summary>
        /// <para></para>
        /// <para>     * Sets the active state of the breakpoint</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Activate(
            BOOL bActive);

        /// <summary>
        /// <para></para>
        /// <para>     * Returns whether the breakpoint is active.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT IsActive(
            out BOOL pbActive);


    }
    [ComImport]
    [Guid("CC7BCAE9-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugFunctionBreakpoint : ICorDebugBreakpoint {
        /// <summary>
        /// <para></para>
        /// <para>     * Returns the function on which this breakpoint is set</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetFunction(
            [Out] out IntPtr ppFunction);

        /// <summary>
        /// <para></para>
        /// <para>     * Returns the offset of this breakpoint within the function</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetOffset(
            out ULONG32 pnOffset);


    }
    [ComImport]
    [Guid("CC7BCAEA-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugModuleBreakpoint : ICorDebugBreakpoint {
        /// <summary>
        /// <para></para>
        /// <para>     * Returns the module on which this breakpoint is set.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetModule(
            [Out] out IntPtr ppModule);


    }
    [ComImport]
    [Guid("CC7BCAEB-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugValueBreakpoint : ICorDebugBreakpoint {
        /// <summary>
        /// <para></para>
        /// <para>     * Gets the value on which this breakpoint is set.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetValue(
            [Out] out IntPtr ppValue);


    }
    /// <summary>
    /// <para></para>
    /// <para> * A Stepper object represents a stepping operation being performed by</para>
    /// <para> * the debugger.  Note that there can be more than one stepper per</para>
    /// <para> * thread; for instance a breakpoint may be hit in the midst of a</para>
    /// <para> * stepping over a function, and the user may wish to start a new</para>
    /// <para> * stepping operation inside that function. (Note that it is up to the</para>
    /// <para> * debugger how to handle this; it may want to cancel the original</para>
    /// <para> * stepping operation, or nest them.  This API allows either behavior.)</para>
    /// <para> *</para>
    /// <para> * Also, a stepper may migrate between threads if a cross-thread</para>
    /// <para> * marshalled call is made by the EE.</para>
    /// <para> *</para>
    /// <para> * This object serves several purposes.  Its serves as an identifier between a</para>
    /// <para> * step command issued and the completion of that command. It also</para>
    /// <para> * provides a central interface to encapsulate all of the stepping</para>
    /// <para> * that can be performed.  Finally it provides a way to prematurely</para>
    /// <para> * cancel a stepping operation.</para>
    /// <para> *</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("CC7BCAEC-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugStepper {
        /// <summary>
        /// <para></para>
        /// <para>     * IsActive returns whether or not the stepper is active, that is, whether</para>
        /// <para>     * it is currently stepping.</para>
        /// <para>     *</para>
        /// <para>     * Any step action remains active until StepComplete is called.  Note that</para>
        /// <para>     * this automatically deactivates the stepper.</para>
        /// <para>     *</para>
        /// <para>     * A stepper may also be deactivated prematurely by calling</para>
        /// <para>     * Deactivate before a callback condition is reached.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT IsActive(
            out BOOL pbActive);

        /// <summary>
        /// <para></para>
        /// <para>     * Deactivate causes a stepper to cancel the last stepping command it</para>
        /// <para>     * received.  A new stepping command may then be issued.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Deactivate(
            );

        /// <summary>
        /// <para></para>
        /// <para>     * SetInterceptMask controls which intercept code will be stepped</para>
        /// <para>     * into by the stepper. If the bit for an interceptor is set, the</para>
        /// <para>     * stepper will complete with reason STEPPER_INTERCEPT when the</para>
        /// <para>     * given type of intercept occurs.  If the bit is cleared, the</para>
        /// <para>     * intercepting code will be skipped.</para>
        /// <para>     *</para>
        /// <para>     * Note that SetInterceptMask may have unforeseen interactions</para>
        /// <para>     * with SetUnmappedStopMask (from the user's point of view).  For</para>
        /// <para>     * example, if the only visible (ie, non internal) portion of class</para>
        /// <para>     * init code lacks mapping info (STOP_NO_MAPPING_INFO) and</para>
        /// <para>     * STOP_NO_MAPPING_INFO isn't set, then we'll step over the class init.</para>
        /// <para>     *</para>
        /// <para>     * By default, only INTERCEPT_NONE will be used.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetInterceptMask(
            CorDebugIntercept mask);

        [PreserveSig]
        HRESULT SetUnmappedStopMask(
            CorDebugUnmappedStop mask);

        /// <summary>
        /// <para></para>
        /// <para>     * Step is called when a thread is to be single stepped.  The step</para>
        /// <para>     * will complete at the next managed instruction executed by the</para>
        /// <para>     * EE in the stepper's frame.</para>
        /// <para>     *</para>
        /// <para>     * If bStepIn is TRUE, any function calls made during the step</para>
        /// <para>     * will be stepped into.  Otherwise they will be skipped.</para>
        /// <para>     *</para>
        /// <para>     * If Step is called on a stepper which is not in managed code,</para>
        /// <para>     * the step will complete when the next managed code is executed</para>
        /// <para>     * by the thread. (if bStepIn is FALSE, it will only complete</para>
        /// <para>     * when managed code is returned to, not when it is stepped into.)</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Step(
            BOOL bStepIn);

        /// <summary>
        /// <para></para>
        /// <para>     * StepRange works just like Step, except it will not complete</para>
        /// <para>     * until code outside the given range is reached.  This can be</para>
        /// <para>     * more efficient than stepping one instruction at a time.</para>
        /// <para>     *</para>
        /// <para>     * Ranges are specified as a list of offset pairs [start, end)</para>
        /// <para>     * (note that end is exclusive) from the start of the stepper's</para>
        /// <para>     * frame's code.</para>
        /// <para>     *</para>
        /// <para>     * Ranges are in relative to the IL code of a method.  Call</para>
        /// <para>     * SetRangeIL(FALSE) to specify ranges relative to the native code</para>
        /// <para>     * of a method.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT StepRange(
            BOOL bStepIn,
            [Out] COR_DEBUG_STEP_RANGE[] ranges,
            ULONG32 cRangeCount);

        /// <summary>
        /// <para></para>
        /// <para>     * A StepOut operation will complete after the current frame is</para>
        /// <para>     * returned from normally and the previous frame is reactivated.</para>
        /// <para>     *</para>
        /// <para>     * If this is called when in unmanaged code, the step will complete</para>
        /// <para>     * when the calling managed code is returned to.</para>
        /// <para>     *</para>
        /// <para>     * In v2.0, we explicitly forbid StepOut with the STOP_UNMANAGED mask</para>
        /// <para>     * and will fail that. Interop debuggers must do step-out-to-native</para>
        /// <para>     * themselves.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT StepOut(
            );

        /// <summary>
        /// <para></para>
        /// <para>     * SetRangeIL is used to set whether the ranges passed StepRange are</para>
        /// <para>     * relative to the IL code or the native code for the method being</para>
        /// <para>     * stepped in.</para>
        /// <para>     *</para>
        /// <para>     * By default the range is in IL.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetRangeIL(
            BOOL bIL);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugStepper2 exposes JMC functionality.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("C5B6E9C3-E7D1-4a8e-873B-7F047F0706F7")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugStepper2 {
        [PreserveSig]
        HRESULT SetJMC(
            BOOL fIsJMCStepper);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugRegisterSet</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("CC7BCB0B-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugRegisterSet {
        /// <summary>
        /// <para></para>
        /// <para>     * GetRegistersAvailable returns a mask indicating which registers</para>
        /// <para>     * are available in the given register set.  Registers may be unavailable</para>
        /// <para>     * if their value is undeterminable for the given situation.  The returned</para>
        /// <para>     * word contains a bit for each register (1 << register index), which will</para>
        /// <para>     * be 1 if the register is available or 0 if it is not.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetRegistersAvailable(
            out ULONG64 pAvailable);

        /// <summary>
        /// <para></para>
        /// <para>     * GetRegisters returns an array of register values corresponding</para>
        /// <para>     * to the given mask.  The registers which have their bit set in</para>
        /// <para>     * the mask will be packed into the resulting array.  (No room is</para>
        /// <para>     * assigned in the array for registers whose mask bit is not set.)</para>
        /// <para>     * Thus, the size of the array should be equal to the number of</para>
        /// <para>     * 1's in the mask.</para>
        /// <para>     *</para>
        /// <para>     * If an unavailable register is indicated by the mask, an indeterminate</para>
        /// <para>     * value will be returned for the corresponding register.</para>
        /// <para>     *</para>
        /// <para>     * registerBufferCount should indicate number of elements in the</para>
        /// <para>     * buffer to receive the register values.  If it is too small for</para>
        /// <para>     * the number of registers indicated by the mask, the higher</para>
        /// <para>     * numbered registers will be truncated from the set.  Or, if it</para>
        /// <para>     * is too large, the unused registerBuffer elements will be</para>
        /// <para>     * unmodified.  </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetRegisters(
            ULONG64 mask,
            ULONG32 regCount,
            [Out] CORDB_REGISTER[] regBuffer);

        /// <summary>
        /// <para></para>
        /// <para>     * NOT YET IMPLEMENTED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetRegisters(
            ULONG64 mask,
            ULONG32 regCount,
            [Out] CORDB_REGISTER[] regBuffer);

        /// <summary>
        /// <para></para>
        /// <para>     * GetThreadContext returns the context for the given thread.  The</para>
        /// <para>     * debugger should call this function rather than the Win32</para>
        /// <para>     * GetThreadContext, because the thread may actually be in a "hijacked"</para>
        /// <para>     * state where its context has been temporarily changed.</para>
        /// <para>     *</para>
        /// <para>     * The data returned is a CONTEXT structure for the current platform.</para>
        /// <para>     *</para>
        /// <para>     * For non-leaf frames, clients should check which registers are valid by</para>
        /// <para>     * using GetRegistersAvailable.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetThreadContext(
            ULONG32 contextSize,
            [Out] BYTE[] context);

        /// <summary>
        /// <para></para>
        /// <para>     * Not implemented in v2.0. It is too dangerous to manipulate the context of</para>
        /// <para>     * threads in Managed code. Use other high level operations (like SetIp,</para>
        /// <para>     * ICorDebugValue::SetValue) instead.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetThreadContext(
            ULONG32 contextSize,
            [Out] BYTE[] context);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugRegisterSet2 is an extension for hardward platforms with more</para>
    /// <para> * than 64 registers, since ICorDebugRegisterSet::GetRegisters() only</para>
    /// <para> * recognizes a 64-bit mask.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("6DC7BA3F-89BA-4459-9EC1-9D60937B468D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugRegisterSet2 {
        /// <summary>
        /// <para></para>
        /// <para>     * Given a CorDebugRegister value, its position in the mask is determined as</para>
        /// <para>     * follows:</para>
        /// <para>     *</para>
        /// <para>     * 1) (value >> 3) is used to index the array of BYTEs, and</para>
        /// <para>     * 2) (value &  7) (the least significant three bits) represents the bit position</para>
        /// <para>     *    within the indexed BYTE, where bit 0 is the least significant bit.</para>
        /// <para>     *</para>
        /// <para>     * Or, in code:</para>
        /// <para>     *</para>
        /// <para>     *    #define REGISTER_IA64_MAX              REGISTER_IA64_F0 + 128</para>
        /// <para>     *    #define MAX_MASK_COUNT                 ((REGISTER_IA64_MAX + 7) >> 3)</para>
        /// <para>     *    #define SET_BIT_MASK(_mask, _reg)      _mask[(_reg) >> 3] |=  (1 << ((_reg) & 7))</para>
        /// <para>     *    #define RESET_BIT_MASK(_mask, _reg)    _mask[(_reg) >> 3] &= ~(1 << ((_reg) & 7))</para>
        /// <para>     *    #define IS_SET_BIT_MASK(_mask, _reg)   _mask[(_reg) >> 3] &   (1 << ((_reg) & 7))</para>
        /// <para>     *</para>
        /// <para>     *    CorDebugRegister value = <some value>;</para>
        /// <para>     *    BYTE pAvailable[MAX_MASK_COUNT];</para>
        /// <para>     *</para>
        /// <para>     *    GetRegistersAvailable(MAX_MASK_COUNT, pAvailable);</para>
        /// <para>     *    ASSERT(value < REGISTER_IA64_MAX);</para>
        /// <para>     *    IS_SET_BIT_MASK(pAvailable, value);</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetRegistersAvailable(
            ULONG32 numChunks,
            [Out] BYTE[] availableRegChunks);

        [PreserveSig]
        HRESULT GetRegisters(
            ULONG32 maskCount,
            [Out] BYTE[] mask,
            ULONG32 regCount,
            [Out] CORDB_REGISTER[] regBuffer);

        [PreserveSig]
        HRESULT SetRegisters(
            ULONG32 maskCount,
            [Out] BYTE[] mask,
            ULONG32 regCount,
            [Out] CORDB_REGISTER[] regBuffer);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugThread represents a thread in the process.  The lifetime of a</para>
    /// <para> * thread object is equal to the lifetime of the thread it represents.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("938c6d66-7fb6-4f69-b389-425b8987329b")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugThread {
        /// <summary>
        /// <para></para>
        /// <para>     * GetProcess returns the process of which this thread is a part.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetProcess(
            [Out] out IntPtr ppProcess);

        /// <summary>
        /// <para></para>
        /// <para>     * GetID returns the current OS ID of the active part of the thread.</para>
        /// <para>     * Note that this may theoretically change as the process executes,</para>
        /// <para>     * and even be different for different parts of the thread.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetID(
            out DWORD pdwThreadId);

        /// <summary>
        /// <para></para>
        /// <para>     * GetHandle returns the current Handle of the active part of the thread.</para>
        /// <para>     * Note that this may theoretically change as the process executes,</para>
        /// <para>     * and even be different for different parts of the thread.</para>
        /// <para>     *</para>
        /// <para>     * This handle is owned by the debugging API. The debugger should duplicate</para>
        /// <para>     * it before using it.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetHandle(
            out HTHREAD phThreadHandle);

        /// <summary>
        /// <para></para>
        /// <para>     * GetAppDomain returns the app domain which the thread is currently</para>
        /// <para>     * executing in.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetAppDomain(
            [Out] out IntPtr ppAppDomain);

        /// <summary>
        /// <para></para>
        /// <para>     * SetDebugState sets the current debug state of the thread.</para>
        /// <para>     * (The "current debug state"</para>
        /// <para>     * represents the debug state if the process were to be continued,</para>
        /// <para>     * not the actual current state.)</para>
        /// <para>     *</para>
        /// <para>     * The normal value for this is THREAD_RUNNING.  Only the debugger</para>
        /// <para>     * can affect the debug state of a thread.  Debug states do</para>
        /// <para>     * last across continues, so if you want to keep a thread</para>
        /// <para>     * THREAD_SUSPENDed over multiple continues, you can set it once</para>
        /// <para>     * and thereafter not have to worry about it.</para>
        /// <para>     *</para>
        /// <para>     * Suspending threads and resuming the process can cause deadlocks, though it's</para>
        /// <para>     * usually unlikely. This is an intrinsic quality of threads and processes and is by-design.</para>
        /// <para>     * A debugger can async break and resume the threads to break the deadlock.</para>
        /// <para>     *</para>
        /// <para>     * If the thread's user state includes USER_UNSAFE_POINT, then the thread may block a GC.</para>
        /// <para>     * This means the suspended thread has a mcuh higher chance of causing a deadlock.</para>
        /// <para>     *</para>
        /// <para>     * This may not affect debug events already queued. Thus a debugger should drain the entire</para>
        /// <para>     * event queue (via calling HasQueuedCallbacks) before suspending or resuming threads. Else it</para>
        /// <para>     * may get events on a thread that it believes it has already suspended.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetDebugState(
            CorDebugThreadState state);

        /// <summary>
        /// <para></para>
        /// <para>     * GetDebugState returns the current debug state of the thread.</para>
        /// <para>     * (If the process is currently stopped, the "current debug state"</para>
        /// <para>     * represents the debug state if the process were to be continued,</para>
        /// <para>     * not the actual current state.)</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetDebugState(
            out CorDebugThreadState pState);

        /// <summary>
        /// <para></para>
        /// <para>     * GetUserState returns the user state of the thread, that is, the state</para>
        /// <para>     * which it has when the program being debugged examines it.</para>
        /// <para>     * A thread may have multiple state bits set.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetUserState(
            out CorDebugUserState pState);

        /// <summary>
        /// <para></para>
        /// <para>     * GetCurrentException returns the exception object which is</para>
        /// <para>     * currently being thrown by the thread.  This will exist from the time the exception</para>
        /// <para>     * is thrown until the end of the catch block. That range will include filters</para>
        /// <para>     * and finallys.</para>
        /// <para>     *</para>
        /// <para>     * FuncEval will clear out the exception object on setup and restore it on completion.</para>
        /// <para>     *</para>
        /// <para>     * Exceptions can be nested (eg, if an exception is thrown in filter or a func-eval),</para>
        /// <para>     * so there may be multiple outstanding exceptions on a single thread.</para>
        /// <para>     * This returns the most current exception.</para>
        /// <para>     *</para>
        /// <para>     * The exception object and type may change throughout the life of the exception. For example, an</para>
        /// <para>     * exception of type X may be thrown, but then the CLR may run out of memory and promote</para>
        /// <para>     * that to an OutOfMemory exception.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetCurrentException(
            [Out] out IntPtr ppExceptionObject);

        /// <summary>
        /// <para></para>
        /// <para>     * This is not implemented.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT ClearCurrentException(
            );

        /// <summary>
        /// <para></para>
        /// <para>     * CreateStepper creates a stepper object which operates relative</para>
        /// <para>     * to the active frame in the given thread. (Note that this may be</para>
        /// <para>     * unmanaged code.)  The Stepper API must then be used to perform</para>
        /// <para>     * actual stepping.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CreateStepper(
            [Out] out IntPtr ppStepper);

        /// <summary>
        /// <para></para>
        /// <para>     * EnumerateChains returns an enum which will return all the stack</para>
        /// <para>     * chains in the thread, starting at the active (most recent) one.</para>
        /// <para>     * These chains represent the physical call stack for the thread.</para>
        /// <para>     *</para>
        /// <para>     * Chain boundaries occur for several reasons:</para>
        /// <para>     *   managed <-> unmanaged transitions</para>
        /// <para>     *   context switches</para>
        /// <para>     *   debugger hijacking of user threads</para>
        /// <para>     *</para>
        /// <para>     * Note that in the simple case for a thread running purely</para>
        /// <para>     * managed code in a single context there will be a one to one</para>
        /// <para>     * correspondence between threads & chains.</para>
        /// <para>     *</para>
        /// <para>     * A debugger may want to rearrange the physical call</para>
        /// <para>     * stacks of all threads into logical call stacks. This would involve</para>
        /// <para>     * sorting all the threads' chains by their caller/callee</para>
        /// <para>     * relationships & regrouping them.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EnumerateChains(
            [Out] out IntPtr ppChains);

        /// <summary>
        /// <para></para>
        /// <para>     * GetActiveChain is a convenience routine to return the</para>
        /// <para>     * active (most recent) chain on the thread, if any.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetActiveChain(
            [Out] out IntPtr ppChain);

        /// <summary>
        /// <para></para>
        /// <para>     * GetActiveFrame is a convenience routine to return the</para>
        /// <para>     * active (most recent) frame on the thread, if any.</para>
        /// <para>     * If there are no frames on the stack, ppFrame will point to NULL</para>
        /// <para>     * and the function still returns S_OK.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetActiveFrame(
            [Out] out IntPtr ppFrame);

        /// <summary>
        /// <para></para>
        /// <para>     * GetRegisterSet returns the register set for the active part</para>
        /// <para>     * of the thread.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetRegisterSet(
            [Out] out IntPtr ppRegisters);

        /// <summary>
        /// <para></para>
        /// <para>     * CreateEval creates an evaluation object which operates on the</para>
        /// <para>     * given thread.  The Eval will push a new chain on the thread before</para>
        /// <para>     * doing its computation.</para>
        /// <para>     *</para>
        /// <para>     * Note that this interrupts the computation currently</para>
        /// <para>     * being performed on the thread until the eval completes.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CreateEval(
            [Out] out IntPtr ppEval);

        /// <summary>
        /// <para></para>
        /// <para>     * Returns the runtime thread object.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetObject(
            [Out] out IntPtr ppObject);


    }
    /// <summary>
    /// <para></para>
    /// <para>  * ICorDebugThread2 is a logical extension to ICorDebugThread.</para>
    /// <para>  </para>
    /// </summary>
    [ComImport]
    [Guid("2BD956D9-7B07-4bef-8A98-12AA862417C5")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugThread2 {
        /// <summary>
        /// <para></para>
        /// <para>     * Retrieves the active functions for the given threads' frames. This</para>
        /// <para>     * includes AppDomain ID, Module ID, Funtion ID and IL offset for</para>
        /// <para>     * each active statement on the stack.  A flags field is also included</para>
        /// <para>     * for future information about the frame that might need to be conveyed.</para>
        /// <para>     *</para>
        /// <para>     * If pFunctions is NULL, returns only the number of functions that</para>
        /// <para>     * is on the stack in pcFunctions.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetActiveFunctions(
            ULONG32 cFunctions,
            out ULONG32 pcFunctions,
            [Out] COR_ACTIVE_FUNCTION[] pFunctions);

        /// <summary>
        /// <para></para>
        /// <para>     * Returns 0 if not part of a connection</para>
        /// <para>     * Maps to a SPID in SQL Server</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetConnectionID(
            out CONNID pdwConnectionId);

        /// <summary>
        /// <para></para>
        /// <para>     * Return the TASKID of this thread.</para>
        /// <para>    </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetTaskID(
            out TASKID pTaskId);

        /// <summary>
        /// <para></para>
        /// <para>     * Return the OS Thread ID</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetVolatileOSThreadID(
            out DWORD pdwTid);

        /// <summary>
        /// <para></para>
        /// <para>     * Allow the debugger to intercept the current exception on a thread.  It can be</para>
        /// <para>     * called between an Exception callback and the associated call to ICorDebugProcess::Continue.</para>
        /// <para>     *</para>
        /// <para>     * pFrame specifies where we should intercept the exception.  It must be a valid ICDFrame pointer,</para>
        /// <para>     * which can be obtained from a stackwalk.  However, you must not call Continue() between</para>
        /// <para>     * doing the stackwalk and calling this function.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT InterceptCurrentException(
            ICorDebugFrame pFrame);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugThread3 is a logical extension to ICorDebugThread.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("F8544EC3-5E4E-46c7-8D3E-A52B8405B1F5")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugThread3 {
        [PreserveSig]
        HRESULT CreateStackWalk(
            [Out] out IntPtr ppStackWalk);

        [PreserveSig]
        HRESULT GetActiveInternalFrames(
            ULONG32 cInternalFrames,
            out ULONG32 pcInternalFrames,
            out ICorDebugInternalFrame2[] ppInternalFrames);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugThread4 is a logical extension to ICorDebugThread.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("1A1F204B-1C66-4637-823F-3EE6C744A69C")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugThread4 {
        /// <summary>
        /// <para></para>
        /// <para>     * Returns S_OK if ICorDebugThread::GetCurrentException() is non-NULL and the exception</para>
        /// <para>     * it refers to has completed the first pass of exception handling without locating</para>
        /// <para>     * a catch clause.</para>
        /// <para>     * Returns S_FALSE if there is no exception, it hasn't completed first pass handling,</para>
        /// <para>     * or a catch handler was located</para>
        /// <para>     * Returns an appropriate error HRESULT when the answer can not be determined</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT HasUnhandledException(
            );

        [PreserveSig]
        HRESULT GetBlockingObjects(
            [Out] out IntPtr ppBlockingObjectEnum);

        /// <summary>
        /// <para></para>
        /// <para>     * Gets the current CustomNotification object on the current thread. This could be NULL if no</para>
        /// <para>     * current notification object exists. If we aren't currently inside a CustomNotification callback,</para>
        /// <para>     * this will always return NULL.</para>
        /// <para>     * A debugger can examine this object to determine how to handle the notification.</para>
        /// <para>     * See ICorDebugManagedCallback3::CustomNotification for more information about</para>
        /// <para>     * custom notifications.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetCurrentCustomDebuggerNotification(
            [Out] out IntPtr ppNotificationObject);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugThread5 is a logical extension to ICorDebugThread.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("F98421C4-E506-4D24-916F-0237EE853EC6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugThread5 {
        /// <summary>
        /// <para></para>
        /// <para>     * Returns S_OK if it was possible to obtain the allocation information for the thread</para>
        /// <para>     * and sets the corresponding SOH and UOH allocations.</para>
        /// <para>     * Returns E_INVALIDARG if any of the pointers for the outputs is null.</para>
        /// <para>     * Can return E_FAIL if the process is not properly stopped.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetBytesAllocated(
            out ULONG64 pSohAllocatedBytes,
            out ULONG64 pUohAllocatedBytes);


    }
    /// <summary>
    /// <para></para>
    /// <para> * The new V3.0 stackwalking API.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("A0647DE9-55DE-4816-929C-385271C64CF7")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugStackWalk {
        /// <summary>
        /// <para></para>
        /// <para>     * Get the current context of this stack frame.</para>
        /// <para>     *</para>
        /// <para>     * The CONTEXT is retrieved from the ICorDebugStackWalk.  As unwinding may only restore a subset of the</para>
        /// <para>     * registers, such as only non-volatile registers, the context may not exactly match the register state at</para>
        /// <para>     * the time of the actual call.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetContext(
            ULONG32 contextFlags,
            ULONG32 contextBufSize,
            out ULONG32 contextSize,
            [Out] BYTE[] contextBuf);

        /// <summary>
        /// <para></para>
        /// <para>     * Change the current context of this stack walk, allowing the</para>
        /// <para>     * debugger to move it to an arbitrary context. Does not actually</para>
        /// <para>     * alter the current context of the thread whose stack is being walked.</para>
        /// <para>     *</para>
        /// <para>     * The CONTEXT has to be a valid CONTEXT of a stack frame on the thread.</para>
        /// <para>     * If the CONTEXT is outside of the current thread's stack range, we'll</para>
        /// <para>     * return a failure HRESULT.  Otherwise, in the case of an invalid CONTEXT,</para>
        /// <para>     * the result is undefined.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetContext(
            CorDebugSetContextFlag flag,
            ULONG32 contextSize,
            [Out] BYTE[] context);

        /// <summary>
        /// <para></para>
        /// <para>     * Attempt to advance the stackwalk to the next frame.</para>
        /// <para>     * If the current frame type is a native stack frame, Next() will not advance to the caller frame.</para>
        /// <para>     * Instead, Next() will advance to the next managed stack frame or the next internal frame marker.</para>
        /// <para>     *</para>
        /// <para>     * If a debugger wants to unwind unmanaged stack frames, it needs to start from the</para>
        /// <para>     * native stack frame itself.  It can seed the unwind by calling GetContext().</para>
        /// <para>     *</para>
        /// <para>     * This function will return CORDBG_S_AT_END_OF_STACK when there are no more frames.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Next(
            );

        /// <summary>
        /// <para></para>
        /// <para>     * Return the current frame.  If the stackwalker is stopped at a native stack frame, we will return S_FALSE</para>
        /// <para>     * and set pFrame to NULL.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetFrame(
            [Out] out IntPtr pFrame);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugChain represents a segment of a physical or logical call</para>
    /// <para> * stack.  All frames in a chain occupy contiguous stack space, and</para>
    /// <para> * they share the same thread & context.  A chain may represent either</para>
    /// <para> * managed or unmanaged code. Chains may be empty. Unmanaged chains are</para>
    /// <para> * always empty.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("CC7BCAEE-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugChain {
        /// <summary>
        /// <para></para>
        /// <para>     * GetThread returns the physical thread which this call chain is</para>
        /// <para>     * part of.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetThread(
            [Out] out IntPtr ppThread);

        /// <summary>
        /// <para></para>
        /// <para>     * GetStackRange returns the address range of the stack segment for the</para>
        /// <para>     * call chain.  Note that you cannot make any assumptions about</para>
        /// <para>     * what is actually stored on the stack - the numeric range is to compare</para>
        /// <para>     * stack frame locations only.</para>
        /// <para>     * The start of a stack range is the leafmost boundary of the chain, and</para>
        /// <para>     * the end of a stack range is the rootmost boundary of the chain.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetStackRange(
            out CORDB_ADDRESS pStart,
            out CORDB_ADDRESS pEnd);

        /// <summary>
        /// <para></para>
        /// <para>     * NOT YET IMPLEMENTED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetContext(
            [Out] out IntPtr ppContext);

        /// <summary>
        /// <para></para>
        /// <para>     * GetCaller returns a pointer to the chain which called this</para>
        /// <para>     * chain.  Note that this may be a chain on another thread in the</para>
        /// <para>     * case of cross-thread-marshalled calls. The caller will be NULL</para>
        /// <para>     * for spontaneously called chains (e.g. the ThreadProc, a</para>
        /// <para>     * debugger initiated call, etc.)</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetCaller(
            [Out] out IntPtr ppChain);

        /// <summary>
        /// <para></para>
        /// <para>     * GetCallee returns a pointer to the chain which this chain is</para>
        /// <para>     * waiting on before it resumes. Note that this may be a chain on</para>
        /// <para>     * another thread in the case of cross-thread-marshalled</para>
        /// <para>     * calls. The callee will be NULL if the chain is currently</para>
        /// <para>     * actively running.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetCallee(
            [Out] out IntPtr ppChain);

        /// <summary>
        /// <para></para>
        /// <para>     * GetPrevious returns a pointer to the chain which was on this</para>
        /// <para>     * thread before the current one was pushed, if there is one.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetPrevious(
            [Out] out IntPtr ppChain);

        /// <summary>
        /// <para></para>
        /// <para>     * GetNext returns a pointer to the chain which was pushed on this</para>
        /// <para>     * thread after the current one, if there is one.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetNext(
            [Out] out IntPtr ppChain);

        /// <summary>
        /// <para></para>
        /// <para>     * IsManaged returns whether or not the chain is running managed</para>
        /// <para>     * code.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT IsManaged(
            out BOOL pManaged);

        /// <summary>
        /// <para></para>
        /// <para>     * These chains represent the physical call stack for the thread.</para>
        /// <para>     * EnumerateFrames returns an iterator which will list all the stack</para>
        /// <para>     * frames in the chain, starting at the active (most recent) one. This</para>
        /// <para>     * should be called only for managed chains.</para>
        /// <para>     *</para>
        /// <para>     * NOTE: The debugging API does not provide methods for obtaining</para>
        /// <para>     * frames contained in unmanaged chains. The debugger needs to use</para>
        /// <para>     * other means to obtain this information.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EnumerateFrames(
            [Out] out IntPtr ppFrames);

        /// <summary>
        /// <para></para>
        /// <para>     * GetActiveFrame is a convenience routine to return the</para>
        /// <para>     * active (most recent) frame on the chain, if any.</para>
        /// <para>     *</para>
        /// <para>     * If the active frame is not available, the call will succeed</para>
        /// <para>     * and *ppFrame will be NULL. Active frames will not be available</para>
        /// <para>     * for all CHAIN_ENTER_UNMANAGED chains, and for some</para>
        /// <para>     * CHAIN_CLASS_INIT chains.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetActiveFrame(
            [Out] out IntPtr ppFrame);

        /// <summary>
        /// <para></para>
        /// <para>     * GetRegisterSet returns the register set for the beginnning (the leafmost end)</para>
        /// <para>     * of the chain.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetRegisterSet(
            [Out] out IntPtr ppRegisters);

        /// <summary>
        /// <para></para>
        /// <para>     * GetReason returns the reason for the genesis of this calling chain.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetReason(
            out CorDebugChainReason pReason);


    }
    [ComImport]
    [Guid("CC7BCAEF-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugFrame {
        /// <summary>
        /// <para></para>
        /// <para>     * GetChain returns the chain of which this stack frame is a part.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetChain(
            [Out] out IntPtr ppChain);

        /// <summary>
        /// <para></para>
        /// <para>     * GetCode returns the code which this stack frame is running if any.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetCode(
            [Out] out IntPtr ppCode);

        /// <summary>
        /// <para></para>
        /// <para>     * GetFunction returns the function for the code which this stack</para>
        /// <para>     * frame is running.</para>
        /// <para>     * For ICorDebugInternalFrames, this may point to a method the</para>
        /// <para>     * frame is associated with (which may be in a different AppDomain</para>
        /// <para>     * from the frame itself), or may fail if the frame doesn't relate to any</para>
        /// <para>     * particular function.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetFunction(
            [Out] out IntPtr ppFunction);

        /// <summary>
        /// <para></para>
        /// <para>     * GetFunctionToken is a convenience routine to return the token for the</para>
        /// <para>     * function for the code which this stack frame is running.</para>
        /// <para>     * The scope to resolve the token can be gotten from the ICorDebugFunction</para>
        /// <para>     * associated with this frame.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetFunctionToken(
            out mdMethodDef pToken);

        /// <summary>
        /// <para></para>
        /// <para>     * GetStackRange returns the absolute address range of the stack</para>
        /// <para>     * frame.  (This is useful for piecing together interleaved stack</para>
        /// <para>     * traces gathered from multiple debugging engines.)  Note that you</para>
        /// <para>     * cannot make any assumptions about what is actually stored on</para>
        /// <para>     * the stack - the numeric range is to compare stack frame</para>
        /// <para>     * locations only.</para>
        /// <para>     * The start of a stack range is the leafmost boundary of the frame, and</para>
        /// <para>     * the end of a stack range is the rootmost boundary of the frame.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetStackRange(
            out CORDB_ADDRESS pStart,
            out CORDB_ADDRESS pEnd);

        /// <summary>
        /// <para></para>
        /// <para>     * GetCaller returns a pointer to the frame in the current chain</para>
        /// <para>     * which called this frame, or NULL if this is the rootmost frame</para>
        /// <para>     * in the chain.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetCaller(
            [Out] out IntPtr ppFrame);

        /// <summary>
        /// <para></para>
        /// <para>     * GetCallee returns a pointer to the frame in the current chain</para>
        /// <para>     * which this frame called, or NULL if this is the leafmost frame</para>
        /// <para>     * in the chain.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetCallee(
            [Out] out IntPtr ppFrame);

        /// <summary>
        /// <para></para>
        /// <para>     * CreateStepper creates a stepper object which operates relative to the</para>
        /// <para>     * frame. The Stepper API must then be used to perform actual stepping.</para>
        /// <para>     *</para>
        /// <para>     * Note that if this frame is not active, the frame will typically have to</para>
        /// <para>     * be returned to before the step is completed.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CreateStepper(
            [Out] out IntPtr ppStepper);


    }
    [ComImport]
    [Guid("B92CC7F7-9D2D-45c4-BC2B-621FCC9DFBF4")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugInternalFrame : ICorDebugFrame {
        [PreserveSig]
        HRESULT GetFrameType(
            out CorDebugInternalFrameType pType);


    }
    [ComImport]
    [Guid("C0815BDC-CFAB-447e-A779-C116B454EB5B")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugInternalFrame2 {
        /// <summary>
        /// <para></para>
        /// <para>     * Returns the stack address of the internal frame marker.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetAddress(
            out CORDB_ADDRESS pAddress);

        /// <summary>
        /// <para></para>
        /// <para>     * Check if an internal frame is closer to the leaf than pFrameToCompare.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT IsCloserToLeaf(
            ICorDebugFrame pFrameToCompare,
            out BOOL pIsCloser);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugILFrame is a specialized interface of ICorDebugFrame for IL frames or jitted frames.</para>
    /// <para> * (Note that jitted frames implement both ICorDebugILFrame and ICorDebugNativeFrame.)</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("03E26311-4F76-11d3-88C6-006097945418")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugILFrame : ICorDebugFrame {
        /// <summary>
        /// <para></para>
        /// <para>     * GetIP returns the stack frame's offset into the function's IL code.</para>
        /// <para>     * If this stack frame is active, this address is the next</para>
        /// <para>     * instruction to execute.  If this stack frame is not active, this is the</para>
        /// <para>     * next instruction to execute when the stack frame is reactivated.</para>
        /// <para>     *</para>
        /// <para>     * Note that if this a jitted frame, the IP will be determined by</para>
        /// <para>     * mapping backwards from the actual native IP, so the value may</para>
        /// <para>     * be only approximately correct.</para>
        /// <para>     *</para>
        /// <para>     * If pMappingResult is not NULL, A mapping result is returned which</para>
        /// <para>     * indicates the details of how the IP was obtained.  The following values</para>
        /// <para>     * can be returned:</para>
        /// <para>     *</para>
        /// <para>     *  MAPPING_EXACT - the IP is correct; either the frame is</para>
        /// <para>     *  interpreted or there is an exact IL map for the function.</para>
        /// <para>     *</para>
        /// <para>     *  MAPPING_APPROXIMATE - the IP was successfully mapped, but may</para>
        /// <para>     *  be only approximately correct</para>
        /// <para>     *</para>
        /// <para>     *  MAPPING_UNMAPPED_ADDRESS - although there is mapping info for</para>
        /// <para>     *  the function, the current address is not mappable to IL.  An</para>
        /// <para>     *  IP of 0 is returned.</para>
        /// <para>     *</para>
        /// <para>     *  MAPPING_PROLOG - the native code is in the prolog, so an IP of</para>
        /// <para>     *  0 is returned</para>
        /// <para>     *</para>
        /// <para>     *  MAPPING_EPILOG - the native code is in an epilog, so the last</para>
        /// <para>     *  IP of the method is returned</para>
        /// <para>     *</para>
        /// <para>     *  MAPPING_NO_INFO - no mapping info is available for the method,</para>
        /// <para>     *  so an IP of 0 is returned</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetIP(
            out ULONG32 pnOffset,
            out CorDebugMappingResult pMappingResult);

        /// <summary>
        /// <para></para>
        /// <para>     * SetIP sets the instruction pointer to the IL at the given offset.</para>
        /// <para>     * The debugger will do its best to fix up the state of the executing code</para>
        /// <para>     * so that it is consistent with the new IP as far as the EE is concerned,</para>
        /// <para>     * while preserving as much of the state of the user program as possible.</para>
        /// <para>     *</para>
        /// <para>     * Calling SetIP immediately invalidates all frames and chains for the</para>
        /// <para>     * current thread; the debugger must perform a new stack trace if it</para>
        /// <para>     * requires frame information after calling SetIP.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetIP(
            ULONG32 nOffset);

        /// <summary>
        /// <para></para>
        /// <para>     * EnumerateLocalVariables returns a list of the local variables</para>
        /// <para>     * available in the frame.  Note that this may not include all of</para>
        /// <para>     * the locals in the running function, as some of them may not be</para>
        /// <para>     * active.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EnumerateLocalVariables(
            [Out] out IntPtr ppValueEnum);

        /// <summary>
        /// <para></para>
        /// <para>     * GetLocalVariable gets the value for a local variable</para>
        /// <para>     * in an IL frame.  This can be used either in an IL</para>
        /// <para>     * frame or a jitted frame.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetLocalVariable(
            DWORD dwIndex,
            [Out] out IntPtr ppValue);

        /// <summary>
        /// <para></para>
        /// <para>     * EnumerateArguments returns a list of the arguments available in the</para>
        /// <para>     * frame.  Note that this will include varargs arguments as well as</para>
        /// <para>     * arguments declared by the function signature (inlucding the implicit</para>
        /// <para>     * "this" argument if any).</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EnumerateArguments(
            [Out] out IntPtr ppValueEnum);

        /// <summary>
        /// <para></para>
        /// <para>     * GetArgument gets the value for an argument</para>
        /// <para>     * in an IL frame.  This can be used either in an IL</para>
        /// <para>     * frame or a jitted frame.</para>
        /// <para>     * For instance (non-static) methods, argument index 0 is the "this" object,</para>
        /// <para>     * and the normal explicit arguments start with index 1.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetArgument(
            DWORD dwIndex,
            [Out] out IntPtr ppValue);

        /// <summary>
        /// <para></para>
        /// <para>     * NOT YET IMPLEMENTED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetStackDepth(
            out ULONG32 pDepth);

        /// <summary>
        /// <para></para>
        /// <para>     * NOT YET IMPLEMENTED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetStackValue(
            DWORD dwIndex,
            [Out] out IntPtr ppValue);

        /// <summary>
        /// <para></para>
        /// <para>     * CanSetIP attempts to determine if it's safe to set the instruction pointer</para>
        /// <para>     * to the IL at the given offset. If this returns S_OK, then executing</para>
        /// <para>     * SetIP (see above) will result in a safe, correct, continued execution.</para>
        /// <para>     * If CanSetIP returns anything else, SetIP can still be invoked, but</para>
        /// <para>     * continued, correct execution of the debuggee cannot be guaranteed.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CanSetIP(
            ULONG32 nOffset);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugILFrame2 is a logical extension to ICorDebugILFrame.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("5D88A994-6C30-479b-890F-BCEF88B129A5")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugILFrame2 {
        /// <summary>
        /// <para></para>
        /// <para>     * Performs an on-stack replacement for an outstanding function remap opportunity.</para>
        /// <para>     * This is used to update execution of an edited function to the latest version,</para>
        /// <para>     * preserving the current frame state (such as the values of all locals).</para>
        /// <para>     * This can only be called when a FunctionRemapOpportunity callback has been delivered</para>
        /// <para>     * for this leaf frame, and the callback has not yet been continued.  newILOffset</para>
        /// <para>     * is the offset into the new function at which execution should continue.</para>
        /// <para>     * When the remap has completed, a FunctionRemapComplete callback will be delivered.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT RemapFunction(
            ULONG32 newILOffset);

        /// <summary>
        /// <para></para>
        /// <para>     * EnumerateTypeParameters returns the type parameters active on a frame.</para>
        /// <para>     * This will include both the class type parameters (if any) followed by the method type</para>
        /// <para>     * parameters (if any).</para>
        /// <para>     * Use the metadata API IMetaDataImport2::EnumGenericParams to determine how many</para>
        /// <para>     * Class type parameters vs. Method Type parameters there are in this list.</para>
        /// <para>     * The type parameters will not always be available.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EnumerateTypeParameters(
            [Out] out IntPtr ppTyParEnum);


    }
    [ComImport]
    [Guid("9A9E2ED6-04DF-4FE0-BB50-CAB64126AD24")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugILFrame3 {
        /// <summary>
        /// <para></para>
        /// <para>     *  For the specified IL offset, obtains an ICorDebugValue object that encapsulates</para>
        /// <para>     *  the return value of a function.  The provided IL offset should be at a function</para>
        /// <para>     *  call site and the debuggee should be stopped at a breakpoint set at the native</para>
        /// <para>     *  offset returned by ICorDebugCode3::GetNativeOffsetForReturnValueBreakpoint for</para>
        /// <para>     *  the same IL offset.</para>
        /// <para>     *  If the debuggee is not stopped at the correct location for the specified IL offset</para>
        /// <para>     *  the API will fail.</para>
        /// <para>     *  If the function call doesn't return a value the API will fail.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetReturnValueForILOffset(
            ULONG32 ILoffset,
            [Out] out IntPtr ppReturnValue);


    }
    [ComImport]
    [Guid("AD914A30-C6D1-4AC5-9C5E-577F3BAA8A45")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugILFrame4 {
        /// <summary>
        /// <para></para>
        /// <para>    * EnumerateLocalVariablesEx returns a list of the local variables</para>
        /// <para>    * available in the frame.  Note that this may not include all of</para>
        /// <para>    * the locals in the running function, as some of them may not be</para>
        /// <para>    * active. The Ex version of this function optionally accesses</para>
        /// <para>    * variables added in profiler ReJIT instrumentation.</para>
        /// <para>    *</para>
        /// <para>    * flags:</para>
        /// <para>    * ILCODE_ORIGINAL_IL preserves the same behavior as calling</para>
        /// <para>    *    EnermateLocalVariables in ICorDebugILFrame.</para>
        /// <para>    *    If the method is instrumented with additional locals, those locals</para>
        /// <para>    *    will not be viewable.</para>
        /// <para>    * ILCODE_REJIT_IL allows viewing the locals defined</para>
        /// <para>    *    in the profiler's updated local var signature included with the</para>
        /// <para>    *    instrumented IL. If the IL is not instrumented the enumeration will</para>
        /// <para>    *    be empty and S_OK is returned.</para>
        /// <para>    </para>
        /// </summary>
        [PreserveSig]
        HRESULT EnumerateLocalVariablesEx(
            ILCodeKind flags,
            [Out] out IntPtr ppValueEnum);

        /// <summary>
        /// <para></para>
        /// <para>    * GetLocalVariableEx gets the value for a local variable</para>
        /// <para>    * in an IL frame. The Ex version of this function optionally accesses</para>
        /// <para>    * variables added in profiler ReJIT instrumentation.</para>
        /// <para>    *</para>
        /// <para>    * flags:</para>
        /// <para>    * ILCODE_ORIGINAL_IL preserves the same behavior as calling</para>
        /// <para>    *    GetLocalVariable in ICorDebugILFrame.</para>
        /// <para>    *    If the method is instrumented with additional locals, those locals</para>
        /// <para>    *    will not be addressable or viewable.</para>
        /// <para>    * ILCODE_REJIT_IL allows viewing the locals defined</para>
        /// <para>    *    in the profiler's updated local var signature included with the</para>
        /// <para>    *    instrumented IL. If the IL is not instrumented the method will</para>
        /// <para>    *    return E_INVALIDARG.</para>
        /// <para>    </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetLocalVariableEx(
            ILCodeKind flags,
            DWORD dwIndex,
            [Out] out IntPtr ppValue);

        /// <summary>
        /// <para></para>
        /// <para>    * GetCode returns the code which this stack frame is running if any.</para>
        /// <para>    *</para>
        /// <para>    * flags:</para>
        /// <para>    * ILCODE_ORIGINAL_IL preserves the same behavior as calling</para>
        /// <para>    *    GetCode in ICorDebugFrame.</para>
        /// <para>    *    If the method is instrumented that IL will not be visible.</para>
        /// <para>    * ILCODE_REJIT_IL allows viewing the IL defined by the profiler's</para>
        /// <para>    *    rejit request. If the IL is not instrumented *ppCode will be</para>
        /// <para>    *    set to NULL and S_OK is returned.</para>
        /// <para>    </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetCodeEx(
            ILCodeKind flags,
            [Out] out IntPtr ppCode);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugNativeFrame is a specialized interface of ICorDebugFrame for jitted frames, i.e.</para>
    /// <para> * native frames for managed methods.</para>
    /// <para> * (Note that jitted frames implement both ICorDebugILFrame and ICorDebugNativeFrame.)</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("03E26314-4F76-11d3-88C6-006097945418")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugNativeFrame : ICorDebugFrame {
        /// <summary>
        /// <para></para>
        /// <para>     * GetIP returns the stack frame's offset into the function's</para>
        /// <para>     * native code.  If this stack frame is active, this address is</para>
        /// <para>     * the next instruction to execute.  If this stack frame is not</para>
        /// <para>     * active, this is the next instruction to execute when the stack</para>
        /// <para>     * frame is reactivated.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetIP(
            out ULONG32 pnOffset);

        /// <summary>
        /// <para></para>
        /// <para>     * SetIP sets the instruction pointer to the given native</para>
        /// <para>     * offset. CorDebug will attempt to keep the stack frame in a</para>
        /// <para>     * coherent state.  (Note that even if the frame is in a valid</para>
        /// <para>     * state as far as the runtime is concerned, there still may be</para>
        /// <para>     * problems - e.g. uninitialized local variables, etc.  The caller</para>
        /// <para>     * (or perhaps the user) is responsible for ensuring coherency of</para>
        /// <para>     * the running program.)</para>
        /// <para>     *</para>
        /// <para>     * Calling SetIP immediately invalidates all frames and chains for the</para>
        /// <para>     * current thread; the debugger must perform a new stack trace if it</para>
        /// <para>     * requires frame information after calling SetIP.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetIP(
            ULONG32 nOffset);

        /// <summary>
        /// <para></para>
        /// <para>     * GetRegisterSet returns the register set for the given frame.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetRegisterSet(
            [Out] out IntPtr ppRegisters);

        /// <summary>
        /// <para></para>
        /// <para>     * GetLocalRegisterValue gets the value for a local variable or</para>
        /// <para>     * argument stored in a register of a native frame. This can be</para>
        /// <para>     * used either in a native frame or a jitted frame.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetLocalRegisterValue(
            CorDebugRegister reg,
            ULONG cbSigBlob,
            PCCOR_SIGNATURE pvSigBlob,
            [Out] out IntPtr ppValue);

        /// <summary>
        /// <para></para>
        /// <para>     * GetLocalDoubleRegisterValue gets the value for a local variable</para>
        /// <para>     * or argument stored in 2 registers of a native frame. This can</para>
        /// <para>     * be used either in a native frame or a jitted frame.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetLocalDoubleRegisterValue(
            CorDebugRegister highWordReg,
            CorDebugRegister lowWordReg,
            ULONG cbSigBlob,
            PCCOR_SIGNATURE pvSigBlob,
            [Out] out IntPtr ppValue);

        /// <summary>
        /// <para></para>
        /// <para>     * GetLocalMemoryValue gets the value for a local variable stored</para>
        /// <para>     * at the given address.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetLocalMemoryValue(
            CORDB_ADDRESS address,
            ULONG cbSigBlob,
            PCCOR_SIGNATURE pvSigBlob,
            [Out] out IntPtr ppValue);

        /// <summary>
        /// <para></para>
        /// <para>     * GetLocalRegisterMemoryValue gets the value for a local which</para>
        /// <para>     * is stored half in a register and half in memory.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetLocalRegisterMemoryValue(
            CorDebugRegister highWordReg,
            CORDB_ADDRESS lowWordAddress,
            ULONG cbSigBlob,
            PCCOR_SIGNATURE pvSigBlob,
            [Out] out IntPtr ppValue);

        /// <summary>
        /// <para></para>
        /// <para>     * GetLocalMemoryRegisterValue gets the value for a local which</para>
        /// <para>     * is stored half in a register and half in memory.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetLocalMemoryRegisterValue(
            CORDB_ADDRESS highWordAddress,
            CorDebugRegister lowWordRegister,
            ULONG cbSigBlob,
            PCCOR_SIGNATURE pvSigBlob,
            [Out] out IntPtr ppValue);

        /// <summary>
        /// <para></para>
        /// <para>     * CanSetIP attempts to determine if it's safe to set the instruction pointer</para>
        /// <para>     * to the given native offset. If this returns S_OK, then executing</para>
        /// <para>     * SetIP (see above) will result in a safe, correct, continued execution.</para>
        /// <para>     * If CanSetIP returns anything else, SetIP can still be invoked, but</para>
        /// <para>     * continued, correct execution of the debuggee cannot be guaranteed.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CanSetIP(
            ULONG32 nOffset);


    }
    [ComImport]
    [Guid("35389FF1-3684-4c55-A2EE-210F26C60E5E")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugNativeFrame2 {
        /// <summary>
        /// <para></para>
        /// <para>     * Returns true if the current frame is a child frame.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT IsChild(
            out BOOL pIsChild);

        /// <summary>
        /// <para></para>
        /// <para>     * Return true if the specified frame is the parent frame of the current frame.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT IsMatchingParentFrame(
            ICorDebugNativeFrame2 pPotentialParentFrame,
            out BOOL pIsParent);

        /// <summary>
        /// <para></para>
        /// <para>     * Return the stack parameter size on x86.  On other platforms, we return S_FALSE and set pSize to 0.</para>
        /// <para>     * This is because other platforms don't need this information for unwinding.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetStackParameterSize(
            out ULONG32 pSize);


    }
    [ComImport]
    [Guid("86F012BF-FF15-4372-BD30-B6F11CAAE1DD")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugModule3 {
        /// <summary>
        /// <para></para>
        /// <para>     * CreateReaderForInMemorySymbols creates a debug symbol reader object (eg.</para>
        /// <para>     * ISymUnmanagedReader) for a dynamic module.  This symbol reader becomes stale</para>
        /// <para>     * and is usually discarded whenever a LoadClass callback is delivered for the</para>
        /// <para>     * module.</para>
        /// <para>     *</para>
        /// <para>     * Arguments:</para>
        /// <para>     *    riid - The IID of the COM interface to return (typically IID_ISymUnmanagedReader)</para>
        /// <para>     *   ppObj - Where to store the reader interface.</para>
        /// <para>     *</para>
        /// <para>     * Return Value:</para>
        /// <para>     *   S_OK on success</para>
        /// <para>     *   Error hresults otherwise, including:</para>
        /// <para>     *   CORDBG_E_MODULE_LOADED_FROM_DISK if this isn't an in-memory or dynamic module</para>
        /// <para>     *   CORDBG_E_SYMBOLS_NOT_AVAILABLE if symbols weren't supplied by the application or aren't</para>
        /// <para>     *      yet available.</para>
        /// <para>     *</para>
        /// <para>     * Notes:</para>
        /// <para>     *   This API can also be used to create a symbol reader object for in-memory</para>
        /// <para>     *   (non-dynamic) modules, but only after the symbols are first available</para>
        /// <para>     *   (indicated by the UpdateModuleSymbols callback).</para>
        /// <para>     *</para>
        /// <para>     *   This API returns a new reader instance every time it is called (like CoCreateInstance)</para>
        /// <para>     *   and so the debugger should cache the result and only request a new one when</para>
        /// <para>     *   the underlying data may have changed (i.e. a LoadClass event).</para>
        /// <para>     *</para>
        /// <para>     *   Dynamic modules do not have any symbols available until the first type has been</para>
        /// <para>     *   loaded into them (as indicated by the LoadClass callback).</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CreateReaderForInMemorySymbols(
            REFIID riid,
            out IntPtr ppObj);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugModule4 is a logical extension to ICorDebugModule.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("FF8B8EAF-25CD-4316-8859-84416DE4402E")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugModule4 {
        /// <summary>
        /// <para></para>
        /// <para>     * Query to see if the module is loaded into memory in mapped/hydrated format</para>
        /// <para>     *</para>
        /// <para>     * Arguments:</para>
        /// <para>     *     pIsMapped - BOOL to store mapping information. TRUE will represent mapped</para>
        /// <para>                      format while FALSE represents flat format.</para>
        /// <para>     * Return Value:</para>
        /// <para>     *     S_OK in successful case.</para>
        /// <para>     *     S_FALSE if they layout could not be determined.</para>
        /// <para>     * Notes:</para>
        /// <para>     *     The pIsMapped value set in pIsMapped should only be interpreted as valid</para>
        /// <para>     *     when this function returns S_OK. All other return values (including</para>
        /// <para>     *     S_FALSE) indicate that the layout could not be determined and pIsMapped</para>
        /// <para>     *     should be ignored.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT IsMappedLayout(
            out BOOL pIsMapped);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugRuntimeUnwindableFrame is a specialized interface of ICorDebugFrame for unmanaged methods</para>
    /// <para> * which requires special knowledge to unwind.  They are not jitted code.  When the debugger sees this type</para>
    /// <para> * of frames, it should use ICorDebugStackWalk::Next() to unwind, but it should do inspection itself.</para>
    /// <para> * The debugger can call ICorDebugStackWalk::GetContext() to retrieve the CONTEXT of the frame when it gets</para>
    /// <para> * an ICorDebugRuntimeUnwindableFrame.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("879CAC0A-4A53-4668-B8E3-CB8473CB187F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugRuntimeUnwindableFrame : ICorDebugFrame {

    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugModule represents a Common Language Runtime module that is loaded into a</para>
    /// <para> * specific AppDomain.  Normally this is an executable or a DLL, but it may also be</para>
    /// <para> * some other file of a multi-module assembly.  There is an ICorDebugModule instance</para>
    /// <para> * for each AppDomain a module is loaded into, even in the case of shared modules like</para>
    /// <para> * CoreLib.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("dba2d8c1-e5c5-4069-8c13-10a7c6abf43d")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugModule {
        /// <summary>
        /// <para></para>
        /// <para>     * GetProcess returns the process of which this module is a part.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetProcess(
            [Out] out IntPtr ppProcess);

        /// <summary>
        /// <para></para>
        /// <para>     * GetBaseAddress returns the base address of the module.</para>
        /// <para>     *</para>
        /// <para>     * For modules loaded from NGEN images, the base address will be 0.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetBaseAddress(
            out CORDB_ADDRESS pAddress);

        /// <summary>
        /// <para></para>
        /// <para>     * GetAssembly returns the assembly of which this module is a part.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetAssembly(
            [Out] out IntPtr ppAssembly);

        /// <summary>
        /// <para></para>
        /// <para>     * GetName returns a name identifying the module.</para>
        /// <para>     *</para>
        /// <para>     * For on-disk modules this is a full path.  For dynamic modules this</para>
        /// <para>     * is just the filename if one was provided.  Otherwise, and for other</para>
        /// <para>     * in-memory modules, this is just the simple name stored in the module's</para>
        /// <para>     * metadata.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetName(
            ULONG32 cchName,
            out ULONG32 pcchName,
            [Out] WCHAR[] szName);

        /// <summary>
        /// <para></para>
        /// <para>     * EnableJITDebugging controls whether the jitter preserves</para>
        /// <para>     * debugging information for methods within this module.</para>
        /// <para>     * If bTrackJITInfo is true, then the jitter preserves</para>
        /// <para>     * mapping information between the IL version of a function and</para>
        /// <para>     * the jitted version for functions in the module.  If bAllowJitOpts</para>
        /// <para>     * is true, then the jitter will generate code with certain (JIT-specific)</para>
        /// <para>     * optimizations.</para>
        /// <para>     *</para>
        /// <para>     * JITDebug is enabled by default for all modules loaded when the</para>
        /// <para>     * debugger is active.  Programmatically enabling/disabling these</para>
        /// <para>     * settings will override global settings.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EnableJITDebugging(
            BOOL bTrackJITInfo,
            BOOL bAllowJitOpts);

        /// <summary>
        /// <para></para>
        /// <para>     * EnableClassLoadCallbacks controls whether on not LoadClass and</para>
        /// <para>     * UnloadClass callbacks are called for the particular module.</para>
        /// <para>     * For non-dynamic modules, they are off by default.</para>
        /// <para>     * For dynamic modules, they are on by default and can not be disabled.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EnableClassLoadCallbacks(
            BOOL bClassLoadCallbacks);

        /// <summary>
        /// <para></para>
        /// <para>     * GetFunctionFromToken returns the ICorDebugFunction from</para>
        /// <para>     * metadata information. Returns CORDBG_E_FUNCTION_NOT_IL if</para>
        /// <para>     * called with a methodDef that does not refer to an IL method.</para>
        /// <para>     * In the EnC case, this will return the most recent version of the function.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetFunctionFromToken(
            mdMethodDef methodDef,
            [Out] out IntPtr ppFunction);

        /// <summary>
        /// <para></para>
        /// <para>     * NOT YET IMPLEMENTED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetFunctionFromRVA(
            CORDB_ADDRESS rva,
            [Out] out IntPtr ppFunction);

        /// <summary>
        /// <para></para>
        /// <para>     * GetClassFromToken returns the ICorDebugClass from metadata information.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetClassFromToken(
            mdTypeDef typeDef,
            [Out] out IntPtr ppClass);

        /// <summary>
        /// <para></para>
        /// <para>     * NOT YET IMPLEMENTED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CreateBreakpoint(
            [Out] out IntPtr ppBreakpoint);

        /// <summary>
        /// <para></para>
        /// <para>     * DEPRECATED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetEditAndContinueSnapshot(
            [Out] out IntPtr ppEditAndContinueSnapshot);

        /// <summary>
        /// <para></para>
        /// <para>     * Return a metadata interface pointer that can be used to examine the</para>
        /// <para>     * metadata for this module.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetMetaDataInterface(
            REFIID riid,
            [Out] out IntPtr ppObj);

        /// <summary>
        /// <para></para>
        /// <para>     * Return the token for the Module table entry for this object.  The token</para>
        /// <para>     * may then be passed to the meta data import api's.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetToken(
            out mdModule pToken);

        /// <summary>
        /// <para></para>
        /// <para>     * If this is a dynamic module, IsDynamic sets *pDynamic to true, otherwise</para>
        /// <para>     * sets *pDynamic to false.</para>
        /// <para>     * Dynamic modules can continue to grow new classes (receive LoadClass callbacks) even after</para>
        /// <para>     * the module is loaded.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT IsDynamic(
            out BOOL pDynamic);

        /// <summary>
        /// <para></para>
        /// <para>     * GetGlobalVariableValue returns a value object for the given global</para>
        /// <para>     * variable.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetGlobalVariableValue(
            mdFieldDef fieldDef,
            [Out] out IntPtr ppValue);

        /// <summary>
        /// <para></para>
        /// <para>     * GetSize returns the size, in bytes, of the module.</para>
        /// <para>     *</para>
        /// <para>     * For modules loaded from NGEN images, the size will be 0.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetSize(
            out ULONG32 pcBytes);

        /// <summary>
        /// <para></para>
        /// <para>     * If this is a module that exists only in the debuggee's memory,</para>
        /// <para>     * then pInMemory will be set to TRUE. The Runtime supports</para>
        /// <para>     * loading assemblies from raw streams of bytes. Such modules are</para>
        /// <para>     * called "in memory" modules and they have no on-disk</para>
        /// <para>     * representation.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT IsInMemory(
            out BOOL pInMemory);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugModule2 is a logical extension to ICorDebugModule.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("7FCC5FB5-49C0-41de-9938-3B88B5B9ADD7")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugModule2 {
        /// <summary>
        /// <para></para>
        /// <para>     * SetUserCode sets the user-code status of all the functions on all the classes in</para>
        /// <para>     * the module to bIsJustMyCode, except for the functions or classes in the tokens array,</para>
        /// <para>     * which it sets to !bIsJustMyCode.</para>
        /// <para>     * These settings erase all previous JMC settings in this module.</para>
        /// <para>     * JMC status can be refined by calls to SetJMCStatus on the Class and Function.</para>
        /// <para>     * Returns S_OK if all functions were set successfully,</para>
        /// <para>     * CORDBG_E_FUNCTION_NOT_DEBUGGABLE if some function to be marked TRUE was not</para>
        /// <para>     * debuggable.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetJMCStatus(
            BOOL bIsJustMyCode,
            ULONG32 cTokens,
            [Out] mdToken[] pTokens);

        /// <summary>
        /// <para></para>
        /// <para>     * ApplyChanges is called to apply an Edit and Continue delta to the running process.</para>
        /// <para>     * An EnC delta consists of a delta metadata blob (created by IMetadataEmit2::SaveDelta)</para>
        /// <para>     * and a delta IL blob (a method body stream just like the one in an on disk assembly).</para>
        /// <para>     * If this operation fails, the debug session is considered to be in an invalid state</para>
        /// <para>     * and must be restarted.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT ApplyChanges(
            ULONG cbMetadata,
            [Out] BYTE[] pbMetadata,
            ULONG cbIL,
            [Out] BYTE[] pbIL);

        /// <summary>
        /// <para></para>
        /// <para>   * SetJITCompilerFlags sets the flags that control the JIT compiler. If the set of flags is invalid,</para>
        /// <para>   * the function will fail. This function can only be called from within the true LoadModule callback</para>
        /// <para>   * for the given module. Attempts to call it after this callback has been delivered or in a "faked"</para>
        /// <para>   * LoadModule callback for debugger attach will fail.</para>
        /// <para>   </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetJITCompilerFlags(
            DWORD dwFlags);

        /// <summary>
        /// <para></para>
        /// <para>    * GetJITCompilerFlags gets the set of flags that control the JIT compiler for this module.</para>
        /// <para>    </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetJITCompilerFlags(
            out DWORD pdwFlags);

        /// <summary>
        /// <para></para>
        /// <para>     * Resolve an assembly given an AssemblyRef token. Note that</para>
        /// <para>     * this will not trigger the loading of assembly. If assembly is not yet loaded,</para>
        /// <para>     * this will return an CORDBG_E_CANNOT_RESOLVE_ASSEMBLY error</para>
        /// <para>     *</para>
        /// <para>    </para>
        /// </summary>
        [PreserveSig]
        HRESULT ResolveAssembly(
            mdToken tkAssemblyRef,
            [Out] out IntPtr ppAssembly);


    }
    /// <summary>
    /// <para></para>
    /// <para>    ICorDebugFunction represents a managed function.</para>
    /// <para>    In the non-EnC case, it is 1:1 with a methoddef metadata token.</para>
    /// <para>    For EnC, each version of a function has its own ICorDebugFunction instance.</para>
    /// <para>    EnCed functions keep the same metadata tokens, but will get new ICorDebugCode instances.</para>
    /// <para></para>
    /// <para>    ICorDebugFunction does not represent generic typeparameters. That means that there's</para>
    /// <para>    an ICDFunction for Func<T>, but not for Func<string> or Func<Bar>. Get the generic</para>
    /// <para>    parameters from ICorDebugIlFrame::EnumerateTypeParameters.</para>
    /// <para></para>
    /// </summary>
    [ComImport]
    [Guid("CC7BCAF3-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugFunction {
        /// <summary>
        /// <para></para>
        /// <para>     * GetModule returns the module for the function.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetModule(
            [Out] out IntPtr ppModule);

        /// <summary>
        /// <para></para>
        /// <para>     * GetClass returns the class for the function. Returns null if</para>
        /// <para>     * the function is not a member.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetClass(
            [Out] out IntPtr ppClass);

        /// <summary>
        /// <para></para>
        /// <para>     * GetToken returns the metadata methodDef token for the function.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetToken(
            out mdMethodDef pMethodDef);

        /// <summary>
        /// <para></para>
        /// <para>     * GetILCode returns the IL code for the function.  Returns null</para>
        /// <para>     * if there is no IL code for the function.  Note that this will</para>
        /// <para>     * get the IL code corresponding to this function's EnC version of</para>
        /// <para>     * the code in the runtime, if this function has been EnC'd.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetILCode(
            [Out] out IntPtr ppCode);

        /// <summary>
        /// <para></para>
        /// <para>     * GetNativeCode returns the native code for the function.</para>
        /// <para>     * Returns null if there is no native code for the function</para>
        /// <para>     * (i.e. it is an IL function which has not been jitted)</para>
        /// <para>     * If this function has been jitted multiple times (Eg, generics) this</para>
        /// <para>     * will return a random Native Code object.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetNativeCode(
            [Out] out IntPtr ppCode);

        /// <summary>
        /// <para></para>
        /// <para>     * CreateBreakpoint creates a breakpoint at the start of the function.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CreateBreakpoint(
            [Out] out IntPtr ppBreakpoint);

        /// <summary>
        /// <para></para>
        /// <para>     * Returns the token for the local variable signature for this function.</para>
        /// <para>     * If there is no signature (ie, the function doesn't have any local</para>
        /// <para>     * variables), then mdSignatureNil will be returned.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetLocalVarSigToken(
            out mdSignature pmdSig);

        /// <summary>
        /// <para></para>
        /// <para>     * Obtains the latest (largest) EnC version number for this function.</para>
        /// <para>     * If this function has never been edited with EnC, this will return</para>
        /// <para>     * the same value as ICorDebugFunction2::GetVersionNumber.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetCurrentVersionNumber(
            out ULONG32 pnCurrentVersion);


    }
    /// <summary>
    /// <para></para>
    /// <para>    ICorDebugFunction2 is a logical extension to ICorDebugFunction.</para>
    /// <para></para>
    /// </summary>
    [ComImport]
    [Guid("EF0C490B-94C3-4e4d-B629-DDC134C532D8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugFunction2 {
        /// <summary>
        /// <para></para>
        /// <para>     * Sets the User-code status (for JMC stepping) for this function.</para>
        /// <para>     * A JMC stepper will skip non-user code.</para>
        /// <para>     * User code must be a subset of debuggable code.</para>
        /// <para>     * Returns S_OK if successful, CORDBG_E_FUNCTION_NOT_DEBUGGABLE</para>
        /// <para>     * if bIsJustMyCode is TRUE and the function is not debuggable.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetJMCStatus(
            BOOL bIsJustMyCode);

        /// <summary>
        /// <para></para>
        /// <para>     * IsUserCode outputs whether the function is marked as user code.</para>
        /// <para>     * Always outputs FALSE for non-debuggable functions.</para>
        /// <para>     * Returns S_OK if successful.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetJMCStatus(
            out BOOL pbIsJustMyCode);

        /// <summary>
        /// <para></para>
        /// <para>     *    Not yet implemented.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EnumerateNativeCode(
            [Out] out IntPtr ppCodeEnum);

        /// <summary>
        /// <para></para>
        /// <para>     * Obtains the EnC version number of the function represented by this ICorDebugFunction2.</para>
        /// <para>     * When a function is edited with EnC, the new function has a larger version number than</para>
        /// <para>     * that of any previous version (not necessarily exactly 1 greater).</para>
        /// <para>     * This function's version number will be less than or equal to the value returned by</para>
        /// <para>     * ICorDebugFunction::GetCurrentVersionNumber.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetVersionNumber(
            out ULONG32 pnVersion);


    }
    /// <summary>
    /// <para></para>
    /// <para>ICorDebugFunction3 is a logical extension to ICorDebugFunction.</para>
    /// <para></para>
    /// </summary>
    [ComImport]
    [Guid("09B70F28-E465-482D-99E0-81A165EB0532")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugFunction3 {
        /// <summary>
        /// <para></para>
        /// <para>     * If this function has an active rejit request it will be returned in</para>
        /// <para>     * pRejitedILCode.</para>
        /// <para>     * If there is no active request (a common case) then *ppRejitedILCode = NULL</para>
        /// <para>     *</para>
        /// <para>     * A rejit request becomes active just after execution returns from the call</para>
        /// <para>     * ICorProfilerCallback4::GetReJITParameters(). It may not yet be jitted</para>
        /// <para>     * and threads may still be executing in the original version of the code.</para>
        /// <para>     *</para>
        /// <para>     * A rejit request becomes inactive during the profiler's call to</para>
        /// <para>     * ICorProfInfo::RequestRevert. Even after being reverted a thread can still</para>
        /// <para>     * be executing in the rejited code.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetActiveReJitRequestILCode(
            ICorDebugILCode ppReJitedILCode);


    }
    /// <summary>
    /// <para></para>
    /// <para>ICorDebugFunction4 is a logical extension to ICorDebugFunction.</para>
    /// <para></para>
    /// </summary>
    [ComImport]
    [Guid("72965963-34fd-46e9-9434-b817fe6e7f43")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugFunction4 {
        /// <summary>
        /// <para></para>
        /// <para>     * Sets a breakpoint at offset 0 of any current or future jitted methods.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CreateNativeBreakpoint(
            ICorDebugFunctionBreakpoint ppBreakpoint);


    }
    /// <summary>
    /// <para></para>
    /// <para>ICorDebugFunction5 is a logical extension to ICorDebugFunction.</para>
    /// <para></para>
    /// </summary>
    [ComImport]
    [Guid("9D4DAB7B-3401-4F37-BD08-CA09F3FDF10F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugFunction5 {
        /// <summary>
        /// <para></para>
        /// <para>     * Triggers a new JIT so the next time the function is called, it will be unoptimized. Will</para>
        /// <para>     * trigger a JIT even for R2R code.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT DisableOptimizations(
            );

        /// <summary>
        /// <para></para>
        /// <para>     * Indicates whether this method had optimizations disabled already.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT AreOptimizationsDisabled(
            IntPtr pOptimizationsDisabled);


    }
    /// <summary>
    /// <para></para>
    /// <para>    ICorDebugCode represents an IL or native code blob.</para>
    /// <para></para>
    /// <para>    For methods that take offsets, the units are the same as the units on the CordbCode object.</para>
    /// <para>    (eg, IL offsets for an IL code object, and native offsets for a native code object)</para>
    /// <para></para>
    /// <para>    V2 allows multiple code-regions. CordbCode presents an abstraction where these</para>
    /// <para>    are merged together in a single linear, continuous space. So if the code is split</para>
    /// <para>    with 0x5 bytes at address 0x1000, and 0x10 bytes at address 0x2000,</para>
    /// <para>    then:</para>
    /// <para>    - GetAddress() yields a start address of 0x1000.</para>
    /// <para>    - GetSize() is the size of the merged regions = 0x5+ 0x10 = 0x15 bytes.</para>
    /// <para>    - The (Offset --> Address) mapping is:</para>
    /// <para>           0x0  --> 0x1000</para>
    /// <para>           0x1  --> 0x1001</para>
    /// <para>           0x4  --> 0x1004</para>
    /// <para>           0x5  --> 0x2000</para>
    /// <para>           0x6  --> 0x2001</para>
    /// <para>           0x15 --> 0x2010</para>
    /// <para></para>
    /// <para>    A caller can get the specific code regions via ICorDebugCode2.</para>
    /// <para></para>
    /// </summary>
    [ComImport]
    [Guid("CC7BCAF4-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugCode {
        /// <summary>
        /// <para></para>
        /// <para>     * IsIL returns whether the code is IL (as opposed to native.)</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT IsIL(
            out BOOL pbIL);

        /// <summary>
        /// <para></para>
        /// <para>     * GetFunction returns the function for the code.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetFunction(
            [Out] out IntPtr ppFunction);

        /// <summary>
        /// <para></para>
        /// <para>     * GetAddress returns the address of the code.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetAddress(
            out CORDB_ADDRESS pStart);

        /// <summary>
        /// <para></para>
        /// <para>     * GetSize returns the size in bytes of the code.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetSize(
            out ULONG32 pcBytes);

        /// <summary>
        /// <para></para>
        /// <para>     * CreateBreakpoint creates a breakpoint in the function at the</para>
        /// <para>     * given offset.</para>
        /// <para>     *</para>
        /// <para>     * If this code is IL code, and there is a jitted native version</para>
        /// <para>     * of the code, the breakpoint will be applied in the jitted code</para>
        /// <para>     * as well.  (The same is true if the code is later jitted.)</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CreateBreakpoint(
            ULONG32 offset,
            [Out] out IntPtr ppBreakpoint);

        /// <summary>
        /// <para></para>
        /// <para>     * GetCode returns the code of the method, suitable for disassembly.  Note</para>
        /// <para>     * that instruction boundaries aren't checked.</para>
        /// <para>     * This glues together multiple code-regions into a single binary stream.</para>
        /// <para>     * Caller must use ICorDebugCode2::GetCodeChunks to get (start,size) for</para>
        /// <para>     * code chunks to be able to properly resolve addresses embedded in the instructions.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetCode(
            ULONG32 startOffset,
            ULONG32 endOffset,
            ULONG32 cBufferAlloc,
            [Out] BYTE[] buffer,
            out ULONG32 pcBufferSize);

        /// <summary>
        /// <para></para>
        /// <para>     * GetVersionNumber returns the 1 based number identifying the</para>
        /// <para>     * version of the code that this ICorDebugCode corresponds to.  The</para>
        /// <para>     * version number is incremented each time the function is Edit-And-</para>
        /// <para>     * Continue'd.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetVersionNumber(
            out ULONG32 nVersion);

        /// <summary>
        /// <para></para>
        /// <para>     * GetILToNativeMapping returns a map from IL offsets to native</para>
        /// <para>     * offsets for this code. An array of COR_DEBUG_IL_TO_NATIVE_MAP</para>
        /// <para>     * structs will be returned, and some of the ilOffsets in this array</para>
        /// <para>     * map be the values specified in CorDebugIlToNativeMappingTypes.</para>
        /// <para>     *</para>
        /// <para>     * Note: this method is only valid for ICorDebugCodes representing</para>
        /// <para>     * native code that was jitted from IL code.</para>
        /// <para>     * Note: There is no ordering to the array of elements returned, nor</para>
        /// <para>     * should you assume that there is or will be.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetILToNativeMapping(
            ULONG32 cMap,
            out ULONG32 pcMap,
            [Out] COR_DEBUG_IL_TO_NATIVE_MAP[] map);

        /// <summary>
        /// <para></para>
        /// <para>     * Not implemented.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetEnCRemapSequencePoints(
            ULONG32 cMap,
            out ULONG32 pcMap,
            [Out] ULONG32[] offsets);


    }
    [ComImport]
    [Guid("5F696509-452F-4436-A3FE-4D11FE7E2347")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugCode2 {
        [PreserveSig]
        HRESULT GetCodeChunks(
            ULONG32 cbufSize,
            out ULONG32 pcnumChunks,
            [Out] CodeChunkInfo[] chunks);

        [PreserveSig]
        HRESULT GetCompilerFlags(
            out DWORD pdwFlags);


    }
    [ComImport]
    [Guid("D13D3E88-E1F2-4020-AA1D-3D162DCBE966")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugCode3 {
        /// <summary>
        /// <para></para>
        /// <para>     *  For the specified IL offset, obtains the native offset where a breakpoint should</para>
        /// <para>     *  be placed so that the debugger can obtain the return value from a function.</para>
        /// <para>     *  The provided IL offset should be at a function call site, if not the API will fail.</para>
        /// <para>     *  If the function call doesn't return a value the API will fail.</para>
        /// <para>     *</para>
        /// <para>     *  Returns:</para>
        /// <para>     *    S_OK - on success.</para>
        /// <para>     *    CORDBG_E_INVALID_OPCODE - If the given IL offset site was not a call instruction</para>
        /// <para>     *                              or if the function returns "void".</para>
        /// <para>     *    CORDBG_E_UNSUPPORTED - If the given IL offset is a proper call, but the return</para>
        /// <para>     *                           type is unsupported for getting return value.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetReturnValueLiveOffset(
            ULONG32 ILoffset,
            ULONG32 bufferSize,
            out ULONG32 pFetched,
            [Out] ULONG32[] pOffsets);


    }
    [ComImport]
    [Guid("18221fa4-20cb-40fa-b19d-9f91c4fa8c14")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugCode4 {
        /// <summary>
        /// <para></para>
        /// <para>     * EnumerateVariableHomes - gives an enum for local variables and arguments</para>
        /// <para>     * in the function.</para>
        /// <para>     * This may include multiple ICorDebugVariableHomes for the same slot or</para>
        /// <para>     * argument index if they have different homes at different points in the</para>
        /// <para>     * function.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EnumerateVariableHomes(
            [Out] out IntPtr ppEnum);


    }
    [ComImport]
    [Guid("598D46C2-C877-42A7-89D2-3D0C7F1C1264")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugILCode {
        /// <summary>
        /// <para></para>
        /// <para>     * Returns a list of EH clauses that were defined for this IL. The EH clause information</para>
        /// <para>     * is defined by the CLI specification.</para>
        /// <para>     * If cClauses is 0 and pcClauses is non-NULL, *pcClauses will be set to the number of</para>
        /// <para>     * available EH clauses.</para>
        /// <para>     * If cClauses is non-zero it represents the storage capacity of the clauses array, which</para>
        /// <para>     * be filled with at most cClauses entries. *pcClauses will be set to the number of clauses</para>
        /// <para>     * actually written into clauses array.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetEHClauses(
            ULONG32 cClauses,
            out ULONG32 pcClauses,
            [Out] CorDebugEHClause[] clauses);


    }
    [ComImport]
    [Guid("46586093-D3F5-4DB6-ACDB-955BCE228C15")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugILCode2 {
        /// <summary>
        /// <para></para>
        /// <para>     * Returns the token for the local variable signature for this function.</para>
        /// <para>     * If there is no signature (ie, the function doesn't have any local</para>
        /// <para>     * variables), then mdSignatureNil will be returned.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetLocalVarSigToken(
            out mdSignature pmdSig);

        /// <summary>
        /// <para></para>
        /// <para>     * GetInstrumentedILMap returns a map from profiler instrumentated IL</para>
        /// <para>     * offsets to original method IL offsets.</para>
        /// <para>     *</para>
        /// <para>     * If the IL hasn't been instrumentated or the mapping wasn't provided</para>
        /// <para>     * by a profiler then this function returns S_OK and pcMap = 0.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetInstrumentedILMap(
            ULONG32 cMap,
            out ULONG32 pcMap,
            [Out] COR_IL_MAP[] map);


    }
    /// <summary>
    /// <para></para>
    /// <para> ICorDebugClass represents a Class (mdTypeDef) in the IL image.</para>
    /// <para> For generic types, it represents the generic type definition (eg. List<T>) not any of</para>
    /// <para> the specific instantiations (eg. List<int>).</para>
    /// <para></para>
    /// <para> Use ICorDebugClass2::GetParameterizedType to build an ICorDebugType from an</para>
    /// <para> ICorDebugClass and type parameters.</para>
    /// <para></para>
    /// <para> Classes live in a module and are uniquely identified by a mdTypeDef.</para>
    /// <para> In other words, you can round-trip a class like so:</para>
    /// <para>    ICorDebugClass * pClass1 = ...; // some initial class</para>
    /// <para></para>
    /// <para>    ICorDebugModule * pModule = NULL;</para>
    /// <para>    pClass1->GetModule(&pModule);</para>
    /// <para></para>
    /// <para>    mdTypeDef token;</para>
    /// <para>    pClass1->GetToken(&token);</para>
    /// <para></para>
    /// <para>    ICorDebugClass * pClass2;</para>
    /// <para>    pModule->GetClassFromToken(token, &pClass2);</para>
    /// <para>    // Now: pClass1 == pClass2</para>
    /// <para></para>
    /// <para></para>
    /// </summary>
    [ComImport]
    [Guid("CC7BCAF5-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugClass {
        /// <summary>
        /// <para></para>
        /// <para>     * GetModule returns the module for the class.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetModule(
            [Out] out IntPtr pModule);

        /// <summary>
        /// <para></para>
        /// <para>     * GetTypeDefToken returns the metadata typedef token for the class.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetToken(
            out mdTypeDef pTypeDef);

        /// <summary>
        /// <para></para>
        /// <para>     * GetStaticFieldValue returns a value object (ICorDebugValue) for the given static field</para>
        /// <para>     * variable. If the static field could possibly be relative to either</para>
        /// <para>     * a thread, context, or appdomain, then pFrame will help the debugger</para>
        /// <para>     * determine the proper value.</para>
        /// <para>     *</para>
        /// <para>     * Note that if the class accepts type parameters, then you should</para>
        /// <para>     * use GetStaticField on an appropriate ICorDebugType rather than on the</para>
        /// <para>     * ICorDebugClass.</para>
        /// <para>     *</para>
        /// <para>     * Returns:</para>
        /// <para>     *  S_OK on success.</para>
        /// <para>     *  CORDBG_E_FIELD_NOT_STATIC if the field is not static.</para>
        /// <para>     *  CORDBG_E_STATIC_VAR_NOT_AVAILABLE if field is not yet available (storage for statics</para>
        /// <para>     *    may be lazily allocated).</para>
        /// <para>     *  CORDBG_E_VARIABLE_IS_ACTUALLY_LITERAL if the field is actually a metadata literal. In this</para>
        /// <para>     *    case, the debugger should get the value from the metadata.</para>
        /// <para>     *  error on other errors.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetStaticFieldValue(
            mdFieldDef fieldDef,
            ICorDebugFrame pFrame,
            [Out] out IntPtr ppValue);


    }
    [ComImport]
    [Guid("B008EA8D-7AB1-43f7-BB20-FBB5A04038AE")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugClass2 {
        /// <summary>
        /// <para></para>
        /// <para>     * GetParameterizedType returns a type that corresponds to this class.</para>
        /// <para>     *</para>
        /// <para>     * If the class is non-generic, i.e. has no type parameters, then</para>
        /// <para>     * this simply gets the type object corresponding to the class.</para>
        /// <para>     * elementType should be set to the correct element type for the</para>
        /// <para>     * class, i.e. ELEMENT_TYPE_VALUETYPE if the class is a value type</para>
        /// <para>     * otherwise ELEMENT_TYPE_CLASS.</para>
        /// <para>     *</para>
        /// <para>     * If the class accepts type parameters, e.g. ArrayList<T>, then</para>
        /// <para>     * this function can be used to construct a type object for an</para>
        /// <para>     * instantiated type such as ArrayList<int>.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetParameterizedType(
            CorElementType elementType,
            ULONG32 nTypeArgs,
            out ICorDebugType[] ppTypeArgs,
            [Out] out IntPtr ppType);

        /// <summary>
        /// <para></para>
        /// <para>     * Sets the User-code status (for JMC stepping) for all methods</para>
        /// <para>     * in this class. This is functionally equivalent to setting the</para>
        /// <para>     * JMCStatus onall methods in this class.</para>
        /// <para>     * A JMC stepper will skip non-user code.</para>
        /// <para>     * User code must be a subset of debuggable code.</para>
        /// <para>     *</para>
        /// <para>     * Returns S_OK if all methods are set successfully.</para>
        /// <para>     * Return failure if any are not set.</para>
        /// <para>     * On failure, some may still be set.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetJMCStatus(
            BOOL bIsJustMyCode);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugEval collects functionality which requires running code</para>
    /// <para> * inside the debuggee. Note that the operations do not complete until</para>
    /// <para> * ICorDebugProcess::Continue is called, and the EvalComplete callback</para>
    /// <para> * is called.</para>
    /// <para> *</para>
    /// <para> * An ICorDebugEval object is created in the context of a specific</para>
    /// <para> * thread, which will be used to perform the evaluations.</para>
    /// <para> *</para>
    /// <para> * If you need to use this functionality without allowing other threads</para>
    /// <para> * to run, set the DebugState of the program's threads to STOP</para>
    /// <para> * before calling Continue.</para>
    /// <para> *</para>
    /// <para> * Note that since user code is running when the evaluation is in</para>
    /// <para> * progress, any debug events can occur, including class loads,</para>
    /// <para> * breakpoints, etc. Callbacks will be called normally in such a</para>
    /// <para> * case. The state of the Eval will be seen as part of the normal</para>
    /// <para> * program state inspection, the stack chain will be a CHAIN_FUNC_EVAL chain;</para>
    /// <para> * the full debugger API continues to operate as normal. Evals can even be nested.</para>
    /// <para> *</para>
    /// <para> * Also, the user code may never complete due to deadlock or infinite</para>
    /// <para> * looping. In this case you will need to Abort the Eval before</para>
    /// <para> * resuming the program.</para>
    /// <para> *</para>
    /// <para> * All objects and types used in a given func-eval must all reside within the</para>
    /// <para> * same app domain. That app-domain need not be the same as the current</para>
    /// <para> * app domain of the thread.</para>
    /// <para> *</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("CC7BCAF6-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugEval {
        /// <summary>
        /// <para></para>
        /// <para>     * CallFunction sets up a function call.  Note that if the function</para>
        /// <para>     * is virtual, this will perform virtual dispatch.  If the function is</para>
        /// <para>     * not static, then the first argument must be the "this" object.</para>
        /// <para>     * If the function is in an a different AppDomain, a transition will</para>
        /// <para>     * occur (but all arguments must also be in the target AppDomain)</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CallFunction(
            ICorDebugFunction pFunction,
            ULONG32 nArgs,
            out ICorDebugValue[] ppArgs);

        /// <summary>
        /// <para></para>
        /// <para>     * NewObject allocates and calls the constructor for an object.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT NewObject(
            ICorDebugFunction pConstructor,
            ULONG32 nArgs,
            out ICorDebugValue[] ppArgs);

        /// <summary>
        /// <para></para>
        /// <para>     * NewObjectNoConstructor allocates a new object without</para>
        /// <para>     * attempting to call any constructor on the object.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT NewObjectNoConstructor(
            ICorDebugClass pClass);

        /// <summary>
        /// <para></para>
        /// <para>     * NewString allocates a string object with the given contents.</para>
        /// <para>     * The string is always created in the AppDomain the thread is currently in.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT NewString(
            [MarshalAs(UnmanagedType.LPWStr)] string @string);

        /// <summary>
        /// <para></para>
        /// <para>     * NewArray allocates a new array with the given element type and</para>
        /// <para>     * dimensions. If the elementType is a primitive, pElementClass</para>
        /// <para>     * may be NULL. Otherwise, pElementClass should be the class of</para>
        /// <para>     * the elements of the array. Note: lowBounds is optional. If</para>
        /// <para>     * omitted, a zero lower bound for each dimension is assumed.</para>
        /// <para>     * The array is always created in the AppDomain the thread is currently in.</para>
        /// <para>     *</para>
        /// <para>     * NOTE: In the current release, rank must be 1.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT NewArray(
            CorElementType elementType,
            ICorDebugClass pElementClass,
            ULONG32 rank,
            [Out] ULONG32[] dims,
            [Out] ULONG32[] lowBounds);

        /// <summary>
        /// <para></para>
        /// <para>     * IsActive returns whether the func-eval is currently executing.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT IsActive(
            out BOOL pbActive);

        /// <summary>
        /// <para></para>
        /// <para>     * Abort aborts the current computation.  Note that in the case of nested</para>
        /// <para>     * Evals, this may fail unless it is the most recent Eval.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Abort(
            );

        /// <summary>
        /// <para></para>
        /// <para>     * GetResult returns the result of the evaluation.  This is only</para>
        /// <para>     * valid after the evaluation is completed.</para>
        /// <para>     *</para>
        /// <para>     * If the evaluation completes normally, the result will be the</para>
        /// <para>     * return value.  If it terminates with an exception, the result</para>
        /// <para>     * is the exception thrown. If the evaluation was for a new object,</para>
        /// <para>     * the return value is the reference to the object.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetResult(
            [Out] out IntPtr ppResult);

        /// <summary>
        /// <para></para>
        /// <para>     * GetThread returns the thread on which this eval will run or is running.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetThread(
            [Out] out IntPtr ppThread);

        /// <summary>
        /// <para></para>
        /// <para>     * CreateValue creates an ICorDebugValue of the given type for the</para>
        /// <para>     * sole purpose of using it in a function evaluation. These can be</para>
        /// <para>     * used to pass user constants as parameters. The value has a zero</para>
        /// <para>     * or NULL initial value. Use ICorDebugValue::SetValue to</para>
        /// <para>     * set the value.</para>
        /// <para>     *</para>
        /// <para>     * pElementClass is only required for value classes. Pass NULL</para>
        /// <para>     * otherwise.</para>
        /// <para>     *</para>
        /// <para>     * If elementType == ELEMENT_TYPE_CLASS, then you get an</para>
        /// <para>     * ICorDebugReferenceValue representing the NULL object reference.</para>
        /// <para>     * You can use this to pass NULL to evals that have object reference</para>
        /// <para>     * parameters. You cannot set the ICorDebugReferenceValue to</para>
        /// <para>     * anything... it always remains NULL.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CreateValue(
            CorElementType elementType,
            ICorDebugClass pElementClass,
            [Out] out IntPtr ppValue);


    }
    [ComImport]
    [Guid("FB0D9CE7-BE66-4683-9D32-A42A04E2FD91")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugEval2 {
        /// <summary>
        /// <para></para>
        /// <para>     * CallParameterizedFunction is like CallFunction except the function</para>
        /// <para>     * may be inside a class with type parameters, or may itself take type</para>
        /// <para>     * parameters, or both.  The type arguments should be given for the</para>
        /// <para>     * class first, then the function.</para>
        /// <para>     *</para>
        /// <para>     * If the function is in an a different AppDomain, a transition will occur.</para>
        /// <para>     * However, all type and value arguments must be in the target AppDomain.</para>
        /// <para>     *</para>
        /// <para>     * Func-eval can only be performed in limited scenarios. If Call*Function</para>
        /// <para>     * fails, then the HR makes a best effort at describing the most general</para>
        /// <para>     * possible reason for failure.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CallParameterizedFunction(
            ICorDebugFunction pFunction,
            ULONG32 nTypeArgs,
            out ICorDebugType[] ppTypeArgs,
            ULONG32 nArgs,
            out ICorDebugValue[] ppArgs);

        /// <summary>
        /// <para></para>
        /// <para>     * CreateValueForType generalizes CreateValue by allowing you to specify an</para>
        /// <para>     * arbitrary object type including constructed types such as List<int>.</para>
        /// <para>     * Once again the sole purpose is to generate a value to pass for a function evaluation.</para>
        /// <para>     *</para>
        /// <para>     * The element type of the type must be ELEMENT_TYPE_CLASS or</para>
        /// <para>     * ELEMENT_TYPE_VALUE, or one of the simple types.  You cannot use this</para>
        /// <para>     * to create array values or string values.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CreateValueForType(
            ICorDebugType pType,
            [Out] out IntPtr ppValue);

        /// <summary>
        /// <para></para>
        /// <para>    * NewParameterizedObject allocates and calls the constructor for an object.</para>
        /// <para>    * The object may be in a class that includes type parameters.</para>
        /// <para>    </para>
        /// </summary>
        [PreserveSig]
        HRESULT NewParameterizedObject(
            ICorDebugFunction pConstructor,
            ULONG32 nTypeArgs,
            out ICorDebugType[] ppTypeArgs,
            ULONG32 nArgs,
            out ICorDebugValue[] ppArgs);

        /// <summary>
        /// <para></para>
        /// <para>     * NewParameterizedObjectNoConstructor allocates a new object without</para>
        /// <para>     * attempting to call any constructor on the object.</para>
        /// <para>     * The object may be in a class that includes type parameters.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT NewParameterizedObjectNoConstructor(
            ICorDebugClass pClass,
            ULONG32 nTypeArgs,
            out ICorDebugType[] ppTypeArgs);

        /// <summary>
        /// <para></para>
        /// <para>     * NewParameterizedArray allocates a new array whose elements may be instances</para>
        /// <para>     * of a generic type.  The array is always created in the AppDomain the thread is</para>
        /// <para>     * currently in.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT NewParameterizedArray(
            ICorDebugType pElementType,
            ULONG32 rank,
            [Out] ULONG32[] dims,
            [Out] ULONG32[] lowBounds);

        /// <summary>
        /// <para></para>
        /// <para>    * NewStringWithLength allocates a string object with the given contents.</para>
        /// <para>    * The length is specified in uiLength. This is used for user to pass in null</para>
        /// <para>    * embedded string. If the string's tailing null is expected to be in</para>
        /// <para>    * the managed string, client has to ensure the length including the tailing null.</para>
        /// <para>    *</para>
        /// <para>    * The string is always created in the AppDomain the thread is currently in.</para>
        /// <para>    </para>
        /// </summary>
        [PreserveSig]
        HRESULT NewStringWithLength(
            [MarshalAs(UnmanagedType.LPWStr)] string @string,
            UINT uiLength);

        /// <summary>
        /// <para></para>
        /// <para>     * RudeAbort aborts the current computation.  Any locks the aborted</para>
        /// <para>     * eval was holding are not released, and thus the debugging session</para>
        /// <para>     * is in an unsafe state.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT RudeAbort(
            );


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugValue represents a value in the remote process.  Note that</para>
    /// <para> * the values can be both Get and Set; they are "lvalues".</para>
    /// <para> *</para>
    /// <para> * In general, ownership of a value object is passed when it is returned. The</para>
    /// <para> * recipient is responsible for removing a reference from the object when</para>
    /// <para> * finished with it.</para>
    /// <para> *</para>
    /// <para> * Depending on where the value was retrieved from, the value may not remain</para>
    /// <para> * valid after the process is resumed,</para>
    /// <para> * so in general they shouldn't be held across continues.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("CC7BCAF7-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugValue {
        /// <summary>
        /// <para></para>
        /// <para>     * GetType returns the simple type of the value.  If the object</para>
        /// <para>     * has a more complex runtime type, that type may be examined through the</para>
        /// <para>     * appropriate subclasses (e.g. ICorDebugObjectValue can get the class of</para>
        /// <para>     * an object.)</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetType(
            out CorElementType pType);

        /// <summary>
        /// <para></para>
        /// <para>     * GetSize returns the size of the value in bytes. Note that for reference</para>
        /// <para>     * types this will be the size of the pointer rather than the size of</para>
        /// <para>     * the object.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetSize(
            out ULONG32 pSize);

        /// <summary>
        /// <para></para>
        /// <para>     * GetAddress returns the address of the value in the debugee</para>
        /// <para>     * process.  This might be useful information for the debugger to</para>
        /// <para>     * show.</para>
        /// <para>     *</para>
        /// <para>     * If the value is unavailable, 0 is returned. This could happen if</para>
        /// <para>     * it is at least partly in registers or stored in a GC Handle.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetAddress(
            out CORDB_ADDRESS pAddress);

        /// <summary>
        /// <para></para>
        /// <para>     * NOT YET IMPLEMENTED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CreateBreakpoint(
            [Out] out IntPtr ppBreakpoint);


    }
    [ComImport]
    [Guid("5E0B54E7-D88A-4626-9420-A691E0A78B49")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugValue2 {
        /// <summary>
        /// <para></para>
        /// <para>     * GetExactType returns the runtime type of the object in the value.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetExactType(
            [Out] out IntPtr ppType);


    }
    [ComImport]
    [Guid("565005FC-0F8A-4F3E-9EDB-83102B156595")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugValue3 {
        /// <summary>
        /// <para></para>
        /// <para>     * GetSize returns the size of the value in bytes. It has the same</para>
        /// <para>     * semantics as ICorDebugValue::GetSize except that it works</para>
        /// <para>     * for arrays >4GB.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetSize64(
            out ULONG64 pSize);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugGenericValue is a subclass of ICorDebugValue which applies to</para>
    /// <para> * all values, and can be used to get & set the value.  It is a</para>
    /// <para> * separate subinterface because it is non-remotable.</para>
    /// <para> *</para>
    /// <para> * Note that for reference types, the value is the reference rather than</para>
    /// <para> * the contents.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("CC7BCAF8-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugGenericValue : ICorDebugValue {
        /// <summary>
        /// <para></para>
        /// <para>     * GetValue copies the value into the specified buffer.  The buffer should</para>
        /// <para>     * be the appropriate size for the simple type.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetValue(
            IntPtr pTo);

        /// <summary>
        /// <para></para>
        /// <para>     * SetValue copies a new value from the specified buffer. The buffer should</para>
        /// <para>     * be the approprirate size for the simple type.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetValue(
            IntPtr pFrom);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugReferenceValue is a subclass of ICorDebugValue which applies to</para>
    /// <para> * a reference type.</para>
    /// <para> * The runtime may Garbage Collect objects once the debuggee is continued. The GC may</para>
    /// <para> * move objects around in memory.</para>
    /// <para> *</para>
    /// <para> * An ICorDebugReference will either cooperate with GCs such that its information is updated</para>
    /// <para> * after the GC, or it will be implicitly neutered before the GC.</para>
    /// <para> *</para>
    /// <para> * The ICorDebugReferenceValue interface may be implicitly neutered after the debuggee</para>
    /// <para> * has been continued. The derived ICorDebugHandleValue is not neutered until explicitly</para>
    /// <para> * released or exposed.</para>
    /// <para> *</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("CC7BCAF9-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugReferenceValue : ICorDebugValue {
        /// <summary>
        /// <para></para>
        /// <para>     * IsNull tests whether the reference is null.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT IsNull(
            out BOOL pbNull);

        /// <summary>
        /// <para></para>
        /// <para>     * GetValue returns the current address of the object referred to by this</para>
        /// <para>     * reference.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetValue(
            out CORDB_ADDRESS pValue);

        /// <summary>
        /// <para></para>
        /// <para>     * SetValue sets this reference to refer to a different address.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetValue(
            CORDB_ADDRESS value);

        /// <summary>
        /// <para></para>
        /// <para>     * Dereference returns a ICorDebugValue representing the value</para>
        /// <para>     * referenced. This is only valid while the interface has not yet been neutered.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Dereference(
            [Out] out IntPtr ppValue);

        /// <summary>
        /// <para></para>
        /// <para>     * DEPRECATED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT DereferenceStrong(
            [Out] out IntPtr ppValue);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugHeapValue is a subclass of ICorDebugValue which represents</para>
    /// <para> * a garbage collected object</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("CC7BCAFA-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugHeapValue : ICorDebugValue {
        /// <summary>
        /// <para></para>
        /// <para>     * DEPRECATED.</para>
        /// <para>     * All objects are only valid until Continue is called, at which time they are neutered.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT IsValid(
            out BOOL pbValid);

        /// <summary>
        /// <para></para>
        /// <para>     * NOT YET IMPLEMENTED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CreateRelocBreakpoint(
            [Out] out IntPtr ppBreakpoint);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugHeapValue2</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("E3AC4D6C-9CB7-43e6-96CC-B21540E5083C")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugHeapValue2 {
        /// <summary>
        /// <para></para>
        /// <para>      * Creates a handle of the given type for this heap value.</para>
        /// <para>      *</para>
        /// <para>      </para>
        /// </summary>
        [PreserveSig]
        HRESULT CreateHandle(
            CorDebugHandleType type,
            [Out] out IntPtr ppHandle);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugHeapValue3 - exposes the monitor lock properties of objects</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("A69ACAD8-2374-46e9-9FF8-B1F14120D296")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugHeapValue3 {
        /// <summary>
        /// <para></para>
        /// <para>     * Gets the owning thread for a monitor lock</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetThreadOwningMonitorLock(
            [Out] out IntPtr ppThread,
            out DWORD pAcquisitionCount);

        /// <summary>
        /// <para></para>
        /// <para>     * Gets the list of threads waiting on a monitor event</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetMonitorEventWaitList(
            [Out] out IntPtr ppThreadEnum);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugHeapValue4</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("B35DD495-A555-463B-9BE9-C55338486BB8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugHeapValue4 {
        /// <summary>
        /// <para></para>
        /// <para>      * Creates a handle of the given type for this heap value.</para>
        /// <para>      *</para>
        /// <para>      </para>
        /// </summary>
        [PreserveSig]
        HRESULT CreatePinnedHandle(
            [Out] out IntPtr ppHandle);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugObjectValue is a subclass of ICorDebugValue which applies to</para>
    /// <para> * values which contain an object.</para>
    /// <para> * An ICorDebugObjectValue becomes invalid after the debuggee is continued.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("18AD3D6E-B7D2-11d2-BD04-0000F80849BD")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugObjectValue : ICorDebugValue {
        /// <summary>
        /// <para></para>
        /// <para>     * GetClass returns the runtime class of the object in the value.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetClass(
            [Out] out IntPtr ppClass);

        /// <summary>
        /// <para></para>
        /// <para>     * GetFieldValue returns a value for the given field in the given</para>
        /// <para>     * class. The class must be on the class hierarchy of the object's</para>
        /// <para>     * class, and the field must be a field of that class.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetFieldValue(
            ICorDebugClass pClass,
            mdFieldDef fieldDef,
            [Out] out IntPtr ppValue);

        /// <summary>
        /// <para></para>
        /// <para>     * NOT YET IMPLEMENTED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetVirtualMethod(
            mdMemberRef memberRef,
            [Out] out IntPtr ppFunction);

        /// <summary>
        /// <para></para>
        /// <para>     * NOT YET IMPLEMENTED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetContext(
            [Out] out IntPtr ppContext);

        /// <summary>
        /// <para></para>
        /// <para>     * IsValueClass returns true if the class of this object is</para>
        /// <para>     * a value class.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT IsValueClass(
            out BOOL pbIsValueClass);

        /// <summary>
        /// <para></para>
        /// <para>     * DEPRECATED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetManagedCopy(
            [Out] out IntPtr ppObject);

        /// <summary>
        /// <para></para>
        /// <para>     * DEPRECATED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetFromManagedCopy(
            IntPtr pObject);


    }
    [ComImport]
    [Guid("49E4A320-4A9B-4eca-B105-229FB7D5009F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugObjectValue2 {
        /// <summary>
        /// <para></para>
        /// <para>     * GetVirtualMethodForType returns the most derived function</para>
        /// <para>     * for the given ref on this object.</para>
        /// <para>     *</para>
        /// <para>     * Note: not yet implemented.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetVirtualMethodAndType(
            mdMemberRef memberRef,
            [Out] out IntPtr ppFunction,
            [Out] out IntPtr ppType);


    }
    [ComImport]
    [Guid("3AF70CC7-6047-47F6-A5C5-090A1A622638")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugDelegateObjectValue {
        /// <summary>
        /// <para></para>
        /// <para>     * GetTarget retrieves the object on which the delegate calls the function.</para>
        /// <para>     * Returns:</para>
        /// <para>     *  - S_OK:</para>
        /// <para>     *      - The ICorDebugReferenceValue object targeted by the function.</para>
        /// <para>     *      - NULL if the delegate function is a static function or an open delegate</para>
        /// <para>     *  - HRESULT CORDBG_E_UNSUPPORTED_DELEGATE for curently unsupported delegates.</para>
        /// <para>     *      In this case, the value of ppObject should not be used. Some of these</para>
        /// <para>     *      include: Wrapper delegates, Open Virual delegates.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetTarget(
            [Out] out IntPtr ppObject);

        /// <summary>
        /// <para></para>
        /// <para>     * GetFunction returns the function that gets run by the delegate.</para>
        /// <para>    *  - S_OK:</para>
        /// <para>     *      - The ICorDebugFunction function for the function the delegate would invoke.</para>
        /// <para>     *      - There are a few cases where the ICorDebugFunction can be different from what's expected,</para>
        /// <para>     *        such as generic methods, which won't contain the instantiation.</para>
        /// <para>     *  - HRESULT CORDBG_E_UNSUPPORTED_DELEGATE for curently unsupported delegates.</para>
        /// <para>     *      In this case, the value of ppObject should not be used. Some of these</para>
        /// <para>     *      include: Wrapper delegates, Open Virual delegates.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetFunction(
            [Out] out IntPtr ppFunction);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugBoxValue is a subclass of ICorDebugValue which</para>
    /// <para> * represents a boxed value class object.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("CC7BCAFC-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugBoxValue : ICorDebugHeapValue {
        /// <summary>
        /// <para></para>
        /// <para>     * GetObject returns the value object which is in the box.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetObject(
            [Out] out IntPtr ppObject);


    }
    [ComImport]
    [Guid("CC7BCAFD-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugStringValue : ICorDebugHeapValue {
        /// <summary>
        /// <para></para>
        /// <para>     * GetLength returns the number of characters in the string.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetLength(
            out ULONG32 pcchString);

        /// <summary>
        /// <para></para>
        /// <para>     * GetString returns the contents of the string.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetString(
            ULONG32 cchString,
            out ULONG32 pcchString,
            [Out] WCHAR[] szString);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugArrayValue is a subclass of ICorDebugValue which applies</para>
    /// <para> * to values which contain an array. This interface supports both</para>
    /// <para> * single and multidimension arrays.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("0405B0DF-A660-11d2-BD02-0000F80849BD")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugArrayValue : ICorDebugHeapValue {
        /// <summary>
        /// <para></para>
        /// <para>     * GetElementType returns the simple type of the elements in the</para>
        /// <para>     * array.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetElementType(
            out CorElementType pType);

        /// <summary>
        /// <para></para>
        /// <para>     * GetRank returns the number of dimensions in the array.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetRank(
            out ULONG32 pnRank);

        /// <summary>
        /// <para></para>
        /// <para>     * GetCount returns the total number of elements in the array.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetCount(
            out ULONG32 pnCount);

        /// <summary>
        /// <para></para>
        /// <para>     * GetDimensions returns the dimensions of the array.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetDimensions(
            ULONG32 cdim,
            [Out] ULONG32[] dims);

        /// <summary>
        /// <para></para>
        /// <para>     * HasBaseIndicies returns whether or not the array has base indices.</para>
        /// <para>     * If the answer is no, then all dimensions have a base index of 0.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT HasBaseIndicies(
            out BOOL pbHasBaseIndicies);

        /// <summary>
        /// <para></para>
        /// <para>     * GetBaseIndicies returns the base index of each dimension in</para>
        /// <para>     * the array</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetBaseIndicies(
            ULONG32 cdim,
            [Out] ULONG32[] indices);

        /// <summary>
        /// <para></para>
        /// <para>     * GetElement returns a value representing the given element in the array.</para>
        /// <para>     * The indices array must not be null.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetElement(
            ULONG32 cdim,
            [Out] ULONG32[] indices,
            [Out] out IntPtr ppValue);

        /// <summary>
        /// <para></para>
        /// <para>     * GetElementAtPosition returns the element at the given position,</para>
        /// <para>     * treating the array as a zero-based, single-dimensional array.</para>
        /// <para>     *</para>
        /// <para>     * Multidimensional array layout follows the C++ style of array layout.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetElementAtPosition(
            ULONG32 nPosition,
            [Out] out IntPtr ppValue);


    }
    [ComImport]
    [Guid("50847b8d-f43f-41b0-924c-6383a5f2278b")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugVariableHome {
        /// <summary>
        /// <para></para>
        /// <para>     * GetCode - gives the ICorDebugCode instance containing this</para>
        /// <para>     * ICorDebugVariableHome.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetCode(
            [Out] out IntPtr ppCode);

        /// <summary>
        /// <para></para>
        /// <para>     * GetSlotIndex - gives the managed slot-index of a local variable.</para>
        /// <para>     * The slot-index can be used to retrieve the metadata for this local.</para>
        /// <para>     * Returns E_FAIL if the variable is a function argument.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetSlotIndex(
            out ULONG32 pSlotIndex);

        /// <summary>
        /// <para></para>
        /// <para>     * GetArgumentIndex - gives the argument index of a function argument.</para>
        /// <para>     * The argument index can be used to retrieve the metadata for this</para>
        /// <para>     * argument.</para>
        /// <para>     * Returns E_FAIL if the variable is a local variable.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetArgumentIndex(
            out ULONG32 pArgumentIndex);

        /// <summary>
        /// <para></para>
        /// <para>     * GetLiveRange - gives the native range over which this variable is live.</para>
        /// <para>     * pStartOffset is the logical offset at which the variable is first live.</para>
        /// <para>     * pEndOffset is the logical offset immediately after that at which the</para>
        /// <para>     * variable is last live.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetLiveRange(
            out ULONG32 pStartOffset,
            out ULONG32 pEndOffset);

        /// <summary>
        /// <para></para>
        /// <para>     * GetLocationType - gives the type of native location. See</para>
        /// <para>     * VariableLocationType.</para>
        /// <para>     * Returns VLT_INVALID if the variable is not stored in a register or in a</para>
        /// <para>     * register-relative memory location.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetLocationType(
            out VariableLocationType pLocationType);

        /// <summary>
        /// <para></para>
        /// <para>     * GetRegister - gives the register containing the variables with location</para>
        /// <para>     * type VLT_REGISTER, and the base register for variables with location</para>
        /// <para>     * type VLT_REGISTER_RELATIVE.</para>
        /// <para>     * Returns E_FAIL if the variable is not in a register or in a</para>
        /// <para>     * register-relative location.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetRegister(
            out CorDebugRegister pRegister);

        /// <summary>
        /// <para></para>
        /// <para>     * GetOffset - gives the offset from the base register for a variable.</para>
        /// <para>     * Returns E_FAIL if the variable is not in a register-relative memory</para>
        /// <para>     * location.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetOffset(
            out LONG pOffset);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugHandleValue represents a reference value that the debugger has</para>
    /// <para> * explicitly created a GC handle to. It does not represent GC Handles in the debuggee process,</para>
    /// <para></para>
    /// <para> * A normal ICorDebugReference becomes neutered after the debuggee has been</para>
    /// <para> * continued. A ICorDebugHandleValue will survive across continues and can be</para>
    /// <para> * dereferenced until the client explicitly disposes the handle.</para>
    /// <para> *</para>
    /// <para> *</para>
    /// <para> * ICorDebugHeapValu2::CreateHandle will create ICorDebugHandleValue</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("029596E8-276B-46a1-9821-732E96BBB00B")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugHandleValue : ICorDebugReferenceValue {
        /// <summary>
        /// <para></para>
        /// <para>      * returns the type of this handle.</para>
        /// <para>      *</para>
        /// <para>      </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetHandleType(
            out CorDebugHandleType pType);

        /// <summary>
        /// <para></para>
        /// <para>      * The final release of the interface will also dispose of the handle. This</para>
        /// <para>      * API provides the ability for client to early dispose the handle.</para>
        /// <para>      *</para>
        /// <para>      </para>
        /// </summary>
        [PreserveSig]
        HRESULT Dispose(
            );


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugContext represents a context object.</para>
    /// <para> *</para>
    /// <para> * Interface TBD.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("CC7BCB00-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugContext : ICorDebugObjectValue {

    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugComObjectValue applies to values which contain a COM object.</para>
    /// <para> * An ICorDebugComObjectValue becomes invalid after the debuggee is continued.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("5F69C5E5-3E12-42DF-B371-F9D761D6EE24")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugComObjectValue {
        /// <summary>
        /// <para></para>
        /// <para>     * GetCachedInterfaceTypes returns an enum of the types of all interfaces</para>
        /// <para>     * that are cached by the COM object.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetCachedInterfaceTypes(
            BOOL bIInspectableOnly,
            [Out] out IntPtr ppInterfacesEnum);

        /// <summary>
        /// <para></para>
        /// <para>     * GetCachedInterfacePointers returns at most celt values of the</para>
        /// <para>     * interface pointer values cached by the COM object. It fills</para>
        /// <para>     * pcEltFetched with the actual number of fetched elements.</para>
        /// <para>     * When called with NULL for ptrs, and 0 for celt, it simply returns</para>
        /// <para>     * the number of elements it needs.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetCachedInterfacePointers(
            BOOL bIInspectableOnly,
            ULONG32 celt,
            out ULONG32 pcEltFetched,
            [Out] CORDB_ADDRESS[] ptrs);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugEnum is an abstract enumerator.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("CC7BCB01-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugEnum {
        /// <summary>
        /// <para></para>
        /// <para>     * Moves the current position forward the given number of</para>
        /// <para>     * elements.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Skip(
            ULONG celt);

        /// <summary>
        /// <para></para>
        /// <para>     * Sets the position of the enumerator to the beginning of the</para>
        /// <para>     * enumeration.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Reset(
            );

        /// <summary>
        /// <para></para>
        /// <para>     * Creates another enumerator with the same current position</para>
        /// <para>     * as this one.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Clone(
            [Out] out IntPtr ppEnum);

        /// <summary>
        /// <para></para>
        /// <para>     * Gets the number of elements in the enumeration</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetCount(
            out ULONG pcelt);


    }
    [ComImport]
    [Guid("CC7BCB02-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugObjectEnum : ICorDebugEnum {
        /// <summary>
        /// <para></para>
        /// <para>     * Gets the next "celt" number of objects in the enumeration.</para>
        /// <para>     * The actual number of objects retrieved is returned in "pceltFetched".</para>
        /// <para>     * Returns S_FALSE if the actual number of objects retrieved is smaller</para>
        /// <para>     * than the number of objects requested.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Next(
            ULONG celt,
            [Out] CORDB_ADDRESS[] objects,
            out ULONG pceltFetched);


    }
    [ComImport]
    [Guid("CC7BCB03-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugBreakpointEnum : ICorDebugEnum {
        /// <summary>
        /// <para></para>
        /// <para>     * Gets the next "celt" number of breakpoints in the enumeration.</para>
        /// <para>     * The actual number of breakpoints retrieved is returned in "pceltFetched".</para>
        /// <para>     * Returns S_FALSE if the actual number of breakpoints retrieved is smaller</para>
        /// <para>     * than the number of breakpoints requested.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Next(
            ULONG celt,
            out ICorDebugBreakpoint[] breakpoints,
            out ULONG pceltFetched);


    }
    [ComImport]
    [Guid("CC7BCB04-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugStepperEnum : ICorDebugEnum {
        /// <summary>
        /// <para></para>
        /// <para>     * Gets the next "celt" number of steppers in the enumeration.</para>
        /// <para>     * The actual number of steppers retrieved is returned in "pceltFetched".</para>
        /// <para>     * Returns S_FALSE if the actual number of steppers retrieved is smaller</para>
        /// <para>     * than the number of steppers requested.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Next(
            ULONG celt,
            out ICorDebugStepper[] steppers,
            out ULONG pceltFetched);


    }
    [ComImport]
    [Guid("CC7BCB05-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugProcessEnum : ICorDebugEnum {
        /// <summary>
        /// <para></para>
        /// <para>     * Gets the next "celt" number of processes in the enumeration.</para>
        /// <para>     * The actual number of processes retrieved is returned in "pceltFetched".</para>
        /// <para>     * Returns S_FALSE if the actual number of processes retrieved is smaller</para>
        /// <para>     * than the number of processes requested.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Next(
            ULONG celt,
            out ICorDebugProcess[] processes,
            out ULONG pceltFetched);


    }
    [ComImport]
    [Guid("CC7BCB06-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugThreadEnum : ICorDebugEnum {
        /// <summary>
        /// <para></para>
        /// <para>     * Gets the next "celt" number of threads in the enumeration.</para>
        /// <para>     * The actual number of threads retrieved is returned in "pceltFetched".</para>
        /// <para>     * Returns S_FALSE if the actual number of threads retrieved is smaller</para>
        /// <para>     * than the number of threads requested.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Next(
            ULONG celt,
            out ICorDebugThread[] threads,
            out ULONG pceltFetched);


    }
    [ComImport]
    [Guid("CC7BCB07-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugFrameEnum : ICorDebugEnum {
        /// <summary>
        /// <para></para>
        /// <para>     * Gets the next "celt" number of frames in the enumeration.</para>
        /// <para>     * The actual number of frames retrieved is returned in "pceltFetched".</para>
        /// <para>     * Returns S_FALSE if the actual number of frames retrieved is smaller</para>
        /// <para>     * than the number of frames requested.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Next(
            ULONG celt,
            out ICorDebugFrame[] frames,
            out ULONG pceltFetched);


    }
    [ComImport]
    [Guid("CC7BCB08-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugChainEnum : ICorDebugEnum {
        /// <summary>
        /// <para></para>
        /// <para>     * Gets the next "celt" number of chains in the enumeration.</para>
        /// <para>     * The actual number of chains retrieved is returned in "pceltFetched".</para>
        /// <para>     * Returns S_FALSE if the actual number of chains retrieved is smaller</para>
        /// <para>     * than the number of chains requested.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Next(
            ULONG celt,
            out ICorDebugChain[] chains,
            out ULONG pceltFetched);


    }
    [ComImport]
    [Guid("CC7BCB09-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugModuleEnum : ICorDebugEnum {
        /// <summary>
        /// <para></para>
        /// <para>     * Gets the next "celt" number of modules in the enumeration.</para>
        /// <para>     * The actual number of modules retrieved is returned in "pceltFetched".</para>
        /// <para>     * Returns S_FALSE if the actual number of modules retrieved is smaller</para>
        /// <para>     * than the number of modules requested.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Next(
            ULONG celt,
            out ICorDebugModule[] modules,
            out ULONG pceltFetched);


    }
    [ComImport]
    [Guid("CC7BCB0A-8A68-11d2-983C-0000F808342D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugValueEnum : ICorDebugEnum {
        /// <summary>
        /// <para></para>
        /// <para>     * Gets the next "celt" number of values in the enumeration.</para>
        /// <para>     * The actual number of values retrieved is returned in "pceltFetched".</para>
        /// <para>     * Returns S_FALSE if the actual number of values retrieved is smaller</para>
        /// <para>     * than the number of values requested.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Next(
            ULONG celt,
            out ICorDebugValue[] values,
            out ULONG pceltFetched);


    }
    [ComImport]
    [Guid("e76b7a57-4f7a-4309-85a7-5d918c3deaf7")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugVariableHomeEnum : ICorDebugEnum {
        /// <summary>
        /// <para></para>
        /// <para>     * Next - gives the specified number of ICorDebugVariableHome instances from</para>
        /// <para>     * the enumeration, starting at the current position.</para>
        /// <para>     * celt is the number of requested instances.</para>
        /// <para>     * pceltFetched is the number of instances retrieved.</para>
        /// <para>     * returns S_FALSE if the actual number of instances retrieved is smaller</para>
        /// <para>     * than the number of instances requested.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Next(
            ULONG celt,
            out ICorDebugVariableHome[] homes,
            out ULONG pceltFetched);


    }
    [ComImport]
    [Guid("55E96461-9645-45e4-A2FF-0367877ABCDE")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugCodeEnum : ICorDebugEnum {
        /// <summary>
        /// <para></para>
        /// <para>     * Gets the next "celt" number of code objects in the enumeration.</para>
        /// <para>     * The actual number of code objects retrieved is returned in "pceltFetched".</para>
        /// <para>     * Returns S_FALSE if the actual number of code objects retrieved is smaller</para>
        /// <para>     * than the number of code objects requested.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Next(
            ULONG celt,
            out ICorDebugCode[] values,
            out ULONG pceltFetched);


    }
    [ComImport]
    [Guid("10F27499-9DF2-43ce-8333-A321D7C99CB4")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugTypeEnum : ICorDebugEnum {
        /// <summary>
        /// <para></para>
        /// <para>     * Gets the next "celt" number of types in the enumeration.</para>
        /// <para>     * The actual number of types retrieved is returned in "pceltFetched".</para>
        /// <para>     * Returns S_FALSE if the actual number of types retrieved is smaller</para>
        /// <para>     * than the number of types requested.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Next(
            ULONG celt,
            out ICorDebugType[] values,
            out ULONG pceltFetched);


    }
    /// <summary>
    /// <para></para>
    /// <para> * ICorDebugType represents an instantiated type in the debugggee.</para>
    /// <para> * Unlike ICorDebugClass, it can store type-parameter information and thus can</para>
    /// <para> * represent instantiated generic types (Eg, List<int>)</para>
    /// <para> * Use the metadata interfaces to get static (Compile-time) information about the type.</para>
    /// <para> *</para>
    /// <para> * A type (and all of its type parameters) lives in an single AppDomain and becomes</para>
    /// <para> * invalid once the containing ICorDebugAppDomain is unloaded.</para>
    /// <para> *</para>
    /// <para> * Types may be lazily loaded, so if the debugger queries for a type that hasn't been</para>
    /// <para> * loaded yet, it may be unavailable.</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("D613F0BB-ACE1-4c19-BD72-E4C08D5DA7F5")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugType {
        /// <summary>
        /// <para></para>
        /// <para>    * GetType gets the basic type of the generic parameter.  This can be used to</para>
        /// <para>    * determine if it is necessary to call GetClass to find the full information for the</para>
        /// <para>    * generic type parameter.</para>
        /// <para>    </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetType(
            out CorElementType ty);

        /// <summary>
        /// <para></para>
        /// <para>    * GetClass is used if the CorElementType returned by GetType is ELEMENT_TYPE_CLASS,</para>
        /// <para>    * ELEMENT_TYPE_VALUETYPE.  If the type is a constructed type, e.g. List<String>,</para>
        /// <para>    * then this will return the ICorDebugClass for the type constructor, i.e. "List<T>".</para>
        /// <para>    *</para>
        /// <para>    * GetClass should not be used if the element type is anything other than these two element</para>
        /// <para>    * types.  In particular, it may not be used if the element type is ELEMENT_TYPE_STRING.</para>
        /// <para>    </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetClass(
            [Out] out IntPtr ppClass);

        /// <summary>
        /// <para></para>
        /// <para>    * EnumerateTypeParameters may be used if the CorElementType</para>
        /// <para>        * returned by GetType is one of ELEMENT_TYPE_CLASS,</para>
        /// <para>        * ELEMENT_TYPE_VALUETYPE, ELEMENT_TYPE_ARRAY, ELEMENT_TYPE_SZARRAY,</para>
        /// <para>    * ELEMENT_TYPE_BYREF, ELEMENT_TYPE_PTR or ELEMENT_TYPE_FNPTR.</para>
        /// <para>        * It returns the parameters specifying further information about</para>
        /// <para>        * the type.  For example, if the type is "class Dict<String,int32>"</para>
        /// <para>    * then EnumerateTypeParameters will return "String" and "int32"</para>
        /// <para>        * in sequence.</para>
        /// <para>    *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT EnumerateTypeParameters(
            [Out] out IntPtr ppTyParEnum);

        /// <summary>
        /// <para></para>
        /// <para>    * GetFirstTypeParameter can be used in those cases where the further</para>
        /// <para>        * information about the type involves at most one type</para>
        /// <para>    * parameter.  You can determine this from the element type returned by</para>
        /// <para>        * GetType.  In particular it may be used with</para>
        /// <para>        * ELEMENT_TYPE_ARRAY, ELEMENT_TYPE_SZARRAY, ELEMENT_TYPE_BYREF</para>
        /// <para>        * or ELEMENT_TYPE_PTR.</para>
        /// <para>     * This can only be called if the type does indeed have a type-parameter.</para>
        /// <para>    </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetFirstTypeParameter(
            [Out] out IntPtr value);

        /// <summary>
        /// <para></para>
        /// <para>     * GetBase returns the ICorDebugType object for the base type of this type, if it</para>
        /// <para>     * has one, i.e. if the type is a class type.</para>
        /// <para>     * For example, if</para>
        /// <para>     *        class MyStringDict<T> : Dict<String,T></para>
        /// <para>     * then the base type of "MyStringDict<int32>" will be "Dict<String,int32>".</para>
        /// <para>     *</para>
        /// <para>     * This is a helper function - you could compute this from EnumerateTypeParameters,</para>
        /// <para>     * GetClass and the relevant metadata, but it is relatively painful: you would</para>
        /// <para>     * have to lookup the class, then the metadata of that class</para>
        /// <para>     * to find the "generic" base type, then instantiate this generic base type by</para>
        /// <para>     * looking up the type parameters to the initial type,</para>
        /// <para>     * and then perform the appropriate instantiation in the case where the class</para>
        /// <para>     * happens to be either a generic class or a normal class with a constructed type</para>
        /// <para>     * as its parent.  Looking up the base types is useful to implement common</para>
        /// <para>     * debugger functionality, e.g. printing out all the fields of an object, including its</para>
        /// <para>     * superclasses.</para>
        /// <para>     *</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetBase(
            [Out] out IntPtr pBase);

        /// <summary>
        /// <para></para>
        /// <para>     * GetStaticFieldValue returns a value object (ICorDebugValue)</para>
        /// <para>         * for the given static field variable. For non-parameterized</para>
        /// <para>         * types, this is identical to calling GetStaticFieldValue on the</para>
        /// <para>         * ICorDebugClass object returned by ICorDebugType::GetClass.</para>
        /// <para>         * For parameterized types a static field value will be relative to a</para>
        /// <para>         * particular instantiation.  If in addition the static field could</para>
        /// <para>         * possibly be relative to either a thread, context, or appdomain, then pFrame</para>
        /// <para>         * will help the debugger determine the proper value.</para>
        /// <para>         *</para>
        /// <para>         * This may only be used when ICorDebugType::GetType returns</para>
        /// <para>         * ELEMENT_TYPE_CLASS or ELEMENT_TYPE_VALUETYPE.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetStaticFieldValue(
            mdFieldDef fieldDef,
            ICorDebugFrame pFrame,
            [Out] out IntPtr ppValue);

        /// <summary>
        /// <para></para>
        /// <para>     * GetRank returns the number of dimensions in an array type</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetRank(
            out ULONG32 pnRank);


    }
    [ComImport]
    [Guid("e6e91d79-693d-48bc-b417-8284b4f10fb5")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugType2 {
        /// <summary>
        /// <para></para>
        /// <para>     * GetTypeID - gives a COR_TYPEID for the ICorDebugType. This</para>
        /// <para>     * provides a mapping from the ICorDebugType, which represents a</para>
        /// <para>     * type that may or may not have been loaded into the runtime, to</para>
        /// <para>     * a COR_TYPEID, which serves as an opaque handle identifying a</para>
        /// <para>     * type loaded into the runtime. When the type that the</para>
        /// <para>     * ICorDebugType represents has not yet been loaded, this returns</para>
        /// <para>     * CORDBG_E_CLASS_NOT_LOADED. Returns CORDBG_E_UNSUPPORTED for</para>
        /// <para>     * unsupported types.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetTypeID(
            out COR_TYPEID id);


    }
    /// <summary>
    /// <para> ------------------------------------------------------------------------- *</para>
    /// <para> * DEPRECATED</para>
    /// <para> *</para>
    /// <para> * ICorDebugErrorInfoEnum interface</para>
    /// <para> *</para>
    /// <para> * ------------------------------------------------------------------------- </para>
    /// </summary>
    [ComImport]
    [Guid("F0E18809-72B5-11d2-976F-00A0C9B4D50C")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugErrorInfoEnum : ICorDebugEnum {
        /// <summary>
        /// <para></para>
        /// <para>     * DEPRECATED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Next(
            ULONG celt,
            out ICorDebugEditAndContinueErrorInfo[] errors,
            out ULONG pceltFetched);


    }
    /// <summary>
    /// <para> ------------------------------------------------------------------------- *</para>
    /// <para> * AppDomainEnum interface</para>
    /// <para> * ------------------------------------------------------------------------- </para>
    /// </summary>
    [ComImport]
    [Guid("63ca1b24-4359-4883-bd57-13f815f58744")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugAppDomainEnum : ICorDebugEnum {
        /// <summary>
        /// <para></para>
        /// <para>     * Gets the next "celt" app domains in the enumeration</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Next(
            ULONG celt,
            out ICorDebugAppDomain[] values,
            out ULONG pceltFetched);


    }
    /// <summary>
    /// <para> ------------------------------------------------------------------------- *</para>
    /// <para> * AssemblyEnum interface</para>
    /// <para> * ------------------------------------------------------------------------- </para>
    /// </summary>
    [ComImport]
    [Guid("4a2a1ec9-85ec-4bfb-9f15-a89fdfe0fe83")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugAssemblyEnum : ICorDebugEnum {
        /// <summary>
        /// <para></para>
        /// <para>     * Gets the next "celt" assemblies in the enumeration</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Next(
            ULONG celt,
            out ICorDebugAssembly[] values,
            out ULONG pceltFetched);


    }
    /// <summary>
    /// <para> ------------------------------------------------------------------------- *</para>
    /// <para> * BlockingObjectEnum interface</para>
    /// <para> * ------------------------------------------------------------------------- </para>
    /// </summary>
    [ComImport]
    [Guid("976A6278-134A-4a81-81A3-8F277943F4C3")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugBlockingObjectEnum : ICorDebugEnum {
        /// <summary>
        /// <para></para>
        /// <para>     * Gets the next "celt" blocking objects in the enumeration</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Next(
            ULONG celt,
            [Out] CorDebugBlockingObject[] values,
            out ULONG pceltFetched);


    }
    [ComImport]
    [Guid("CC726F2F-1DB7-459b-B0EC-05F01D841B42")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugMDA {
        [PreserveSig]
        HRESULT GetName(
            ULONG32 cchName,
            out ULONG32 pcchName,
            [Out] WCHAR[] szName);

        [PreserveSig]
        HRESULT GetDescription(
            ULONG32 cchName,
            out ULONG32 pcchName,
            [Out] WCHAR[] szName);

        [PreserveSig]
        HRESULT GetXML(
            ULONG32 cchName,
            out ULONG32 pcchName,
            [Out] WCHAR[] szName);

        [PreserveSig]
        HRESULT GetFlags(
            IntPtr pFlags);

        [PreserveSig]
        HRESULT GetOSThreadId(
            out DWORD pOsTid);


    }
    /// <summary>
    /// <para></para>
    /// <para> * DEPRECATED</para>
    /// <para> *</para>
    /// <para> * ICorDebugEditAndContinueErrorInfo</para>
    /// <para> *</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("8D600D41-F4F6-4cb3-B7EC-7BD164944036")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugEditAndContinueErrorInfo {
        /// <summary>
        /// <para></para>
        /// <para>     * DEPRECATED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetModule(
            [Out] out IntPtr ppModule);

        /// <summary>
        /// <para></para>
        /// <para>     * DEPRECATED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetToken(
            out mdToken pToken);

        /// <summary>
        /// <para></para>
        /// <para>     * DEPRECATED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetErrorCode(
            out HRESULT pHr);

        /// <summary>
        /// <para></para>
        /// <para>     * DEPRECATED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetString(
            ULONG32 cchString,
            out ULONG32 pcchString,
            [Out] WCHAR[] szString);


    }
    /// <summary>
    /// <para></para>
    /// <para> * DEPRECATED</para>
    /// <para> *</para>
    /// <para> * ICorDebugEditAndContinueSnapshot</para>
    /// <para> </para>
    /// </summary>
    [ComImport]
    [Guid("6DC3FA01-D7CB-11d2-8A95-0080C792E5D8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugEditAndContinueSnapshot {
        /// <summary>
        /// <para></para>
        /// <para>     * DEPRECATED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT CopyMetaData(
            IStream pIStream,
            out GUID pMvid);

        /// <summary>
        /// <para></para>
        /// <para>     * DEPRECATED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetMvid(
            out GUID pMvid);

        /// <summary>
        /// <para></para>
        /// <para>     * DEPRECATED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetRoDataRVA(
            out ULONG32 pRoDataRVA);

        /// <summary>
        /// <para></para>
        /// <para>     * DEPRECATED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT GetRwDataRVA(
            out ULONG32 pRwDataRVA);

        /// <summary>
        /// <para></para>
        /// <para>     * DEPRECATED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetPEBytes(
            IStream pIStream);

        /// <summary>
        /// <para></para>
        /// <para>     * DEPRECATED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetILMap(
            mdToken mdFunction,
            ULONG cMapSize,
            [Out] COR_IL_MAP[] map);

        /// <summary>
        /// <para></para>
        /// <para>     * DEPRECATED</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT SetPESymbolBytes(
            IStream pIStream);


    }
    [ComImport]
    [Guid("ED775530-4DC4-41F7-86D0-9E2DEF7DFC66")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugExceptionObjectCallStackEnum : ICorDebugEnum {
        /// <summary>
        /// <para></para>
        /// <para>     * Gets the next "celt" number of frames in the enumeration.</para>
        /// <para>     * The actual number of frames retrieved is returned in "pceltFetched".</para>
        /// <para>     * Returns S_FALSE if the actual number of frames retrieved is smaller</para>
        /// <para>     * than the number of frames requested.</para>
        /// <para>     </para>
        /// </summary>
        [PreserveSig]
        HRESULT Next(
            ULONG celt,
            [Out] CorDebugExceptionObjectStackFrame[] values,
            out ULONG pceltFetched);


    }
    [ComImport]
    [Guid("AE4CA65D-59DD-42A2-83A5-57E8A08D8719")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugExceptionObjectValue {
        [PreserveSig]
        HRESULT EnumerateExceptionCallStack(
            [Out] out IntPtr ppCallStackEnum);


    }
    [ComImport]
    [Guid("e3b2f332-cc46-4f1e-ab4e-5400e332195e")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICorDebugExceptionObjectValue2 {
        [PreserveSig]
        HRESULT ForceCatchHandlerFoundEvents(
            BOOL enableEvents);


    }
}
