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

namespace RuntimeSpy.VirtualMachine.X86 {
    /// <summary>
    /// Everything a thread keeps of the processor while it's switched out: its registers,
    /// flags, instruction pointer, SSE and x87 state, and segment bases. Loading it into a
    /// processor resumes the thread exactly where it was.
    /// </summary>
    internal struct CpuState {
        public Registers Regs;
        public RFlags Flags;
        public ulong Rip;
        public XmmFile Xmm;
        public uint Mxcsr;
        public FpuFile FpuRegs;
        public int FpuTop;
        public ushort FpuControl;
        public ushort FpuStatus;
        public byte FpuValid;
        public ulong FsBase;
        public ulong GsBase;
    }

    public partial class Cpu {
        /// <summary>
        /// Takes a snapshot of the running thread's state, to switch it out.
        /// </summary>
        /// <returns>The state.</returns>
        internal CpuState SaveState() {
            return new CpuState {
                Regs = Regs,
                Flags = Flags,
                Rip = Rip,
                Xmm = Xmm,
                Mxcsr = Mxcsr,
                FpuRegs = FpuRegs,
                FpuTop = FpuTop,
                FpuControl = FpuControl,
                FpuStatus = fpuStatus,
                FpuValid = fpuValid,
                FsBase = FsBase,
                GsBase = GsBase,
            };
        }

        /// <summary>
        /// Switches a thread in: the processor continues with its state.
        /// </summary>
        /// <param name="state">The thread's state.</param>
        internal void LoadState(in CpuState state) {
            Regs = state.Regs;
            Flags = state.Flags;
            Rip = state.Rip;
            Xmm = state.Xmm;
            Mxcsr = state.Mxcsr;
            FpuRegs = state.FpuRegs;
            FpuTop = state.FpuTop;
            FpuControl = state.FpuControl;
            fpuStatus = state.FpuStatus;
            fpuValid = state.FpuValid;
            FsBase = state.FsBase;
            GsBase = state.GsBase;
        }
    }
}
