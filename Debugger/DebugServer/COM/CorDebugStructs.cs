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
using BOOL = System.UInt32;
using CORDB_ADDRESS = System.UInt64;
using CorElementType = System.UInt64;
using DWORD = System.UInt32;
using mdFieldDef = System.UInt32;
using mdMethodDef = System.UInt32;
using ULONG = System.UInt64;
using ULONG32 = System.UInt32;
using ULONG64 = System.UInt64;
using UINT64 = System.UInt64;

namespace DebugServer.COM {
    public struct COR_IL_MAP {
        public ULONG32 oldOffset, newOffset;
        public BOOL fAccurate;
    }

    public struct COR_DEBUG_IL_TO_NATIVE_MAP {
        public ULONG32 ilOffset, nativeStartOffset, nativeEndOffset;
    }

    public struct CorDebugBlockingObject {
        public IntPtr pBlockingObject; // ICorDebugValue
        public DWORD dwTimeout;
        public CorDebugBlockingReason blockingReason;
    }

    public struct CorDebugExceptionObjectStackFrame {
        public IntPtr pModule; // ICorDebugModule
        public CORDB_ADDRESS ip;
        public mdMethodDef methodDef;
        public BOOL isLastForeignExceptionFrame;
    }

    public struct CorDebugGuidToTypeMapping {
        public Guid iid;
        public IntPtr pType; // ICorDebugType
    }

    public struct COR_VERSION {
        public DWORD dwMajor, dwMinor, dwBuild, dwSubBuild;
    }

    public struct COR_TYPEID {
        public UINT64 token1, token2;
    }

    public struct COR_HEAPOBJECT {
        public CORDB_ADDRESS address;  // The address (in memory) of the object.
        public ULONG64 size;           // The total size of the object.
        public COR_TYPEID type;        // The fully instantiated type of the object.
    }

    public struct COR_SEGMENT {
        public CORDB_ADDRESS start;          // The start address of the segment.
        public CORDB_ADDRESS end;            // The end address of the segment.
        public CorDebugGenerationTypes type; // The generation of the segment.
        public ULONG heap;                   // The heap the segment resides in.
    }

    public struct COR_HEAPINFO {
        public BOOL areGCStructuresValid;  // TRUE if it's ok to walk the heap, FALSE otherwise.
        public DWORD pointerSize;          // The size of pointers on the target architecture in bytes.
        public DWORD numHeaps;             // The number of logical GC heaps in the process.
        public BOOL concurrent;            // Is the GC concurrent?
        public CorDebugGCType gcType;      // Workstation or Server?
    }

    public struct COR_GC_REFERENCE {
        public IntPtr Domain;         // The AppDomain of the handle/object, may be null. ICorDebugAppDomain
        public IntPtr Location;           // A reference to the object. ICorDebugValue
        public CorGCReferenceType Type;            // Where the root came from.
        public UINT64 ExtraData;
    }

    public struct COR_ARRAY_LAYOUT {
        public COR_TYPEID componentID; // The type of objects the array contains

        public CorElementType componentType;  // Whether the component itself is a GC reference, value class, or primitive

        public ULONG32 firstElementOffset; // The offset to the first element
        public ULONG32 elementSize;     // The size of each element
        public ULONG32 countOffset;     // The offset to the number of elements in the array.

        // For multidimensional arrays (works with normal arrays too).
        public ULONG32 rankSize;       // The size of the rank
        public ULONG32 numRanks;       // The number of ranks in the array (1 for array, N for multidimensional array)
        public ULONG32 rankOffset;     // The offset at which the ranks start
    }

    public struct COR_TYPE_LAYOUT {
        public COR_TYPEID parentID;
        public ULONG32 objectSize;
        public ULONG32 numFields;
        public ULONG32 boxOffset;
        public CorElementType type;
    }

    public struct COR_FIELD {
        public mdFieldDef token;   // FieldDef token to get the field info
        public ULONG32 offset;     // Offset in object of data.
        public COR_TYPEID id;      // TYPEID of the field

        public CorElementType fieldType;
    }

    public struct COR_MEMORY_RANGE {
        public CORDB_ADDRESS start;          // The start address of the range.
        public CORDB_ADDRESS end;            // The end address of the range.
    }

    public struct COR_ACTIVE_FUNCTION {
        public IntPtr pAppDomain;   // Pointer to the owning AppDomain of the below IL Offset. ICorDebugAppDomain
        public IntPtr pModule;         // Pointer to the owning Module of the below IL Offset. ICorDebugModule
        public IntPtr pFunction;    // Pointer to the owning Function of the below IL Offset. ICorDebugFunction
        public ULONG32 ilOffset;                 // IL Offset of the frame.
        public ULONG32 flags;                    // Bit mask of flags, currently unused.  Reserved.
    }

    public struct CodeChunkInfo {
        public CORDB_ADDRESS startAddr;
        public ULONG32 length;
    }

    public struct CorDebugEHClause {
        public ULONG32 Flags;
        public ULONG32 TryOffset;
        public ULONG32 TryLength;
        public ULONG32 HandlerOffset;
        public ULONG32 HandlerLength;
        public ULONG32 ClassToken;
        public ULONG32 FilterOffset;
    }

    public struct COR_DEBUG_STEP_RANGE {
        public ULONG32 startOffset, endOffset;
    }
}
