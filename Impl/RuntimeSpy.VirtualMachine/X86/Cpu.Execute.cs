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
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;

namespace RuntimeSpy.VirtualMachine.X86 {
    public partial class Cpu {
        public ulong FsBase, GsBase;
        internal IX86CallInterceptor? CallInterceptor { get; set; }

        /// <summary>
        /// Receives faults. Without one, faults propagate out of <see cref="Step"/> as exceptions.
        /// </summary>
        internal ICpuFaultSink? FaultSink { get; set; }
        private Decoder? decoder;

        /// <summary>
        /// Executes one instruction, or one call into a managed API implementation.
        /// </summary>
        /// <remarks>
        /// Faults are precise: if the instruction faults, every register is restored to
        /// its value before the instruction, and the instruction pointer is left on it,
        /// so the instruction can be retried once the cause is fixed. The fault then goes
        /// to <see cref="FaultSink"/>.
        /// </remarks>
        /// <exception cref="VMAccessViolationException">
        /// The instruction accessed memory it isn't allowed to, and there is no <see cref="FaultSink"/>.
        /// </exception>
        /// <exception cref="CpuException">
        /// The instruction raised another fault, such as a divide error, and there is no <see cref="FaultSink"/>.
        /// </exception>
        public void Step() {
            ulong start = Bus.Ip;
            Registers savedRegisters = Regs;
            RFlags savedFlags = Flags;

            try {
                // Most instructions come from the cache. A cached address is never a thunk,
                // since thunks never decode.
                if (!TryGetDecoded(start, out Instruction i)) {
                    // Imported functions resolve to thunk addresses that contain no guest code.
                    // Reaching one, whether through "call [iat]" or a "jmp [iat]" stub, runs
                    // the managed implementation instead, which also performs the return.
                    if (CallInterceptor is not null && CallInterceptor.InterceptsCall(start)) {
                        CallInterceptor.InterceptCall(start);
                        Retire();
                        return;
                    }

                    Decoder d = decoder ??= Decoder.Create(Bitness, Bus.GetCodeReader());
                    d.IP = start;
                    d.Decode(out i);

                    // Iced reports undecodable bytes as an INVALID instruction rather than
                    // faulting, so those are cached like any other.
                    CacheDecoded(in i);
                }

                Bus.Ip = i.NextIP;
                Execute(in i);
                Retire();
            } catch (Exception e) when (e is VMAccessViolationException or CpuException) {
                // Like a real fault, undo the instruction's effect on registers and leave
                // the instruction pointer on it.
                Regs = savedRegisters;
                Flags = savedFlags;
                Bus.Ip = start;

                if (e is VMAccessViolationException accessViolation)
                    accessViolation.InstructionPointer ??= start;

                if (FaultSink is null)
                    throw;

                FaultSink.OnFault(start, e);
            }
        }

        public ulong Run(ulong limit = ulong.MaxValue) {
            ulong n = 0;
            while (!Halted && n < limit) { Step(); n++; }
            return n;
        }

        private static bool IsXmm(Register r) => r is >= Register.XMM0 and <= Register.XMM15;
        private static int StIdx(Register r) => r - Register.ST0;
        private static RepPrefix RepOf(in Instruction i) => i.HasRepnePrefix ? RepPrefix.Repne : i.HasRepPrefix ? RepPrefix.Rep : RepPrefix.None;

        private static ulong SignExtend(ulong v, int size) => size switch {
            1 => (ulong)(long)(sbyte)v,
            2 => (ulong)(long)(short)v,
            4 => (ulong)(long)(int)v,
            _ => v,
        };

        private static int Gpr8(Register r) => r <= Register.BL ? r - Register.AL : r - Register.SPL + 4;

        private static int GprIndex<T>(Register r) where T : unmanaged
            => Unsafe.SizeOf<T>() == 8 ? r - Register.RAX : Unsafe.SizeOf<T>() == 4 ? r - Register.EAX : r - Register.AX;

        private T ReadReg<T>(Register r) where T : unmanaged, IBinaryInteger<T> => Unsafe.SizeOf<T>() == 1
                ? r is >= Register.AH and <= Register.BH ? T.CreateTruncating(Regs.GetHigh8(r - Register.AH)) : Regs.Get<T>(Gpr8(r))
                : Regs.Get<T>(GprIndex<T>(r));

