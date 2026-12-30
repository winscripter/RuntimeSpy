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
using System.Runtime.Intrinsics;

namespace RuntimeSpy.VirtualMachine.X86 {
    // The fast path: runs of common instructions, translated once and then executed by one
    // loop, without what Step does around each instruction.
    //
    // It never faults and never calls into the VM. An instruction that isn't one of the
    // common ones, or whose memory isn't in the TLB, ends the run before it has changed
    // anything, and Step executes it. So everything that can go wrong is still handled there,
    // and a run has the same effect as that many Steps.
    //
    // A block starts where a run got to, and ends after a branch, before an instruction that
    // isn't fast, or at the end of a page. The same conditions as for the cache of decoded
    // instructions keep a block from being stale; they're checked when a block starts, and a
    // write to a page with cached code ends the block, in case it's the block's own.
    public partial class Cpu {
        /// <summary>
        /// How many blocks are kept, a power of two. With <see cref="MaxBlockLength"/>, it
        /// limits how much of the host's memory they take.
        /// </summary>
        private const int BlockCacheSize = 32768;

        private const int MaxBlockLength = 16;

        private readonly Block?[] blockCache = new Block?[BlockCacheSize];
        private readonly FastInstruction[] translated = new FastInstruction[MaxBlockLength];
        private BlockCodeReader? blockReader;
        private Decoder? blockDecoder;

