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

using Iced.Intel;
using RuntimeSpy.VirtualMachine.Memory;
using System.Runtime.CompilerServices;

namespace RuntimeSpy.VirtualMachine.X86 {
    // The cache of decoded instructions: decoding is most of what an instruction costs, and
    // programs run the same instructions over and over.
    //
    // It's 2-way set-associative by instruction address: each set holds the instruction
    // used last (way 0) and the one before (way 1), so two hot instructions whose addresses
    // share a set don't keep evicting each other. An entry is used only if all of these
    // still hold, so that it's never stale:
    //   - The address is the same.
    //   - The address still translates, with execute access, to the same byte of RAM:
    //     the page wasn't remapped, and it's still executable. (The TLB makes this cheap.)
    //   - The frame's code version is the same: nothing wrote to it since, whether the
    //     program itself, an API on its behalf, the loader, or another process sharing it.
    // Instructions that cross into another page aren't cached, since the second page isn't
    // checked. Import thunks are never cached either: the CPU looks for one before it
    // decodes, and creating a thunk rewrites its bytes, which drops any stale entry for it.
    public partial class Cpu {
        /// <summary>
        /// Sets in the cache, a power of two, of two entries each. An entry holds a decoded
        /// instruction (about 64 bytes in all), so the cache costs the host a fixed 4 MiB per CPU.
        /// </summary>
        private const int DecodeCacheSets = 32768;

        private readonly DecodedInstruction[] decodeCache = new DecodedInstruction[DecodeCacheSets * 2];

        /// <summary>
        /// Instructions this CPU had to decode because the cache didn't have them (or had them
        /// stale). With <see cref="InstructionsRetired"/>, it tells how well the cache works.
        /// </summary>
        public ulong DecodeCacheMisses { get; private set; }

        /// <summary>
        /// The misses where the cache had the instruction, but stale: its page had been
        /// written to or remapped since. The other misses are new code, or entries another
        /// address took.
        /// </summary>
        public ulong DecodeCacheStaleMisses { get; private set; }

        /// <summary>
        /// The index of a set's way 0; way 1 follows it.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int DecodeCacheSet(ulong address) => ((int)(address ^ (address >> 15)) & (DecodeCacheSets - 1)) * 2;

        /// <summary>
        /// Finds an instruction in the cache.
        /// </summary>
        /// <param name="address">Its address.</param>
        /// <param name="instruction">The decoded instruction.</param>
        /// <returns>Whether the cache had it, current.</returns>
        /// <exception cref="VMAccessViolationException">The cache had the address, but it isn't executable now.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool TryGetDecoded(ulong address, out Instruction instruction) {
            int set = DecodeCacheSet(address);
            ref DecodedInstruction first = ref decodeCache[set];

            // Address 0 is never mapped, so an empty entry never matches an address that runs.
            if (first.Address == address && address != 0)
                return TryUseDecoded(ref first, out instruction);

            ref DecodedInstruction second = ref decodeCache[set + 1];

            if (second.Address == address && address != 0 && TryUseDecoded(ref second, out instruction)) {
                // It's the one used last now.
                (first, second) = (second, first);
                return true;
            }

            instruction = default;
            return false;
        }

        /// <summary>
        /// Uses an entry whose address matches, if it's still current.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool TryUseDecoded(ref DecodedInstruction entry, out Instruction instruction) {
            int offset = Bus.TranslateCode(entry.Address);

            if (entry.RamOffset == offset && entry.Version == Bus.GetCodeVersion(offset)) {
                instruction = entry.Instruction;
                return true;
            }

            DecodeCacheStaleMisses++;
            instruction = default;
            return false;
        }

        /// <summary>
        /// Caches an instruction just decoded, unless it crosses into another page.
        /// </summary>
        /// <param name="instruction">The instruction.</param>
        private void CacheDecoded(in Instruction instruction) {
            DecodeCacheMisses++;
            ulong address = instruction.IP;

            if ((int)(address & VirtualMemory.PageMask) + instruction.Length > VirtualMemory.PageSize)
                return;

            int offset = Bus.TranslateCode(address);
            Bus.MarkCode(offset);

            // It goes in way 0, as the one used last; way 0's goes to way 1, evicting way 1's.
            // (A stale entry for the same address may stay in way 1; it never matches again
            // before it's evicted, since way 0 is looked at first.)
            int set = DecodeCacheSet(address);
            decodeCache[set + 1] = decodeCache[set];

            ref DecodedInstruction entry = ref decodeCache[set];
            entry.Address = address;
            entry.RamOffset = offset;
            entry.Version = Bus.GetCodeVersion(offset);
            entry.Instruction = instruction;
        }

        /// <summary>
        /// A cache entry: an instruction, and where its bytes were when it was decoded.
        /// </summary>
        private struct DecodedInstruction {
            /// <summary>
            /// The instruction's address, or 0 for an empty entry.
            /// </summary>
            public ulong Address;

            /// <summary>
            /// Where its first byte was in RAM.
            /// </summary>
            public int RamOffset;

            /// <summary>
            /// Its frame's code version then.
            /// </summary>
            public int Version;

            /// <summary>
            /// The instruction.
            /// </summary>
            public Instruction Instruction;
        }
    }
}
