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

namespace RuntimeSpy.VirtualMachine.Memory {
    /// <summary>
    /// The outcome of resizing a heap block.
    /// </summary>
    internal enum HeapReallocationResult {
        Success,

        /// <summary>
        /// The heap or the block doesn't exist.
        /// </summary>
        InvalidPointer,

        /// <summary>
        /// There isn't enough memory, or the block can't grow in place when it must.
        /// </summary>
        NoMemory
    }

    /// <summary>
    /// The process's heaps (HeapCreate, HeapAlloc and friends), built on the address space.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Block bookkeeping lives in the host, not next to the blocks in guest memory as on
    /// Windows, so a program can overwrite its own data but never corrupt the allocator.
    /// </para>
    /// <para>
    /// A heap is made of segments: committed regions that blocks are carved from,
    /// first fit, with freed blocks merged with their free neighbors. Growable heaps
    /// start with a 64 KiB segment and add bigger ones as needed; large blocks get a
    /// region of their own. Fixed-size heaps have exactly one segment.
    /// </para>
    /// <para>
    /// The numbers of heaps and of live blocks are capped, so a program can't make the
    /// host's bookkeeping grow without bound by allocating tiny blocks; the memory
    /// itself is already limited by the address space's commit limit.
    /// </para>
    /// </remarks>
    internal sealed class HeapManager {
        public const int MaxHeaps = 4096;
        public const int MaxAllocations = 1 << 20;

        private const ulong InitialSegmentSize = 64 * 1024;
        private const ulong MaxSegmentSize = 4 * 1024 * 1024;

        /// <summary>
        /// Blocks this big or bigger get a region of their own in growable heaps.
        /// </summary>
        private const ulong LargeBlockThreshold = 512 * 1024;

        private const int CopyChunkSize = 64 * 1024;

        private struct FreeRange {
            public ulong Address;
            public ulong Size;
        }

        private sealed class Segment {
            public ulong Base { get; set; }
            public ulong Size { get; set; }

            /// <summary>
            /// Free ranges, sorted by address, never adjacent to each other.
            /// </summary>
            public List<FreeRange> Free { get; } = new();
        }

        private sealed class Block {
            public ulong Address { get; set; }

            /// <summary>
            /// Bytes the block occupies: the requested size, aligned, with a minimum.
            /// </summary>
            public ulong Capacity { get; set; }

            /// <summary>
            /// The size the program asked for, which HeapSize reports.
            /// </summary>
            public ulong Size { get; set; }

            /// <summary>
            /// The segment the block was carved from, or null for a large block with a region of its own.
            /// </summary>
            public Segment? Segment { get; set; }
        }

        private sealed class Heap {
            public List<Segment> Segments { get; } = new();
            public Dictionary<ulong, Block> Blocks { get; } = new();
            public bool Growable { get; set; }
            public bool GeneratesExceptions { get; set; }
            public PageProtection Protection { get; set; }
            public ulong NextSegmentSize { get; set; }
        }

        private readonly GuestMemory memory;
        private readonly ulong alignment;
        private readonly Dictionary<ulong, Heap> heaps = new();
        private int blockCount;

        /// <summary>
        /// Creates the heap manager for a process, with no heaps.
        /// </summary>
        /// <param name="memory">The program's memory.</param>
        /// <param name="bitness">The program's bitness: blocks are 8-byte aligned for 32-bit programs and 16-byte aligned for 64-bit ones.</param>
        public HeapManager(GuestMemory memory, int bitness) {
            this.memory = memory;
            alignment = bitness == 32 ? 8UL : 16UL;
        }

        private VirtualMemory Space => memory.AddressSpace;

