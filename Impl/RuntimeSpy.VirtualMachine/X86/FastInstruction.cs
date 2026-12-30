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

namespace RuntimeSpy.VirtualMachine.X86 {
    /// <summary>
    /// What a <see cref="FastInstruction"/> does. R is a register, I an immediate and M
    /// memory; the destination comes first.
    /// </summary>
    internal enum FastOp : byte {
        None, Nop,
        MovRR, MovRI, Load, LoadSigned, MovSigned, Store, StoreI, Lea,
        MergeRR, MergeRI, MergeLoad,
        AddRR, AddRI, AddRM, SubRR, SubRI, SubRM, AndRR, AndRI, AndRM, OrRR, OrRI, OrRM, XorRR, XorRI, XorRM,
        CmpRR, CmpRI, CmpRM, CmpMR, CmpMI, TestRR, TestRI, TestMR, TestMI,
        Inc, Dec, Neg, Not, Shl, Shr, Sar, ImulRR, ImulRM, ImulRRI, ImulRMI,
        PushR, PushI, PopR, Call, CallR, CallM, Ret, Jmp, JmpR, JmpM, JumpEqual, JumpNotEqual, JumpIf, SetIf, MoveIfRR, MoveIfRM,
        SignExtendAx, SignExtendToDx, ArithmeticSmall, ArithmeticM, MovXX, LoadX, StoreX
    }

    /// <summary>
    /// What <see cref="FastOp.ArithmeticSmall"/> (on an 8-bit or 16-bit register) or
    /// <see cref="FastOp.ArithmeticM"/> does. These are less common, so they share an operation each.
    /// </summary>
    internal enum FastArithmetic : byte {
        Add, Sub, And, Or, Xor, Inc, Dec
    }

    /// <summary>
    /// A common instruction with its operands worked out in advance, so running it doesn't
    /// take more than what it does.
    /// </summary>
    internal struct FastInstruction {
        /// <summary>
        /// The <see cref="Source"/>, <see cref="Base"/> or <see cref="Index"/> that means there's none.
        /// </summary>
        public const byte NoRegister = 0xFF;

        /// <summary>
        /// The immediate; for arithmetic, shifted left by <see cref="Shift"/>.
        /// </summary>
        public ulong Immediate;

        /// <summary>
        /// The displacement of the memory operand, or a branch's target.
        /// </summary>
        public ulong Address;

        public FastOp Op;

        /// <summary>
        /// The register written, or the first one read: 0 to 15, as all registers here.
        /// </summary>
        public byte Destination;

        public byte Source;
        public byte Base;
        public byte Index;

        /// <summary>
        /// By how many bits <see cref="Index"/> is shifted.
        /// </summary>
        public byte Scale;

        /// <summary>
        /// Whether the address wraps at 32 bits.
        /// </summary>
        public bool Is32BitAddress;

        /// <summary>
        /// How many bytes are read or written, in memory or on the stack.
        /// </summary>
        public byte Size;

        /// <summary>
        /// 64 minus the operand's bits. Shifted left by it, operands of all sizes have their
        /// sign and carry in the same place.
        /// </summary>
        public byte Shift;

        /// <summary>
        /// For <see cref="FastOp.LoadSigned"/> and <see cref="FastOp.MovSigned"/>, 64 minus the bits of what's extended.
        /// </summary>
        public byte SourceShift;

        /// <summary>
        /// The <see cref="X86.Condition"/> of a jump, SETcc or CMOVcc.
        /// </summary>
        public byte Condition;

        /// <summary>
        /// The operation, for those that share a <see cref="FastOp"/>.
        /// </summary>
        public FastArithmetic Arithmetic;

        /// <summary>
        /// Where the next instruction is, in bytes from the start of the block.
        /// </summary>
        public byte Next;

        /// <summary>
        /// Translates an instruction.
        /// </summary>
        /// <param name="i">The instruction.</param>
        /// <param name="bitness">The CPU's mode: 32 or 64.</param>
        /// <param name="fast">The translated instruction, without <see cref="Next"/>.</param>
        /// <returns>False if it isn't one of the common ones, so <see cref="Cpu.Step"/> has to run it.</returns>
        public static bool TryTranslate(in Instruction i, int bitness, out FastInstruction fast) {
            fast = new FastInstruction { Source = NoRegister, Base = NoRegister, Index = NoRegister };

            if (i.HasLockPrefix || ((i.HasRepPrefix || i.HasRepnePrefix) && i.Mnemonic != Mnemonic.Ret))
                return false;

            return TryTranslateFlow(in i, bitness, ref fast) || TryTranslateData(in i, ref fast);
        }

