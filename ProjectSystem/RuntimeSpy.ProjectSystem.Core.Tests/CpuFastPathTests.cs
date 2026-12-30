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

using RuntimeSpy.VirtualMachine.Memory;
using RuntimeSpy.VirtualMachine.X86;
using System.Runtime.Intrinsics;
using Xunit;

namespace RuntimeSpy.ProjectSystem.Core.Tests {
    /// <summary>
    /// Runs random programs with and without the CPU's fast path, which must not make a difference.
    /// </summary>
    public class CpuFastPathTests {
        const ulong CODE = 0x10000;
        const ulong DATA = 0x20000;
        const int CODE_SIZE = 0x2000;
        const int DATA_SIZE = 0x3000;
        const int MAX_STEPS = 300;

        /// <summary>
        /// Opcodes with a ModRM byte, and how many bytes of immediate follow (4 means 2 with an operand size prefix).
        /// </summary>
        static readonly (int Opcode, int Immediate)[] MODRM = [
            (0x00, 0), (0x01, 0), (0x02, 0), (0x03, 0), (0x08, 0), (0x09, 0), (0x0B, 0), (0x11, 0), (0x13, 0), (0x19, 0), (0x1B, 0),
            (0x21, 0), (0x23, 0), (0x28, 0), (0x29, 0), (0x2B, 0), (0x31, 0), (0x33, 0), (0x38, 0), (0x39, 0), (0x3A, 0), (0x3B, 0),
            (0x63, 0), (0x69, 4), (0x6B, 1), (0x80, 1), (0x81, 4), (0x83, 1), (0x84, 0), (0x85, 0), (0x87, 0), (0x88, 0), (0x89, 0), (0x8A, 0),
            (0x8B, 0), (0x8D, 0), (0xC0, 1), (0xC1, 1), (0xD1, 0), (0xD3, 0), (0xC6, 1), (0xC7, 4), (0xF7, -1), (0xFF, 0),
            (0x0FAF, 0), (0x0FB6, 0), (0x0FB7, 0), (0x0FBE, 0), (0x0FBF, 0), (0xFE, 0),
            (0x0F10, 0), (0x0F11, 0), (0x0F28, 0), (0x0F29, 0), (0x0F6F, 0), (0x0F7F, 0)
        ];

        static Cpu CreateCpu(int bitness, byte[] code, byte[] data, ulong[] registers, ulong flags) {
            VirtualMemory memory = new(0x20000, bitness);
            foreach ((ulong address, int size) in new[] { (CODE, CODE_SIZE), (DATA, DATA_SIZE) }) {
                Assert.Equal(MemoryResult.Success, memory.Reserve(address, (ulong)size, PageProtection.All, RegionType.Private, out _));
                Assert.Equal(MemoryResult.Success, memory.Commit(address, (ulong)size, PageProtection.All, out _));
            }
            // One page of data can't be written.
            memory.Protect(DATA + 0x2000, 0x1000, PageProtection.Read, out _);
            memory.WritePrivileged(CODE, code);
            memory.WritePrivileged(DATA, data);

            Cpu cpu = new(memory, bitness) { Rip = CODE, Flags = new RFlags(flags) };
            for (int i = 0; i < 16; i++) {
                cpu.Regs[i] = registers[i];
            }
            memories.Add(cpu, memory);
            return cpu;
        }

        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Cpu, VirtualMemory> memories = new();

        static byte[] GetMemory(Cpu cpu) {
            byte[] bytes = new byte[CODE_SIZE + DATA_SIZE];
            Assert.True(memories.TryGetValue(cpu, out VirtualMemory? memory));
            Assert.True(memory.TryReadPrivileged(CODE, bytes.AsSpan(0, CODE_SIZE)));
            Assert.True(memory.TryReadPrivileged(DATA, bytes.AsSpan(CODE_SIZE)));
            return bytes;
        }