        /// <summary>
        /// Creates a heap.
        /// </summary>
        /// <param name="maximumSize">0 for a growable heap, otherwise the heap's fixed size.</param>
        /// <param name="executable">Whether the heap's memory is executable (HEAP_CREATE_ENABLE_EXECUTE).</param>
        /// <param name="generatesExceptions">Whether failures raise STATUS_NO_MEMORY (HEAP_GENERATE_EXCEPTIONS).</param>
        /// <param name="handle">The heap's handle: the address of its first segment.</param>
        /// <returns>False if there isn't enough memory or there are too many heaps.</returns>
        public bool TryCreateHeap(ulong maximumSize, bool executable, bool generatesExceptions, out ulong handle) {
            handle = 0;

            if (heaps.Count >= MaxHeaps || maximumSize > Space.MaxAddress)
                return false;

            Heap heap = new() {
                Growable = maximumSize == 0,
                GeneratesExceptions = generatesExceptions,
                Protection = executable ? PageProtection.All : PageProtection.ReadWrite,
                NextSegmentSize = InitialSegmentSize * 2,
            };

            ulong firstSegmentSize = heap.Growable ? InitialSegmentSize : AlignUp(maximumSize, VirtualMemory.PageSize);
            Segment? segment = TryCreateSegment(firstSegmentSize, heap.Protection);

            if (segment is null)
                return false;

            heap.Segments.Add(segment);
            handle = segment.Base;
            heaps.Add(handle, heap);
            return true;
        }

        /// <summary>
        /// Destroys a heap, releasing all its memory.
        /// </summary>
        /// <param name="handle">The heap's handle.</param>
        /// <returns>False if there is no such heap.</returns>
        public bool TryDestroyHeap(ulong handle) {
            if (!heaps.Remove(handle, out Heap? heap))
                return false;

            foreach (Block block in heap.Blocks.Values) {
                if (block.Segment is null)
                    Space.Release(block.Address);
            }

            foreach (Segment segment in heap.Segments)
                Space.Release(segment.Base);

            blockCount -= heap.Blocks.Count;
            return true;
        }

        /// <summary>
        /// Whether <paramref name="handle"/> is a heap.
        /// </summary>
        /// <param name="handle">The handle.</param>
        /// <returns>Whether the heap exists.</returns>
        public bool IsHeap(ulong handle) => heaps.ContainsKey(handle);

        /// <summary>
        /// Whether a heap was created with HEAP_GENERATE_EXCEPTIONS.
        /// </summary>
        /// <param name="handle">The heap's handle.</param>
        /// <returns>False if it wasn't, or there is no such heap.</returns>
        public bool GeneratesExceptions(ulong handle) => heaps.TryGetValue(handle, out Heap? heap) && heap.GeneratesExceptions;

        /// <summary>
        /// Allocates a block.
        /// </summary>
        /// <param name="handle">The heap's handle.</param>
        /// <param name="size">Size in bytes; 0 gives a valid, empty block.</param>
        /// <param name="zero">Whether to zero the block (HEAP_ZERO_MEMORY).</param>
        /// <param name="address">The block's address, aligned to 8 or 16 bytes.</param>
        /// <returns>False if there is no such heap or not enough memory.</returns>
        /// <exception cref="VMAccessViolationException">The block couldn't be zeroed because the program made heap memory inaccessible.</exception>
        public bool TryAllocate(ulong handle, ulong size, bool zero, out ulong address) {
            address = 0;

            if (!heaps.TryGetValue(handle, out Heap? heap) || blockCount >= MaxAllocations || size > Space.MaxAddress)
                return false;

            ulong capacity = GetCapacity(size);
            Block block;

            if (heap.Growable && capacity >= LargeBlockThreshold) {
                capacity = AlignUp(capacity, VirtualMemory.PageSize);

                if (Space.Reserve(0, capacity, heap.Protection, RegionType.Private, out ulong region) != MemoryResult.Success)
                    return false;

                if (Space.Commit(region, capacity, heap.Protection, out _) != MemoryResult.Success) {
                    Space.Release(region);
                    return false;
                }

                // A fresh region is already zero.
                block = new Block { Address = region, Capacity = capacity, Size = size };
            } else {
                if (!TryCarve(heap, capacity, out ulong carved, out Segment? segment))
                    return false;

                block = new Block { Address = carved, Capacity = capacity, Size = size, Segment = segment };

                if (zero)
                    Fill(carved, capacity);
            }

            heap.Blocks.Add(block.Address, block);
            blockCount++;
            address = block.Address;
            return true;
        }