        /// <summary>
        /// Whether nothing after it is in the same block.
        /// </summary>
        public readonly bool EndsBlock => Op is FastOp.Call or FastOp.CallR or FastOp.CallM or FastOp.Ret or FastOp.Jmp or FastOp.JmpR or FastOp.JmpM or FastOp.JumpEqual or FastOp.JumpNotEqual or FastOp.JumpIf;

        private static bool TryTranslateFlow(in Instruction i, int bitness, ref FastInstruction fast) {
            bool isNear = i.Op0Kind == (bitness == 32 ? OpKind.NearBranch32 : OpKind.NearBranch64);
            fast.Size = (byte)(bitness / 8);

            switch (i.Mnemonic) {
                case Mnemonic.Nop:
                    fast.Op = FastOp.Nop;
                    return true;

                case Mnemonic.Jmp when isNear:
                    fast.Op = FastOp.Jmp;
                    fast.Address = i.NearBranchTarget;
                    return true;

                case Mnemonic.Call when isNear:
                    fast.Op = FastOp.Call;
                    fast.Address = i.NearBranchTarget;
                    return true;

                case Mnemonic.Jmp when TryGetRegister(i.Op0Register, i.Op0Kind, out byte register, out int size) && size * 8 == bitness:
                    fast.Op = FastOp.JmpR;
                    fast.Source = register;
                    return true;

                case Mnemonic.Call when TryGetRegister(i.Op0Register, i.Op0Kind, out byte register, out int size) && size * 8 == bitness:
                    fast.Op = FastOp.CallR;
                    fast.Source = register;
                    return true;

                case Mnemonic.Jmp when i.Op0Kind == OpKind.Memory && i.MemorySize.GetSize() * 8 == bitness:
                    fast.Op = FastOp.JmpM;
                    return fast.TrySetAddress(in i, false);

                case Mnemonic.Call when i.Op0Kind == OpKind.Memory && i.MemorySize.GetSize() * 8 == bitness:
                    fast.Op = FastOp.CallM;
                    return fast.TrySetAddress(in i, false);

                case Mnemonic.Cdqe:
                    fast.Op = FastOp.SignExtendAx;
                    return true;

                case Mnemonic.Cdq:
                case Mnemonic.Cqo:
                    fast.Op = FastOp.SignExtendToDx;
                    fast.Shift = (byte)(i.Mnemonic == Mnemonic.Cdq ? 32 : 0);
                    return true;

                case Mnemonic.Movups:
                case Mnemonic.Movaps:
                case Mnemonic.Movdqu:
                case Mnemonic.Movdqa:
                    return fast.TrySetVectorMove(in i);

                case Mnemonic.Ret:
                    fast.Op = FastOp.Ret;
                    fast.Immediate = i.OpCount > 0 ? i.Immediate16 : 0u;
                    return true;

                case Mnemonic.Push when TryGetRegister(i.Op0Register, i.Op0Kind, out byte register, out int size) && size * 8 == bitness:
                    fast.Op = FastOp.PushR;
                    fast.Source = register;
                    return true;

                case Mnemonic.Push when IsImmediate(i.Op0Kind):
                    fast.Op = FastOp.PushI;
                    fast.Immediate = i.GetImmediate(0);
                    return true;

                case Mnemonic.Pop when TryGetRegister(i.Op0Register, i.Op0Kind, out byte register, out int size) && size * 8 == bitness:
                    fast.Op = FastOp.PopR;
                    fast.Destination = register;
                    return true;
            }

            if (i.ConditionCode == ConditionCode.None || !TryGetCondition(i.ConditionCode, out Condition condition))
                return false;

            fast.Condition = (byte)condition;

            if (i.FlowControl == FlowControl.ConditionalBranch) {
                // Not LOOPcc, which has a condition too.
                if (!isNear || !i.IsJccShortOrNear)
                    return false;

                fast.Op = condition switch {
                    X86.Condition.E => FastOp.JumpEqual,
                    X86.Condition.NE => FastOp.JumpNotEqual,
                    _ => FastOp.JumpIf,
                };
                fast.Address = i.NearBranchTarget;
                return true;
            }

            if (!TryGetRegister(i.Op0Register, i.Op0Kind, out fast.Destination, out int width))
                return false;

            if (i.OpCount == 1) {
                fast.Op = FastOp.SetIf;
                return width == 1;
            }

            // CMOVcc; not FCMOVcc, whose registers aren't general ones.
            if (width < 4 || i.OpCount != 2)
                return false;

            fast.Size = (byte)width;
            fast.Shift = (byte)(64 - (width * 8));

            if (i.Op1Kind == OpKind.Memory) {
                fast.Op = FastOp.MoveIfRM;
                return fast.TrySetAddress(in i, false);
            }

            fast.Op = FastOp.MoveIfRR;
            return TryGetRegister(i.Op1Register, i.Op1Kind, out fast.Source, out _);
        }

