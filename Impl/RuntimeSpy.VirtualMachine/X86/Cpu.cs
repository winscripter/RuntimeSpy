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
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace RuntimeSpy.VirtualMachine.X86 {
    public sealed partial class Cpu {
        public Registers Regs;
        public RFlags Flags = new(0);
        public readonly BusInterfaceUnit Bus;
        public IPortIO? Ports;
        public bool Halted;
        public event Action<byte>? Interrupt;

        /// <summary>
        /// Creates a CPU that runs in an address space.
        /// </summary>
        /// <param name="memory">The address space the CPU sees.</param>
        /// <param name="bitness">
        /// 64 for long mode (PE32+ images), 32 for protected mode (PE32 images).
        /// </param>
        /// <param name="time">The VM's time, which the CPUs of other processes share; a time of its own if null.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="bitness"/> is neither 32 nor 64.</exception>
        internal Cpu(VirtualMemory memory, int bitness = 64, MachineTime? time = null) {
            if (bitness is not 32 and not 64)
                throw new ArgumentOutOfRangeException(nameof(bitness), "Only 32-bit and 64-bit modes are supported.");

            Bus = new BusInterfaceUnit(memory);
            Bitness = bitness;
            this.time = time ?? new MachineTime();
        }

        private readonly MachineTime time;

        /// <summary>
        /// Operating mode: 32 or 64. Determines instruction decoding and the width
        /// of stack operations such as call, ret, push and pop.
        /// </summary>
        public int Bitness { get; }

        public ulong Rip {
            get => Bus.Ip;
            set => Bus.Ip = value;
        }

        public void Push<T>(T value) where T : unmanaged {
            Regs.Rsp -= (ulong)Unsafe.SizeOf<T>();
            Bus.Write(Regs.Rsp, value);
        }

        public T Pop<T>() where T : unmanaged {
            T value = Bus.Read<T>(Regs.Rsp);
            Regs.Rsp += (ulong)Unsafe.SizeOf<T>();
            return value;
        }

        /// <summary>
        /// Pushes a value with the stack width of the current mode (4 or 8 bytes).
        /// </summary>
        public void PushNative(ulong value) {
            if (Bitness == 32)
                Push((uint)value);
            else
                Push(value);
        }

        /// <summary>
        /// Pops a value with the stack width of the current mode (4 or 8 bytes).
        /// </summary>
        public ulong PopNative() => Bitness == 32 ? Pop<uint>() : Pop<ulong>();

        public void Jmp(ulong target) => Bus.Ip = target;

        public void Call(ulong target) {
            PushNative(Bus.Ip);
            Bus.Ip = target;
        }

        public void Ret(ushort imm = 0) { Bus.Ip = PopNative(); Regs.Rsp += imm; }
        public void Retf(ushort imm = 0) { Bus.Ip = PopNative(); _ = PopNative(); Regs.Rsp += imm; }
        public void Jrcxz(ulong target) { if (Regs.Rcx == 0) Bus.Ip = target; }
        public void Loop(ulong target) { if (--Regs.Rcx != 0) Bus.Ip = target; }
        public void Loope(ulong target) { if (--Regs.Rcx != 0 && Flags.ZF) Bus.Ip = target; }
        public void Loopne(ulong target) { if (--Regs.Rcx != 0 && !Flags.ZF) Bus.Ip = target; }

        public void Enter(ushort size, byte nesting) {
            nesting &= 31;
            ulong width = (ulong)Bitness / 8;
            PushNative(Regs.Rbp);
            ulong frame = Regs.Rsp;

            for (int i = 1; i < nesting; i++) {
                Regs.Rbp -= width;
                PushNative(Bitness == 32 ? Bus.Read<uint>(Regs.Rbp) : Bus.Read<ulong>(Regs.Rbp));
            }

            if (nesting > 0) {
                PushNative(frame);
            }

            Regs.Rbp = frame;
            Regs.Rsp -= size;
        }

        public void Leave() {
            Regs.Rsp = Regs.Rbp;
            Regs.Rbp = PopNative();
        }

        public void Pushfq() => Push(Flags.Value);
        public void Popfq() => Flags = new RFlags((Pop<ulong>() & RFlags.UserMask) | (Flags.Value & ~RFlags.UserMask));

        public void Sahf() {
            byte ah = Regs.Ah;
            Flags.SF = (ah & 0x80) != 0;
            Flags.ZF = (ah & 0x40) != 0;
            Flags.AF = (ah & 0x10) != 0;
            Flags.PF = (ah & 0x04) != 0;
            Flags.CF = (ah & 0x01) != 0;
        }

        public void Lahf() => Regs.Ah = (byte)((Flags.Value & 0xD5) | 2);

        public void Stc() => Flags.CF = true;
        public void Clc() => Flags.CF = false;
        public void Cmc() => Flags.CF = !Flags.CF;
        public void Std() => Flags.DF = true;
        public void Cld() => Flags.DF = false;
        public void Sti() => Flags.IF = true;
        public void Cli() => Flags.IF = false;

        public void Nop() { }
        public void Pause() { }
        public void Wait() { }
        public void Sfence() { }
        public void Prefetch() { }

        public void Hlt() => Halted = true;
        /// <summary>
        /// Raises a breakpoint fault. As on Windows, the exception reports the address of
        /// the INT3 itself, and continuing re-executes it unless a handler moves past it.
        /// </summary>
        /// <exception cref="CpuException">Always, with <see cref="Fault.Breakpoint"/>.</exception>
        [DoesNotReturn] public void Int3() => throw new CpuException(Fault.Breakpoint);
        public void Int(byte vector) => Interrupt?.Invoke(vector);

        [DoesNotReturn] public void Ud0() => throw new CpuException(Fault.InvalidOpcode);
        [DoesNotReturn] public void Ud1() => throw new CpuException(Fault.InvalidOpcode);
        [DoesNotReturn] public void Ud2() => throw new CpuException(Fault.InvalidOpcode);

        public void Cpuid() {
            (uint a, uint b, uint c, uint d) = QueryCpuid(Regs.Eax, Regs.Ecx);
            Regs.Eax = a;
            Regs.Ebx = b;
            Regs.Ecx = c;
            Regs.Edx = d;
        }

        /// <summary>
        /// What CPUID reports for a leaf: the features the emulator implements. The
        /// operating system's feature queries (IsProcessorFeaturePresent) answer from this
        /// too, so the two never disagree.
        /// </summary>
        /// <param name="leaf">EAX: the leaf.</param>
        /// <param name="subleaf">ECX: the subleaf, for leaves that have them.</param>
        /// <returns>EAX, EBX, ECX and EDX.</returns>
        public static (uint Eax, uint Ebx, uint Ecx, uint Edx) QueryCpuid(uint leaf, uint subleaf) {
            return (leaf, subleaf) switch {
                // "GenuineIntel", up to leaf 7.
                (0, _) => (7u, 0x756E6547u, 0x6C65746Eu, 0x49656E69u),

                // EDX: FPU, TSC, CX8, CMOV, FXSR, SSE, SSE2. ECX: POPCNT.
                (1, _) => (0x000306A9u, 0u, 1u << 23, (1u << 0) | (1u << 4) | (1u << 8) | (1u << 15) | (1u << 24) | (1u << 25) | (1u << 26)),

                // EBX: BMI1.
                (7, 0) => (0u, 1u << 3, 0u, 0u),
                _ => (0u, 0u, 0u, 0u),
            };
        }

        /// <summary>
        /// Reads the time-stamp counter: <see cref="TimeStampCounter"/>, never the host's.
        /// </summary>
        public void Rdtsc() {
            ulong t = TimeStampCounter;
            Regs.Eax = (uint)t;
            Regs.Edx = (uint)(t >> 32);
        }

        /// <summary>
        /// The virtual CPU's clock rate: a constant 1 GHz, so one cycle is one nanosecond.
        /// </summary>
        public const ulong CyclesPerSecond = 1_000_000_000;

        /// <summary>
        /// Instructions this CPU executed to completion. A call into a managed API counts as
        /// one; an instruction that faults doesn't count.
        /// </summary>
        public ulong InstructionsRetired { get; private set; }

        /// <summary>
        /// Cycles the VM spent idle: sleeping, or waiting until a timeout. Only grows.
        /// </summary>
        public ulong IdleCycles => time.IdleCycles;

        /// <summary>
        /// The time-stamp counter: one cycle per instruction any CPU of the VM retired,
        /// plus the idle cycles. It depends only on what the programs did, so every run sees
        /// the same times, and nothing about the host's clock leaks into the VM.
        /// </summary>
        public ulong TimeStampCounter => time.Cycles;

        /// <summary>
        /// Lets time pass while the CPU does nothing.
        /// </summary>
        /// <param name="cycles">How long, in cycles (nanoseconds).</param>
        public void Idle(ulong cycles) => time.Idle(cycles);

        /// <summary>
        /// Counts an instruction retired, by this CPU and by the VM.
        /// </summary>
        private void Retire() {
            InstructionsRetired++;
            time.Retire();
        }

        public void Xgetbv() {
            Regs.Eax = 3;
            Regs.Edx = 0;
        }
    }
}
