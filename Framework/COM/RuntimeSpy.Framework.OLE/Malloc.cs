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
using System.Buffers;
using System.Collections.Generic;
using System.ComponentModel.Composition;

namespace RuntimeSpy.OLE {
    /// <summary>
    /// Implementation of the OLE Malloc service based on managed memory-pooling.
    /// </summary>
    public sealed unsafe class Malloc : IMalloc {
        struct MemoryEntry {
            public MemoryHandle Handle;
            public IMemoryOwner<byte> Owner;

            public MemoryEntry(MemoryHandle handle, IMemoryOwner<byte> owner) {
                Handle = handle;
                Owner = owner;
            }
        }

        readonly Dictionary<IntPtr, MemoryEntry> allocatorTable = new();
        readonly MemoryPool<byte> pool;
        static readonly object syncRoot = new();

        [ImportingConstructor]
        public Malloc(MemoryPool<byte> pool) {
            this.pool = pool;
        }

        public IntPtr Alloc(IntPtr cb) {
            lock (syncRoot) {
                long size = cb.ToInt64();

                if (size < 0 || size > int.MaxValue) {
                    return IntPtr.Zero;
                }

                try {
                    IMemoryOwner<byte> owner = pool.Rent(cb.ToInt32());
                    Memory<byte> allocatedMemory = owner.Memory;

                    // MemoryPool<T> has NO GUARANTEE that the GC won't move stuff
                    // around the memory in the resulting allocated memory.
                    //
                    // It could move memory, so we cannot return the address
                    // directly, because it could be a valid address **at first**,
                    // but later during the GC phase the returned address could no
                    // longer be valid as the GC has moved the original memory elsewhere.
                    MemoryHandle pinned = allocatedMemory.Pin();
                    IntPtr address = (IntPtr)pinned.Pointer;

                    allocatorTable[address] = new(pinned, owner);
                    return address;
                } catch (OutOfMemoryException) {
                    return IntPtr.Zero;
                }
            }
        }

        public IntPtr Realloc(IntPtr pv, IntPtr cb) {
            lock (syncRoot) {
                long size = cb.ToInt64();

                if (size < 0 || size > int.MaxValue) {
                    return IntPtr.Zero;
                }

                if (pv == IntPtr.Zero) {
                    return Alloc(cb);
                }

                if (size == 0) {
                    Free(pv);
                    return IntPtr.Zero;
                }

                if (!allocatorTable.TryGetValue(pv, out MemoryEntry oldEntry)) {
                    return IntPtr.Zero;
                }

                IMemoryOwner<byte>? newOwner = null;
                MemoryHandle newHandle = default;
                bool committed = false;

                try {
                    newOwner = pool.Rent((int)size);
                    newHandle = newOwner.Memory.Pin();

                    IntPtr newAddress = (IntPtr)newHandle.Pointer;

                    // Preserve as much of the old allocation as possible.
                    int copyLength = Math.Min(oldEntry.Owner.Memory.Length, (int)size);
                    oldEntry.Owner.Memory.Span[..copyLength].CopyTo(newOwner.Memory.Span);

                    // Register the new allocation before releasing the old one.
                    allocatorTable.Add(newAddress, new(newHandle, newOwner));

                    committed = true;

                    // Free up the old one
                    allocatorTable.Remove(pv);
                    oldEntry.Handle.Dispose();
                    oldEntry.Owner.Dispose();

                    return newAddress;
                } catch (OutOfMemoryException) {
                    return IntPtr.Zero;
                } finally {
                    if (!committed) {
                        newHandle.Dispose();
                        newOwner?.Dispose();
                    }
                }
            }
        }

        public void Free(IntPtr pv) {
            lock (syncRoot) {
                if (allocatorTable.Remove(pv, out MemoryEntry entry)) {
                    entry.Handle.Dispose();
                    entry.Owner.Dispose();
                }
            }
        }

        public IntPtr GetSize(IntPtr pv) {
            if (allocatorTable.TryGetValue(pv, out MemoryEntry entry)) {
                return (IntPtr)entry.Owner.Memory.Length;
            }

            return IntPtr.Zero;
        }

        public int DidAlloc(IntPtr pv) {
            return allocatorTable.ContainsKey(pv) ? 1 : 0;
        }

        public void HeapMinimize() {
            lock (syncRoot) {
                allocatorTable.TrimExcess();
            }
        }
    }
}