        private static bool TryTranslateData(in Instruction i, ref FastInstruction fast) {
            if (i.OpCount == 0)
                return false;

            bool toRegister = TryGetRegister(i.Op0Register, i.Op0Kind, out fast.Destination, out int size);
            bool toMemory = i.Op0Kind == OpKind.Memory;

            if (toMemory)
                size = i.MemorySize.GetSize();
            else if (!toRegister)
                return false;

            if (size is not (1 or 2 or 4 or 8))
                return false;

            fast.Size = (byte)size;
            fast.Shift = (byte)(64 - (size * 8));

            // Writing the low 32 bits of a register clears the others; writing fewer keeps them.
            bool isWide = toRegister && size >= 4;

            switch (i.Mnemonic) {
                case Mnemonic.Mov:
                    if (toMemory)
                        return fast.TrySetSource(in i, 1, size, FastOp.None, FastOp.None, FastOp.None, FastOp.Store, FastOp.StoreI, false);

                    return isWide
                        ? fast.TrySetSource(in i, 1, size, FastOp.MovRR, FastOp.MovRI, FastOp.Load, FastOp.None, FastOp.None, false)
                        : fast.TrySetSource(in i, 1, size, FastOp.MergeRR, FastOp.MergeRI, FastOp.MergeLoad, FastOp.None, FastOp.None, false);

                case Mnemonic.Movzx when isWide:
                case Mnemonic.Movsx when isWide:
                case Mnemonic.Movsxd when isWide:
                    bool isSigned = i.Mnemonic != Mnemonic.Movzx;

                    if (i.Op1Kind == OpKind.Memory) {
                        fast.Op = isSigned ? FastOp.LoadSigned : FastOp.Load;
                        fast.Size = (byte)i.MemorySize.GetSize();
                        fast.SourceShift = (byte)(64 - (fast.Size * 8));
                        return fast.TrySetAddress(in i, false);
                    }

                    if (!TryGetRegister(i.Op1Register, i.Op1Kind, out fast.Source, out int sourceSize))
                        return false;

                    fast.SourceShift = (byte)(64 - (sourceSize * 8));

                    if (isSigned) {
                        fast.Op = FastOp.MovSigned;
                    } else {
                        // The upper bits are cleared by a move of the smaller size.
                        fast.Op = FastOp.MovRR;
                        fast.Shift = fast.SourceShift;
                    }

                    return true;

                case Mnemonic.Lea when isWide:
                    fast.Op = FastOp.Lea;
                    return fast.TrySetAddress(in i, true);

                case Mnemonic.Add when isWide:
                    return fast.TrySetSource(in i, 1, size, FastOp.AddRR, FastOp.AddRI, FastOp.AddRM, FastOp.None, FastOp.None, true);

                case Mnemonic.Sub when isWide:
                    return fast.TrySetSource(in i, 1, size, FastOp.SubRR, FastOp.SubRI, FastOp.SubRM, FastOp.None, FastOp.None, true);

                case Mnemonic.And when isWide:
                    return fast.TrySetSource(in i, 1, size, FastOp.AndRR, FastOp.AndRI, FastOp.AndRM, FastOp.None, FastOp.None, true);

                case Mnemonic.Or when isWide:
                    return fast.TrySetSource(in i, 1, size, FastOp.OrRR, FastOp.OrRI, FastOp.OrRM, FastOp.None, FastOp.None, true);

                case Mnemonic.Xor when isWide:
                    return fast.TrySetSource(in i, 1, size, FastOp.XorRR, FastOp.XorRI, FastOp.XorRM, FastOp.None, FastOp.None, true);

                case Mnemonic.Cmp:
                    return fast.TrySetSource(in i, 1, size, FastOp.CmpRR, FastOp.CmpRI, FastOp.CmpRM, FastOp.CmpMR, FastOp.CmpMI, true);

                case Mnemonic.Test:
                    return fast.TrySetSource(in i, 1, size, FastOp.TestRR, FastOp.TestRI, FastOp.None, FastOp.TestMR, FastOp.TestMI, true);

                case Mnemonic.Inc when isWide:
                    fast.Op = FastOp.Inc;
                    return true;

                case Mnemonic.Dec when isWide:
                    fast.Op = FastOp.Dec;
                    return true;

                case Mnemonic.Neg when isWide:
                    fast.Op = FastOp.Neg;
                    return true;

                case Mnemonic.Not when isWide:
                    fast.Op = FastOp.Not;
                    return true;

                case Mnemonic.Shl when isWide:
                    return fast.TrySetCount(in i, FastOp.Shl);

                case Mnemonic.Shr when isWide:
                    return fast.TrySetCount(in i, FastOp.Shr);

                case Mnemonic.Sar when isWide:
                    return fast.TrySetCount(in i, FastOp.Sar);

                case Mnemonic.Imul when isWide && i.OpCount == 2:
                    return fast.TrySetSource(in i, 1, size, FastOp.ImulRR, FastOp.None, FastOp.ImulRM, FastOp.None, FastOp.None, false);

                case Mnemonic.Imul when isWide && i.OpCount == 3:
                    fast.Immediate = i.GetImmediate(2);
                    return fast.TrySetSource(in i, 1, size, FastOp.ImulRRI, FastOp.None, FastOp.ImulRMI, FastOp.None, FastOp.None, false);

                case Mnemonic.Add:
                    return fast.TrySetArithmetic(in i, size, FastArithmetic.Add);

                case Mnemonic.Sub:
                    return fast.TrySetArithmetic(in i, size, FastArithmetic.Sub);

                case Mnemonic.And:
                    return fast.TrySetArithmetic(in i, size, FastArithmetic.And);

                case Mnemonic.Or:
                    return fast.TrySetArithmetic(in i, size, FastArithmetic.Or);

                case Mnemonic.Xor:
                    return fast.TrySetArithmetic(in i, size, FastArithmetic.Xor);

                case Mnemonic.Inc:
                    return fast.TrySetArithmetic(in i, size, FastArithmetic.Inc);

                case Mnemonic.Dec:
                    return fast.TrySetArithmetic(in i, size, FastArithmetic.Dec);

                default:
                    return false;
            }
        }