        /// <summary>
        /// Frees a block.
        /// </summary>
        /// <param name="handle">The heap's handle.</param>
        /// <param name="address">The block's address, as an allocation returned it.</param>
        /// <returns>False if there is no such heap or block.</returns>
        public bool TryFree(ulong handle, ulong address) {
            if (!heaps.TryGetValue(handle, out Heap? heap) || !heap.Blocks.Remove(address, out Block? block))
                return false;

            if (block.Segment is null)
                Space.Release(block.Address);
            else
                ReturnRange(block.Segment, block.Address, block.Capacity);

            blockCount--;
            return true;
        }

        /// <summary>
        /// Gets the size a block was allocated or last resized with.
        /// </summary>
        /// <param name="handle">The heap's handle.</param>
        /// <param name="address">The block's address.</param>
        /// <param name="size">The size in bytes.</param>
        /// <returns>False if there is no such heap or block.</returns>
        public bool TryGetSize(ulong handle, ulong address, out ulong size) {
            size = 0;

            if (!heaps.TryGetValue(handle, out Heap? heap) || !heap.Blocks.TryGetValue(address, out Block? block))
                return false;

            size = block.Size;
            return true;
        }

        /// <summary>
        /// Resizes a block: in place if it fits (shrinking always does, growing does if
        /// the space after it is free), otherwise by moving it, keeping its contents.
        /// </summary>
        /// <param name="handle">The heap's handle.</param>
        /// <param name="address">The block's address.</param>
        /// <param name="size">The new size in bytes.</param>
        /// <param name="zero">Whether to zero the bytes added beyond the old size (HEAP_ZERO_MEMORY).</param>
        /// <param name="inPlaceOnly">Whether moving is forbidden (HEAP_REALLOC_IN_PLACE_ONLY).</param>
        /// <param name="newAddress">The block's address afterwards.</param>
        /// <returns>The outcome. On failure the block is unchanged.</returns>
        /// <exception cref="VMAccessViolationException">The contents couldn't be moved or zeroed because the program made heap memory inaccessible.</exception>
        public HeapReallocationResult TryReallocate(ulong handle, ulong address, ulong size, bool zero, bool inPlaceOnly, out ulong newAddress) {
            newAddress = 0;

            if (!heaps.TryGetValue(handle, out Heap? heap) || !heap.Blocks.TryGetValue(address, out Block? block))
                return HeapReallocationResult.InvalidPointer;

            if (size > Space.MaxAddress)
                return HeapReallocationResult.NoMemory;

            ulong capacity = GetCapacity(size);
            ulong oldSize = block.Size;

            if (capacity <= block.Capacity) {
                // Shrinking (or growing within the block's slack) stays in place; a
                // segment block gives its tail back.
                if (block.Segment is not null && capacity < block.Capacity) {
                    ReturnRange(block.Segment, block.Address + capacity, block.Capacity - capacity);
                    block.Capacity = capacity;
                }
            } else if (block.Segment is null || !TryGrowInPlace(block, capacity)) {
                if (inPlaceOnly || !TryAllocate(handle, size, false, out ulong moved))
                    return HeapReallocationResult.NoMemory;

                Copy(block.Address, moved, Math.Min(oldSize, size));
                TryFree(handle, block.Address);
                block = heap.Blocks[moved];
            }

            block.Size = size;

            if (zero && size > oldSize)
                Fill(block.Address + oldSize, size - oldSize);

            newAddress = block.Address;
            return HeapReallocationResult.Success;
        }

        /// <summary>
        /// Bytes a block of <paramref name="size"/> bytes occupies: aligned, and at least
        /// two alignment units, so tiny blocks can't multiply the bookkeeping.
        /// </summary>
        private ulong GetCapacity(ulong size) => Math.Max(AlignUp(size, alignment), 2 * alignment);

        /// <summary>
        /// Takes <paramref name="capacity"/> bytes from the first segment with room,
        /// adding a segment to a growable heap if none has.
        /// </summary>
        private bool TryCarve(Heap heap, ulong capacity, out ulong address, out Segment? segment) {
            foreach (Segment candidate in heap.Segments) {
                if (TryTakeRange(candidate, capacity, out address)) {
                    segment = candidate;
                    return true;
                }
            }

            address = 0;
            segment = null;

            if (!heap.Growable)
                return false;

            ulong size = Math.Max(heap.NextSegmentSize, AlignUp(capacity, VirtualMemory.AllocationGranularity));
            Segment? added = TryCreateSegment(size, heap.Protection);

            if (added is null)
                return false;

            heap.Segments.Add(added);
            heap.NextSegmentSize = Math.Min(heap.NextSegmentSize * 2, MaxSegmentSize);
            segment = added;
            return TryTakeRange(added, capacity, out address);
        }