        /// <summary>
        /// Executes instructions as long as they're common ones.
        /// </summary>
        /// <param name="limit">The most to execute.</param>
        /// <returns>How many were executed. The next one may need <see cref="Step"/>.</returns>
        public ulong RunFast(ulong limit) {
            ref ulong gpr = ref Unsafe.As<Registers, ulong>(ref Regs);
            LazyFlags lazy = default;
            ulong ip = Bus.Ip;
            ulong done = 0;

            while (done < limit) {
                Block? block = blockCache[BlockCacheIndex(ip)];

                if (block is null || block.Address != ip || !Bus.IsCodeCurrent(ip, block.RamOffset, block.Version)) {
                    block = TranslateBlock(ip);

                    if (block is null)
                        break;
                }

                FastInstruction[] code = block.Code;
                int count = (int)Math.Min((ulong)code.Length, limit - done);
                int i = 0;

                if (count == 0)
                    break;

                for (; i < count; i++) {
                    ref readonly FastInstruction f = ref code[i];
                    ulong value, left, right, result;
                    bool wroteCode = false;

                    switch (f.Op) {
                        case FastOp.Nop:
                            continue;

                        case FastOp.MovRR:
                            Unsafe.Add(ref gpr, f.Destination) = Unsafe.Add(ref gpr, f.Source) << f.Shift >> f.Shift;
                            continue;

                        case FastOp.MovRI:
                            Unsafe.Add(ref gpr, f.Destination) = f.Immediate;
                            continue;

                        case FastOp.Load:
                            if (!Bus.TryRead(FastAddress(in f, ref gpr), f.Size, out value))
                                goto Stop;
                            Unsafe.Add(ref gpr, f.Destination) = value;
                            continue;

                        case FastOp.LoadSigned:
                            if (!Bus.TryRead(FastAddress(in f, ref gpr), f.Size, out value))
                                goto Stop;
                            Unsafe.Add(ref gpr, f.Destination) = (ulong)((long)(value << f.SourceShift) >> f.SourceShift) << f.Shift >> f.Shift;
                            continue;

                        case FastOp.MovSigned:
                            Unsafe.Add(ref gpr, f.Destination) = (ulong)((long)(Unsafe.Add(ref gpr, f.Source) << f.SourceShift) >> f.SourceShift) << f.Shift >> f.Shift;
                            continue;

                        case FastOp.Store:
                            if (!Bus.TryWrite(FastAddress(in f, ref gpr), f.Size, Unsafe.Add(ref gpr, f.Source), ref wroteCode))
                                goto Stop;
                            if (wroteCode)
                                goto WroteCode;
                            continue;

                        case FastOp.StoreI:
                            if (!Bus.TryWrite(FastAddress(in f, ref gpr), f.Size, f.Immediate, ref wroteCode))
                                goto Stop;
                            if (wroteCode)
                                goto WroteCode;
                            continue;

                        case FastOp.Lea:
                            Unsafe.Add(ref gpr, f.Destination) = FastAddress(in f, ref gpr) << f.Shift >> f.Shift;
                            continue;

                        case FastOp.MergeRR:
                            value = Unsafe.Add(ref gpr, f.Source) << f.Shift >> f.Shift;
                            goto Merge;

                        case FastOp.MergeRI:
                            value = f.Immediate;
                            goto Merge;

                        case FastOp.MergeLoad:
                            if (!Bus.TryRead(FastAddress(in f, ref gpr), f.Size, out value))
                                goto Stop;
                            goto Merge;

                        case FastOp.AddRR:
                            left = Unsafe.Add(ref gpr, f.Destination) << f.Shift;
                            right = Unsafe.Add(ref gpr, f.Source) << f.Shift;
                            result = left + right;
                            Unsafe.Add(ref gpr, f.Destination) = result >> f.Shift;
                            goto SetAdd;

                        case FastOp.AddRI:
                            left = Unsafe.Add(ref gpr, f.Destination) << f.Shift;
                            right = f.Immediate;
                            result = left + right;
                            Unsafe.Add(ref gpr, f.Destination) = result >> f.Shift;
                            goto SetAdd;

                        case FastOp.AddRM:
                            if (!Bus.TryRead(FastAddress(in f, ref gpr), f.Size, out value))
                                goto Stop;
                            left = Unsafe.Add(ref gpr, f.Destination) << f.Shift;
                            right = value << f.Shift;
                            result = left + right;
                            Unsafe.Add(ref gpr, f.Destination) = result >> f.Shift;
                            goto SetAdd;

                        case FastOp.SubRR:
                            left = Unsafe.Add(ref gpr, f.Destination) << f.Shift;
                            right = Unsafe.Add(ref gpr, f.Source) << f.Shift;
                            result = left - right;
                            Unsafe.Add(ref gpr, f.Destination) = result >> f.Shift;
                            goto SetSub;

                        case FastOp.SubRI:
                            left = Unsafe.Add(ref gpr, f.Destination) << f.Shift;
                            right = f.Immediate;
                            result = left - right;
                            Unsafe.Add(ref gpr, f.Destination) = result >> f.Shift;
                            goto SetSub;

                        case FastOp.SubRM:
                            if (!Bus.TryRead(FastAddress(in f, ref gpr), f.Size, out value))
                                goto Stop;
                            left = Unsafe.Add(ref gpr, f.Destination) << f.Shift;
                            right = value << f.Shift;
                            result = left - right;
                            Unsafe.Add(ref gpr, f.Destination) = result >> f.Shift;
                            goto SetSub;

                        case FastOp.AndRR:
                            left = Unsafe.Add(ref gpr, f.Destination) << f.Shift;
                            right = Unsafe.Add(ref gpr, f.Source) << f.Shift;
                            result = left & right;
                            Unsafe.Add(ref gpr, f.Destination) = result >> f.Shift;
                            goto SetLogic;

                        case FastOp.AndRI:
                            left = Unsafe.Add(ref gpr, f.Destination) << f.Shift;
                            right = f.Immediate;
                            result = left & right;
                            Unsafe.Add(ref gpr, f.Destination) = result >> f.Shift;
                            goto SetLogic;

                        case FastOp.AndRM:
                            if (!Bus.TryRead(FastAddress(in f, ref gpr), f.Size, out value))
                                goto Stop;
                            left = Unsafe.Add(ref gpr, f.Destination) << f.Shift;
                            right = value << f.Shift;
                            result = left & right;
                            Unsafe.Add(ref gpr, f.Destination) = result >> f.Shift;
                            goto SetLogic;

                        case FastOp.OrRR:
                            left = Unsafe.Add(ref gpr, f.Destination) << f.Shift;
                            right = Unsafe.Add(ref gpr, f.Source) << f.Shift;
                            result = left | right;
                            Unsafe.Add(ref gpr, f.Destination) = result >> f.Shift;
                            goto SetLogic;

                        case FastOp.OrRI:
                            left = Unsafe.Add(ref gpr, f.Destination) << f.Shift;
                            right = f.Immediate;
                            result = left | right;
                            Unsafe.Add(ref gpr, f.Destination) = result >> f.Shift;
                            goto SetLogic;

                        case FastOp.OrRM:
                            if (!Bus.TryRead(FastAddress(in f, ref gpr), f.Size, out value))
                                goto Stop;
                            left = Unsafe.Add(ref gpr, f.Destination) << f.Shift;
                            right = value << f.Shift;
                            result = left | right;
                            Unsafe.Add(ref gpr, f.Destination) = result >> f.Shift;
                            goto SetLogic;

                        case FastOp.XorRR:
                            left = Unsafe.Add(ref gpr, f.Destination) << f.Shift;
                            right = Unsafe.Add(ref gpr, f.Source) << f.Shift;
                            result = left ^ right;
                            Unsafe.Add(ref gpr, f.Destination) = result >> f.Shift;
                            goto SetLogic;

                        case FastOp.XorRI:
                            left = Unsafe.Add(ref gpr, f.Destination) << f.Shift;
                            right = f.Immediate;
                            result = left ^ right;
                            Unsafe.Add(ref gpr, f.Destination) = result >> f.Shift;
                            goto SetLogic;

                        case FastOp.XorRM:
                            if (!Bus.TryRead(FastAddress(in f, ref gpr), f.Size, out value))
                                goto Stop;
                            left = Unsafe.Add(ref gpr, f.Destination) << f.Shift;
                            right = value << f.Shift;
                            result = left ^ right;
                            Unsafe.Add(ref gpr, f.Destination) = result >> f.Shift;
                            goto SetLogic;

                        case FastOp.CmpRR:
                            left = Unsafe.Add(ref gpr, f.Destination) << f.Shift;
                            right = Unsafe.Add(ref gpr, f.Source) << f.Shift;
                            result = left - right;
                            goto SetSub;

                        case FastOp.CmpRI:
                            left = Unsafe.Add(ref gpr, f.Destination) << f.Shift;
                            right = f.Immediate;
                            result = left - right;
                            goto SetSub;

                        case FastOp.CmpRM:
                            if (!Bus.TryRead(FastAddress(in f, ref gpr), f.Size, out value))
                                goto Stop;
                            left = Unsafe.Add(ref gpr, f.Destination) << f.Shift;
                            right = value << f.Shift;
                            result = left - right;
                            goto SetSub;

                        case FastOp.CmpMR:
                            if (!Bus.TryRead(FastAddress(in f, ref gpr), f.Size, out value))
                                goto Stop;
                            left = value << f.Shift;
                            right = Unsafe.Add(ref gpr, f.Source) << f.Shift;
                            result = left - right;
                            goto SetSub;

                        case FastOp.CmpMI:
                            if (!Bus.TryRead(FastAddress(in f, ref gpr), f.Size, out value))
                                goto Stop;
                            left = value << f.Shift;
                            right = f.Immediate;
                            result = left - right;
                            goto SetSub;

                        case FastOp.TestRR:
                            left = Unsafe.Add(ref gpr, f.Destination) << f.Shift;
                            right = Unsafe.Add(ref gpr, f.Source) << f.Shift;
                            result = left & right;
                            goto SetLogic;

                        case FastOp.TestRI:
                            left = Unsafe.Add(ref gpr, f.Destination) << f.Shift;
                            right = f.Immediate;
                            result = left & right;
                            goto SetLogic;

                        case FastOp.TestMR:
                            if (!Bus.TryRead(FastAddress(in f, ref gpr), f.Size, out value))
                                goto Stop;
                            left = value << f.Shift;
                            right = Unsafe.Add(ref gpr, f.Source) << f.Shift;
                            result = left & right;
                            goto SetLogic;

                        case FastOp.TestMI:
                            if (!Bus.TryRead(FastAddress(in f, ref gpr), f.Size, out value))
                                goto Stop;
                            left = value << f.Shift;
                            right = f.Immediate;
                            result = left & right;
                            goto SetLogic;

                        case FastOp.Inc:
                            left = Unsafe.Add(ref gpr, f.Destination) << f.Shift;
                            right = 1UL << f.Shift;
                            result = left + right;
                            Unsafe.Add(ref gpr, f.Destination) = result >> f.Shift;
                            lazy.KeptCarry = lazy.IsCarry(Flags.Value);
                            lazy.Kind = LazyFlagsKind.Inc;
                            goto SetOperands;

                        case FastOp.Dec:
                            left = Unsafe.Add(ref gpr, f.Destination) << f.Shift;
                            right = 1UL << f.Shift;
                            result = left - right;
                            Unsafe.Add(ref gpr, f.Destination) = result >> f.Shift;
                            lazy.KeptCarry = lazy.IsCarry(Flags.Value);
                            lazy.Kind = LazyFlagsKind.Dec;
                            goto SetOperands;

                        case FastOp.Neg:
                            left = 0;
                            right = Unsafe.Add(ref gpr, f.Destination) << f.Shift;
                            result = left - right;
                            Unsafe.Add(ref gpr, f.Destination) = result >> f.Shift;
                            goto SetSub;

                        case FastOp.Not:
                            Unsafe.Add(ref gpr, f.Destination) = ~Unsafe.Add(ref gpr, f.Destination) << f.Shift >> f.Shift;
                            continue;

                        case FastOp.Shl:
                        case FastOp.Shr:
                        case FastOp.Sar:
                            // These keep some of the flags.
                            Flags.Value = lazy.Apply(Flags.Value);
                            lazy.Kind = LazyFlagsKind.None;
                            FastShift(in f, ref gpr);
                            continue;

                        case FastOp.ImulRR:
                            left = Unsafe.Add(ref gpr, f.Destination);
                            right = Unsafe.Add(ref gpr, f.Source);
                            goto Multiply;

                        case FastOp.ImulRM:
                            if (!Bus.TryRead(FastAddress(in f, ref gpr), f.Size, out right))
                                goto Stop;
                            left = Unsafe.Add(ref gpr, f.Destination);
                            goto Multiply;

                        case FastOp.ImulRRI:
                            left = Unsafe.Add(ref gpr, f.Source);
                            right = f.Immediate;
                            goto Multiply;

                        case FastOp.ImulRMI:
                            if (!Bus.TryRead(FastAddress(in f, ref gpr), f.Size, out left))
                                goto Stop;
                            right = f.Immediate;
                            goto Multiply;

                        case FastOp.PushR:
                            value = Unsafe.Add(ref gpr, f.Source);
                            goto Push;

                        case FastOp.PushI:
                            value = f.Immediate;
                            goto Push;

                        case FastOp.PopR:
                            if (!Bus.TryRead(Regs.Rsp, f.Size, out value))
                                goto Stop;
                            // In this order, since the register may be the stack pointer.
                            Regs.Rsp += f.Size;
                            Unsafe.Add(ref gpr, f.Destination) = value;
                            continue;

                        case FastOp.Call:
                            if (!Bus.TryWrite(Regs.Rsp - f.Size, f.Size, block.Address + f.Next, ref wroteCode))
                                goto Stop;
                            Regs.Rsp -= f.Size;
                            ip = f.Address;
                            goto Branched;

                        case FastOp.CallR:
                            value = Unsafe.Add(ref gpr, f.Source);
                            goto CallTo;

                        case FastOp.CallM:
                            if (!Bus.TryRead(FastAddress(in f, ref gpr), f.Size, out value))
                                goto Stop;
                            goto CallTo;

                        case FastOp.JmpR:
                            ip = Unsafe.Add(ref gpr, f.Source);
                            goto Branched;

                        case FastOp.JmpM:
                            if (!Bus.TryRead(FastAddress(in f, ref gpr), f.Size, out value))
                                goto Stop;
                            ip = value;
                            goto Branched;

                        case FastOp.Ret:
                            if (!Bus.TryRead(Regs.Rsp, f.Size, out value))
                                goto Stop;
                            Regs.Rsp += f.Size + f.Immediate;
                            ip = value;
                            goto Branched;

                        case FastOp.Jmp:
                            ip = f.Address;
                            goto Branched;

                        case FastOp.JumpEqual:
                            if (!lazy.IsZero(Flags.Value))
                                continue;
                            ip = f.Address;
                            goto Branched;

                        case FastOp.JumpNotEqual:
                            if (lazy.IsZero(Flags.Value))
                                continue;
                            ip = f.Address;
                            goto Branched;

                        case FastOp.JumpIf:
                            if (!lazy.IsMet(f.Condition, Flags.Value))
                                continue;
                            ip = f.Address;
                            goto Branched;

                        case FastOp.SetIf:
                            value = lazy.IsMet(f.Condition, Flags.Value) ? 1UL : 0;
                            Unsafe.Add(ref gpr, f.Destination) = (Unsafe.Add(ref gpr, f.Destination) & ~0xFFUL) | value;
                            continue;

                        case FastOp.MoveIfRR:
                            value = Unsafe.Add(ref gpr, f.Source);
                            goto MoveIf;

                        case FastOp.MoveIfRM:
                            // It reads the memory even if the condition isn't met.
                            if (!Bus.TryRead(FastAddress(in f, ref gpr), f.Size, out value))
                                goto Stop;
                            goto MoveIf;

                        case FastOp.SignExtendAx:
                            Regs.Rax = (ulong)(int)Regs.Rax;
                            continue;

                        case FastOp.SignExtendToDx:
                            Regs.Rdx = (ulong)((long)(Regs.Rax << f.Shift) >> 63) >> f.Shift;
                            continue;

                        case FastOp.ArithmeticSmall:
                            left = Unsafe.Add(ref gpr, f.Destination) << f.Shift;
                            value = Calculate(in f, ref gpr, left, ref lazy) >> f.Shift;
                            goto Merge;

                        case FastOp.ArithmeticM:
                            value = FastAddress(in f, ref gpr);
                            // If it can't be written, nothing may have changed, the flags included.
                            if (!Bus.TryRead(value, f.Size, out left) || !Bus.CanWriteFast(value, f.Size))
                                goto Stop;
                            result = Calculate(in f, ref gpr, left << f.Shift, ref lazy) >> f.Shift;
                            Bus.TryWrite(value, f.Size, result, ref wroteCode);
                            if (wroteCode)
                                goto WroteCode;
                            continue;

                        case FastOp.MovXX:
                            Xmm[f.Destination] = Xmm[f.Source];
                            continue;

                        case FastOp.LoadX:
                            if (!Bus.TryRead(FastAddress(in f, ref gpr), out Vector128<ulong> vector))
                                goto Stop;
                            Xmm[f.Destination] = vector;
                            continue;

                        case FastOp.StoreX:
                            if (!Bus.TryWrite(FastAddress(in f, ref gpr), Xmm[f.Source], ref wroteCode))
                                goto Stop;
                            if (wroteCode)
                                goto WroteCode;
                            continue;

                        default:
                            goto Stop;
                    }

                Merge:
                    left = Unsafe.Add(ref gpr, f.Destination);
                    Unsafe.Add(ref gpr, f.Destination) = (left & ~(ulong.MaxValue >> f.Shift)) | value;
                    continue;

                MoveIf:
                    if (!lazy.IsMet(f.Condition, Flags.Value))
                        value = Unsafe.Add(ref gpr, f.Destination);
                    Unsafe.Add(ref gpr, f.Destination) = value << f.Shift >> f.Shift;
                    continue;

                Multiply:
                    Flags.Value = lazy.Apply(Flags.Value);
                    lazy.Kind = LazyFlagsKind.None;
                    Unsafe.Add(ref gpr, f.Destination) = f.Size == 8 ? Imul(left, right) : Imul((uint)left, (uint)right);
                    continue;

                CallTo:
                    // The target is read first, as it may depend on the stack pointer.
                    if (!Bus.TryWrite(Regs.Rsp - f.Size, f.Size, block.Address + f.Next, ref wroteCode))
                        goto Stop;
                    Regs.Rsp -= f.Size;
                    ip = value;
                    goto Branched;

                Push:
                    if (!Bus.TryWrite(Regs.Rsp - f.Size, f.Size, value, ref wroteCode))
                        goto Stop;
                    Regs.Rsp -= f.Size;
                    if (wroteCode)
                        goto WroteCode;
                    continue;

                SetAdd:
                    lazy.Kind = LazyFlagsKind.Add;
                    goto SetOperands;

                SetSub:
                    lazy.Kind = LazyFlagsKind.Sub;
                    goto SetOperands;

                SetLogic:
                    lazy.Kind = LazyFlagsKind.Logic;

                SetOperands:
                    lazy.Left = left;
                    lazy.Right = right;
                    lazy.Result = result;
                    lazy.Shift = f.Shift;
                    continue;

                WroteCode:
                    // The rest of the block may be what was overwritten.
                    ip = block.Address + f.Next;

                Branched:
                    done += (ulong)i + 1;
                    goto NextBlock;

                Stop:
                    if (i > 0)
                        ip = block.Address + code[i - 1].Next;
                    done += (ulong)i;
                    goto End;
                }

                done += (ulong)count;
                ip = block.Address + code[count - 1].Next;

            NextBlock:;
            }

        End:
            Flags.Value = lazy.Apply(Flags.Value);
            Bus.Ip = ip;
            InstructionsRetired += done;
            time.Retire(done);
            return done;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong FastAddress(in FastInstruction f, ref ulong gpr) {
            ulong address = f.Address;

            if (f.Base != FastInstruction.NoRegister)
                address += Unsafe.Add(ref gpr, f.Base);

            if (f.Index != FastInstruction.NoRegister)
                address += Unsafe.Add(ref gpr, f.Index) << f.Scale;

            return f.Is32BitAddress ? (uint)address : address;
        }

        /// <summary>
        /// Does the arithmetic of the operations that share a <see cref="FastOp"/>.
        /// </summary>
        /// <param name="f">The instruction.</param>
        /// <param name="gpr">The first register.</param>
        /// <param name="left">The first operand, shifted left.</param>
        /// <param name="lazy">Gets what the flags follow from.</param>
        /// <returns>The result, shifted left.</returns>
        private ulong Calculate(in FastInstruction f, ref ulong gpr, ulong left, ref LazyFlags lazy) {
            ulong right = f.Source == FastInstruction.NoRegister ? f.Immediate : Unsafe.Add(ref gpr, f.Source) << f.Shift;
            ulong result;

            switch (f.Arithmetic) {
                case FastArithmetic.Add:
                    result = left + right;
                    lazy.Kind = LazyFlagsKind.Add;
                    break;
                case FastArithmetic.Sub:
                    result = left - right;
                    lazy.Kind = LazyFlagsKind.Sub;
                    break;
                case FastArithmetic.And:
                    result = left & right;
                    lazy.Kind = LazyFlagsKind.Logic;
                    break;
                case FastArithmetic.Or:
                    result = left | right;
                    lazy.Kind = LazyFlagsKind.Logic;
                    break;
                case FastArithmetic.Xor:
                    result = left ^ right;
                    lazy.Kind = LazyFlagsKind.Logic;
                    break;
                case FastArithmetic.Inc:
                    result = left + right;
                    lazy.KeptCarry = lazy.IsCarry(Flags.Value);
                    lazy.Kind = LazyFlagsKind.Inc;
                    break;
                default:
                    result = left - right;
                    lazy.KeptCarry = lazy.IsCarry(Flags.Value);
                    lazy.Kind = LazyFlagsKind.Dec;
                    break;
            }

            lazy.Left = left;
            lazy.Right = right;
            lazy.Result = result;
            lazy.Shift = f.Shift;
            return result;
        }

        private void FastShift(in FastInstruction f, ref ulong gpr) {
            ref ulong target = ref Unsafe.Add(ref gpr, f.Destination);
            int count = (byte)(f.Source == FastInstruction.NoRegister ? f.Immediate : Unsafe.Add(ref gpr, f.Source));

            if (f.Size == 8) {
                target = f.Op switch {
                    FastOp.Shl => Shl(target, count),
                    FastOp.Shr => Shr(target, count),
                    _ => Sar(target, count),
                };
            } else {
                target = f.Op switch {
                    FastOp.Shl => Shl((uint)target, count),
                    FastOp.Shr => Shr((uint)target, count),
                    _ => Sar((uint)target, count),
                };
            }
        }

        private static int BlockCacheIndex(ulong address) => (int)(address ^ (address >> 15)) & (BlockCacheSize - 1);

        /// <summary>
        /// Translates the block at an address, and caches it.
        /// </summary>
        /// <param name="address">The address of its first instruction.</param>
        /// <returns>The block, which is empty if the first instruction isn't fast; null if the address isn't in the TLB.</returns>
        private Block? TranslateBlock(ulong address) {
            int offset = Bus.TryGetCode(address, out ArraySegment<byte> bytes);

            if (offset < 0)
                return null;

            BlockCodeReader reader = blockReader ??= new BlockCodeReader();
            Decoder d = blockDecoder ??= Decoder.Create(Bitness, reader);
            reader.Start(bytes);
            d.IP = address;
            int count = 0;

            while (count < MaxBlockLength) {
                // Past the end of the page, it decodes to an invalid instruction.
                d.Decode(out Instruction instruction);

                if (instruction.IsInvalid || !FastInstruction.TryTranslate(in instruction, Bitness, out FastInstruction fast))
                    break;

                fast.Next = (byte)(instruction.NextIP - address);
                translated[count++] = fast;

                if (fast.EndsBlock)
                    break;
            }

            Bus.MarkCode(offset);
            Block block = new(address, offset, Bus.GetCodeVersion(offset), translated.AsSpan(0, count).ToArray());
            blockCache[BlockCacheIndex(address)] = block;
            return block;
        }

        /// <summary>
        /// A run of common instructions, one after the other in memory.
        /// </summary>
        private sealed class Block {
            public Block(ulong address, int ramOffset, int version, FastInstruction[] code) {
                Address = address;
                RamOffset = ramOffset;
                Version = version;
                Code = code;
            }

            public ulong Address { get; }

            /// <summary>
            /// Where its first byte was in RAM.
            /// </summary>
            public int RamOffset { get; }

            /// <summary>
            /// Its frame's code version when it was translated.
            /// </summary>
            public int Version { get; }

            public FastInstruction[] Code { get; }
        }

        private sealed class BlockCodeReader : CodeReader {
            private byte[] bytes = [];
            private int position;
            private int end;

            public void Start(ArraySegment<byte> code) {
                bytes = code.Array!;
                position = code.Offset;
                end = code.Offset + code.Count;
            }

            public override int ReadByte() => position < end ? bytes[position++] : -1;
        }
    }
}