        private bool TrySetArithmetic(in Instruction i, int size, FastArithmetic arithmetic) {
            Arithmetic = arithmetic;

            if (i.OpCount == 1) {
                Op = i.Op0Kind == OpKind.Memory ? FastOp.ArithmeticM : FastOp.ArithmeticSmall;
                Immediate = 1UL << Shift;
                return Op == FastOp.ArithmeticSmall || TrySetAddress(in i, false);
            }

            return TrySetSource(in i, 1, size, FastOp.ArithmeticSmall, FastOp.ArithmeticSmall, FastOp.None, FastOp.ArithmeticM, FastOp.ArithmeticM, true);
        }

        private bool TrySetVectorMove(in Instruction i) {
            bool toMemory = i.Op0Kind == OpKind.Memory;
            bool fromMemory = i.Op1Kind == OpKind.Memory;
            Op = toMemory ? FastOp.StoreX : fromMemory ? FastOp.LoadX : FastOp.MovXX;

            if (!toMemory) {
                if (i.Op0Register is < Register.XMM0 or > Register.XMM15)
                    return false;

                Destination = (byte)(i.Op0Register - Register.XMM0);
            }

            if (!fromMemory) {
                if (i.Op1Register is < Register.XMM0 or > Register.XMM15)
                    return false;

                Source = (byte)(i.Op1Register - Register.XMM0);
            }

            return !(toMemory || fromMemory) || TrySetAddress(in i, false);
        }

