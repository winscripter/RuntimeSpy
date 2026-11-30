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

using RuntimeSpy.Contracts.VirtualMachine;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace RuntimeSpy.VirtualMachine {
    internal unsafe sealed class VMMemory : IVMMemory, IDisposable {
        private const int Alignment = 16;

        private sealed class Block {
            public int Offset;
            public int Size;
            public bool Free;
            public bool Stack;

            public Block(int offset, int size, bool free, bool stack = false) {
                Offset = offset;
                Size = size;
                Free = free;
                Stack = stack;
            }
        }

        private readonly object sync = new();
        private readonly List<Block> blocks = new();

        private readonly byte[] ram;
        private GCHandle pin;
        private byte* baseAddress;
        private bool disposed;

        public long SizeInBytes => ram.Length;
        public byte[] RAM => ram;

        [SuppressMessage("Maintainability", "CA1512:Use ArgumentOutOfRangeException throw helper", Justification = ".ThrowIfLessThanOrEqual requires a string parameter directly which is a GC allocation even if the value isn't <= 0.")]
        public VMMemory(int size) {
            if (size <= 0)
                throw new ArgumentOutOfRangeException(nameof(size));

            ram = new byte[size];

            pin = GCHandle.Alloc(ram, GCHandleType.Pinned);
            baseAddress = (byte*)pin.AddrOfPinnedObject().ToPointer();

            blocks.Add(new Block(0, size, true));
        }

        [SuppressMessage("Maintainability", "CA1512:Use ArgumentOutOfRangeException throw helper", Justification = ".ThrowIfLessThanOrEqual requires a string parameter directly which is a GC allocation even if the value isn't <= 0.")]
        private static int Align(int size) {
            if (size <= 0)
                throw new ArgumentOutOfRangeException(nameof(size));

            return checked((size + Alignment - 1) & ~(Alignment - 1));
        }

        private void ThrowIfDisposed() {
            ObjectDisposedException.ThrowIf(disposed, this);
        }

        private void* GetPointer(int offset) {
            return baseAddress + offset;
        }

        private int GetOffset(void* data) {
            if (data == null)
                throw new ArgumentNullException(nameof(data));

            long offset = (byte*)data - baseAddress;

            if (offset < 0 || offset >= ram.Length)
                throw new ArgumentException("Pointer does not belong to this RAM.");

            return (int)offset;
        }

        private int FindBlock(int offset) {
            for (int i = 0; i < blocks.Count; i++) {
                if (blocks[i].Offset == offset)
                    return i;
            }

            return -1;
        }

        private void MergeFreeBlocks() {
            for (int i = 0; i < blocks.Count - 1;) {
                Block current = blocks[i];
                Block next = blocks[i + 1];

                if (current.Free && next.Free) {
                    current.Size += next.Size;
                    blocks.RemoveAt(i + 1);
                } else {
                    i++;
                }
            }
        }

        private void* Allocate(int size, bool zero) {
            int alignedSize = Align(size);

            lock (sync) {
                ThrowIfDisposed();

                for (int i = 0; i < blocks.Count; i++) {
                    Block block = blocks[i];

                    if (!block.Free || block.Stack || block.Size < alignedSize)
                        continue;

                    int offset = block.Offset;

                    if (block.Size > alignedSize) {
                        blocks.Insert(i + 1, new Block(
                            offset + alignedSize,
                            block.Size - alignedSize,
                            true
                        ));

                        block.Size = alignedSize;
                    }

                    block.Free = false;

                    if (zero)
                        Array.Clear(ram, offset, alignedSize);

                    return GetPointer(offset);
                }

                return null;
            }
        }

        public void* Alloc(int size) {
            return Allocate(size, false);
        }

        /// <summary>
        /// Allocates zeroed memory at a fixed guest address, for example to map a PE
        /// image at its preferred <c>ImageBase</c>. Returns null if any part of the
        /// range is already in use or lies outside RAM.
        /// </summary>
        public void* AllocAt(int offset, int size) {
            if (offset < 0 || (offset % Alignment) != 0)
                throw new ArgumentOutOfRangeException(nameof(offset), "The address must be non-negative and 16-byte aligned.");

            int alignedSize = Align(size);

            lock (sync) {
                ThrowIfDisposed();

                for (int i = 0; i < blocks.Count; i++) {
                    Block block = blocks[i];

                    if (!block.Free || block.Stack)
                        continue;

                    long blockEnd = (long)block.Offset + block.Size;
                    long end = (long)offset + alignedSize;

                    if (offset < block.Offset || end > blockEnd)
                        continue;

                    int before = offset - block.Offset;
                    int after = (int)(blockEnd - end);
                    int blockStart = block.Offset;

                    block.Offset = offset;
                    block.Size = alignedSize;
                    block.Free = false;

                    if (after > 0)
                        blocks.Insert(i + 1, new Block((int)end, after, true));

                    if (before > 0)
                        blocks.Insert(i, new Block(blockStart, before, true));

                    Array.Clear(ram, offset, alignedSize);
                    return GetPointer(offset);
                }

                return null;
            }
        }

        /// <summary>
        /// Converts a pointer into this RAM to the guest address the CPU uses.
        /// </summary>
        public ulong ToGuestAddress(void* data) {
            lock (sync) {
                ThrowIfDisposed();
                return (ulong)GetOffset(data);
            }
        }

        public void* Allocz(int size) {
            return Allocate(size, true);
        }

        public void* Alloca(int size) {
            int alignedSize = Align(size);

            lock (sync) {
                ThrowIfDisposed();

                if (blocks.Count == 0)
                    return null;

                Block last = blocks[blocks.Count - 1];

                // Stack allocations grow backwards from the end of RAM.
                if (!last.Free || last.Size < alignedSize)
                    return null;

                int offset = last.Offset + last.Size - alignedSize;

                last.Size -= alignedSize;

                if (last.Size == 0)
                    blocks.RemoveAt(blocks.Count - 1);

                blocks.Add(new Block(offset, alignedSize, false, true));

                return GetPointer(offset);
            }
        }

        public void Free(void* data) {
            if (data == null)
                return;

            lock (sync) {
                ThrowIfDisposed();

                int offset = GetOffset(data);
                int index = FindBlock(offset);

                if (index < 0)
                    throw new ArgumentException("Invalid allocation pointer.");

                Block block = blocks[index];

                if (block.Free || block.Stack)
                    throw new InvalidOperationException("Invalid heap free.");

                block.Free = true;

                MergeFreeBlocks();
            }
        }

        public void Freea(void* data) {
            if (data == null)
                return;

            lock (sync) {
                ThrowIfDisposed();

                int offset = GetOffset(data);

                if (blocks.Count == 0)
                    throw new InvalidOperationException("No stack allocations exist.");

                Block last = blocks[blocks.Count - 1];

                if (!last.Stack || last.Offset != offset)
                    throw new InvalidOperationException("Stack allocations must be freed in reverse order.");

                blocks.RemoveAt(blocks.Count - 1);

                if (blocks.Count > 0 && blocks[blocks.Count - 1].Free) {
                    Block previous = blocks[blocks.Count - 1];
                    previous.Size += last.Size;
                } else {
                    blocks.Add(new Block(last.Offset, last.Size, true));
                }

                MergeFreeBlocks();
            }
        }

        public void* Realloc(void* data, int len) {
            if (data == null)
                return len == 0 ? null : Alloc(len);

            if (len == 0) {
                Free(data);
                return null;
            }

            int alignedSize = Align(len);

            lock (sync) {
                ThrowIfDisposed();

                int offset = GetOffset(data);
                int index = FindBlock(offset);

                if (index < 0)
                    throw new ArgumentException("Invalid allocation pointer.");

                Block block = blocks[index];

                if (block.Free || block.Stack)
                    throw new InvalidOperationException("Invalid realloc pointer.");

                int oldSize = block.Size;

                // Shrinking the allocation.
                if (alignedSize <= oldSize) {
                    if (alignedSize < oldSize) {
                        block.Size = alignedSize;

                        blocks.Insert(index + 1, new Block(
                            offset + alignedSize,
                            oldSize - alignedSize,
                            true
                        ));

                        MergeFreeBlocks();
                    }

                    return data;
                }

                if (index + 1 < blocks.Count) {
                    Block next = blocks[index + 1];

                    if (next.Free && !next.Stack &&
                        block.Size + next.Size >= alignedSize) {

                        int required = alignedSize - block.Size;

                        block.Size = alignedSize;
                        next.Offset += required;
                        next.Size -= required;

                        if (next.Size == 0)
                            blocks.RemoveAt(index + 1);

                        return data;
                    }
                }

                void* replacement = Allocate(len, false);

                if (replacement == null)
                    return null;

                Buffer.MemoryCopy(data, replacement, alignedSize, oldSize);

                block.Free = true;
                MergeFreeBlocks();

                return replacement;
            }
        }

        public void Dispose() {
            lock (sync) {
                if (disposed)
                    return;

                disposed = true;
                baseAddress = null;

                if (pin.IsAllocated)
                    pin.Free();
            }

            GC.SuppressFinalize(this);
        }
    }
}
