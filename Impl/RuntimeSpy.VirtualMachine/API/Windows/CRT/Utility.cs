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
//  Implementation of api-ms-win-crt-utility-l1-1-0.dll's qsort, and the floating-point
//  control functions of api-ms-win-crt-runtime-l1-1-0.dll
//

// Almost all CRT methods aren't PascalCase, but casing must match with
// the generated ABI code.
#pragma warning disable IDE1006 // Naming rule violation

using RuntimeSpy.VirtualMachine.Memory;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // qsort sorts with a merge sort, so it's stable, and takes n log n comparisons at most.
    // The program's comparison function runs as a guest call for each one, after the one
    // before it returns; the elements stay where they are until the order is known, so the
    // function always gets the elements' own addresses. Then they're moved into place.
    //
    // The floating-point control word (_controlfp_s) is kept but changes nothing: the VM's
    // processor always rounds to nearest, with every floating-point exception masked.
    public partial class WindowsMethods {
        /// <summary>
        /// The most elements qsort sorts: the order takes 4 bytes of host memory for each.
        /// </summary>
        private const ulong MaxSortElements = 1 << 24;

        // The floating-point control word: _MCW_EM (exception masks), _MCW_RC (rounding),
        // _MCW_PC (precision, x86 only), _MCW_DN (denormal control) and _MCW_IC (infinity, x86).
        private const uint _MCW_EM = 0x0008001F;
        private const uint _MCW_RC = 0x00000300;
        private const uint _MCW_PC = 0x00030000;
        private const uint _MCW_DN = 0x03000000;
        private const uint _MCW_IC = 0x00040000;

        /// <summary>
        /// The control word's initial value, _CW_DEFAULT: every exception masked, round to
        /// nearest, and on x86 53-bit precision.
        /// </summary>
        private uint DefaultControlWord => pointerSize == 4 ? 0x0009001FU : 0x0008001FU;

        private uint? controlWord;

        /// <summary>
        /// Sorts an array.
        /// </summary>
        /// <param name="arrayBase">The array.</param>
        /// <param name="number">How many elements it has.</param>
        /// <param name="width">Each one's size in bytes.</param>
        /// <param name="compare">int __cdecl Compare(const void *a, const void *b): below 0, 0 or above 0 as a comes before, with or after b.</param>
        /// <remarks>
        /// The sort is done once the call returns. A NULL array (with elements) or function,
        /// or more than 16,777,216 elements, fails fast.
        /// </remarks>
        public void qsort(ulong arrayBase, ulong number, ulong width, ulong compare) {
            if (number < 2 || width == 0)
                return;

            if (arrayBase == 0 || compare == 0 || number > MaxSortElements) {
                PrintfInvalidParameter();
                return;
            }

            SortJob job = new(arrayBase, (int)number, width, compare);
            job.Steps = MergeSort(job).GetEnumerator();
            ContinueSort(job);
        }

        /// <summary>
        /// Starts the sort's next comparison, or finishes it.
        /// </summary>
        private void ContinueSort(SortJob job) {
            if (!job.Steps!.MoveNext()) {
                ApplySortOrder(job);
                return;
            }

            (int a, int b) = job.Steps.Current;
            GuestCall call = new(job.Compare, new[] { job.Address(a), job.Address(b) }, mustSucceed: false, returned: value => job.LastResult = (int)(uint)value);
            QueueGuestCalls?.Invoke(new List<GuestCall> { call }, () => ContinueSort(job));
        }

        /// <summary>
        /// A bottom-up merge sort of the elements' indices; it yields each pair to compare,
        /// and reads the comparison's result from the job.
        /// </summary>
        private static IEnumerable<(int, int)> MergeSort(SortJob job) {
            int n = job.Order.Length;
            int[] order = job.Order;
            int[] merged = new int[n];

            for (int run = 1; run < n; run *= 2) {
                for (int low = 0; low < n - run; low += 2 * run) {
                    int middle = low + run;
                    int high = Math.Min(low + (2 * run), n);
                    int i = low, j = middle, k = low;

                    while (i < middle && j < high) {
                        yield return (order[i], order[j]);

                        // Equal elements keep their order.
                        merged[k++] = job.LastResult <= 0 ? order[i++] : order[j++];
                    }

                    while (i < middle)
                        merged[k++] = order[i++];

                    while (j < high)
                        merged[k++] = order[j++];

                    Array.Copy(merged, low, order, low, high - low);
                }
            }
        }

        /// <summary>
        /// Moves the elements to their sorted places, one cycle of the permutation at a time,
        /// through a block that holds one element.
        /// </summary>
        private void ApplySortOrder(SortJob job) {
            int n = job.Order.Length;

            if (!heaps.TryAllocate(processHeap, job.Width, zero: false, out ulong held)) {
                SetErrno(ENOMEM);
                CrtFailFast(FAST_FAIL_FATAL_APP_EXIT);
                return;
            }

            bool[] placed = new bool[n];

            for (int start = 0; start < n; start++) {
                if (placed[start] || job.Order[start] == start) {
                    placed[start] = true;
                    continue;
                }

                // Position k gets the element that was at Order[k].
                CopyGuestBlock(held, job.Address(start), job.Width);
                int position = start;

                while (true) {
                    placed[position] = true;
                    int from = job.Order[position];

                    if (from == start) {
                        CopyGuestBlock(job.Address(position), held, job.Width);
                        break;
                    }

                    CopyGuestBlock(job.Address(position), job.Address(from), job.Width);
                    position = from;
                }
            }

            heaps.TryFree(processHeap, held);
        }

        /// <summary>
        /// Copies bytes within guest memory, a page at a time.
        /// </summary>
        /// <exception cref="VMAccessViolationException">The memory isn't accessible; on Windows the program would crash too.</exception>
        private void CopyGuestBlock(ulong destination, ulong source, ulong length) {
            Span<byte> chunk = stackalloc byte[4096];

            for (ulong done = 0; done < length;) {
                Span<byte> part = chunk.Slice(0, (int)Math.Min((ulong)chunk.Length, length - done));

                if (!memory.TryRead(source + done, part))
                    throw new VMAccessViolationException(source + done, Memory.MemoryAccessKind.Read);

                WriteGuestBytes(destination + done, part);
                done += (ulong)part.Length;
            }
        }

        /// <summary>
        /// Gets and sets the floating-point control word. It's kept, but the VM's processor
        /// always rounds to nearest with every exception masked.
        /// </summary>
        /// <param name="currentControl">Receives the new control word, or NULL.</param>
        /// <param name="newControl">The new bits.</param>
        /// <param name="mask">Which bits to change; 0 only reads it.</param>
        /// <returns>0, or EINVAL for bits that aren't control bits (on x64 also precision and infinity control), which fails fast.</returns>
        /// <exception cref="VMAccessViolationException"><paramref name="currentControl"/> isn't writable; on Windows the program would crash too.</exception>
        public int _controlfp_s(ulong currentControl, uint newControl, uint mask) {
            uint valid = _MCW_EM | _MCW_RC | _MCW_DN | (pointerSize == 4 ? _MCW_PC | _MCW_IC : 0);

            if ((mask & ~valid) != 0) {
                if (currentControl != 0)
                    WriteGuestUInt32(currentControl, controlWord ?? DefaultControlWord);

                PrintfInvalidParameter();
                return EINVAL;
            }

            uint word = controlWord ?? DefaultControlWord;
            word = (word & ~mask) | (newControl & mask);
            controlWord = word;

            if (currentControl != 0)
                WriteGuestUInt32(currentControl, word);

            return 0;
        }

        /// <summary>
        /// Reports an invalid argument to a C runtime function: the invalid parameter
        /// handler, which fails fast with FAST_FAIL_INVALID_ARG.
        /// </summary>
        public void _invalid_parameter_noinfo() {
            CrtFailFast(FAST_FAIL_INVALID_ARG);
        }

        /// <summary>
        /// A qsort in progress.
        /// </summary>
        private sealed class SortJob {
            public SortJob(ulong arrayBase, int count, ulong width, ulong compare) {
                Base = arrayBase;
                Width = width;
                Compare = compare;
                Order = new int[count];

                for (int i = 0; i < count; i++)
                    Order[i] = i;
            }

            public ulong Base { get; }

            public ulong Width { get; }

            /// <summary>
            /// The comparison function.
            /// </summary>
            public ulong Compare { get; }

            /// <summary>
            /// The sorted order: position k gets the element that was at Order[k].
            /// </summary>
            public int[] Order { get; }

            /// <summary>
            /// The sort's comparisons still to make.
            /// </summary>
            public IEnumerator<(int, int)>? Steps { get; set; }

            /// <summary>
            /// What the last comparison returned.
            /// </summary>
            public int LastResult { get; set; }

            public ulong Address(int index) => Base + ((ulong)index * Width);
        }
    }
}
