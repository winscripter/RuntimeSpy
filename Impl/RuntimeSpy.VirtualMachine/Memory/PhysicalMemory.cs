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

using System.Runtime.CompilerServices;

namespace RuntimeSpy.VirtualMachine.Memory {
    /// <summary>
    /// The VM's physical memory: the page frames every address space's committed pages
    /// live in, and the commit limit they share. Shared memory (file mappings) is frames
    /// that several address spaces, of one process or of several, map at once.
    /// </summary>
    /// <remarks>
    /// Each frame also has a code version, for the CPUs' caches of decoded instructions. A
    /// CPU that caches an instruction marks its frame as holding code. The first write to a
    /// marked frame, through any path, changes the frame's version and clears the mark, so
    /// every instruction cached from the frame is decoded again. Writes to frames nobody
    /// decoded from only cost the check.
    /// </remarks>
    internal sealed class PhysicalMemory {
        private readonly Stack<int> freeFrames;
        private readonly bool[] codeFrames;
        private readonly int[] frameVersions;

        /// <summary>
        /// Creates the VM's physical memory, zeroed.
        /// </summary>
        /// <param name="ramBytes">Its size, a positive multiple of <see cref="VirtualMemory.PageSize"/>.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="ramBytes"/> isn't a positive multiple of the page size.</exception>
        public PhysicalMemory(int ramBytes) {
            if (ramBytes <= 0 || (ramBytes % VirtualMemory.PageSize) != 0)
                throw new ArgumentOutOfRangeException(nameof(ramBytes), $"RAM must be a positive multiple of {VirtualMemory.PageSize} bytes.");

            Ram = new byte[ramBytes];

            int frames = ramBytes / VirtualMemory.PageSize;
            freeFrames = new Stack<int>(frames);

            for (int frame = frames - 1; frame >= 0; frame--)
                freeFrames.Push(frame);

            TotalPages = frames;
            codeFrames = new bool[frames];
            frameVersions = new int[frames];
        }

        /// <summary>
        /// The code version of the frame a byte of <see cref="Ram"/> is in.
        /// </summary>
        /// <param name="ramOffset">The byte's offset in <see cref="Ram"/>.</param>
        /// <returns>The version; it changes whenever the frame is written after <see cref="MarkCode"/>.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetCodeVersion(int ramOffset) => frameVersions[ramOffset >> VirtualMemory.PageShift];

        /// <summary>
        /// Marks the frame a byte of <see cref="Ram"/> is in as holding cached code, so the next write to it changes its version.
        /// </summary>
        /// <param name="ramOffset">The byte's offset in <see cref="Ram"/>.</param>
        public void MarkCode(int ramOffset) => codeFrames[ramOffset >> VirtualMemory.PageShift] = true;

        /// <summary>
        /// Notes a write to the frame a byte of <see cref="Ram"/> is in: if code was cached from it, the code is stale now.
        /// Everything that writes to <see cref="Ram"/> must call this (or <see cref="NoteWrite(int, int)"/>).
        /// </summary>
        /// <param name="ramOffset">The byte's offset in <see cref="Ram"/>.</param>
        /// <returns>Whether code was cached from the frame.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool NoteWrite(int ramOffset) {
            int frame = ramOffset >> VirtualMemory.PageShift;

            if (!codeFrames[frame])
                return false;

            codeFrames[frame] = false;
            frameVersions[frame]++;
            return true;
        }

        /// <summary>
        /// Notes a write to a range of <see cref="Ram"/>, which may span frames.
        /// </summary>
        /// <param name="ramOffset">Where the range starts in <see cref="Ram"/>.</param>
        /// <param name="length">Its length in bytes.</param>
        public void NoteWrite(int ramOffset, int length) {
            if (length <= 0)
                return;

            int last = (ramOffset + length - 1) >> VirtualMemory.PageShift;

            for (int frame = ramOffset >> VirtualMemory.PageShift; frame <= last; frame++)
                NoteWrite(frame << VirtualMemory.PageShift);
        }

        /// <summary>
        /// The memory itself. Only buses and address spaces use it directly.
        /// </summary>
        public byte[] Ram { get; }

        /// <summary>
        /// How many pages can be committed at once, by all address spaces together: one
        /// per frame.
        /// </summary>
        public long TotalPages { get; }

        /// <summary>
        /// How many pages all address spaces have committed.
        /// </summary>
        public long CommittedPages { get; private set; }

        /// <summary>
        /// Charges pages to the commit limit, if they fit.
        /// </summary>
        /// <param name="pages">How many.</param>
        /// <returns>False if they don't fit; nothing is charged then.</returns>
        public bool TryCharge(long pages) {
            if (pages > TotalPages - CommittedPages)
                return false;

            CommittedPages += pages;
            return true;
        }

        /// <summary>
        /// Gives back pages charged to the commit limit.
        /// </summary>
        /// <param name="pages">How many.</param>
        public void Uncharge(long pages) {
            CommittedPages -= pages;
        }

        /// <summary>
        /// Takes a free frame, zeroed. The commit charge guarantees one for every committed page.
        /// </summary>
        /// <returns>The frame.</returns>
        /// <exception cref="InvalidOperationException">There's none, which commit accounting rules out.</exception>
        public int AllocateFrame() {
            if (!freeFrames.TryPop(out int frame))
                throw new InvalidOperationException("Out of physical pages despite commit accounting.");

            // A frame freed and taken again may have held code another mapping cached.
            NoteWrite(frame * VirtualMemory.PageSize);
            Array.Clear(Ram, frame * VirtualMemory.PageSize, VirtualMemory.PageSize);
            return frame;
        }

        /// <summary>
        /// Gives back a frame.
        /// </summary>
        /// <param name="frame">The frame.</param>
        public void FreeFrame(int frame) {
            freeFrames.Push(frame);
        }
    }
}