        static byte[] CreateCode(Random random, int bitness) {
            List<byte> code = new();
            while (code.Count < CODE_SIZE - 32) {
                bool isSmall = random.Next(8) == 0;
                if (isSmall) {
                    code.Add(0x66);
                }
                if (random.Next(40) == 0) {
                    code.Add(random.Next(3) switch { 0 => 0x67, 1 => 0xF3, _ => 0xF0 });
                }
                if (bitness == 64 && random.Next(2) == 0) {
                    code.Add((byte)(0x40 + random.Next(16)));
                }
                int kind = random.Next(20);
                if (kind < 13) {
                    (int opcode, int immediate) = MODRM[random.Next(MODRM.Length)];
                    if (random.Next(12) == 0) {
                        opcode = 0x0F40 + random.Next(16);
                        immediate = 0;
                    } else if (random.Next(12) == 0) {
                        opcode = 0x0F90 + random.Next(16);
                        immediate = 0;
                    }
                    if (opcode > 0xFF) {
                        code.Add((byte)(opcode >> 8));
                    }
                    code.Add((byte)opcode);
                    int modRM = random.Next(256);
                    if (opcode == 0xF7) {
                        // TEST has an immediate, NOT and NEG don't.
                        modRM = (modRM & 0xC7) | (random.Next(3) switch { 0 => 0, 1 => 2, _ => 3 } << 3);
                        immediate = (modRM & 0x38) == 0 ? 4 : 0;
                    } else if (opcode == 0xFE) {
                        modRM &= 0xCF;
                    } else if (opcode == 0xFF) {
                        // INC, DEC, CALL, JMP and PUSH; not the far ones.
                        modRM = (modRM & 0xC7) | (new[] { 0, 1, 0, 1, 2, 4, 6 }[random.Next(7)] << 3);
                    } else if (opcode is 0xC6 or 0xC7) {
                        modRM &= 0xC7;
                    }
                    code.Add((byte)modRM);
                    int mod = modRM >> 6;
                    int rm = modRM & 7;
                    if (mod != 3 && rm == 4) {
                        code.Add((byte)random.Next(256));
                    }
                    if (mod == 1) {
                        code.Add((byte)random.Next(256));
                    } else if (mod == 2 || (mod == 0 && rm == 5)) {
                        code.AddRange(BitConverter.GetBytes(mod == 0 && bitness == 32 ? (int)DATA + random.Next(DATA_SIZE) : random.Next(-64, 64)));
                    }
                    AddImmediate(immediate == 4 && isSmall ? 2 : immediate);
                } else if (kind < 15) {
                    code.Add((byte)(0x50 + random.Next(16)));
                } else if (kind < 17) {
                    code.Add((byte)(0x70 + random.Next(16)));
                    code.Add((byte)random.Next(0, 24));
                } else if (kind == 17) {
                    code.Add((byte)(0xB0 + random.Next(8)));
                    AddImmediate(1);
                } else if (kind == 18) {
                    code.Add((byte)(random.Next(5) switch { 0 => 0x6A, 1 => 0xEB, 2 => 0x98, 3 => 0x99, _ => 0x90 }));
                    if (code[^1] is 0x6A or 0xEB) {
                        code.Add((byte)random.Next(0, 24));
                    }
                } else {
                    code.Add(random.Next(2) == 0 ? (byte)0xE8 : (byte)0xC3);
                    if (code[^1] == 0xE8) {
                        code.AddRange(BitConverter.GetBytes(random.Next(0, 24)));
                    }
                }
            }
            return code.ToArray();

            void AddImmediate(int size) {
                for (int i = 0; i < size; i++) {
                    code.Add((byte)(random.Next(3) == 0 ? random.Next(256) : 0));
                }
            }
        }

        static ulong CreateValue(Random random, int bitness) {
            ulong value = random.Next(8) switch {
                // Mostly somewhere in the data, now and then across pages, outside of it or in the code.
                < 4 => DATA + (ulong)random.Next(0x100, 0x1F00),
                4 => DATA + 0x1000 - (ulong)random.Next(10),
                5 => random.Next(3) == 0 ? CODE + (ulong)random.Next(CODE_SIZE) : DATA + 0x2000 + (ulong)random.Next(0x1100),
                6 => (ulong)random.Next(-4, 5),
                _ => (ulong)random.NextInt64(long.MinValue, long.MaxValue)
            };
            return bitness == 32 ? (uint)value : value;
        }

