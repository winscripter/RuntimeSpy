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
using System.Runtime.Intrinsics;
using Iced.Intel;

namespace RuntimeSpy.VirtualMachine.X86;

public partial class Cpu
{
    void Execute(in Instruction i)
    {
        switch (i.Mnemonic)
        {
            case Mnemonic.Add:
                DoAdd(in i);
                break;
            case Mnemonic.Adc:
                DoAdc(in i);
                break;
            case Mnemonic.Sub:
                DoSub(in i);
                break;
            case Mnemonic.Sbb:
                DoSbb(in i);
                break;
            case Mnemonic.And:
                DoAnd(in i);
                break;
            case Mnemonic.Or:
                DoOr(in i);
                break;
            case Mnemonic.Xor:
                DoXor(in i);
                break;
            case Mnemonic.Cmp:
                DoCmp(in i);
                break;
            case Mnemonic.Test:
                DoTest(in i);
                break;
            case Mnemonic.Inc:
                DoInc(in i);
                break;
            case Mnemonic.Dec:
                DoDec(in i);
                break;
            case Mnemonic.Neg:
                DoNeg(in i);
                break;
            case Mnemonic.Not:
                DoNot(in i);
                break;
            case Mnemonic.Shl:
                DoShl(in i);
                break;
            case Mnemonic.Shr:
                DoShr(in i);
                break;
            case Mnemonic.Sar:
                DoSar(in i);
                break;
            case Mnemonic.Rol:
                DoRol(in i);
                break;
            case Mnemonic.Ror:
                DoRor(in i);
                break;
            case Mnemonic.Rcl:
                DoRcl(in i);
                break;
            case Mnemonic.Rcr:
                DoRcr(in i);
                break;
            case Mnemonic.Bt:
                DoBt(in i);
                break;
            case Mnemonic.Bts:
                DoBts(in i);
                break;
            case Mnemonic.Btr:
                DoBtr(in i);
                break;
            case Mnemonic.Btc:
                DoBtc(in i);
                break;
            case Mnemonic.Bsf:
                DoBsf(in i);
                break;
            case Mnemonic.Bsr:
                DoBsr(in i);
                break;
            case Mnemonic.Popcnt:
                DoPopcnt(in i);
                break;
            case Mnemonic.Tzcnt:
                DoTzcnt(in i);
                break;
            case Mnemonic.Blsi:
                DoBlsi(in i);
                break;
            case Mnemonic.Blsmsk:
                DoBlsmsk(in i);
                break;
            case Mnemonic.Blsr:
                DoBlsr(in i);
                break;
            case Mnemonic.Andn:
                DoAndn(in i);
                break;
            case Mnemonic.Bextr:
                DoBextr(in i);
                break;
            case Mnemonic.Bswap:
                DoBswap(in i);
                break;
            case Mnemonic.Xadd:
                DoXadd(in i);
                break;
            case Mnemonic.Cmpxchg:
                DoCmpxchg(in i);
                break;
            case Mnemonic.Xchg:
                DoXchg(in i);
                break;
            case Mnemonic.Mov:
                DoMov(in i);
                break;
            case Mnemonic.Movzx:
                WriteU(in i, 0, ReadU(in i, 1));
                break;
            case Mnemonic.Movsx:
                WriteU(in i, 0, SignExtend(ReadU(in i, 1), OpSize(in i, 1)));
                break;
            case Mnemonic.Movsxd:
                WriteU(in i, 0, SignExtend(ReadU(in i, 1), OpSize(in i, 1)));
                break;
            case Mnemonic.Lea:
                WriteU(in i, 0, GetEffectiveAddress(in i));
                break;
            case Mnemonic.Mul:
                DoMul(in i);
                break;
            case Mnemonic.Imul:
                DoImul(in i);
                break;
            case Mnemonic.Div:
                DoDiv(in i);
                break;
            case Mnemonic.Idiv:
                DoIdiv(in i);
                break;
            case Mnemonic.Cbw:
                Cbw();
                break;
            case Mnemonic.Cwde:
                Cwde();
                break;
            case Mnemonic.Cdqe:
                Cdqe();
                break;
            case Mnemonic.Cwd:
                Cwd();
                break;
            case Mnemonic.Cdq:
                Cdq();
                break;
            case Mnemonic.Cqo:
                Cqo();
                break;
            case Mnemonic.Jo:
                Jo(i.NearBranchTarget);
                break;
            case Mnemonic.Seto:
                Write<byte>(in i, 0, Seto());
                break;
            case Mnemonic.Cmovo:
                DoCmovo(in i);
                break;
            case Mnemonic.Jno:
                Jno(i.NearBranchTarget);
                break;
            case Mnemonic.Setno:
                Write<byte>(in i, 0, Setno());
                break;
            case Mnemonic.Cmovno:
                DoCmovno(in i);
                break;
            case Mnemonic.Jb:
                Jb(i.NearBranchTarget);
                break;
            case Mnemonic.Setb:
                Write<byte>(in i, 0, Setb());
                break;
            case Mnemonic.Cmovb:
                DoCmovb(in i);
                break;
            case Mnemonic.Jae:
                Jae(i.NearBranchTarget);
                break;
            case Mnemonic.Setae:
                Write<byte>(in i, 0, Setae());
                break;
            case Mnemonic.Cmovae:
                DoCmovae(in i);
                break;
            case Mnemonic.Je:
                Je(i.NearBranchTarget);
                break;
            case Mnemonic.Sete:
                Write<byte>(in i, 0, Sete());
                break;
            case Mnemonic.Cmove:
                DoCmove(in i);
                break;
            case Mnemonic.Jne:
                Jne(i.NearBranchTarget);
                break;
            case Mnemonic.Setne:
                Write<byte>(in i, 0, Setne());
                break;
            case Mnemonic.Cmovne:
                DoCmovne(in i);
                break;
            case Mnemonic.Jbe:
                Jbe(i.NearBranchTarget);
                break;
            case Mnemonic.Setbe:
                Write<byte>(in i, 0, Setbe());
                break;
            case Mnemonic.Cmovbe:
                DoCmovbe(in i);
                break;
            case Mnemonic.Ja:
                Ja(i.NearBranchTarget);
                break;
            case Mnemonic.Seta:
                Write<byte>(in i, 0, Seta());
                break;
            case Mnemonic.Cmova:
                DoCmova(in i);
                break;
            case Mnemonic.Js:
                Js(i.NearBranchTarget);
                break;
            case Mnemonic.Sets:
                Write<byte>(in i, 0, Sets());
                break;
            case Mnemonic.Cmovs:
                DoCmovs(in i);
                break;
            case Mnemonic.Jns:
                Jns(i.NearBranchTarget);
                break;
            case Mnemonic.Setns:
                Write<byte>(in i, 0, Setns());
                break;
            case Mnemonic.Cmovns:
                DoCmovns(in i);
                break;
            case Mnemonic.Jp:
                Jp(i.NearBranchTarget);
                break;
            case Mnemonic.Setp:
                Write<byte>(in i, 0, Setp());
                break;
            case Mnemonic.Cmovp:
                DoCmovp(in i);
                break;
            case Mnemonic.Jnp:
                Jnp(i.NearBranchTarget);
                break;
            case Mnemonic.Setnp:
                Write<byte>(in i, 0, Setnp());
                break;
            case Mnemonic.Cmovnp:
                DoCmovnp(in i);
                break;
            case Mnemonic.Jl:
                Jl(i.NearBranchTarget);
                break;
            case Mnemonic.Setl:
                Write<byte>(in i, 0, Setl());
                break;
            case Mnemonic.Cmovl:
                DoCmovl(in i);
                break;
            case Mnemonic.Jge:
                Jge(i.NearBranchTarget);
                break;
            case Mnemonic.Setge:
                Write<byte>(in i, 0, Setge());
                break;
            case Mnemonic.Cmovge:
                DoCmovge(in i);
                break;
            case Mnemonic.Jle:
                Jle(i.NearBranchTarget);
                break;
            case Mnemonic.Setle:
                Write<byte>(in i, 0, Setle());
                break;
            case Mnemonic.Cmovle:
                DoCmovle(in i);
                break;
            case Mnemonic.Jg:
                Jg(i.NearBranchTarget);
                break;
            case Mnemonic.Setg:
                Write<byte>(in i, 0, Setg());
                break;
            case Mnemonic.Cmovg:
                DoCmovg(in i);
                break;
            case Mnemonic.Jmp:
                Jmp(BranchTarget(in i));
                break;
            case Mnemonic.Call:
                Call(BranchTarget(in i));
                break;
            case Mnemonic.Ret:
                Ret(i.OpCount > 0 ? i.Immediate16 : (ushort)0);
                break;
            case Mnemonic.Retf:
                Retf(i.OpCount > 0 ? i.Immediate16 : (ushort)0);
                break;
            case Mnemonic.Jrcxz:
                Jrcxz(i.NearBranchTarget);
                break;
            case Mnemonic.Loop:
                Loop(i.NearBranchTarget);
                break;
            case Mnemonic.Loope:
                Loope(i.NearBranchTarget);
                break;
            case Mnemonic.Loopne:
                Loopne(i.NearBranchTarget);
                break;
            case Mnemonic.Leave:
                Leave();
                break;
            case Mnemonic.Enter:
                Enter(i.Immediate16, i.Immediate8_2nd);
                break;
            case Mnemonic.Push:
                PushOp(in i);
                break;
            case Mnemonic.Pop:
                PopOp(in i);
                break;
            case Mnemonic.Pushfq:
                Pushfq();
                break;
            case Mnemonic.Popfq:
                Popfq();
                break;
            case Mnemonic.Nop:
                Nop();
                break;
            case Mnemonic.Pause:
                Pause();
                break;
            case Mnemonic.Wait:
                Wait();
                break;
            case Mnemonic.Sfence:
                Sfence();
                break;
            case Mnemonic.Hlt:
                Hlt();
                break;
            case Mnemonic.Int3:
                Int3();
                break;
            case Mnemonic.Ud0:
                Ud0();
                break;
            case Mnemonic.Ud1:
                Ud1();
                break;
            case Mnemonic.Ud2:
                Ud2();
                break;
            case Mnemonic.Cpuid:
                Cpuid();
                break;
            case Mnemonic.Rdtsc:
                Rdtsc();
                break;
            case Mnemonic.Xgetbv:
                Xgetbv();
                break;
            case Mnemonic.Sahf:
                Sahf();
                break;
            case Mnemonic.Lahf:
                Lahf();
                break;
            case Mnemonic.Cld:
                Cld();
                break;
            case Mnemonic.Std:
                Std();
                break;
            case Mnemonic.Sti:
                Sti();
                break;
            case Mnemonic.Cli:
                Cli();
                break;
            case Mnemonic.Stc:
                Stc();
                break;
            case Mnemonic.Clc:
                Clc();
                break;
            case Mnemonic.Cmc:
                Cmc();
                break;
            case Mnemonic.Lfence:
                Nop();
                break;
            case Mnemonic.Mfence:
                Nop();
                break;
            case Mnemonic.Rdsspd:
                Nop();
                break;
            case Mnemonic.Rdsspq:
                Nop();
                break;
            case Mnemonic.Endbr32:
                Nop();
                break;
            case Mnemonic.Endbr64:
                Nop();
                break;
            case Mnemonic.Prefetchw:
                Prefetch();
                break;
            case Mnemonic.Prefetcht0:
                Prefetch();
                break;
            case Mnemonic.Prefetcht1:
                Prefetch();
                break;
            case Mnemonic.Prefetcht2:
                Prefetch();
                break;
            case Mnemonic.Prefetchnta:
                Prefetch();
                break;
            case Mnemonic.Int:
                Int(i.Immediate8);
                break;
            case Mnemonic.INVALID:
                Ud2();
                break;
            case Mnemonic.In:
                DoIn(in i);
                break;
            case Mnemonic.Out:
                DoOut(in i);
                break;
            case Mnemonic.Movsb:
                Movs<byte>(RepOf(in i));
                break;
            case Mnemonic.Movsw:
                Movs<ushort>(RepOf(in i));
                break;
            case Mnemonic.Movsq:
                Movs<ulong>(RepOf(in i));
                break;
            case Mnemonic.Stosb:
                Stos<byte>(RepOf(in i));
                break;
            case Mnemonic.Stosw:
                Stos<ushort>(RepOf(in i));
                break;
            case Mnemonic.Stosd:
                Stos<uint>(RepOf(in i));
                break;
            case Mnemonic.Stosq:
                Stos<ulong>(RepOf(in i));
                break;
            case Mnemonic.Lodsb:
                Lods<byte>(RepOf(in i));
                break;
            case Mnemonic.Lodsw:
                Lods<ushort>(RepOf(in i));
                break;
            case Mnemonic.Lodsd:
                Lods<uint>(RepOf(in i));
                break;
            case Mnemonic.Lodsq:
                Lods<ulong>(RepOf(in i));
                break;
            case Mnemonic.Scasb:
                Scas<byte>(RepOf(in i));
                break;
            case Mnemonic.Scasw:
                Scas<ushort>(RepOf(in i));
                break;
            case Mnemonic.Scasd:
                Scas<uint>(RepOf(in i));
                break;
            case Mnemonic.Scasq:
                Scas<ulong>(RepOf(in i));
                break;
            case Mnemonic.Cmpsb:
                Cmps<byte>(RepOf(in i));
                break;
            case Mnemonic.Cmpsw:
                Cmps<ushort>(RepOf(in i));
                break;
            case Mnemonic.Cmpsq:
                Cmps<ulong>(RepOf(in i));
                break;
            case Mnemonic.Insb:
                Ins<byte>(RepOf(in i));
                break;
            case Mnemonic.Insw:
                Ins<ushort>(RepOf(in i));
                break;
            case Mnemonic.Insd:
                Ins<uint>(RepOf(in i));
                break;
            case Mnemonic.Outsb:
                Outs<byte>(RepOf(in i));
                break;
            case Mnemonic.Outsw:
                Outs<ushort>(RepOf(in i));
                break;
            case Mnemonic.Outsd:
                Outs<uint>(RepOf(in i));
                break;
            case Mnemonic.Movsd:
                if (i.Op0Kind == OpKind.MemoryESRDI) Movs<uint>(RepOf(in i)); else MovsX(in i, 8);
                break;
            case Mnemonic.Addps:
                DoAddps(in i);
                break;
            case Mnemonic.Subps:
                DoSubps(in i);
                break;
            case Mnemonic.Mulps:
                DoMulps(in i);
                break;
            case Mnemonic.Divps:
                DoDivps(in i);
                break;
            case Mnemonic.Minps:
                DoMinps(in i);
                break;
            case Mnemonic.Maxps:
                DoMaxps(in i);
                break;
            case Mnemonic.Andps:
                DoAndps(in i);
                break;
            case Mnemonic.Andnps:
                DoAndnps(in i);
                break;
            case Mnemonic.Orps:
                DoOrps(in i);
                break;
            case Mnemonic.Xorps:
                DoXorps(in i);
                break;
            case Mnemonic.Unpcklps:
                DoUnpcklps(in i);
                break;
            case Mnemonic.Unpckhps:
                DoUnpckhps(in i);
                break;
            case Mnemonic.Movlhps:
                DoMovlhps(in i);
                break;
            case Mnemonic.Movhlps:
                DoMovhlps(in i);
                break;
            case Mnemonic.Addss:
                DoAddss(in i);
                break;
            case Mnemonic.Subss:
                DoSubss(in i);
                break;
            case Mnemonic.Mulss:
                DoMulss(in i);
                break;
            case Mnemonic.Divss:
                DoDivss(in i);
                break;
            case Mnemonic.Minss:
                DoMinss(in i);
                break;
            case Mnemonic.Maxss:
                DoMaxss(in i);
                break;
            case Mnemonic.Sqrtss:
                DoSqrtss(in i);
                break;
            case Mnemonic.Rcpss:
                DoRcpss(in i);
                break;
            case Mnemonic.Rsqrtss:
                DoRsqrtss(in i);
                break;
            case Mnemonic.Addpd:
                DoAddpd(in i);
                break;
            case Mnemonic.Subpd:
                DoSubpd(in i);
                break;
            case Mnemonic.Mulpd:
                DoMulpd(in i);
                break;
            case Mnemonic.Divpd:
                DoDivpd(in i);
                break;
            case Mnemonic.Minpd:
                DoMinpd(in i);
                break;
            case Mnemonic.Maxpd:
                DoMaxpd(in i);
                break;
            case Mnemonic.Andpd:
                DoAndpd(in i);
                break;
            case Mnemonic.Andnpd:
                DoAndnpd(in i);
                break;
            case Mnemonic.Orpd:
                DoOrpd(in i);
                break;
            case Mnemonic.Xorpd:
                DoXorpd(in i);
                break;
            case Mnemonic.Unpcklpd:
                DoUnpcklpd(in i);
                break;
            case Mnemonic.Unpckhpd:
                DoUnpckhpd(in i);
                break;
            case Mnemonic.Addsd:
                DoAddsd(in i);
                break;
            case Mnemonic.Subsd:
                DoSubsd(in i);
                break;
            case Mnemonic.Mulsd:
                DoMulsd(in i);
                break;
            case Mnemonic.Divsd:
                DoDivsd(in i);
                break;
            case Mnemonic.Minsd:
                DoMinsd(in i);
                break;
            case Mnemonic.Maxsd:
                DoMaxsd(in i);
                break;
            case Mnemonic.Sqrtsd:
                DoSqrtsd(in i);
                break;
            case Mnemonic.Pand:
                DoPand(in i);
                break;
            case Mnemonic.Pandn:
                DoPandn(in i);
                break;
            case Mnemonic.Por:
                DoPor(in i);
                break;
            case Mnemonic.Pxor:
                DoPxor(in i);
                break;
            case Mnemonic.Paddb:
                WriteX(in i, 0, Padd(ReadX(in i, 0).AsByte(), ReadX(in i, 1, 16).AsByte()).AsUInt64());
                break;
            case Mnemonic.Psubb:
                WriteX(in i, 0, Psub(ReadX(in i, 0).AsByte(), ReadX(in i, 1, 16).AsByte()).AsUInt64());
                break;
            case Mnemonic.Punpcklbw:
                DoPunpcklbw(in i);
                break;
            case Mnemonic.Punpckhbw:
                DoPunpckhbw(in i);
                break;
            case Mnemonic.Paddw:
                DoPaddw(in i);
                break;
            case Mnemonic.Psubw:
                DoPsubw(in i);
                break;
            case Mnemonic.Punpcklwd:
                DoPunpcklwd(in i);
                break;
            case Mnemonic.Punpckhwd:
                DoPunpckhwd(in i);
                break;
            case Mnemonic.Paddd:
                DoPaddd(in i);
                break;
            case Mnemonic.Psubd:
                DoPsubd(in i);
                break;
            case Mnemonic.Punpckldq:
                DoPunpckldq(in i);
                break;
            case Mnemonic.Punpckhdq:
                DoPunpckhdq(in i);
                break;
            case Mnemonic.Paddq:
                DoPaddq(in i);
                break;
            case Mnemonic.Psubq:
                DoPsubq(in i);
                break;
            case Mnemonic.Punpcklqdq:
                DoPunpcklqdq(in i);
                break;
            case Mnemonic.Punpckhqdq:
                DoPunpckhqdq(in i);
                break;
            case Mnemonic.Pcmpeqb:
                WriteX(in i, 0, Pcmpeq(ReadX(in i, 0).AsByte(), ReadX(in i, 1, 16).AsByte()).AsUInt64());
                break;
            case Mnemonic.Pcmpgtb:
                DoPcmpgtb(in i);
                break;
            case Mnemonic.Pcmpeqw:
                DoPcmpeqw(in i);
                break;
            case Mnemonic.Pcmpgtw:
                DoPcmpgtw(in i);
                break;
            case Mnemonic.Pcmpeqd:
                DoPcmpeqd(in i);
                break;
            case Mnemonic.Pcmpgtd:
                DoPcmpgtd(in i);
                break;
            case Mnemonic.Pmaxub:
                WriteX(in i, 0, Pmax(ReadX(in i, 0).AsByte(), ReadX(in i, 1, 16).AsByte()).AsUInt64());
                break;
            case Mnemonic.Pmaxsw:
                WriteX(in i, 0, Pmax(ReadX(in i, 0).AsInt16(), ReadX(in i, 1, 16).AsInt16()).AsUInt64());
                break;
            case Mnemonic.Pmaxud:
                DoPmaxud(in i);
                break;
            case Mnemonic.Pmaxsd:
                WriteX(in i, 0, Pmax(ReadX(in i, 0).AsInt32(), ReadX(in i, 1, 16).AsInt32()).AsUInt64());
                break;
            case Mnemonic.Pminub:
                WriteX(in i, 0, Pmin(ReadX(in i, 0).AsByte(), ReadX(in i, 1, 16).AsByte()).AsUInt64());
                break;
            case Mnemonic.Pminsw:
                WriteX(in i, 0, Pmin(ReadX(in i, 0).AsInt16(), ReadX(in i, 1, 16).AsInt16()).AsUInt64());
                break;
            case Mnemonic.Pminud:
                DoPminud(in i);
                break;
            case Mnemonic.Pminsd:
                WriteX(in i, 0, Pmin(ReadX(in i, 0).AsInt32(), ReadX(in i, 1, 16).AsInt32()).AsUInt64());
                break;
            case Mnemonic.Pmullw:
                DoPmullw(in i);
                break;
            case Mnemonic.Pmuludq:
                DoPmuludq(in i);
                break;
            case Mnemonic.Paddsb:
                DoPaddsb(in i);
                break;
            case Mnemonic.Paddsw:
                DoPaddsw(in i);
                break;
            case Mnemonic.Psubsb:
                DoPsubsb(in i);
                break;
            case Mnemonic.Psubsw:
                DoPsubsw(in i);
                break;
            case Mnemonic.Paddusb:
                DoPaddusb(in i);
                break;
            case Mnemonic.Paddusw:
                DoPaddusw(in i);
                break;
            case Mnemonic.Psubusb:
                DoPsubusb(in i);
                break;
            case Mnemonic.Psubusw:
                DoPsubusw(in i);
                break;
            case Mnemonic.Packsswb:
                DoPacksswb(in i);
                break;
            case Mnemonic.Packuswb:
                DoPackuswb(in i);
                break;
            case Mnemonic.Packssdw:
                DoPackssdw(in i);
                break;
            case Mnemonic.Pavgb:
                WriteX(in i, 0, Pavgb(ReadX(in i, 0).AsByte(), ReadX(in i, 1, 16).AsByte()).AsUInt64());
                break;
            case Mnemonic.Pavgw:
                DoPavgw(in i);
                break;
            case Mnemonic.Pmulhw:
                DoPmulhw(in i);
                break;
            case Mnemonic.Pmulhuw:
                DoPmulhuw(in i);
                break;
            case Mnemonic.Pmaddwd:
                DoPmaddwd(in i);
                break;
            case Mnemonic.Psadbw:
                WriteX(in i, 0, Psadbw(ReadX(in i, 0).AsByte(), ReadX(in i, 1, 16).AsByte()).AsUInt64());
                break;
            case Mnemonic.Sqrtps:
                WriteX(in i, 0, Sqrtps(ReadX(in i, 1, 16).AsSingle()).AsUInt64());
                break;
            case Mnemonic.Rcpps:
                WriteX(in i, 0, Rcpps(ReadX(in i, 1, 16).AsSingle()).AsUInt64());
                break;
            case Mnemonic.Rsqrtps:
                WriteX(in i, 0, Rsqrtps(ReadX(in i, 1, 16).AsSingle()).AsUInt64());
                break;
            case Mnemonic.Sqrtpd:
                WriteX(in i, 0, Sqrtpd(ReadX(in i, 1, 16).AsDouble()).AsUInt64());
                break;
            case Mnemonic.Cvtps2pd:
                WriteX(in i, 0, Cvtps2pd(ReadX(in i, 1, 8).AsSingle()).AsUInt64());
                break;
            case Mnemonic.Cvtpd2ps:
                WriteX(in i, 0, Cvtpd2ps(ReadX(in i, 1, 16).AsDouble()).AsUInt64());
                break;
            case Mnemonic.Cvtdq2ps:
                WriteX(in i, 0, Cvtdq2ps(ReadX(in i, 1, 16).AsInt32()).AsUInt64());
                break;
            case Mnemonic.Cvtdq2pd:
                WriteX(in i, 0, Cvtdq2pd(ReadX(in i, 1, 8).AsInt32()).AsUInt64());
                break;
            case Mnemonic.Cvtps2dq:
                WriteX(in i, 0, Cvtps2dq(ReadX(in i, 1, 16).AsSingle()).AsUInt64());
                break;
            case Mnemonic.Cvttps2dq:
                WriteX(in i, 0, Cvttps2dq(ReadX(in i, 1, 16).AsSingle()).AsUInt64());
                break;
            case Mnemonic.Cvtpd2dq:
                WriteX(in i, 0, Cvtpd2dq(ReadX(in i, 1, 16).AsDouble()).AsUInt64());
                break;
            case Mnemonic.Cvttpd2dq:
                WriteX(in i, 0, Cvttpd2dq(ReadX(in i, 1, 16).AsDouble()).AsUInt64());
                break;
            case Mnemonic.Cmpps:
                DoCmpps(in i);
                break;
            case Mnemonic.Cmpss:
                DoCmpss(in i);
                break;
            case Mnemonic.Cmppd:
                DoCmppd(in i);
                break;
            case Mnemonic.Shufps:
                DoShufps(in i);
                break;
            case Mnemonic.Shufpd:
                DoShufpd(in i);
                break;
            case Mnemonic.Cmpsd:
                DoCmpsd(in i);
                break;
            case Mnemonic.Pshufd:
                WriteX(in i, 0, Pshufd(ReadX(in i, 1).AsUInt32(), i.Immediate8).AsUInt64());
                break;
            case Mnemonic.Pshuflw:
                WriteX(in i, 0, Pshuflw(ReadX(in i, 1).AsUInt16(), i.Immediate8).AsUInt64());
                break;
            case Mnemonic.Pshufhw:
                WriteX(in i, 0, Pshufhw(ReadX(in i, 1).AsUInt16(), i.Immediate8).AsUInt64());
                break;
            case Mnemonic.Psllw:
                WriteX(in i, 0, Psllw(ReadX(in i, 0).AsUInt16(), ShiftCount(in i)).AsUInt64());
                break;
            case Mnemonic.Pslld:
                WriteX(in i, 0, Pslld(ReadX(in i, 0).AsUInt32(), ShiftCount(in i)).AsUInt64());
                break;
            case Mnemonic.Psllq:
                WriteX(in i, 0, Psllq(ReadX(in i, 0).AsUInt64(), ShiftCount(in i)).AsUInt64());
                break;
            case Mnemonic.Psrlw:
                WriteX(in i, 0, Psrlw(ReadX(in i, 0).AsUInt16(), ShiftCount(in i)).AsUInt64());
                break;
            case Mnemonic.Psrld:
                WriteX(in i, 0, Psrld(ReadX(in i, 0).AsUInt32(), ShiftCount(in i)).AsUInt64());
                break;
            case Mnemonic.Psrlq:
                WriteX(in i, 0, Psrlq(ReadX(in i, 0).AsUInt64(), ShiftCount(in i)).AsUInt64());
                break;
            case Mnemonic.Psraw:
                WriteX(in i, 0, Psraw(ReadX(in i, 0).AsInt16(), ShiftCount(in i)).AsUInt64());
                break;
            case Mnemonic.Psrad:
                WriteX(in i, 0, Psrad(ReadX(in i, 0).AsInt32(), ShiftCount(in i)).AsUInt64());
                break;
            case Mnemonic.Pslldq:
                WriteX(in i, 0, Pslldq(ReadX(in i, 0).AsByte(), i.Immediate8).AsUInt64());
                break;
            case Mnemonic.Psrldq:
                WriteX(in i, 0, Psrldq(ReadX(in i, 0).AsByte(), i.Immediate8).AsUInt64());
                break;
            case Mnemonic.Movaps:
                WriteX(in i, 0, ReadX(in i, 1));
                break;
            case Mnemonic.Movups:
                WriteX(in i, 0, ReadX(in i, 1));
                break;
            case Mnemonic.Movapd:
                WriteX(in i, 0, ReadX(in i, 1));
                break;
            case Mnemonic.Movupd:
                WriteX(in i, 0, ReadX(in i, 1));
                break;
            case Mnemonic.Movdqa:
                WriteX(in i, 0, ReadX(in i, 1));
                break;
            case Mnemonic.Movdqu:
                WriteX(in i, 0, ReadX(in i, 1));
                break;
            case Mnemonic.Movss:
                MovsX(in i, 4);
                break;
            case Mnemonic.Movd:
                MovdMovq(in i, 4);
                break;
            case Mnemonic.Movq:
                MovdMovq(in i, 8);
                break;
            case Mnemonic.Cvtsi2sd:
                CvtSi2F(in i, true);
                break;
            case Mnemonic.Cvtsi2ss:
                CvtSi2F(in i, false);
                break;
            case Mnemonic.Cvtsd2si:
                DoCvtsd2si(in i);
                break;
            case Mnemonic.Cvttsd2si:
                DoCvttsd2si(in i);
                break;
            case Mnemonic.Cvtss2si:
                DoCvtss2si(in i);
                break;
            case Mnemonic.Cvttss2si:
                DoCvttss2si(in i);
                break;
            case Mnemonic.Cvtss2sd:
                DoCvtss2sd(in i);
                break;
            case Mnemonic.Cvtsd2ss:
                DoCvtsd2ss(in i);
                break;
            case Mnemonic.Comiss:
                Comiss(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 4).AsSingle());
                break;
            case Mnemonic.Ucomiss:
                Ucomiss(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 4).AsSingle());
                break;
            case Mnemonic.Comisd:
                Comisd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 8).AsDouble());
                break;
            case Mnemonic.Ucomisd:
                Ucomisd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 8).AsDouble());
                break;
            case Mnemonic.Movmskps:
                WriteU(in i, 0, Movmskps(ReadX(in i, 1).AsSingle()));
                break;
            case Mnemonic.Movmskpd:
                WriteU(in i, 0, Movmskpd(ReadX(in i, 1).AsDouble()));
                break;
            case Mnemonic.Pmovmskb:
                WriteU(in i, 0, Pmovmskb(ReadX(in i, 1).AsByte()));
                break;
            case Mnemonic.Pextrw:
                WriteU(in i, 0, Pextr(ReadX(in i, 1).AsUInt16(), i.Immediate8));
                break;
            case Mnemonic.Pinsrw:
                DoPinsrw(in i);
                break;
            case Mnemonic.Pinsrb:
                DoPinsrb(in i);
                break;
            case Mnemonic.Ldmxcsr:
                Ldmxcsr(Read<uint>(in i, 0));
                break;
            case Mnemonic.Stmxcsr:
                Write<uint>(in i, 0, Stmxcsr());
                break;
            case Mnemonic.Fadd:
                FpuArith(in i, FpuOp.Add);
                break;
            case Mnemonic.Faddp:
                Fopp(FpuOp.Add, StIdx(i.Op0Register));
                break;
            case Mnemonic.Fiadd:
                FpuArith(in i, FpuOp.Add);
                break;
            case Mnemonic.Fsub:
                FpuArith(in i, FpuOp.Sub);
                break;
            case Mnemonic.Fsubp:
                Fopp(FpuOp.Sub, StIdx(i.Op0Register));
                break;
            case Mnemonic.Fisub:
                FpuArith(in i, FpuOp.Sub);
                break;
            case Mnemonic.Fsubr:
                FpuArith(in i, FpuOp.Subr);
                break;
            case Mnemonic.Fsubrp:
                Fopp(FpuOp.Subr, StIdx(i.Op0Register));
                break;
            case Mnemonic.Fisubr:
                FpuArith(in i, FpuOp.Subr);
                break;
            case Mnemonic.Fmul:
                FpuArith(in i, FpuOp.Mul);
                break;
            case Mnemonic.Fmulp:
                Fopp(FpuOp.Mul, StIdx(i.Op0Register));
                break;
            case Mnemonic.Fimul:
                FpuArith(in i, FpuOp.Mul);
                break;
            case Mnemonic.Fdiv:
                FpuArith(in i, FpuOp.Div);
                break;
            case Mnemonic.Fdivp:
                Fopp(FpuOp.Div, StIdx(i.Op0Register));
                break;
            case Mnemonic.Fidiv:
                FpuArith(in i, FpuOp.Div);
                break;
            case Mnemonic.Fdivr:
                FpuArith(in i, FpuOp.Divr);
                break;
            case Mnemonic.Fdivrp:
                Fopp(FpuOp.Divr, StIdx(i.Op0Register));
                break;
            case Mnemonic.Fidivr:
                FpuArith(in i, FpuOp.Divr);
                break;
            case Mnemonic.Fld:
                FpuLoad(in i);
                break;
            case Mnemonic.Fild:
                FpuPush(ReadFpuMem(in i));
                break;
            case Mnemonic.Fst:
                FpuStore(in i, false);
                break;
            case Mnemonic.Fstp:
                FpuStore(in i, true);
                break;
            case Mnemonic.Fist:
                FpuIntStore(in i, 0);
                break;
            case Mnemonic.Fistp:
                FpuIntStore(in i, 1);
                break;
            case Mnemonic.Fisttp:
                FpuIntStore(in i, 2);
                break;
            case Mnemonic.Fcom:
                Fcom(FpuSrc(in i));
                break;
            case Mnemonic.Fucom:
                Fcom(FpuSrc(in i));
                break;
            case Mnemonic.Ficom:
                Fcom(FpuSrc(in i));
                break;
            case Mnemonic.Fcomp:
                Fcomp(FpuSrc(in i));
                break;
            case Mnemonic.Fucomp:
                Fcomp(FpuSrc(in i));
                break;
            case Mnemonic.Ficomp:
                Fcomp(FpuSrc(in i));
                break;
            case Mnemonic.Fcompp:
                Fcompp();
                break;
            case Mnemonic.Fucompp:
                Fcompp();
                break;
            case Mnemonic.Fcomi:
                Fcomi(FpuReg(in i));
                break;
            case Mnemonic.Fucomi:
                Fcomi(FpuReg(in i));
                break;
            case Mnemonic.Fcomip:
                Fcomip(FpuReg(in i));
                break;
            case Mnemonic.Fucomip:
                Fcomip(FpuReg(in i));
                break;
            case Mnemonic.Fxch:
                Fxch(FpuReg(in i));
                break;
            case Mnemonic.Ffree:
                Ffree(StIdx(i.Op0Register));
                break;
            case Mnemonic.Fcmovb:
                Fcmovb(FpuReg(in i));
                break;
            case Mnemonic.Fcmove:
                Fcmove(FpuReg(in i));
                break;
            case Mnemonic.Fcmovbe:
                Fcmovbe(FpuReg(in i));
                break;
            case Mnemonic.Fcmovu:
                Fcmovu(FpuReg(in i));
                break;
            case Mnemonic.Fcmovnb:
                Fcmovnb(FpuReg(in i));
                break;
            case Mnemonic.Fcmovne:
                Fcmovne(FpuReg(in i));
                break;
            case Mnemonic.Fcmovnbe:
                Fcmovnbe(FpuReg(in i));
                break;
            case Mnemonic.Fcmovnu:
                Fcmovnu(FpuReg(in i));
                break;
            case Mnemonic.Fldz:
                Fldz();
                break;
            case Mnemonic.Fld1:
                Fld1();
                break;
            case Mnemonic.Fldpi:
                Fldpi();
                break;
            case Mnemonic.Fldl2e:
                Fldl2e();
                break;
            case Mnemonic.Fldl2t:
                Fldl2t();
                break;
            case Mnemonic.Fldlg2:
                Fldlg2();
                break;
            case Mnemonic.Fldln2:
                Fldln2();
                break;
            case Mnemonic.Fchs:
                Fchs();
                break;
            case Mnemonic.Fabs:
                Fabs();
                break;
            case Mnemonic.Fsqrt:
                Fsqrt();
                break;
            case Mnemonic.Frndint:
                Frndint();
                break;
            case Mnemonic.Fscale:
                Fscale();
                break;
            case Mnemonic.Fxtract:
                Fxtract();
                break;
            case Mnemonic.Fprem:
                Fprem();
                break;
            case Mnemonic.Fprem1:
                Fprem1();
                break;
            case Mnemonic.Fsin:
                Fsin();
                break;
            case Mnemonic.Fcos:
                Fcos();
                break;
            case Mnemonic.Fsincos:
                Fsincos();
                break;
            case Mnemonic.Fptan:
                Fptan();
                break;
            case Mnemonic.Fpatan:
                Fpatan();
                break;
            case Mnemonic.F2xm1:
                F2xm1();
                break;
            case Mnemonic.Fyl2x:
                Fyl2x();
                break;
            case Mnemonic.Fyl2xp1:
                Fyl2xp1();
                break;
            case Mnemonic.Fxam:
                Fxam();
                break;
            case Mnemonic.Ftst:
                Ftst();
                break;
            case Mnemonic.Fdecstp:
                Fdecstp();
                break;
            case Mnemonic.Fincstp:
                Fincstp();
                break;
            case Mnemonic.Fnop:
                Fnop();
                break;
            case Mnemonic.Fninit:
                Fninit();
                break;
            case Mnemonic.Finit:
                Fninit();
                break;
            case Mnemonic.Fnclex:
                Fnclex();
                break;
            case Mnemonic.Fclex:
                Fnclex();
                break;
            case Mnemonic.Fldcw:
                Fldcw(Read<ushort>(in i, 0));
                break;
            case Mnemonic.Fnstcw:
                Write<ushort>(in i, 0, Fnstcw());
                break;
            case Mnemonic.Fstcw:
                Write<ushort>(in i, 0, Fnstcw());
                break;
            case Mnemonic.Fnstsw:
                DoFnstsw(in i);
                break;
            case Mnemonic.Fstsw:
                DoFstsw(in i);
                break;
            case Mnemonic.Fxsave:
                Fxsave(Addr(in i));
                break;
            case Mnemonic.Fxsave64:
                Fxsave(Addr(in i));
                break;
            case Mnemonic.Fxrstor:
                Fxrstor(Addr(in i));
                break;
            case Mnemonic.Fxrstor64:
                Fxrstor(Addr(in i));
                break;
            default:
                throw new NotSupportedException(i.Mnemonic.ToString());
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoAdd(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: Write<byte>(in i, 0, Add(Read<byte>(in i, 0), Read<byte>(in i, 1))); break;
            case 2: Write<ushort>(in i, 0, Add(Read<ushort>(in i, 0), Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Add(Read<uint>(in i, 0), Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Add(Read<ulong>(in i, 0), Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoAdc(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: Write<byte>(in i, 0, Adc(Read<byte>(in i, 0), Read<byte>(in i, 1))); break;
            case 2: Write<ushort>(in i, 0, Adc(Read<ushort>(in i, 0), Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Adc(Read<uint>(in i, 0), Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Adc(Read<ulong>(in i, 0), Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoSub(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: Write<byte>(in i, 0, Sub(Read<byte>(in i, 0), Read<byte>(in i, 1))); break;
            case 2: Write<ushort>(in i, 0, Sub(Read<ushort>(in i, 0), Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Sub(Read<uint>(in i, 0), Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Sub(Read<ulong>(in i, 0), Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoSbb(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: Write<byte>(in i, 0, Sbb(Read<byte>(in i, 0), Read<byte>(in i, 1))); break;
            case 2: Write<ushort>(in i, 0, Sbb(Read<ushort>(in i, 0), Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Sbb(Read<uint>(in i, 0), Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Sbb(Read<ulong>(in i, 0), Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoAnd(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: Write<byte>(in i, 0, And(Read<byte>(in i, 0), Read<byte>(in i, 1))); break;
            case 2: Write<ushort>(in i, 0, And(Read<ushort>(in i, 0), Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, And(Read<uint>(in i, 0), Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, And(Read<ulong>(in i, 0), Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoOr(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: Write<byte>(in i, 0, Or(Read<byte>(in i, 0), Read<byte>(in i, 1))); break;
            case 2: Write<ushort>(in i, 0, Or(Read<ushort>(in i, 0), Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Or(Read<uint>(in i, 0), Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Or(Read<ulong>(in i, 0), Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoXor(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: Write<byte>(in i, 0, Xor(Read<byte>(in i, 0), Read<byte>(in i, 1))); break;
            case 2: Write<ushort>(in i, 0, Xor(Read<ushort>(in i, 0), Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Xor(Read<uint>(in i, 0), Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Xor(Read<ulong>(in i, 0), Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCmp(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: Cmp(Read<byte>(in i, 0), Read<byte>(in i, 1)); break;
            case 2: Cmp(Read<ushort>(in i, 0), Read<ushort>(in i, 1)); break;
            case 4: Cmp(Read<uint>(in i, 0), Read<uint>(in i, 1)); break;
            default: Cmp(Read<ulong>(in i, 0), Read<ulong>(in i, 1)); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoTest(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: Test(Read<byte>(in i, 0), Read<byte>(in i, 1)); break;
            case 2: Test(Read<ushort>(in i, 0), Read<ushort>(in i, 1)); break;
            case 4: Test(Read<uint>(in i, 0), Read<uint>(in i, 1)); break;
            default: Test(Read<ulong>(in i, 0), Read<ulong>(in i, 1)); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoInc(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: Write<byte>(in i, 0, Inc(Read<byte>(in i, 0))); break;
            case 2: Write<ushort>(in i, 0, Inc(Read<ushort>(in i, 0))); break;
            case 4: Write<uint>(in i, 0, Inc(Read<uint>(in i, 0))); break;
            default: Write<ulong>(in i, 0, Inc(Read<ulong>(in i, 0))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoDec(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: Write<byte>(in i, 0, Dec(Read<byte>(in i, 0))); break;
            case 2: Write<ushort>(in i, 0, Dec(Read<ushort>(in i, 0))); break;
            case 4: Write<uint>(in i, 0, Dec(Read<uint>(in i, 0))); break;
            default: Write<ulong>(in i, 0, Dec(Read<ulong>(in i, 0))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoNeg(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: Write<byte>(in i, 0, Neg(Read<byte>(in i, 0))); break;
            case 2: Write<ushort>(in i, 0, Neg(Read<ushort>(in i, 0))); break;
            case 4: Write<uint>(in i, 0, Neg(Read<uint>(in i, 0))); break;
            default: Write<ulong>(in i, 0, Neg(Read<ulong>(in i, 0))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoNot(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: Write<byte>(in i, 0, Not(Read<byte>(in i, 0))); break;
            case 2: Write<ushort>(in i, 0, Not(Read<ushort>(in i, 0))); break;
            case 4: Write<uint>(in i, 0, Not(Read<uint>(in i, 0))); break;
            default: Write<ulong>(in i, 0, Not(Read<ulong>(in i, 0))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoShl(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: Write<byte>(in i, 0, Shl(Read<byte>(in i, 0), (int)ReadU(in i, 1))); break;
            case 2: Write<ushort>(in i, 0, Shl(Read<ushort>(in i, 0), (int)ReadU(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Shl(Read<uint>(in i, 0), (int)ReadU(in i, 1))); break;
            default: Write<ulong>(in i, 0, Shl(Read<ulong>(in i, 0), (int)ReadU(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoShr(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: Write<byte>(in i, 0, Shr(Read<byte>(in i, 0), (int)ReadU(in i, 1))); break;
            case 2: Write<ushort>(in i, 0, Shr(Read<ushort>(in i, 0), (int)ReadU(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Shr(Read<uint>(in i, 0), (int)ReadU(in i, 1))); break;
            default: Write<ulong>(in i, 0, Shr(Read<ulong>(in i, 0), (int)ReadU(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoSar(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: Write<byte>(in i, 0, Sar(Read<byte>(in i, 0), (int)ReadU(in i, 1))); break;
            case 2: Write<ushort>(in i, 0, Sar(Read<ushort>(in i, 0), (int)ReadU(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Sar(Read<uint>(in i, 0), (int)ReadU(in i, 1))); break;
            default: Write<ulong>(in i, 0, Sar(Read<ulong>(in i, 0), (int)ReadU(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoRol(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: Write<byte>(in i, 0, Rol(Read<byte>(in i, 0), (int)ReadU(in i, 1))); break;
            case 2: Write<ushort>(in i, 0, Rol(Read<ushort>(in i, 0), (int)ReadU(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Rol(Read<uint>(in i, 0), (int)ReadU(in i, 1))); break;
            default: Write<ulong>(in i, 0, Rol(Read<ulong>(in i, 0), (int)ReadU(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoRor(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: Write<byte>(in i, 0, Ror(Read<byte>(in i, 0), (int)ReadU(in i, 1))); break;
            case 2: Write<ushort>(in i, 0, Ror(Read<ushort>(in i, 0), (int)ReadU(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Ror(Read<uint>(in i, 0), (int)ReadU(in i, 1))); break;
            default: Write<ulong>(in i, 0, Ror(Read<ulong>(in i, 0), (int)ReadU(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoRcl(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: Write<byte>(in i, 0, Rcl(Read<byte>(in i, 0), (int)ReadU(in i, 1))); break;
            case 2: Write<ushort>(in i, 0, Rcl(Read<ushort>(in i, 0), (int)ReadU(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Rcl(Read<uint>(in i, 0), (int)ReadU(in i, 1))); break;
            default: Write<ulong>(in i, 0, Rcl(Read<ulong>(in i, 0), (int)ReadU(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoRcr(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: Write<byte>(in i, 0, Rcr(Read<byte>(in i, 0), (int)ReadU(in i, 1))); break;
            case 2: Write<ushort>(in i, 0, Rcr(Read<ushort>(in i, 0), (int)ReadU(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Rcr(Read<uint>(in i, 0), (int)ReadU(in i, 1))); break;
            default: Write<ulong>(in i, 0, Rcr(Read<ulong>(in i, 0), (int)ReadU(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoBt(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 2: BitTest<ushort>(in i, 0); break;
            case 4: BitTest<uint>(in i, 0); break;
            default: BitTest<ulong>(in i, 0); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoBts(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 2: BitTest<ushort>(in i, 1); break;
            case 4: BitTest<uint>(in i, 1); break;
            default: BitTest<ulong>(in i, 1); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoBtr(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 2: BitTest<ushort>(in i, 2); break;
            case 4: BitTest<uint>(in i, 2); break;
            default: BitTest<ulong>(in i, 2); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoBtc(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 2: BitTest<ushort>(in i, 3); break;
            case 4: BitTest<uint>(in i, 3); break;
            default: BitTest<ulong>(in i, 3); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoBsf(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 2: Write<ushort>(in i, 0, Bsf(Read<ushort>(in i, 1), Read<ushort>(in i, 0))); break;
            case 4: Write<uint>(in i, 0, Bsf(Read<uint>(in i, 1), Read<uint>(in i, 0))); break;
            default: Write<ulong>(in i, 0, Bsf(Read<ulong>(in i, 1), Read<ulong>(in i, 0))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoBsr(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 2: Write<ushort>(in i, 0, Bsr(Read<ushort>(in i, 1), Read<ushort>(in i, 0))); break;
            case 4: Write<uint>(in i, 0, Bsr(Read<uint>(in i, 1), Read<uint>(in i, 0))); break;
            default: Write<ulong>(in i, 0, Bsr(Read<ulong>(in i, 1), Read<ulong>(in i, 0))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPopcnt(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 2: Write<ushort>(in i, 0, Popcnt(Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Popcnt(Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Popcnt(Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoTzcnt(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 2: Write<ushort>(in i, 0, Tzcnt(Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Tzcnt(Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Tzcnt(Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoBlsi(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 4: Write<uint>(in i, 0, Blsi(Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Blsi(Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoBlsmsk(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 4: Write<uint>(in i, 0, Blsmsk(Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Blsmsk(Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoBlsr(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 4: Write<uint>(in i, 0, Blsr(Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Blsr(Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoAndn(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 4: Write<uint>(in i, 0, Andn(Read<uint>(in i, 1), Read<uint>(in i, 2))); break;
            default: Write<ulong>(in i, 0, Andn(Read<ulong>(in i, 1), Read<ulong>(in i, 2))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoBextr(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 4: Write<uint>(in i, 0, Bextr(Read<uint>(in i, 1), Read<uint>(in i, 2))); break;
            default: Write<ulong>(in i, 0, Bextr(Read<ulong>(in i, 1), Read<ulong>(in i, 2))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoBswap(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 4: Write<uint>(in i, 0, Bswap(Read<uint>(in i, 0))); break;
            default: Write<ulong>(in i, 0, Bswap(Read<ulong>(in i, 0))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoXadd(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: { var (d, s) = Xadd(Read<byte>(in i, 0), Read<byte>(in i, 1)); Write<byte>(in i, 1, s); Write<byte>(in i, 0, d); } break;
            case 2: { var (d, s) = Xadd(Read<ushort>(in i, 0), Read<ushort>(in i, 1)); Write<ushort>(in i, 1, s); Write<ushort>(in i, 0, d); } break;
            case 4: { var (d, s) = Xadd(Read<uint>(in i, 0), Read<uint>(in i, 1)); Write<uint>(in i, 1, s); Write<uint>(in i, 0, d); } break;
            default: { var (d, s) = Xadd(Read<ulong>(in i, 0), Read<ulong>(in i, 1)); Write<ulong>(in i, 1, s); Write<ulong>(in i, 0, d); } break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCmpxchg(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: { var (d, a) = Cmpxchg(Regs.Get<byte>(0), Read<byte>(in i, 0), Read<byte>(in i, 1)); Write<byte>(in i, 0, d); if (!Flags.ZF) Regs.Set(0, a); } break;
            case 2: { var (d, a) = Cmpxchg(Regs.Get<ushort>(0), Read<ushort>(in i, 0), Read<ushort>(in i, 1)); Write<ushort>(in i, 0, d); if (!Flags.ZF) Regs.Set(0, a); } break;
            case 4: { var (d, a) = Cmpxchg(Regs.Get<uint>(0), Read<uint>(in i, 0), Read<uint>(in i, 1)); Write<uint>(in i, 0, d); if (!Flags.ZF) Regs.Set(0, a); } break;
            default: { var (d, a) = Cmpxchg(Regs.Get<ulong>(0), Read<ulong>(in i, 0), Read<ulong>(in i, 1)); Write<ulong>(in i, 0, d); if (!Flags.ZF) Regs.Set(0, a); } break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoXchg(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: { var a = Read<byte>(in i, 0); var b = Read<byte>(in i, 1); Write<byte>(in i, 0, b); Write<byte>(in i, 1, a); } break;
            case 2: { var a = Read<ushort>(in i, 0); var b = Read<ushort>(in i, 1); Write<ushort>(in i, 0, b); Write<ushort>(in i, 1, a); } break;
            case 4: { var a = Read<uint>(in i, 0); var b = Read<uint>(in i, 1); Write<uint>(in i, 0, b); Write<uint>(in i, 1, a); } break;
            default: { var a = Read<ulong>(in i, 0); var b = Read<ulong>(in i, 1); Write<ulong>(in i, 0, b); Write<ulong>(in i, 1, a); } break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoMov(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: Write<byte>(in i, 0, Read<byte>(in i, 1)); break;
            case 2: Write<ushort>(in i, 0, Read<ushort>(in i, 1)); break;
            case 4: Write<uint>(in i, 0, Read<uint>(in i, 1)); break;
            default: Write<ulong>(in i, 0, Read<ulong>(in i, 1)); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoMul(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: MulOp<byte>(in i); break;
            case 2: MulOp<ushort>(in i); break;
            case 4: MulOp<uint>(in i); break;
            default: MulOp<ulong>(in i); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoImul(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: ImulOp<byte>(in i); break;
            case 2: ImulOp<ushort>(in i); break;
            case 4: ImulOp<uint>(in i); break;
            default: ImulOp<ulong>(in i); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoDiv(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: DivOp<byte>(in i, false); break;
            case 2: DivOp<ushort>(in i, false); break;
            case 4: DivOp<uint>(in i, false); break;
            default: DivOp<ulong>(in i, false); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoIdiv(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: DivOp<byte>(in i, true); break;
            case 2: DivOp<ushort>(in i, true); break;
            case 4: DivOp<uint>(in i, true); break;
            default: DivOp<ulong>(in i, true); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCmovo(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 2: Write<ushort>(in i, 0, Cmovo(Read<ushort>(in i, 0), Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Cmovo(Read<uint>(in i, 0), Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Cmovo(Read<ulong>(in i, 0), Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCmovno(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 2: Write<ushort>(in i, 0, Cmovno(Read<ushort>(in i, 0), Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Cmovno(Read<uint>(in i, 0), Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Cmovno(Read<ulong>(in i, 0), Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCmovb(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 2: Write<ushort>(in i, 0, Cmovb(Read<ushort>(in i, 0), Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Cmovb(Read<uint>(in i, 0), Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Cmovb(Read<ulong>(in i, 0), Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCmovae(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 2: Write<ushort>(in i, 0, Cmovae(Read<ushort>(in i, 0), Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Cmovae(Read<uint>(in i, 0), Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Cmovae(Read<ulong>(in i, 0), Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCmove(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 2: Write<ushort>(in i, 0, Cmove(Read<ushort>(in i, 0), Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Cmove(Read<uint>(in i, 0), Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Cmove(Read<ulong>(in i, 0), Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCmovne(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 2: Write<ushort>(in i, 0, Cmovne(Read<ushort>(in i, 0), Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Cmovne(Read<uint>(in i, 0), Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Cmovne(Read<ulong>(in i, 0), Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCmovbe(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 2: Write<ushort>(in i, 0, Cmovbe(Read<ushort>(in i, 0), Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Cmovbe(Read<uint>(in i, 0), Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Cmovbe(Read<ulong>(in i, 0), Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCmova(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 2: Write<ushort>(in i, 0, Cmova(Read<ushort>(in i, 0), Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Cmova(Read<uint>(in i, 0), Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Cmova(Read<ulong>(in i, 0), Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCmovs(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 2: Write<ushort>(in i, 0, Cmovs(Read<ushort>(in i, 0), Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Cmovs(Read<uint>(in i, 0), Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Cmovs(Read<ulong>(in i, 0), Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCmovns(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 2: Write<ushort>(in i, 0, Cmovns(Read<ushort>(in i, 0), Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Cmovns(Read<uint>(in i, 0), Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Cmovns(Read<ulong>(in i, 0), Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCmovp(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 2: Write<ushort>(in i, 0, Cmovp(Read<ushort>(in i, 0), Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Cmovp(Read<uint>(in i, 0), Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Cmovp(Read<ulong>(in i, 0), Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCmovnp(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 2: Write<ushort>(in i, 0, Cmovnp(Read<ushort>(in i, 0), Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Cmovnp(Read<uint>(in i, 0), Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Cmovnp(Read<ulong>(in i, 0), Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCmovl(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 2: Write<ushort>(in i, 0, Cmovl(Read<ushort>(in i, 0), Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Cmovl(Read<uint>(in i, 0), Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Cmovl(Read<ulong>(in i, 0), Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCmovge(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 2: Write<ushort>(in i, 0, Cmovge(Read<ushort>(in i, 0), Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Cmovge(Read<uint>(in i, 0), Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Cmovge(Read<ulong>(in i, 0), Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCmovle(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 2: Write<ushort>(in i, 0, Cmovle(Read<ushort>(in i, 0), Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Cmovle(Read<uint>(in i, 0), Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Cmovle(Read<ulong>(in i, 0), Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCmovg(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 2: Write<ushort>(in i, 0, Cmovg(Read<ushort>(in i, 0), Read<ushort>(in i, 1))); break;
            case 4: Write<uint>(in i, 0, Cmovg(Read<uint>(in i, 0), Read<uint>(in i, 1))); break;
            default: Write<ulong>(in i, 0, Cmovg(Read<ulong>(in i, 0), Read<ulong>(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoIn(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 1: Write<byte>(in i, 0, In<byte>(Port(in i, 1))); break;
            case 2: Write<ushort>(in i, 0, In<ushort>(Port(in i, 1))); break;
            default: Write<uint>(in i, 0, In<uint>(Port(in i, 1))); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoOut(in Instruction i)
    {
        switch (OpSize(in i, 1))
        {
            case 1: Out<byte>(Port(in i, 0), Read<byte>(in i, 1)); break;
            case 2: Out<ushort>(Port(in i, 0), Read<ushort>(in i, 1)); break;
            default: Out<uint>(Port(in i, 0), Read<uint>(in i, 1)); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoAddps(in Instruction i)
    {
        WriteX(in i, 0, Addps(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 16).AsSingle()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoSubps(in Instruction i)
    {
        WriteX(in i, 0, Subps(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 16).AsSingle()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoMulps(in Instruction i)
    {
        WriteX(in i, 0, Mulps(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 16).AsSingle()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoDivps(in Instruction i)
    {
        WriteX(in i, 0, Divps(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 16).AsSingle()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoMinps(in Instruction i)
    {
        WriteX(in i, 0, Minps(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 16).AsSingle()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoMaxps(in Instruction i)
    {
        WriteX(in i, 0, Maxps(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 16).AsSingle()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoAndps(in Instruction i)
    {
        WriteX(in i, 0, Andps(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 16).AsSingle()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoAndnps(in Instruction i)
    {
        WriteX(in i, 0, Andnps(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 16).AsSingle()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoOrps(in Instruction i)
    {
        WriteX(in i, 0, Orps(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 16).AsSingle()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoXorps(in Instruction i)
    {
        WriteX(in i, 0, Xorps(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 16).AsSingle()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoUnpcklps(in Instruction i)
    {
        WriteX(in i, 0, Unpcklps(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 16).AsSingle()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoUnpckhps(in Instruction i)
    {
        WriteX(in i, 0, Unpckhps(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 16).AsSingle()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoMovlhps(in Instruction i)
    {
        WriteX(in i, 0, Movlhps(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 16).AsSingle()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoMovhlps(in Instruction i)
    {
        WriteX(in i, 0, Movhlps(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 16).AsSingle()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoAddss(in Instruction i)
    {
        WriteX(in i, 0, Addss(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 4).AsSingle()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoSubss(in Instruction i)
    {
        WriteX(in i, 0, Subss(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 4).AsSingle()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoMulss(in Instruction i)
    {
        WriteX(in i, 0, Mulss(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 4).AsSingle()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoDivss(in Instruction i)
    {
        WriteX(in i, 0, Divss(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 4).AsSingle()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoMinss(in Instruction i)
    {
        WriteX(in i, 0, Minss(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 4).AsSingle()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoMaxss(in Instruction i)
    {
        WriteX(in i, 0, Maxss(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 4).AsSingle()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoSqrtss(in Instruction i)
    {
        WriteX(in i, 0, Sqrtss(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 4).AsSingle()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoRcpss(in Instruction i)
    {
        WriteX(in i, 0, Rcpss(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 4).AsSingle()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoRsqrtss(in Instruction i)
    {
        WriteX(in i, 0, Rsqrtss(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 4).AsSingle()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoAddpd(in Instruction i)
    {
        WriteX(in i, 0, Addpd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 16).AsDouble()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoSubpd(in Instruction i)
    {
        WriteX(in i, 0, Subpd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 16).AsDouble()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoMulpd(in Instruction i)
    {
        WriteX(in i, 0, Mulpd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 16).AsDouble()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoDivpd(in Instruction i)
    {
        WriteX(in i, 0, Divpd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 16).AsDouble()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoMinpd(in Instruction i)
    {
        WriteX(in i, 0, Minpd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 16).AsDouble()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoMaxpd(in Instruction i)
    {
        WriteX(in i, 0, Maxpd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 16).AsDouble()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoAndpd(in Instruction i)
    {
        WriteX(in i, 0, Andpd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 16).AsDouble()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoAndnpd(in Instruction i)
    {
        WriteX(in i, 0, Andnpd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 16).AsDouble()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoOrpd(in Instruction i)
    {
        WriteX(in i, 0, Orpd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 16).AsDouble()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoXorpd(in Instruction i)
    {
        WriteX(in i, 0, Xorpd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 16).AsDouble()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoUnpcklpd(in Instruction i)
    {
        WriteX(in i, 0, Unpcklpd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 16).AsDouble()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoUnpckhpd(in Instruction i)
    {
        WriteX(in i, 0, Unpckhpd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 16).AsDouble()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoAddsd(in Instruction i)
    {
        WriteX(in i, 0, Addsd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 8).AsDouble()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoSubsd(in Instruction i)
    {
        WriteX(in i, 0, Subsd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 8).AsDouble()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoMulsd(in Instruction i)
    {
        WriteX(in i, 0, Mulsd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 8).AsDouble()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoDivsd(in Instruction i)
    {
        WriteX(in i, 0, Divsd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 8).AsDouble()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoMinsd(in Instruction i)
    {
        WriteX(in i, 0, Minsd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 8).AsDouble()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoMaxsd(in Instruction i)
    {
        WriteX(in i, 0, Maxsd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 8).AsDouble()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoSqrtsd(in Instruction i)
    {
        WriteX(in i, 0, Sqrtsd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 8).AsDouble()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPand(in Instruction i)
    {
        WriteX(in i, 0, Pand(ReadX(in i, 0).AsUInt64(), ReadX(in i, 1, 16).AsUInt64()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPandn(in Instruction i)
    {
        WriteX(in i, 0, Pandn(ReadX(in i, 0).AsUInt64(), ReadX(in i, 1, 16).AsUInt64()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPor(in Instruction i)
    {
        WriteX(in i, 0, Por(ReadX(in i, 0).AsUInt64(), ReadX(in i, 1, 16).AsUInt64()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPxor(in Instruction i)
    {
        WriteX(in i, 0, Pxor(ReadX(in i, 0).AsUInt64(), ReadX(in i, 1, 16).AsUInt64()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPunpcklbw(in Instruction i)
    {
        WriteX(in i, 0, Punpckl(ReadX(in i, 0).AsByte(), ReadX(in i, 1, 16).AsByte()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPunpckhbw(in Instruction i)
    {
        WriteX(in i, 0, Punpckh(ReadX(in i, 0).AsByte(), ReadX(in i, 1, 16).AsByte()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPaddw(in Instruction i)
    {
        WriteX(in i, 0, Padd(ReadX(in i, 0).AsUInt16(), ReadX(in i, 1, 16).AsUInt16()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPsubw(in Instruction i)
    {
        WriteX(in i, 0, Psub(ReadX(in i, 0).AsUInt16(), ReadX(in i, 1, 16).AsUInt16()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPunpcklwd(in Instruction i)
    {
        WriteX(in i, 0, Punpckl(ReadX(in i, 0).AsUInt16(), ReadX(in i, 1, 16).AsUInt16()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPunpckhwd(in Instruction i)
    {
        WriteX(in i, 0, Punpckh(ReadX(in i, 0).AsUInt16(), ReadX(in i, 1, 16).AsUInt16()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPaddd(in Instruction i)
    {
        WriteX(in i, 0, Padd(ReadX(in i, 0).AsUInt32(), ReadX(in i, 1, 16).AsUInt32()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPsubd(in Instruction i)
    {
        WriteX(in i, 0, Psub(ReadX(in i, 0).AsUInt32(), ReadX(in i, 1, 16).AsUInt32()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPunpckldq(in Instruction i)
    {
        WriteX(in i, 0, Punpckl(ReadX(in i, 0).AsUInt32(), ReadX(in i, 1, 16).AsUInt32()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPunpckhdq(in Instruction i)
    {
        WriteX(in i, 0, Punpckh(ReadX(in i, 0).AsUInt32(), ReadX(in i, 1, 16).AsUInt32()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPaddq(in Instruction i)
    {
        WriteX(in i, 0, Padd(ReadX(in i, 0).AsUInt64(), ReadX(in i, 1, 16).AsUInt64()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPsubq(in Instruction i)
    {
        WriteX(in i, 0, Psub(ReadX(in i, 0).AsUInt64(), ReadX(in i, 1, 16).AsUInt64()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPunpcklqdq(in Instruction i)
    {
        WriteX(in i, 0, Punpckl(ReadX(in i, 0).AsUInt64(), ReadX(in i, 1, 16).AsUInt64()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPunpckhqdq(in Instruction i)
    {
        WriteX(in i, 0, Punpckh(ReadX(in i, 0).AsUInt64(), ReadX(in i, 1, 16).AsUInt64()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPcmpgtb(in Instruction i)
    {
        WriteX(in i, 0, Pcmpgt(ReadX(in i, 0).AsSByte(), ReadX(in i, 1, 16).AsSByte()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPcmpeqw(in Instruction i)
    {
        WriteX(in i, 0, Pcmpeq(ReadX(in i, 0).AsUInt16(), ReadX(in i, 1, 16).AsUInt16()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPcmpgtw(in Instruction i)
    {
        WriteX(in i, 0, Pcmpgt(ReadX(in i, 0).AsInt16(), ReadX(in i, 1, 16).AsInt16()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPcmpeqd(in Instruction i)
    {
        WriteX(in i, 0, Pcmpeq(ReadX(in i, 0).AsUInt32(), ReadX(in i, 1, 16).AsUInt32()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPcmpgtd(in Instruction i)
    {
        WriteX(in i, 0, Pcmpgt(ReadX(in i, 0).AsInt32(), ReadX(in i, 1, 16).AsInt32()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPmaxud(in Instruction i)
    {
        WriteX(in i, 0, Pmax(ReadX(in i, 0).AsUInt32(), ReadX(in i, 1, 16).AsUInt32()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPminud(in Instruction i)
    {
        WriteX(in i, 0, Pmin(ReadX(in i, 0).AsUInt32(), ReadX(in i, 1, 16).AsUInt32()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPmullw(in Instruction i)
    {
        WriteX(in i, 0, Pmullw(ReadX(in i, 0).AsInt16(), ReadX(in i, 1, 16).AsInt16()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPmuludq(in Instruction i)
    {
        WriteX(in i, 0, Pmuludq(ReadX(in i, 0).AsUInt64(), ReadX(in i, 1, 16).AsUInt64()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPaddsb(in Instruction i)
    {
        WriteX(in i, 0, Paddsb(ReadX(in i, 0).AsSByte(), ReadX(in i, 1, 16).AsSByte()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPaddsw(in Instruction i)
    {
        WriteX(in i, 0, Paddsw(ReadX(in i, 0).AsInt16(), ReadX(in i, 1, 16).AsInt16()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPsubsb(in Instruction i)
    {
        WriteX(in i, 0, Psubsb(ReadX(in i, 0).AsSByte(), ReadX(in i, 1, 16).AsSByte()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPsubsw(in Instruction i)
    {
        WriteX(in i, 0, Psubsw(ReadX(in i, 0).AsInt16(), ReadX(in i, 1, 16).AsInt16()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPaddusb(in Instruction i)
    {
        WriteX(in i, 0, Paddusb(ReadX(in i, 0).AsByte(), ReadX(in i, 1, 16).AsByte()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPaddusw(in Instruction i)
    {
        WriteX(in i, 0, Paddusw(ReadX(in i, 0).AsUInt16(), ReadX(in i, 1, 16).AsUInt16()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPsubusb(in Instruction i)
    {
        WriteX(in i, 0, Psubusb(ReadX(in i, 0).AsByte(), ReadX(in i, 1, 16).AsByte()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPsubusw(in Instruction i)
    {
        WriteX(in i, 0, Psubusw(ReadX(in i, 0).AsUInt16(), ReadX(in i, 1, 16).AsUInt16()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPacksswb(in Instruction i)
    {
        WriteX(in i, 0, Packsswb(ReadX(in i, 0).AsInt16(), ReadX(in i, 1, 16).AsInt16()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPackuswb(in Instruction i)
    {
        WriteX(in i, 0, Packuswb(ReadX(in i, 0).AsInt16(), ReadX(in i, 1, 16).AsInt16()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPackssdw(in Instruction i)
    {
        WriteX(in i, 0, Packssdw(ReadX(in i, 0).AsInt32(), ReadX(in i, 1, 16).AsInt32()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPavgw(in Instruction i)
    {
        WriteX(in i, 0, Pavgw(ReadX(in i, 0).AsUInt16(), ReadX(in i, 1, 16).AsUInt16()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPmulhw(in Instruction i)
    {
        WriteX(in i, 0, Pmulhw(ReadX(in i, 0).AsInt16(), ReadX(in i, 1, 16).AsInt16()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPmulhuw(in Instruction i)
    {
        WriteX(in i, 0, Pmulhuw(ReadX(in i, 0).AsUInt16(), ReadX(in i, 1, 16).AsUInt16()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPmaddwd(in Instruction i)
    {
        WriteX(in i, 0, Pmaddwd(ReadX(in i, 0).AsInt16(), ReadX(in i, 1, 16).AsInt16()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCmpps(in Instruction i)
    {
        WriteX(in i, 0, Cmpps(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 16).AsSingle(), i.Immediate8).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCmpss(in Instruction i)
    {
        WriteX(in i, 0, Cmpss(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 4).AsSingle(), i.Immediate8).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCmppd(in Instruction i)
    {
        WriteX(in i, 0, Cmppd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 16).AsDouble(), i.Immediate8).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoShufps(in Instruction i)
    {
        WriteX(in i, 0, Shufps(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 16).AsSingle(), i.Immediate8).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoShufpd(in Instruction i)
    {
        WriteX(in i, 0, Shufpd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 16).AsDouble(), i.Immediate8).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCmpsd(in Instruction i)
    {
        if (i.Op0Kind == OpKind.Register) WriteX(in i, 0, Cmpsd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 8).AsDouble(), i.Immediate8).AsUInt64()); else Cmps<uint>(RepOf(in i));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCvtsd2si(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 4: Write<uint>(in i, 0, Cvtsd2si<uint>(ReadX(in i, 1, 8).AsDouble())); break;
            default: Write<ulong>(in i, 0, Cvtsd2si<ulong>(ReadX(in i, 1, 8).AsDouble())); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCvttsd2si(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 4: Write<uint>(in i, 0, Cvttsd2si<uint>(ReadX(in i, 1, 8).AsDouble())); break;
            default: Write<ulong>(in i, 0, Cvttsd2si<ulong>(ReadX(in i, 1, 8).AsDouble())); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCvtss2si(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 4: Write<uint>(in i, 0, Cvtss2si<uint>(ReadX(in i, 1, 4).AsSingle())); break;
            default: Write<ulong>(in i, 0, Cvtss2si<ulong>(ReadX(in i, 1, 4).AsSingle())); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCvttss2si(in Instruction i)
    {
        switch (OpSize(in i, 0))
        {
            case 4: Write<uint>(in i, 0, Cvttss2si<uint>(ReadX(in i, 1, 4).AsSingle())); break;
            default: Write<ulong>(in i, 0, Cvttss2si<ulong>(ReadX(in i, 1, 4).AsSingle())); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCvtss2sd(in Instruction i)
    {
        WriteX(in i, 0, Cvtss2sd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 4).AsSingle()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoCvtsd2ss(in Instruction i)
    {
        WriteX(in i, 0, Cvtsd2ss(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 8).AsDouble()).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPinsrw(in Instruction i)
    {
        WriteX(in i, 0, Pinsr(ReadX(in i, 0).AsUInt16(), (ushort)ReadU(in i, 1), i.Immediate8).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoPinsrb(in Instruction i)
    {
        WriteX(in i, 0, Pinsr(ReadX(in i, 0).AsByte(), (byte)ReadU(in i, 1), i.Immediate8).AsUInt64());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoFnstsw(in Instruction i)
    {
        if (i.Op0Kind == OpKind.Register) Regs.Ax = Fnstsw(); else Write<ushort>(in i, 0, Fnstsw());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void DoFstsw(in Instruction i)
    {
        if (i.Op0Kind == OpKind.Register) Regs.Ax = Fnstsw(); else Write<ushort>(in i, 0, Fnstsw());
    }

}