        private void WriteReg<T>(Register r, T v) where T : unmanaged, IBinaryInteger<T> {
            if (Unsafe.SizeOf<T>() == 1) {
                if (r is >= Register.AH and <= Register.BH)
                    Regs.SetHigh8(r - Register.AH, byte.CreateTruncating(v));
                else
                    Regs.Set(Gpr8(r), v);
            } else {
                Regs.Set(GprIndex<T>(r), v);
            }
        }

        private ulong ReadAddrReg(Register r)
            => r is >= Register.RAX and <= Register.R15 ? Regs[r - Register.RAX] : Regs[r - Register.EAX] & 0xFFFFFFFF;

        private ulong GetEffectiveAddress(in Instruction i) {
            ulong a = i.MemoryDisplacement64;
            Register b = i.MemoryBase, x = i.MemoryIndex;
            if (b is not Register.None and not Register.RIP and not Register.EIP)
                a += ReadAddrReg(b);
            if (x != Register.None)
                a += ReadAddrReg(x) * (ulong)i.MemoryIndexScale;
            if ((b >= Register.EAX && b <= Register.R15D) || (x >= Register.EAX && x <= Register.R15D))
                a = (uint)a;
            return a;
        }

        private ulong Addr(in Instruction i) {
            ulong a = GetEffectiveAddress(in i);
            return i.MemorySegment switch {
                Register.FS => a + FsBase,
                Register.GS => a + GsBase,
                _ => a,
            };
        }

        private static int OpSize(in Instruction i, int n) => i.GetOpKind(n) switch {
            OpKind.Register => i.GetOpRegister(n).GetSize(),
            OpKind.Memory => i.MemorySize.GetSize(),
            _ => 8,
        };

        private T Read<T>(in Instruction i, int n) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            return i.GetOpKind(n) switch {
                OpKind.Register => ReadReg<T>(i.GetOpRegister(n)),
                OpKind.Memory => Bus.Read<T>(Addr(in i)),
                _ => T.CreateTruncating(i.GetImmediate(n)),
            };
        }