        [Theory]
        [InlineData(64, 1)]
        [InlineData(64, 2)]
        [InlineData(32, 3)]
        public void RandomPrograms_RunTheSame(int bitness, int seed) {
            Random random = new(seed);
            long fastCount = 0;
            long allCount = 0;
            int faults = 0;

            for (int program = 0; program < 500; program++) {
                byte[] code = CreateCode(random, bitness);
                byte[] data = new byte[DATA_SIZE];
                random.NextBytes(data);
                ulong[] registers = Enumerable.Range(0, 16).Select(i => CreateValue(random, bitness)).ToArray();
                registers[4] = DATA + 0x800;
                Vector128<ulong>[] vectors = Enumerable.Range(0, 16).Select(i => Vector128.Create((ulong)random.NextInt64(), (ulong)i)).ToArray();
                ulong flags = (ulong)random.Next() & 0x8D5;

                // Return addresses that lead somewhere.
                for (int i = 0x7F0; i < 0x900; i += bitness / 8) {
                    BitConverter.TryWriteBytes(data.AsSpan(i), CODE + (ulong)random.Next(CODE_SIZE));
                }

                Cpu slow = CreateCpu(bitness, code, data, registers, flags);
                Cpu fast = CreateCpu(bitness, code, data, registers, flags);
                for (int i = 0; i < 16; i++) {
                    slow.Xmm[i] = fast.Xmm[i] = vectors[i];
                }
                ulong steps = 0;

                while (steps < MAX_STEPS) {
                    ulong done = fast.RunFast((ulong)random.Next(1, 40));
                    fastCount += (long)done;

                    for (ulong i = 0; i < done; i++) {
                        slow.Step();
                    }
                    AssertSame(slow, fast, program);

                    Exception? error = Record.Exception(fast.Step);
                    Assert.Equal(error?.GetType(), Record.Exception(slow.Step)?.GetType());
                    AssertSame(slow, fast, program);
                    steps += done + 1;

                    if (error != null) {
                        // Most programs soon do something impossible. They go on somewhere else, with other registers.
                        faults++;
                        slow.Rip = fast.Rip = CODE + (ulong)random.Next(CODE_SIZE - 64);
                        for (int i = 0; i < 16; i++) {
                            slow.Regs[i] = fast.Regs[i] = i == 4 ? DATA + 0x800 : CreateValue(random, bitness);
                        }
                    }
                }
                allCount += (long)steps;
                Assert.Equal(GetMemory(slow), GetMemory(fast));
            }
            // Otherwise it wouldn't have tested much.
            Assert.True(fastCount > allCount / 4 && faults > 100, $"{fastCount} of {allCount} instructions were fast, with {faults} faults.");
        }

        static void AssertSame(Cpu slow, Cpu fast, int program) {
            bool same = slow.Rip == fast.Rip && slow.Flags.Value == fast.Flags.Value && slow.InstructionsRetired == fast.InstructionsRetired;
            for (int i = 0; i < 16; i++) {
                same &= slow.Regs[i] == fast.Regs[i] && slow.Xmm[i] == fast.Xmm[i];
            }
            Assert.True(same, same ? null : $"Program {program}: {Describe(slow)} but fast {Describe(fast)}");
        }

        static string Describe(Cpu cpu) {
            return $"rip={cpu.Rip:X} flags={cpu.Flags.Value:X} n={cpu.InstructionsRetired} " + string.Join(' ', Enumerable.Range(0, 16).Select(i => cpu.Regs[i].ToString("X")));
        }

        [Fact]
        public void CodeThatOverwritesTheNextInstruction_RunsTheNewOne() {
            byte[] code = new byte[64];
            // mov byte [rip+3], 2 (the immediate of the next one); mov eax, 1; hlt
            new byte[] { 0xC6, 0x05, 0x01, 0, 0, 0, 2, 0xB8, 1, 0, 0, 0, 0xF4 }.CopyTo(code, 0);
            Cpu cpu = CreateCpu(64, code, new byte[DATA_SIZE], new ulong[16], 0);
            // The translated block has to exist, and the page has to be in the TLB.
            for (int i = 0; i < 3; i++) {
                cpu.Rip = CODE;
                cpu.Halted = false;
                while (!cpu.Halted) {
                    cpu.RunFast(100);
                    cpu.Step();
                }
                Assert.Equal(2UL, cpu.Regs.Rax);
                cpu.Bus.Write(CODE + 8, (byte)1);
            }
        }
    }
}