        private Segment? TryCreateSegment(ulong size, PageProtection protection) {
            if (Space.Reserve(0, size, protection, RegionType.Private, out ulong segmentBase) != MemoryResult.Success)
                return null;

            if (Space.Commit(segmentBase, size, protection, out _) != MemoryResult.Success) {
                Space.Release(segmentBase);
                return null;
            }

            Segment segment = new() { Base = segmentBase, Size = size };
            segment.Free.Add(new FreeRange { Address = segmentBase, Size = size });
            return segment;
        }

        private static bool TryTakeRange(Segment segment, ulong capacity, out ulong address) {
            for (int i = 0; i < segment.Free.Count; i++) {
                FreeRange range = segment.Free[i];

                if (range.Size < capacity)
                    continue;

                address = range.Address;

                if (range.Size == capacity) {
                    segment.Free.RemoveAt(i);
                } else {
                    range.Address += capacity;
                    range.Size -= capacity;
                    segment.Free[i] = range;
                }

                return true;
            }

            address = 0;
            return false;
        }

        /// <summary>
        /// Grows a segment block into the free range right after it, if that range is big enough.
        /// </summary>
        private static bool TryGrowInPlace(Block block, ulong capacity) {
            List<FreeRange> free = block.Segment!.Free;
            ulong end = block.Address + block.Capacity;
            ulong needed = capacity - block.Capacity;

            for (int i = 0; i < free.Count; i++) {
                FreeRange range = free[i];

                if (range.Address != end)
                    continue;

                if (range.Size < needed)
                    return false;

                if (range.Size == needed) {
                    free.RemoveAt(i);
                } else {
                    range.Address += needed;
                    range.Size -= needed;
                    free[i] = range;
                }

                block.Capacity = capacity;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Gives a range back to its segment, merging it with free neighbors.
        /// </summary>
        private static void ReturnRange(Segment segment, ulong address, ulong size) {
            List<FreeRange> free = segment.Free;
            int index = 0;

            while (index < free.Count && free[index].Address < address)
                index++;

            FreeRange range = new() { Address = address, Size = size };

            // Merge with the range after it.
            if (index < free.Count && address + size == free[index].Address) {
                range.Size += free[index].Size;
                free.RemoveAt(index);
            }

            // Merge with the range before it.
            if (index > 0 && free[index - 1].Address + free[index - 1].Size == address) {
                FreeRange previous = free[index - 1];
                previous.Size += range.Size;
                free[index - 1] = previous;
                return;
            }

            free.Insert(index, range);
        }

        private void Fill(ulong address, ulong length) {
            byte[] zeros = new byte[(int)Math.Min(length, CopyChunkSize)];

            while (length > 0) {
                int count = (int)Math.Min(length, (ulong)zeros.Length);

                if (!memory.TryWrite(address, zeros.AsSpan(0, count)))
                    throw new VMAccessViolationException(address, MemoryAccessKind.Write);

                address += (ulong)count;
                length -= (ulong)count;
            }
        }

        private void Copy(ulong source, ulong destination, ulong length) {
            byte[] buffer = new byte[(int)Math.Min(length, CopyChunkSize)];

            while (length > 0) {
                int count = (int)Math.Min(length, (ulong)buffer.Length);

                if (!memory.TryRead(source, buffer.AsSpan(0, count)))
                    throw new VMAccessViolationException(source, MemoryAccessKind.Read);

                if (!memory.TryWrite(destination, buffer.AsSpan(0, count)))
                    throw new VMAccessViolationException(destination, MemoryAccessKind.Write);

                source += (ulong)count;
                destination += (ulong)count;
                length -= (ulong)count;
            }
        }

        private static ulong AlignUp(ulong value, ulong alignmentValue) => (value + alignmentValue - 1) & ~(alignmentValue - 1);
    }
}