        /// <summary>
        /// Sets the operation by what the source operand is, and the operands. An operation
        /// that's <see cref="FastOp.None"/> isn't supported.
        /// </summary>
        private bool TrySetSource(in Instruction i, int operand, int size, FastOp rr, FastOp ri, FastOp rm, FastOp mr, FastOp mi, bool shiftImmediate) {
            bool toMemory = i.Op0Kind == OpKind.Memory;
            OpKind kind = i.GetOpKind(operand);

            if (kind == OpKind.Memory) {
                Op = rm;
                return Op != FastOp.None && TrySetAddress(in i, false);
            }

            if (kind == OpKind.Register) {
                Op = toMemory ? mr : rr;

                if (Op == FastOp.None || !TryGetRegister(i.GetOpRegister(operand), kind, out Source, out int sourceSize) || sourceSize != size)
                    return false;
            } else {
                Op = toMemory ? mi : ri;

                if (Op == FastOp.None || !IsImmediate(kind))
                    return false;

                // Without the bits beyond the operand's size.
                Immediate = i.GetImmediate(operand) << Shift;

                if (!shiftImmediate)
                    Immediate >>= Shift;
            }

            return !toMemory || TrySetAddress(in i, false);
        }

        private bool TrySetCount(in Instruction i, FastOp op) {
            Op = op;

            if (i.Op1Kind == OpKind.Register) {
                Source = 1; // CL is the only one.
                return i.Op1Register == Register.CL;
            }

            Immediate = i.GetImmediate(1);
            return IsImmediate(i.Op1Kind);
        }

        private bool TrySetAddress(in Instruction i, bool ignoreSegment) {
            // Thread-local data; the bases can change.
            if (!ignoreSegment && i.MemorySegment is Register.FS or Register.GS)
                return false;

            Address = i.MemoryDisplacement64;

            // Relative to the instruction pointer: Iced has added it already.
            if (i.MemoryBase is not (Register.None or Register.RIP or Register.EIP) && !TryGetAddressRegister(i.MemoryBase, out Base))
                return false;

            if (i.MemoryIndex != Register.None && !TryGetAddressRegister(i.MemoryIndex, out Index))
                return false;

            Scale = (byte)System.Numerics.BitOperations.Log2((uint)i.MemoryIndexScale);
            return true;
        }

        private bool TryGetAddressRegister(Register register, out byte number) {
            bool is32Bit = register is >= Register.EAX and <= Register.R15D;
            number = (byte)(is32Bit ? register - Register.EAX : register - Register.RAX);
            Is32BitAddress |= is32Bit;
            return is32Bit || register is >= Register.RAX and <= Register.R15;
        }

        private static bool TryGetRegister(Register register, OpKind kind, out byte number, out int size) {
            number = 0;
            size = 0;

            if (kind != OpKind.Register)
                return false;

            switch (register) {
                case >= Register.RAX and <= Register.R15:
                    number = (byte)(register - Register.RAX);
                    size = 8;
                    return true;
                case >= Register.EAX and <= Register.R15D:
                    number = (byte)(register - Register.EAX);
                    size = 4;
                    return true;
                case >= Register.AX and <= Register.R15W:
                    number = (byte)(register - Register.AX);
                    size = 2;
                    return true;
                case >= Register.AL and <= Register.BL:
                    number = (byte)(register - Register.AL);
                    size = 1;
                    return true;
                case >= Register.SPL and <= Register.R15L:
                    number = (byte)(register - Register.SPL + 4);
                    size = 1;
                    return true;
                default:
                    // Among others, AH to BH, which aren't the low bits of a register.
                    return false;
            }
        }

        private static bool IsImmediate(OpKind kind) => kind is >= OpKind.Immediate8 and <= OpKind.Immediate32to64;

        private static bool TryGetCondition(ConditionCode code, out Condition condition) {
            Condition? found = code switch {
                ConditionCode.o => X86.Condition.O,
                ConditionCode.no => X86.Condition.NO,
                ConditionCode.b => X86.Condition.B,
                ConditionCode.ae => X86.Condition.AE,
                ConditionCode.e => X86.Condition.E,
                ConditionCode.ne => X86.Condition.NE,
                ConditionCode.be => X86.Condition.BE,
                ConditionCode.a => X86.Condition.A,
                ConditionCode.s => X86.Condition.S,
                ConditionCode.ns => X86.Condition.NS,
                ConditionCode.p => X86.Condition.P,
                ConditionCode.np => X86.Condition.NP,
                ConditionCode.l => X86.Condition.L,
                ConditionCode.ge => X86.Condition.GE,
                ConditionCode.le => X86.Condition.LE,
                ConditionCode.g => X86.Condition.G,
                _ => null,
            };
            condition = found ?? default;
            return found is not null;
        }
    }
}