        private void Write<T>(in Instruction i, int n, T v) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            if (i.GetOpKind(n) == OpKind.Register)
                WriteReg(i.GetOpRegister(n), v);
            else
                Bus.Write(Addr(in i), v);
        }

        private ulong ReadU(in Instruction i, int n) {
            OpKind k = i.GetOpKind(n);
            return k is not OpKind.Register and not OpKind.Memory
                ? i.GetImmediate(n)
                : OpSize(in i, n) switch {
                    1 => Read<byte>(in i, n),
                    2 => Read<ushort>(in i, n),
                    4 => Read<uint>(in i, n),
                    _ => Read<ulong>(in i, n),
                };
        }

        private void WriteU(in Instruction i, int n, ulong v) {
            switch (OpSize(in i, n)) {
                case 1:
                    Write(in i, n, (byte)v);
                    break;
                case 2:
                    Write(in i, n, (ushort)v);
                    break;
                case 4:
                    Write(in i, n, (uint)v);
                    break;
                default:
                    Write(in i, n, v);
                    break;
            }
        }

        private ulong BranchTarget(in Instruction i) {
            return i.Op0Kind is OpKind.NearBranch16 or OpKind.NearBranch32 or OpKind.NearBranch64
                ? i.NearBranchTarget
                : ReadU(in i, 0);
        }

        private ushort Port(in Instruction i, int n) => i.GetOpKind(n) == OpKind.Register ? Regs.Dx : i.Immediate8;

        private void PushOp(in Instruction i) {
            ulong v = ReadU(in i, 0);
            if (i.Op0Kind is OpKind.Register or OpKind.Memory && OpSize(in i, 0) == 2)
                Push((ushort)v);
            else
                PushNative(v);
        }

        private void PopOp(in Instruction i) {
            bool w = i.Op0Kind is OpKind.Register or OpKind.Memory && OpSize(in i, 0) == 2;
            WriteU(in i, 0, w ? Pop<ushort>() : PopNative());
        }

        private void BitTest<T>(in Instruction i, int kind) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            int bits = Bits.Width<T>();
            bool mem = i.Op0Kind == OpKind.Memory;
            ulong addr = 0;
            int bit;
            T v;
            if (mem) {
                if (i.Op1Kind == OpKind.Register) {
                    long off = (long)Bits.Sx(Read<T>(in i, 1));
                    addr = Addr(in i) + (ulong)((off >> BitOperations.Log2((uint)bits)) * (bits / 8));
                    bit = (int)(off & (bits - 1));
                } else {
                    addr = Addr(in i);
                    bit = i.Immediate8 & (bits - 1);
                }
                v = Bus.Read<T>(addr);
            } else {
                v = Read<T>(in i, 0);
                bit = (int)(ReadU(in i, 1) & (ulong)(bits - 1));
            }
            switch (kind) {
                case 0:
                    Bt(v, bit);
                    return;
                case 1:
                    v = Bts(v, bit);
                    break;
                case 2:
                    v = Btr(v, bit);
                    break;
                default:
                    v = Btc(v, bit);
                    break;
            }
            if (mem)
                Bus.Write(addr, v);
            else
                Write(in i, 0, v);
        }

        private void StoreWide<T>(T lo, T hi) where T : unmanaged, IBinaryInteger<T> {
            if (Unsafe.SizeOf<T>() == 1)
                Regs.Ax = (ushort)(ushort.CreateTruncating(lo) | (ushort.CreateTruncating(hi) << 8));
            else { Regs.Set(0, lo); Regs.Set(2, hi); }
        }

        private void MulOp<T>(in Instruction i) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            var (lo, hi) = Mul(Regs.Get<T>(0), Read<T>(in i, 0));
            StoreWide(lo, hi);
        }

        private void ImulOp<T>(in Instruction i) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            if (i.OpCount == 1) {
                var (lo, hi) = ImulWide(Regs.Get<T>(0), Read<T>(in i, 0));
                StoreWide(lo, hi);
            } else if (i.OpCount == 2)
                Write(in i, 0, Imul(Read<T>(in i, 0), Read<T>(in i, 1)));
            else
                Write(in i, 0, Imul(Read<T>(in i, 1), Read<T>(in i, 2)));
        }

        private void DivOp<T>(in Instruction i, bool signed) where T : unmanaged, IBinaryInteger<T>, IUnsignedNumber<T> {
            T lo, hi;
            if (Unsafe.SizeOf<T>() == 1) {
                ushort ax = Regs.Ax;
                lo = T.CreateTruncating(ax & 0xFF);
                hi = T.CreateTruncating(ax >> 8);
            } else { lo = Regs.Get<T>(0); hi = Regs.Get<T>(2); }
            T d = Read<T>(in i, 0);
            var (q, r) = signed ? Idiv(hi, lo, d) : Div(hi, lo, d);
            if (Unsafe.SizeOf<T>() == 1)
                Regs.Ax = (ushort)(ushort.CreateTruncating(q) | (ushort.CreateTruncating(r) << 8));
            else { Regs.Set(0, q); Regs.Set(2, r); }
        }

        private Vector128<ulong> ReadX(in Instruction i, int n, int bytes = 16) {
            if (i.GetOpKind(n) == OpKind.Register)
                return Xmm[i.GetOpRegister(n) - Register.XMM0];
            ulong a = Addr(in i);
            return bytes switch {
                4 => Vector128.CreateScalar((ulong)Bus.Read<uint>(a)),
                8 => Vector128.CreateScalar(Bus.Read<ulong>(a)),
                _ => Bus.Read<Vector128<ulong>>(a),
            };
        }

        private void WriteX(in Instruction i, int n, Vector128<ulong> v, int bytes = 16) {
            if (i.GetOpKind(n) == OpKind.Register) { Xmm[i.GetOpRegister(n) - Register.XMM0] = v; return; }
            ulong a = Addr(in i);
            switch (bytes) {
                case 4:
                    Bus.Write(a, (uint)v.GetElement(0));
                    break;
                case 8:
                    Bus.Write(a, v.GetElement(0));
                    break;
                default:
                    Bus.Write(a, v);
                    break;
            }
        }

        private ulong ShiftCount(in Instruction i) => i.Op1Kind == OpKind.Immediate8 ? i.Immediate8 : ReadX(in i, 1).GetElement(0);

        private void MovsX(in Instruction i, int bytes) {
            if (i.Op0Kind == OpKind.Register) {
                if (i.Op1Kind == OpKind.Register) {
                    Vector128<ulong> d = ReadX(in i, 0), s = ReadX(in i, 1);
                    WriteX(in i, 0, bytes == 4 ? Movss(d.AsSingle(), s.AsSingle()).AsUInt64() : Movsd(d.AsDouble(), s.AsDouble()).AsUInt64());
                } else
                    WriteX(in i, 0, ReadX(in i, 1, bytes));
            } else
                WriteX(in i, 0, ReadX(in i, 1), bytes);
        }

        private void MovdMovq(in Instruction i, int bytes) {
            if (i.Op0Kind == OpKind.Register && IsXmm(i.Op0Register)) {
                ulong v = i.Op1Kind == OpKind.Register && IsXmm(i.Op1Register) ? ReadX(in i, 1).GetElement(0) : ReadU(in i, 1);
                WriteX(in i, 0, Vector128.CreateScalar(bytes == 4 ? (uint)v : v));
            } else
                WriteU(in i, 0, ReadX(in i, 1).GetElement(0));
        }

        private void CvtSi2F(in Instruction i, bool dbl) {
            long v = OpSize(in i, 1) == 4 ? (int)Read<uint>(in i, 1) : (long)Read<ulong>(in i, 1);
            Vector128<ulong> d = ReadX(in i, 0);
            WriteX(in i, 0, dbl ? Cvtsi2sd(d.AsDouble(), v).AsUInt64() : Cvtsi2ss(d.AsSingle(), v).AsUInt64());
        }

        private double ReadFpuMem(in Instruction i) {
            ulong a = Addr(in i);
            return i.MemorySize switch {
                MemorySize.Float32 => Bus.Read<float>(a),
                MemorySize.Float64 => Bus.Read<double>(a),
                MemorySize.Int16 => Bus.Read<short>(a),
                MemorySize.Int32 => Bus.Read<int>(a),
                MemorySize.Int64 => Bus.Read<long>(a),
                _ => throw new NotSupportedException(i.MemorySize.ToString()),
            };
        }

        private double FpuSrc(in Instruction i) => i.Op0Kind == OpKind.Memory ? ReadFpuMem(in i)
            : St(StIdx(i.OpCount > 1 ? i.Op1Register : i.Op0Register));

        private int FpuReg(in Instruction i) => StIdx(i.OpCount > 1 ? i.Op1Register : i.Op0Register);

        private void FpuArith(in Instruction i, FpuOp op) {
            if (i.Op0Kind == OpKind.Memory)
                FopMem(op, ReadFpuMem(in i));
            else
                Fop(op, StIdx(i.Op0Register), StIdx(i.Op1Register));
        }

        private void FpuLoad(in Instruction i) {
            if (i.Op0Kind != OpKind.Memory)
                FldSt(StIdx(i.Op0Register));
            else if (i.MemorySize == MemorySize.Float80)
                FldTbyte(Addr(in i));
            else
                FpuPush(ReadFpuMem(in i));
        }

        private void FpuStore(in Instruction i, bool pop) {
            if (i.Op0Kind != OpKind.Memory) { if (pop) Fstp(StIdx(i.Op0Register)); else Fst(StIdx(i.Op0Register)); return; }
            ulong a = Addr(in i);
            switch (i.MemorySize) {
                case MemorySize.Float32:
                    Bus.Write(a, (float)(pop ? FstpValue() : FstValue()));
                    break;
                case MemorySize.Float64:
                    Bus.Write(a, pop ? FstpValue() : FstValue());
                    break;
                default:
                    if (pop)
                        FstpTbyte(a);
                    else
                        FstTbyte(a);
                    break;
            }
        }

        private void FpuIntStore(in Instruction i, int mode) {
            ulong a = Addr(in i);
            switch (i.MemorySize) {
                case MemorySize.Int16:
                    Bus.Write(a, mode == 0 ? Fist<ushort>() : mode == 1 ? Fistp<ushort>() : Fisttp<ushort>());
                    break;
                case MemorySize.Int32:
                    Bus.Write(a, mode == 0 ? Fist<uint>() : mode == 1 ? Fistp<uint>() : Fisttp<uint>());
                    break;
                default:
                    Bus.Write(a, mode == 0 ? Fist<ulong>() : mode == 1 ? Fistp<ulong>() : Fisttp<ulong>());
                    break;
            }
        }
    }
}
