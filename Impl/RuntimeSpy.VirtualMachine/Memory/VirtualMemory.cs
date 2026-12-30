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
    /// What a memory access does: read data, write data, or fetch an instruction.
    /// </summary>
    public enum MemoryAccessKind {
        Read,
        Write,
        Execute
    }

    /// <summary>
    /// What a committed page allows. Reading is also allowed on execute-only pages,
    /// as on x86 hardware.
    /// </summary>
    [Flags]
    internal enum PageProtection {
        None = 0,
        Read = 1,
        Write = 2,
        Execute = 4,
        ReadWrite = Read | Write,
        ReadExecute = Read | Execute,
        All = Read | Write | Execute,

        /// <summary>
        /// PAGE_GUARD: a modifier. The first access to the page faults, whatever the
        /// protection allows, and removes the modifier.
        /// </summary>
        Guard = 8
    }

    /// <summary>
    /// What the guard page handler did about a touched guard page.
    /// </summary>
    internal enum GuardPageResult {
        /// <summary>
        /// Nothing: it isn't a page the handler looks after, such as a thread's stack guard.
        /// </summary>
        Unhandled,

        /// <summary>
        /// It grew a thread's stack: the page is accessible now, and the access can go on.
        /// </summary>
        Grown,

        /// <summary>
        /// The stack can't grow any further.
        /// </summary>
        Overflow,
    }

    /// <summary>
    /// The outcome of an address space operation.
    /// </summary>
    internal enum MemoryResult {
        Success,
        InvalidParameter,

        /// <summary>
        /// The range isn't free, isn't reserved, or isn't committed, as the operation requires.
        /// </summary>
        InvalidAddress,

        /// <summary>
        /// No free range of the requested size is left in the address space.
        /// </summary>
        NoAddressSpace,

        /// <summary>
        /// Committing would exceed the VM's physical memory.
        /// </summary>
        CommitLimit,

        /// <summary>
        /// Unlocking pages that aren't all locked.
        /// </summary>
        NotLocked
    }

    internal enum RegionState {
        Free,
        Reserved,
        Committed
    }

    internal enum RegionType {
        None,

        /// <summary>
        /// Memory a program allocated itself, such as with VirtualAlloc.
        /// </summary>
        Private,

        /// <summary>
        /// A mapped executable image. Programs can't free it with VirtualFree.
        /// </summary>
        Image,

        /// <summary>
        /// A view of a file mapping (section). Programs can't free it with VirtualFree;
        /// UnmapViewOfFile does.
        /// </summary>
        Mapped
    }

    /// <summary>
    /// Physical memory several views can map at once, for file mappings: a write through
    /// one view is seen through all of them. Its frames are allocated, and charged to the
    /// commit limit, when it's created.
    /// </summary>
    internal sealed class SharedMemory {
        internal SharedMemory(int[] frames) {
            Frames = frames;
        }

        /// <summary>
        /// The physical page backing each page.
        /// </summary>
        internal int[] Frames { get; }

        /// <summary>
        /// Size in pages.
        /// </summary>
        public int PageCount => Frames.Length;

        /// <summary>
        /// How many views map it.
        /// </summary>
        public int Views { get; internal set; }

        /// <summary>
        /// Whether it was released; its frames are gone.
        /// </summary>
        public bool Released { get; internal set; }
    }

    /// <summary>
    /// A run of pages with the same state and protection, as VirtualQuery reports it.
    /// </summary>
    internal readonly struct MemoryRegionInfo {
        /// <summary>
        /// Creates a region description.
        /// </summary>
        /// <param name="baseAddress">First address of the run.</param>
        /// <param name="allocationBase">Base of the reservation the run belongs to, or 0 for free memory.</param>
        /// <param name="allocationProtection">Protection the reservation was created with.</param>
        /// <param name="regionSize">Size of the run in bytes.</param>
        /// <param name="state">Whether the run is free, reserved or committed.</param>
        /// <param name="protection">Protection of the run's pages; <see cref="PageProtection.None"/> unless committed.</param>
        /// <param name="type">Kind of reservation, or <see cref="RegionType.None"/> for free memory.</param>
        public MemoryRegionInfo(ulong baseAddress, ulong allocationBase, PageProtection allocationProtection, ulong regionSize, RegionState state, PageProtection protection, RegionType type) {
            BaseAddress = baseAddress;
            AllocationBase = allocationBase;
            AllocationProtection = allocationProtection;
            RegionSize = regionSize;
            State = state;
            Protection = protection;
            Type = type;
        }

        public ulong BaseAddress { get; }
        public ulong AllocationBase { get; }
        public PageProtection AllocationProtection { get; }
        public ulong RegionSize { get; }
        public RegionState State { get; }
        public PageProtection Protection { get; }
        public RegionType Type { get; }
    }

    /// <summary>
    /// The virtual address space of the program running in the VM, backed by the VM's
    /// physical memory.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This follows Windows' rules: reservations are aligned to 64 KiB, pages are 4 KiB
    /// and each committed page has its own protection. Nothing can be mapped below
    /// <see cref="MinAddress"/>, so NULL and small invalid pointers always fault.
    /// </para>
    /// <para>
    /// Reserving only records a range, so it is cheap however large the range is.
    /// Committing charges one physical page per page against <see cref="CommitLimitPages"/>,
    /// so a program can never commit more than the VM's RAM, and a committed page always
    /// gets memory when first touched. Physical pages are zero-filled on first touch.
    /// </para>
    /// <para>
    /// Translations are cached in a small direct-mapped TLB, which is flushed whenever
    /// a mapping or protection changes.
    /// </para>
    /// </remarks>
    internal sealed class VirtualMemory {
        public const int PageSize = 4096;
        public const int PageShift = 12;
        public const ulong PageMask = PageSize - 1;
        public const ulong AllocationGranularity = 0x10000;

        /// <summary>
        /// Lowest address that can be mapped. Everything below it always faults.
        /// </summary>
        public const ulong MinAddress = 0x10000;

        private const int TlbSize = 256;

        private sealed class Page {
            /// <summary>
            /// Physical page backing this page, or -1 until it is first touched.
            /// </summary>
            public int Frame { get; set; } = -1;
            public PageProtection Protection { get; set; }

            /// <summary>
            /// Whether VirtualLock locked it. Decommitting the page drops the lock with it.
            /// </summary>
            public bool Locked { get; set; }

            /// <summary>
            /// For a page of a shared view, whether its frame belongs to shared memory, so
            /// removing the page neither frees the frame nor uncharges the commit.
            /// </summary>
            public bool Shared { get; set; }
        }

        private sealed class Reservation {
            public ulong Base { get; set; }
            public ulong Size { get; set; }
            public PageProtection Protection { get; set; }
            public RegionType Type { get; set; }
            public ulong End => Base + Size;

            /// <summary>
            /// For a shared view, the memory it maps.
            /// </summary>
            public SharedMemory? Shared { get; set; }
        }

        /// <summary>
        /// Most reservations at once. Each costs host memory even with nothing committed,
        /// and a 64-bit address space has room for billions, so without a cap a program
        /// reserving in a loop could use up the host's memory.
        /// </summary>
        public const int MaxReservations = 65536;

        private readonly PhysicalMemory physical;
        private readonly byte[] ram;

        /// <summary>
        /// The physical memory the pages live in; buses use it to keep cached code current.
        /// </summary>
        public PhysicalMemory Physical => physical;
        private readonly Dictionary<ulong, Page> pages = new();

        // Sorted by base address.
        private readonly List<Reservation> reservations = new();

        // Direct-mapped TLB, indexed by the low bits of the page number. A tag is the
        // page number plus one, so that 0 means empty.
        private readonly ulong[] tlbTags = new ulong[TlbSize];
        private readonly int[] tlbOffsets = new int[TlbSize];
        private readonly PageProtection[] tlbProtections = new PageProtection[TlbSize];

        /// <summary>
        /// Creates an empty address space.
        /// </summary>
        /// <param name="ramBytes">Size of the VM's physical memory, a multiple of <see cref="PageSize"/>.</param>
        /// <param name="bitness">32 or 64; decides where user space ends.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="ramBytes"/> isn't a positive multiple of the page size, or
        /// <paramref name="bitness"/> is neither 32 nor 64.
        /// </exception>
        public VirtualMemory(int ramBytes, int bitness) : this(new PhysicalMemory(ramBytes), bitness) {
        }

        /// <summary>
        /// Creates an empty address space whose pages live in physical memory other address
        /// spaces share.
        /// </summary>
        /// <param name="physical">The VM's physical memory.</param>
        /// <param name="bitness">32 or 64; decides where user space ends.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="bitness"/> is neither 32 nor 64.</exception>
        public VirtualMemory(PhysicalMemory physical, int bitness) {
            if (bitness is not 32 and not 64)
                throw new ArgumentOutOfRangeException(nameof(bitness), "Only 32-bit and 64-bit address spaces are supported.");

            this.physical = physical;
            ram = physical.Ram;

            // One past lpMaximumApplicationAddress, as Windows reports it.
            MaxAddress = bitness == 32 ? 0x7FFF0000UL : 0x7FFFFFFF0000UL;
        }

        /// <summary>
        /// The VM's physical memory. Only the bus uses it directly.
        /// </summary>
        public byte[] Ram => ram;

        /// <summary>
        /// First address above user space.
        /// </summary>
        public ulong MaxAddress { get; }

        /// <summary>
        /// How many pages can be committed at once: one per physical page.
        /// </summary>
        public long CommitLimitPages => physical.TotalPages;

        /// <summary>
        /// How many pages all address spaces together have committed, which the commit
        /// limit counts against.
        /// </summary>
        public long SystemCommittedPages => physical.CommittedPages;

        /// <summary>
        /// How many pages are committed.
        /// </summary>
        public long CommittedPages { get; private set; }

        /// <summary>
        /// The most pages that have been committed at once.
        /// </summary>
        public long PeakCommittedPages { get; private set; }

        /// <summary>
        /// How many bytes of the address space are reserved (committed or not), images included.
        /// </summary>
        public ulong ReservedBytes {
            get {
                ulong total = 0;

                foreach (Reservation reservation in reservations)
                    total += reservation.Size;

                return total;
            }
        }

        /// <summary>
        /// Reserves a range of the address space without committing memory.
        /// </summary>
        /// <param name="address">Where to reserve, rounded down to 64 KiB; 0 to pick the lowest free range.</param>
        /// <param name="size">Size in bytes; the end is rounded up to a page.</param>
        /// <param name="protection">Protection recorded for the reservation (reported by VirtualQuery).</param>
        /// <param name="type">Kind of reservation.</param>
        /// <param name="baseAddress">The reservation's base address.</param>
        /// <returns>The outcome.</returns>
        public MemoryResult Reserve(ulong address, ulong size, PageProtection protection, RegionType type, out ulong baseAddress) {
            baseAddress = 0;

            if (size == 0 || size > MaxAddress)
                return MemoryResult.InvalidParameter;

            if (reservations.Count >= MaxReservations)
                return MemoryResult.NoAddressSpace;

            ulong start;
            ulong end;

            if (address != 0) {
                if (address >= MaxAddress)
                    return MemoryResult.InvalidAddress;

                start = address & ~(AllocationGranularity - 1);
                end = AlignUp(address + size, PageSize);

                if (start < MinAddress || end > MaxAddress || Overlaps(start, end))
                    return MemoryResult.InvalidAddress;
            } else {
                ulong length = AlignUp(size, PageSize);

                if (!TryFindFreeRange(length, out start))
                    return MemoryResult.NoAddressSpace;

                end = start + length;
            }

            Reservation reservation = new() { Base = start, Size = end - start, Protection = protection, Type = type };
            int index = reservations.FindIndex(r => r.Base > start);
            reservations.Insert(index < 0 ? reservations.Count : index, reservation);

            baseAddress = start;
            return MemoryResult.Success;
        }

        /// <summary>
        /// Commits the pages of a range inside one reservation. Pages that are already
        /// committed keep their contents and get the new protection.
        /// </summary>
        /// <param name="address">Start of the range, rounded down to a page.</param>
        /// <param name="size">Size in bytes; the end is rounded up to a page.</param>
        /// <param name="protection">Protection for the pages.</param>
        /// <param name="baseAddress">The first committed page.</param>
        /// <returns>The outcome.</returns>
        public MemoryResult Commit(ulong address, ulong size, PageProtection protection, out ulong baseAddress) {
            baseAddress = 0;

            if (size == 0)
                return MemoryResult.InvalidParameter;

            if (!TryGetPageRange(address, size, out ulong start, out ulong end))
                return MemoryResult.InvalidAddress;

            Reservation? reservation = FindReservation(start);

            if (reservation is null || end > reservation.End)
                return MemoryResult.InvalidAddress;

            // A range with more pages than can ever be committed fails without looking
            // at each page, which matters for huge ranges.
            ulong rangePages = (end - start) >> PageShift;

            if (rangePages > (ulong)CommitLimitPages)
                return MemoryResult.CommitLimit;

            long newPages = 0;

            for (ulong page = start; page < end; page += PageSize) {
                if (!pages.ContainsKey(page >> PageShift))
                    newPages++;
            }

            if (!physical.TryCharge(newPages))
                return MemoryResult.CommitLimit;

            for (ulong page = start; page < end; page += PageSize) {
                if (pages.TryGetValue(page >> PageShift, out Page? existing))
                    existing.Protection = protection;
                else
                    pages.Add(page >> PageShift, new Page { Protection = protection });
            }

            CommittedPages += newPages;
            PeakCommittedPages = Math.Max(PeakCommittedPages, CommittedPages);
            FlushTlb();

            baseAddress = start;
            return MemoryResult.Success;
        }

        /// <summary>
        /// Locks committed pages in memory, for VirtualLock. All committed memory stays in
        /// RAM anyway, so this only records the lock.
        /// </summary>
        /// <param name="address">Start of the range, rounded down to a page.</param>
        /// <param name="size">Size in bytes; the end is rounded up to a page.</param>
        /// <returns>Success, or InvalidAddress if any page isn't committed (nothing is locked then).</returns>
        public MemoryResult Lock(ulong address, ulong size) => SetLocked(address, size, true);

        /// <summary>
        /// Unlocks pages, for VirtualUnlock.
        /// </summary>
        /// <param name="address">Start of the range, rounded down to a page.</param>
        /// <param name="size">Size in bytes; the end is rounded up to a page.</param>
        /// <returns>Success; InvalidAddress if any page isn't committed; NotLocked if any isn't locked. Nothing changes on failure.</returns>
        public MemoryResult Unlock(ulong address, ulong size) => SetLocked(address, size, false);

        private MemoryResult SetLocked(ulong address, ulong size, bool locked) {
            if (size == 0 || !TryGetPageRange(address, size, out ulong start, out ulong end))
                return MemoryResult.InvalidAddress;

            // Checked first, so failing changes nothing. More pages than are committed
            // can't all be committed, which also bounds the loops.
            if ((end - start) >> PageShift > (ulong)CommittedPages)
                return MemoryResult.InvalidAddress;

            for (ulong page = start; page < end; page += PageSize) {
                if (!pages.TryGetValue(page >> PageShift, out Page? existing))
                    return MemoryResult.InvalidAddress;

                if (!locked && !existing.Locked)
                    return MemoryResult.NotLocked;
            }

            for (ulong page = start; page < end; page += PageSize)
                pages[page >> PageShift].Locked = locked;

            return MemoryResult.Success;
        }

        /// <summary>
        /// Decommits the pages of a range inside one reservation, which stays reserved.
        /// Their contents are lost.
        /// </summary>
        /// <param name="address">Start of the range, rounded down to a page.</param>
        /// <param name="size">Size in bytes; 0 means the whole reservation, which <paramref name="address"/> must then be the base of.</param>
        /// <returns>The outcome.</returns>
        public MemoryResult Decommit(ulong address, ulong size) {
            Reservation? reservation = FindReservation(address);

            if (reservation is null)
                return MemoryResult.InvalidAddress;

            if (reservation.Type is RegionType.Image or RegionType.Mapped)
                return MemoryResult.InvalidParameter;

            ulong start;
            ulong end;

            if (size == 0) {
                if (address != reservation.Base)
                    return MemoryResult.InvalidParameter;

                start = reservation.Base;
                end = reservation.End;
            } else if (!TryGetPageRange(address, size, out start, out end) || end > reservation.End) {
                return MemoryResult.InvalidAddress;
            }

            DecommitRange(start, end);
            return MemoryResult.Success;
        }

        /// <summary>
        /// Releases a whole reservation, decommitting its pages.
        /// </summary>
        /// <param name="address">The reservation's base address.</param>
        /// <returns>The outcome.</returns>
        public MemoryResult Release(ulong address) {
            int index = reservations.FindIndex(r => r.Base == address);

            if (index < 0)
                return FindReservation(address) is null ? MemoryResult.InvalidAddress : MemoryResult.InvalidParameter;

            Reservation reservation = reservations[index];

            if (reservation.Type is RegionType.Image or RegionType.Mapped)
                return MemoryResult.InvalidParameter;

            DecommitRange(reservation.Base, reservation.End);
            reservations.RemoveAt(index);
            return MemoryResult.Success;
        }

        /// <summary>
        /// Allocates shared memory for a file mapping, zero-filled, charging all of it to
        /// the commit limit.
        /// </summary>
        /// <param name="size">Size in bytes; rounded up to a page.</param>
        /// <param name="shared">The memory, or null.</param>
        /// <returns>Success, InvalidParameter for a size of 0, or CommitLimit.</returns>
        public MemoryResult CreateShared(ulong size, out SharedMemory? shared) {
            shared = null;

            if (size == 0)
                return MemoryResult.InvalidParameter;

            ulong pageCount = (size + PageMask) >> PageShift;

            if (pageCount > (ulong)CommitLimitPages || !physical.TryCharge((long)pageCount))
                return MemoryResult.CommitLimit;

            int[] frames = new int[pageCount];

            for (int i = 0; i < frames.Length; i++)
                frames[i] = AllocateFrame();

            CommittedPages += frames.Length;
            PeakCommittedPages = Math.Max(PeakCommittedPages, CommittedPages);
            shared = new SharedMemory(frames);
            return MemoryResult.Success;
        }

        /// <summary>
        /// Frees shared memory, once no view maps it any more.
        /// </summary>
        /// <param name="shared">The memory.</param>
        /// <exception cref="InvalidOperationException">A view still maps it.</exception>
        public void ReleaseShared(SharedMemory shared) {
            if (shared.Released)
                return;

            if (shared.Views > 0)
                throw new InvalidOperationException("Shared memory is still mapped.");

            foreach (int frame in shared.Frames)
                physical.FreeFrame(frame);

            CommittedPages -= shared.Frames.Length;
            physical.Uncharge(shared.Frames.Length);
            shared.Released = true;
        }

        /// <summary>
        /// Maps pages of shared memory as a view: a new reservation whose pages use the
        /// shared frames.
        /// </summary>
        /// <param name="shared">The memory.</param>
        /// <param name="firstPage">The first page to map.</param>
        /// <param name="pageCount">How many pages.</param>
        /// <param name="protection">The view's protection.</param>
        /// <param name="address">Where to map it, rounded down to 64 KiB, or 0 for anywhere.</param>
        /// <param name="baseAddress">The view's address.</param>
        /// <returns>The outcome of reserving the view's address range.</returns>
        public MemoryResult MapShared(SharedMemory shared, int firstPage, int pageCount, PageProtection protection, ulong address, out ulong baseAddress) {
            baseAddress = 0;

            if (shared.Released || firstPage < 0 || pageCount <= 0 || pageCount > shared.PageCount - firstPage)
                return MemoryResult.InvalidParameter;

            MemoryResult result = Reserve(address, (ulong)pageCount << PageShift, protection, RegionType.Mapped, out baseAddress);

            if (result != MemoryResult.Success)
                return result;

            FindReservation(baseAddress)!.Shared = shared;

            for (int i = 0; i < pageCount; i++)
                pages.Add((baseAddress >> PageShift) + (ulong)i, new Page { Frame = shared.Frames[firstPage + i], Protection = protection, Shared = true });

            shared.Views++;
            FlushTlb();
            return MemoryResult.Success;
        }

        /// <summary>
        /// Maps a private copy of pages of shared memory, for copy-on-write views: the
        /// copy is committed like any private memory, and writes to it stay in it.
        /// </summary>
        /// <param name="shared">The memory.</param>
        /// <param name="firstPage">The first page to copy.</param>
        /// <param name="pageCount">How many pages.</param>
        /// <param name="protection">The view's protection.</param>
        /// <param name="address">Where to map it, rounded down to 64 KiB, or 0 for anywhere.</param>
        /// <param name="baseAddress">The view's address.</param>
        /// <returns>The outcome; CommitLimit if there's no memory for the copy.</returns>
        public MemoryResult MapCopy(SharedMemory shared, int firstPage, int pageCount, PageProtection protection, ulong address, out ulong baseAddress) {
            baseAddress = 0;

            if (shared.Released || firstPage < 0 || pageCount <= 0 || pageCount > shared.PageCount - firstPage)
                return MemoryResult.InvalidParameter;

            ulong size = (ulong)pageCount << PageShift;
            MemoryResult result = Reserve(address, size, protection, RegionType.Mapped, out baseAddress);

            if (result != MemoryResult.Success)
                return result;

            result = Commit(baseAddress, size, protection, out _);

            if (result != MemoryResult.Success) {
                Unmap(baseAddress);
                baseAddress = 0;
                return result;
            }

            for (int i = 0; i < pageCount; i++) {
                Page page = pages[(baseAddress >> PageShift) + (ulong)i];
                page.Frame = AllocateFrame();
                ram.AsSpan(shared.Frames[firstPage + i] * PageSize, PageSize).CopyTo(ram.AsSpan(page.Frame * PageSize, PageSize));
            }

            FlushTlb();
            return MemoryResult.Success;
        }

        /// <summary>
        /// Finds the view (shared or copy) that contains an address.
        /// </summary>
        /// <param name="address">Any address in the view.</param>
        /// <param name="baseAddress">The view's address.</param>
        /// <param name="size">The view's size in bytes.</param>
        /// <param name="shared">The memory a shared view maps; null for a copy.</param>
        /// <returns>Whether the address is in a view.</returns>
        public bool TryFindView(ulong address, out ulong baseAddress, out ulong size, out SharedMemory? shared) {
            Reservation? reservation = FindReservation(address);

            if (reservation is null || reservation.Type != RegionType.Mapped) {
                baseAddress = 0;
                size = 0;
                shared = null;
                return false;
            }

            baseAddress = reservation.Base;
            size = reservation.Size;
            shared = reservation.Shared;
            return true;
        }

        /// <summary>
        /// Copies bytes out of shared memory.
        /// </summary>
        /// <param name="shared">The memory.</param>
        /// <param name="offset">Where to start, in bytes.</param>
        /// <param name="destination">Where to put them; it must fit in the memory.</param>
        public void ReadShared(SharedMemory shared, long offset, Span<byte> destination) {
            while (!destination.IsEmpty) {
                int inPage = PageSize - (int)(offset & (long)PageMask);
                int count = Math.Min(inPage, destination.Length);
                int frame = shared.Frames[(int)(offset >> PageShift)];

                ram.AsSpan((frame * PageSize) + (int)(offset & (long)PageMask), count).CopyTo(destination);
                destination = destination.Slice(count);
                offset += count;
            }
        }

        /// <summary>
        /// Copies bytes into shared memory.
        /// </summary>
        /// <param name="shared">The memory.</param>
        /// <param name="offset">Where to start, in bytes.</param>
        /// <param name="data">The bytes; they must fit in the memory.</param>
        public void WriteShared(SharedMemory shared, long offset, ReadOnlySpan<byte> data) {
            while (!data.IsEmpty) {
                int inPage = PageSize - (int)(offset & (long)PageMask);
                int count = Math.Min(inPage, data.Length);
                int frame = shared.Frames[(int)(offset >> PageShift)];

                physical.NoteWrite(frame * PageSize);
                data.Slice(0, count).CopyTo(ram.AsSpan((frame * PageSize) + (int)(offset & (long)PageMask), count));
                data = data.Slice(count);
                offset += count;
            }

            FlushTlb();
        }

        /// <summary>
        /// Releases a whole reservation of any kind, images included, for the VM itself
        /// (for example the loader unloading a DLL). Programs use <see cref="Release"/>,
        /// which refuses images.
        /// </summary>
        /// <param name="address">The reservation's base address.</param>
        /// <returns>False if no reservation starts there.</returns>
        public bool Unmap(ulong address) {
            int index = reservations.FindIndex(r => r.Base == address);

            if (index < 0)
                return false;

            Reservation reservation = reservations[index];
            DecommitRange(reservation.Base, reservation.End);
            reservations.RemoveAt(index);

            if (reservation.Shared is not null)
                reservation.Shared.Views--;

            return true;
        }

        /// <summary>
        /// Unmaps every reservation, giving every page's frame and commit charge back, as when
        /// the process the address space belongs to ends. Shared memory stays, with one view
        /// fewer for each view unmapped.
        /// </summary>
        public void Clear() {
            foreach (Reservation reservation in reservations.ToArray())
                Unmap(reservation.Base);
        }

        /// <summary>
        /// Changes the protection of committed pages inside one reservation.
        /// </summary>
        /// <param name="address">Start of the range, rounded down to a page.</param>
        /// <param name="size">Size in bytes; the end is rounded up to a page.</param>
        /// <param name="protection">The new protection.</param>
        /// <param name="oldProtection">The previous protection of the first page.</param>
        /// <returns>The outcome. Fails with <see cref="MemoryResult.InvalidAddress"/> if any page isn't committed.</returns>
        public MemoryResult Protect(ulong address, ulong size, PageProtection protection, out PageProtection oldProtection) {
            oldProtection = PageProtection.None;

            if (size == 0)
                return MemoryResult.InvalidParameter;

            if (!TryGetPageRange(address, size, out ulong start, out ulong end))
                return MemoryResult.InvalidAddress;

            Reservation? reservation = FindReservation(start);

            if (reservation is null || end > reservation.End || ((end - start) >> PageShift) > (ulong)pages.Count)
                return MemoryResult.InvalidAddress;

            for (ulong page = start; page < end; page += PageSize) {
                if (!pages.ContainsKey(page >> PageShift))
                    return MemoryResult.InvalidAddress;
            }

            oldProtection = pages[start >> PageShift].Protection;

            for (ulong page = start; page < end; page += PageSize)
                pages[page >> PageShift].Protection = protection;

            FlushTlb();
            return MemoryResult.Success;
        }

        /// <summary>
        /// Describes the run of pages that <paramref name="address"/> lies in, as VirtualQuery does.
        /// </summary>
        /// <param name="address">Any address in user space.</param>
        /// <param name="info">The run's description.</param>
        /// <returns>False if <paramref name="address"/> is above user space.</returns>
        public bool Query(ulong address, out MemoryRegionInfo info) {
            info = default;

            if (address >= MaxAddress)
                return false;

            ulong page = address & ~PageMask;
            Reservation? reservation = FindReservation(page);

            if (reservation is null) {
                ulong next = MaxAddress;

                foreach (Reservation r in reservations) {
                    if (r.Base > page) {
                        next = r.Base;
                        break;
                    }
                }

                info = new MemoryRegionInfo(page, 0, PageProtection.None, next - page, RegionState.Free, PageProtection.None, RegionType.None);
                return true;
            }

            ulong end;
            RegionState state;
            PageProtection protection;

            if (pages.TryGetValue(page >> PageShift, out Page? first)) {
                // Extend over following committed pages with the same protection.
                end = page + PageSize;

                while (end < reservation.End && pages.TryGetValue(end >> PageShift, out Page? next) && next.Protection == first.Protection)
                    end += PageSize;

                state = RegionState.Committed;
                protection = first.Protection;
            } else {
                // Extend up to the next committed page. Scanning the committed pages is
                // bounded by the commit limit, however large the reservation is.
                end = reservation.End;

                foreach (ulong pageNumber in pages.Keys) {
                    ulong committed = pageNumber << PageShift;

                    if (committed > page && committed < end)
                        end = committed;
                }

                state = RegionState.Reserved;
                protection = PageProtection.None;
            }

            info = new MemoryRegionInfo(page, reservation.Base, reservation.Protection, end - page, state, protection, reservation.Type);
            return true;
        }

        /// <summary>
        /// Translates an address for the CPU, checking the page's protection.
        /// </summary>
        /// <param name="address">The virtual address.</param>
        /// <param name="access">What the access does.</param>
        /// <returns>The offset of the byte in <see cref="Ram"/>.</returns>
        /// <exception cref="VMAccessViolationException">The page isn't committed or doesn't allow the access.</exception>
        public int Translate(ulong address, MemoryAccessKind access) {
            ulong pageNumber = address >> PageShift;
            int slot = (int)(pageNumber & (TlbSize - 1));

            if (tlbTags[slot] == pageNumber + 1 && Allows(tlbProtections[slot], access))
                return tlbOffsets[slot] + (int)(address & PageMask);

            // The program's own access: a guard page it touches does what Windows does.
            if (!TryTranslateSlow(address, access, handleGuard: true, out int offset, out MemoryFaultKind fault))
                throw new VMAccessViolationException(address, access, fault);

            return offset;
        }

        /// <summary>
        /// Translates an address without side effects or exceptions, for the CPU's fast path:
        /// only if the TLB has the page, and the access stays within it.
        /// </summary>
        /// <param name="address">The virtual address.</param>
        /// <param name="size">How many bytes are accessed.</param>
        /// <param name="access">What the access does.</param>
        /// <returns>
        /// The offset of the first byte in <see cref="Ram"/>, or -1 if it takes
        /// <see cref="Translate"/> to find out, or to raise the fault.
        /// </returns>
        public int TryTranslateFast(ulong address, int size, MemoryAccessKind access) {
            ulong pageNumber = address >> PageShift;
            int slot = (int)(pageNumber & (TlbSize - 1));
            int inPage = (int)(address & PageMask);

            return tlbTags[slot] == pageNumber + 1 && inPage <= PageSize - size && Allows(tlbProtections[slot], access)
                ? tlbOffsets[slot] + inPage
                : -1;
        }

        /// <summary>
        /// Called when the program touches a guard page, before the page's guard is removed:
        /// it may grow the running thread's stack, which is how stacks grow on Windows.
        /// </summary>
        public Func<ulong, GuardPageResult>? GuardPageTouched { get; set; }

        /// <summary>
        /// For accesses the VM makes on the program's behalf (API implementations): lets
        /// the guard page handler grow the running thread's stack over guard pages in a
        /// range, as the Windows kernel does when it touches a user stack. Other guard
        /// pages stay as they are, so the access fails over them.
        /// </summary>
        /// <param name="address">Start of the range.</param>
        /// <param name="length">Length in bytes.</param>
        public void TouchGuardPages(ulong address, ulong length) {
            if (GuardPageTouched is null || length == 0 || address >= MaxAddress || length > MaxAddress - address)
                return;

            ulong first = address >> PageShift;
            ulong last = (address + length - 1) >> PageShift;

            // A range with more pages than are committed can't be accessible anyway.
            if (last - first + 1 > (ulong)pages.Count)
                return;

            // From the top down, the way stacks grow: each growth puts the next guard page
            // below, where the walk goes next.
            for (ulong pageNumber = last; ; pageNumber--) {
                if (pages.TryGetValue(pageNumber, out Page? page) && (page.Protection & PageProtection.Guard) != 0 &&
                    GuardPageTouched(pageNumber << PageShift) != GuardPageResult.Grown)
                    return;

                if (pageNumber == first)
                    return;
            }
        }

        /// <summary>
        /// Gets the RAM backing <paramref name="address"/> up to the end of its page.
        /// </summary>
        /// <param name="address">The virtual address.</param>
        /// <param name="maxLength">Maximum length of the span.</param>
        /// <param name="access">What the access does.</param>
        /// <param name="span">The RAM, at most up to the end of the page.</param>
        /// <returns>False if the page isn't committed or doesn't allow the access.</returns>
        public bool TryGetSpanInPage(ulong address, ulong maxLength, MemoryAccessKind access, out Span<byte> span) {
            ulong pageNumber = address >> PageShift;
            int slot = (int)(pageNumber & (TlbSize - 1));
            int offset;

            if (tlbTags[slot] == pageNumber + 1 && Allows(tlbProtections[slot], access)) {
                offset = tlbOffsets[slot] + (int)(address & PageMask);
            } else if (!TryTranslateSlow(address, access, handleGuard: false, out offset, out _)) {
                span = default;
                return false;
            }

            int inPage = PageSize - (int)(address & PageMask);
            span = ram.AsSpan(offset, (int)Math.Min((ulong)inPage, maxLength));

            if (access == MemoryAccessKind.Write)
                physical.NoteWrite(offset);

            return true;
        }

        /// <summary>
        /// Checks whether every page of a range is committed and allows an access. Has no
        /// side effects, and its cost is bounded by the number of committed pages.
        /// </summary>
        /// <param name="address">Start of the range.</param>
        /// <param name="length">Length in bytes.</param>
        /// <param name="access">What the access does.</param>
        /// <returns>Whether the whole range is accessible. Always true for an empty range.</returns>
        public bool CanAccess(ulong address, ulong length, MemoryAccessKind access) {
            if (length == 0)
                return true;

            if (address >= MaxAddress || length > MaxAddress - address)
                return false;

            ulong first = address >> PageShift;
            ulong last = (address + length - 1) >> PageShift;

            if (last - first + 1 > (ulong)pages.Count)
                return false;

            for (ulong pageNumber = first; pageNumber <= last; pageNumber++) {
                if (!pages.TryGetValue(pageNumber, out Page? page) || !Allows(page.Protection, access))
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Writes to committed pages regardless of their protection, for the VM itself
        /// (for example the loader).
        /// </summary>
        /// <param name="address">Start of the range.</param>
        /// <param name="data">The bytes to write.</param>
        /// <exception cref="InvalidOperationException">Part of the range isn't committed.</exception>
        public void WritePrivileged(ulong address, ReadOnlySpan<byte> data) {
            while (!data.IsEmpty) {
                if (!pages.TryGetValue(address >> PageShift, out Page? page))
                    throw new InvalidOperationException($"Privileged write to uncommitted memory at 0x{address:X}.");

                if (page.Frame < 0)
                    page.Frame = AllocateFrame();

                int inPage = PageSize - (int)(address & PageMask);
                int count = Math.Min(inPage, data.Length);

                physical.NoteWrite(page.Frame * PageSize);
                data.Slice(0, count).CopyTo(ram.AsSpan((page.Frame * PageSize) + (int)(address & PageMask), count));
                data = data.Slice(count);
                address += (ulong)count;
            }

            FlushTlb();
        }

        /// <summary>
        /// Reads committed pages regardless of their protection, for the VM itself (for
        /// example the loader and debugger views). Untouched pages read as zero.
        /// </summary>
        /// <param name="address">Start of the range.</param>
        /// <param name="destination">Where to put the bytes.</param>
        /// <returns>False if part of the range isn't committed.</returns>
        public bool TryReadPrivileged(ulong address, Span<byte> destination) {
            while (!destination.IsEmpty) {
                if (!pages.TryGetValue(address >> PageShift, out Page? page))
                    return false;

                int inPage = PageSize - (int)(address & PageMask);
                int count = Math.Min(inPage, destination.Length);

                if (page.Frame < 0)
                    destination.Slice(0, count).Clear();
                else
                    ram.AsSpan((page.Frame * PageSize) + (int)(address & PageMask), count).CopyTo(destination);

                destination = destination.Slice(count);
                address += (ulong)count;
            }

            return true;
        }

        /// <summary>
        /// Translates an address the TLB doesn't have, and caches the page.
        /// </summary>
        /// <param name="address">The address.</param>
        /// <param name="access">What the access does.</param>
        /// <param name="handleGuard">
        /// Whether a guard page fires: the handler may grow a stack over it; otherwise its
        /// guard is removed and the access faults with <see cref="MemoryFaultKind.GuardPage"/>.
        /// Without it, a guard page just denies the access.
        /// </param>
        /// <param name="offset">The address's offset in RAM.</param>
        /// <param name="fault">Why the access failed.</param>
        /// <returns>Whether the access is allowed.</returns>
        private bool TryTranslateSlow(ulong address, MemoryAccessKind access, bool handleGuard, out int offset, out MemoryFaultKind fault) {
            ulong pageNumber = address >> PageShift;
            offset = 0;
            fault = MemoryFaultKind.AccessViolation;

            if (!pages.TryGetValue(pageNumber, out Page? page))
                return false;

            if ((page.Protection & PageProtection.Guard) != 0 && handleGuard) {
                switch (GuardPageTouched?.Invoke(address) ?? GuardPageResult.Unhandled) {
                    case GuardPageResult.Grown:
                        // The handler made the page accessible.
                        return TryTranslateSlow(address, access, handleGuard: false, out offset, out fault);

                    case GuardPageResult.Overflow:
                        fault = MemoryFaultKind.StackOverflow;
                        return false;

                    default:
                        // A guard page fires once.
                        page.Protection &= ~PageProtection.Guard;
                        fault = MemoryFaultKind.GuardPage;
                        return false;
                }
            }

            if (!Allows(page.Protection, access))
                return false;

            if (page.Frame < 0)
                page.Frame = AllocateFrame();

            int slot = (int)(pageNumber & (TlbSize - 1));
            tlbTags[slot] = pageNumber + 1;
            tlbOffsets[slot] = page.Frame * PageSize;
            tlbProtections[slot] = page.Protection;

            offset = (page.Frame * PageSize) + (int)(address & PageMask);
            return true;
        }

        private static bool Allows(PageProtection protection, MemoryAccessKind access) {
            // A guard page allows nothing until it has fired.
            if ((protection & PageProtection.Guard) != 0)
                return false;

            return access switch {
                MemoryAccessKind.Read => (protection & (PageProtection.Read | PageProtection.Execute)) != 0,
                MemoryAccessKind.Write => (protection & PageProtection.Write) != 0,
                _ => (protection & PageProtection.Execute) != 0,
            };
        }

        private int AllocateFrame() => physical.AllocateFrame();

        private void DecommitRange(ulong start, ulong end) {
            ulong rangePages = (end - start) >> PageShift;

            // Look at whichever is smaller: the range's pages or all committed pages.
            List<ulong> toRemove = new();

            if (rangePages <= (ulong)pages.Count) {
                for (ulong page = start; page < end; page += PageSize) {
                    if (pages.ContainsKey(page >> PageShift))
                        toRemove.Add(page >> PageShift);
                }
            } else {
                foreach (ulong pageNumber in pages.Keys) {
                    ulong address = pageNumber << PageShift;

                    if (address >= start && address < end)
                        toRemove.Add(pageNumber);
                }
            }

            long uncharged = 0;

            foreach (ulong pageNumber in toRemove) {
                Page page = pages[pageNumber];

                // A shared view's frames, and their commit charge, belong to the shared memory.
                if (!page.Shared) {
                    if (page.Frame >= 0)
                        physical.FreeFrame(page.Frame);

                    uncharged++;
                }

                pages.Remove(pageNumber);
            }

            CommittedPages -= uncharged;
            physical.Uncharge(uncharged);
            FlushTlb();
        }

        private bool TryGetPageRange(ulong address, ulong size, out ulong start, out ulong end) {
            if (address < MinAddress || address >= MaxAddress || size > MaxAddress - address) {
                start = 0;
                end = 0;
                return false;
            }

            start = address & ~PageMask;
            end = AlignUp(address + size, PageSize);
            return true;
        }

        private bool TryFindFreeRange(ulong length, out ulong start) {
            ulong candidate = MinAddress;

            foreach (Reservation reservation in reservations) {
                if (candidate + length <= reservation.Base)
                    break;

                candidate = Math.Max(candidate, AlignUp(reservation.End, AllocationGranularity));
            }

            start = candidate;
            return candidate + length <= MaxAddress;
        }

        private bool Overlaps(ulong start, ulong end) {
            foreach (Reservation reservation in reservations) {
                if (reservation.Base < end && start < reservation.End)
                    return true;
            }

            return false;
        }

        private Reservation? FindReservation(ulong address) {
            foreach (Reservation reservation in reservations) {
                if (address >= reservation.Base && address < reservation.End)
                    return reservation;
            }

            return null;
        }

        private void FlushTlb() => Array.Clear(tlbTags);

        private static ulong AlignUp(ulong value, ulong alignment) => (value + alignment - 1) & ~(alignment - 1);
    }
}
