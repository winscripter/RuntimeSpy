from pathlib import Path

out = Path(__file__).parent / "Generated"
out.mkdir(exist_ok=True)

NAMESPACE = "RuntimeSpy.VirtualMachine.X86"

HEADER = """\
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
"""


def write(name, usings, body):
    """Writes Generated/<name> with the license header, usings and file-scoped namespace."""
    lines = [HEADER]
    if usings:
        lines += [f"using {u};" for u in usings] + [""]
    lines += [f"namespace {NAMESPACE};", ""] + body
    # .editorconfig requires CRLF for *.cs, independent of the host OS.
    (out / name).write_text("\n".join(lines) + "\n", encoding="utf-8", newline="\r\n")


R64 = "rax rcx rdx rbx rsp rbp rsi rdi".split() + [f"r{i}" for i in range(8, 16)]
R32 = "eax ecx edx ebx esp ebp esi edi".split() + [f"r{i}d" for i in range(8, 16)]
R16 = "ax cx dx bx sp bp si di".split() + [f"r{i}w" for i in range(8, 16)]
R8 = "al cl dl bl spl bpl sil dil".split() + [f"r{i}b" for i in range(8, 16)]
R8H = "ah ch dh bh".split()

L = [
    "[InlineArray(16)]",
    "public struct GprFile { private ulong _e; }",
    "",
    "public partial struct Registers",
    "{",
    "    private GprFile gpr;",
    "    public ulong this[int index] { readonly get => gpr[index]; set => gpr[index] = value; }",
]
for i, n in enumerate(R64):
    L.append(f"    public ulong {n.capitalize()} {{ readonly get => gpr[{i}]; set => gpr[{i}] = value; }}")
for i, n in enumerate(R32):
    L.append(f"    public uint {n.capitalize()} {{ readonly get => (uint)gpr[{i}]; set => gpr[{i}] = value; }}")
for i, n in enumerate(R16):
    L.append(f"    public ushort {n.capitalize()} {{ readonly get => (ushort)gpr[{i}]; set => gpr[{i}] = (gpr[{i}] & ~0xFFFFUL) | value; }}")
for i, n in enumerate(R8):
    L.append(f"    public byte {n.capitalize()} {{ readonly get => (byte)gpr[{i}]; set => gpr[{i}] = (gpr[{i}] & ~0xFFUL) | value; }}")
for i, n in enumerate(R8H):
    L.append(f"    public byte {n.capitalize()} {{ readonly get => (byte)(gpr[{i}] >> 8); set => gpr[{i}] = (gpr[{i}] & ~0xFF00UL) | ((ulong)value << 8); }}")
L.append("}")
write("Registers.g.cs", ["System.Runtime.CompilerServices"], L)

BITS = dict(CF=0, PF=2, AF=4, ZF=6, SF=7, TF=8, IF=9, DF=10, OF=11, NT=14, RF=16, VM=17, AC=18, VIF=19, VIP=20, ID=21)
USER = ["CF", "PF", "AF", "ZF", "SF", "TF", "DF", "OF", "NT", "AC", "ID"]
CONDS = [
    ("O", "OF"), ("NO", "!OF"), ("B", "CF"), ("AE", "!CF"),
    ("E", "ZF"), ("NE", "!ZF"), ("BE", "CF || ZF"), ("A", "!CF && !ZF"),
    ("S", "SF"), ("NS", "!SF"), ("P", "PF"), ("NP", "!PF"),
    ("L", "SF != OF"), ("GE", "SF == OF"), ("LE", "ZF || SF != OF"), ("G", "!ZF && SF == OF"),
]

L = ["public enum Condition : byte", "{", "    " + ", ".join(c for c, _ in CONDS), "}", "",
     "public partial struct RFlags", "{", "    public ulong Value;",
     "    public RFlags(ulong value) => Value = value | 2;",
     f"    public const ulong UserMask = 0x{sum(1 << BITS[n] for n in USER):X}UL;"]
for n, b in BITS.items():
    m = f"0x{1 << b:X}UL"
    L.append(f"    public bool {n} {{ readonly get => (Value & {m}) != 0; set => Value = value ? Value | {m} : Value & ~{m}; }}")
for c, e in CONDS:
    L.append(f"    public readonly bool {c} => {e};")
L.append("    public readonly bool Test(Condition cc) => cc switch")
L.append("    {")
for c, _ in CONDS:
    L.append(f"        Condition.{c} => {c},")
L.append("        _ => false,")
L.append("    };")
L.append("}")
write("RFlags.g.cs", [], L)

L = ["public partial class Cpu", "{"]
for c, _ in CONDS:
    n = c.lower()
    L.append(f"    public void J{n}(ulong target) {{ if (Flags.{c}) Bus.Ip = target; }}")
    L.append(f"    public byte Set{n}() => Flags.{c} ? (byte)1 : (byte)0;")
    L.append(f"    public T Cmov{n}<T>(T dest, T src) where T : unmanaged => Flags.{c} ? src : dest;")
L.append("}")
write("Cpu.Conditions.g.cs", [], L)

SZ = {1: "byte", 2: "ushort", 4: "uint", 8: "ulong"}
cases = {}


def add(m, *stmts):
    assert m not in cases, m
    cases[m] = list(stmts)


def sized(body, sizes=(1, 2, 4, 8), n=0):
    out = [f"switch (OpSize(in i, {n}))", "{"]
    for z in sizes[:-1]:
        out.append(f"    case {z}: {body.replace('@T', SZ[z])} break;")
    out.append(f"    default: {body.replace('@T', SZ[sizes[-1]])} break;")
    out.append("}")
    return out


def w(m, *a, **k):
    add(m, *sized(*a, **k))


for m in "Add Adc Sub Sbb And Or Xor".split():
    w(m, f"Write<@T>(in i, 0, {m}(Read<@T>(in i, 0), Read<@T>(in i, 1)));")
for m in ("Cmp", "Test"):
    w(m, f"{m}(Read<@T>(in i, 0), Read<@T>(in i, 1));")
for m in "Inc Dec Neg Not".split():
    w(m, f"Write<@T>(in i, 0, {m}(Read<@T>(in i, 0)));")
for m in "Shl Shr Sar Rol Ror Rcl Rcr".split():
    w(m, f"Write<@T>(in i, 0, {m}(Read<@T>(in i, 0), (int)ReadU(in i, 1)));")
for k, m in enumerate(["Bt", "Bts", "Btr", "Btc"]):
    w(m, f"BitTest<@T>(in i, {k});", sizes=(2, 4, 8))
for m in ("Bsf", "Bsr"):
    w(m, f"Write<@T>(in i, 0, {m}(Read<@T>(in i, 1), Read<@T>(in i, 0)));", sizes=(2, 4, 8))
for m in ("Popcnt", "Tzcnt"):
    w(m, f"Write<@T>(in i, 0, {m}(Read<@T>(in i, 1)));", sizes=(2, 4, 8))
for m in ("Blsi", "Blsmsk", "Blsr"):
    w(m, f"Write<@T>(in i, 0, {m}(Read<@T>(in i, 1)));", sizes=(4, 8))
for m in ("Andn", "Bextr"):
    w(m, f"Write<@T>(in i, 0, {m}(Read<@T>(in i, 1), Read<@T>(in i, 2)));", sizes=(4, 8))
w("Bswap", "Write<@T>(in i, 0, Bswap(Read<@T>(in i, 0)));", sizes=(4, 8))
w("Xadd", "{ var (d, s) = Xadd(Read<@T>(in i, 0), Read<@T>(in i, 1)); Write<@T>(in i, 1, s); Write<@T>(in i, 0, d); }")
w("Cmpxchg", "{ var (d, a) = Cmpxchg(Regs.Get<@T>(0), Read<@T>(in i, 0), Read<@T>(in i, 1)); Write<@T>(in i, 0, d); if (!Flags.ZF) Regs.Set(0, a); }")
w("Xchg", "{ var a = Read<@T>(in i, 0); var b = Read<@T>(in i, 1); Write<@T>(in i, 0, b); Write<@T>(in i, 1, a); }")
w("Mov", "Write<@T>(in i, 0, Read<@T>(in i, 1));")
add("Movzx", "WriteU(in i, 0, ReadU(in i, 1));")
add("Movsx", "WriteU(in i, 0, SignExtend(ReadU(in i, 1), OpSize(in i, 1)));")
add("Movsxd", "WriteU(in i, 0, SignExtend(ReadU(in i, 1), OpSize(in i, 1)));")
add("Lea", "WriteU(in i, 0, GetEffectiveAddress(in i));")
w("Mul", "MulOp<@T>(in i);")
w("Imul", "ImulOp<@T>(in i);")
w("Div", "DivOp<@T>(in i, false);")
w("Idiv", "DivOp<@T>(in i, true);")
for m in "Cbw Cwde Cdqe Cwd Cdq Cqo".split():
    add(m, f"{m}();")

for c, _ in CONDS:
    n = c.lower()
    # NearBranchTarget works for 16-, 32- and 64-bit code alike.
    add(f"J{n}", f"J{n}(i.NearBranchTarget);")
    add(f"Set{n}", f"Write<byte>(in i, 0, Set{n}());")
    w(f"Cmov{n}", f"Write<@T>(in i, 0, Cmov{n}(Read<@T>(in i, 0), Read<@T>(in i, 1)));", sizes=(2, 4, 8))

add("Jmp", "Jmp(BranchTarget(in i));")
add("Call", "Call(BranchTarget(in i));")
add("Ret", "Ret(i.OpCount > 0 ? i.Immediate16 : (ushort)0);")
add("Retf", "Retf(i.OpCount > 0 ? i.Immediate16 : (ushort)0);")
add("Jrcxz", "Jrcxz(i.NearBranchTarget);")
for m in ("Loop", "Loope", "Loopne"):
    add(m, f"{m}(i.NearBranchTarget);")
add("Leave", "Leave();")
add("Enter", "Enter(i.Immediate16, i.Immediate8_2nd);")
add("Push", "PushOp(in i);")
add("Pop", "PopOp(in i);")
add("Pushfq", "Pushfq();")
add("Popfq", "Popfq();")

for m in "Nop Pause Wait Sfence Hlt Int3 Ud0 Ud1 Ud2 Cpuid Rdtsc Xgetbv Sahf Lahf Cld Std Sti Cli Stc Clc Cmc".split():
    add(m, f"{m}();")
for m in ("Lfence", "Mfence"):
    add(m, "Nop();")
# CET (shadow stacks, indirect branch tracking) isn't enabled, and CPUID doesn't report
# it, so its hint-space instructions are NOPs, as on a processor without it: RDSSP
# leaves its destination as it was (programs zero it first, and see 0 as "no shadow
# stack"), and ENDBR marks branch targets that nothing checks.
for m in ("Rdsspd", "Rdsspq", "Endbr32", "Endbr64"):
    add(m, "Nop();")
for m in "Prefetchw Prefetcht0 Prefetcht1 Prefetcht2 Prefetchnta".split():
    add(m, "Prefetch();")
add("Int", "Int(i.Immediate8);")
add("INVALID", "Ud2();")

w("In", "Write<@T>(in i, 0, In<@T>(Port(in i, 1)));", sizes=(1, 2, 4))
w("Out", "Out<@T>(Port(in i, 0), Read<@T>(in i, 1));", sizes=(1, 2, 4), n=1)

for pre, ms in {"Movs": "bwq", "Stos": "bwdq", "Lods": "bwdq", "Scas": "bwdq", "Cmps": "bwq", "Ins": "bwd", "Outs": "bwd"}.items():
    for ch in ms:
        t = {"b": "byte", "w": "ushort", "d": "uint", "q": "ulong"}[ch]
        add(f"{pre}{ch}", f"{pre}<{t}>(RepOf(in i));")
add("Movsd", "if (i.Op0Kind == OpKind.MemoryESRDI) Movs<uint>(RepOf(in i)); else MovsX(in i, 8);")


def vt(t):
    return f".As{t}()"


def sse_bin(m, meth, t, b):
    add(m, f"WriteX(in i, 0, {meth}(ReadX(in i, 0){vt(t)}, ReadX(in i, 1, {b}){vt(t)}).AsUInt64());")


def sse_un(m, meth, t, b):
    add(m, f"WriteX(in i, 0, {meth}(ReadX(in i, 1, {b}){vt(t)}).AsUInt64());")


def sse_imm(m, meth, t, b):
    add(m, f"WriteX(in i, 0, {meth}(ReadX(in i, 0){vt(t)}, ReadX(in i, 1, {b}){vt(t)}, i.Immediate8).AsUInt64());")


for m in "Addps Subps Mulps Divps Minps Maxps Andps Andnps Orps Xorps Unpcklps Unpckhps Movlhps Movhlps".split():
    sse_bin(m, m, "Single", 16)
for m in "Addss Subss Mulss Divss Minss Maxss Sqrtss Rcpss Rsqrtss".split():
    sse_bin(m, m, "Single", 4)
for m in "Addpd Subpd Mulpd Divpd Minpd Maxpd Andpd Andnpd Orpd Xorpd Unpcklpd Unpckhpd".split():
    sse_bin(m, m, "Double", 16)
for m in "Addsd Subsd Mulsd Divsd Minsd Maxsd Sqrtsd".split():
    sse_bin(m, m, "Double", 8)
for m in "Pand Pandn Por Pxor".split():
    sse_bin(m, m, "UInt64", 16)
TY = {"b": "Byte", "w": "UInt16", "d": "UInt32", "q": "UInt64"}
STY = {"b": "SByte", "w": "Int16", "d": "Int32", "q": "Int64"}
for ch in "bwdq":
    sse_bin(f"Padd{ch}", "Padd", TY[ch], 16)
    sse_bin(f"Psub{ch}", "Psub", TY[ch], 16)
    sse_bin(f"Punpckl{ {'b':'bw','w':'wd','d':'dq','q':'qdq'}[ch] }", "Punpckl", TY[ch], 16)
    sse_bin(f"Punpckh{ {'b':'bw','w':'wd','d':'dq','q':'qdq'}[ch] }", "Punpckh", TY[ch], 16)
for ch in "bwd":
    sse_bin(f"Pcmpeq{ch}", "Pcmpeq", TY[ch], 16)
    sse_bin(f"Pcmpgt{ch}", "Pcmpgt", STY[ch], 16)
for pre, meth in (("Pmax", "Pmax"), ("Pmin", "Pmin")):
    sse_bin(f"{pre}ub", meth, "Byte", 16)
    sse_bin(f"{pre}sw", meth, "Int16", 16)
    sse_bin(f"{pre}ud", meth, "UInt32", 16)
    sse_bin(f"{pre}sd", meth, "Int32", 16)
sse_bin("Pmullw", "Pmullw", "Int16", 16)
sse_bin("Pmuludq", "Pmuludq", "UInt64", 16)
# SSE2's saturating, packing, averaging and multiply-high instructions.
for m, t in (("Paddsb", "SByte"), ("Paddsw", "Int16"), ("Psubsb", "SByte"), ("Psubsw", "Int16"),
             ("Paddusb", "Byte"), ("Paddusw", "UInt16"), ("Psubusb", "Byte"), ("Psubusw", "UInt16"),
             ("Packsswb", "Int16"), ("Packuswb", "Int16"), ("Packssdw", "Int32"),
             ("Pavgb", "Byte"), ("Pavgw", "UInt16"), ("Pmulhw", "Int16"), ("Pmulhuw", "UInt16"),
             ("Pmaddwd", "Int16"), ("Psadbw", "Byte")):
    sse_bin(m, m, t, 16)

for m, t, b in (("Sqrtps", "Single", 16), ("Rcpps", "Single", 16), ("Rsqrtps", "Single", 16), ("Sqrtpd", "Double", 16),
                ("Cvtps2pd", "Single", 8), ("Cvtpd2ps", "Double", 16), ("Cvtdq2ps", "Int32", 16), ("Cvtdq2pd", "Int32", 8),
                ("Cvtps2dq", "Single", 16), ("Cvttps2dq", "Single", 16), ("Cvtpd2dq", "Double", 16), ("Cvttpd2dq", "Double", 16)):
    sse_un(m, m, t, b)

for m, t, b in (("Cmpps", "Single", 16), ("Cmpss", "Single", 4), ("Cmppd", "Double", 16),
                ("Shufps", "Single", 16), ("Shufpd", "Double", 16)):
    sse_imm(m, m, t, b)
add("Cmpsd", f"if (i.Op0Kind == OpKind.Register) WriteX(in i, 0, Cmpsd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 8).AsDouble(), i.Immediate8).AsUInt64()); else Cmps<uint>(RepOf(in i));")

add("Pshufd", "WriteX(in i, 0, Pshufd(ReadX(in i, 1).AsUInt32(), i.Immediate8).AsUInt64());")
add("Pshuflw", "WriteX(in i, 0, Pshuflw(ReadX(in i, 1).AsUInt16(), i.Immediate8).AsUInt64());")
add("Pshufhw", "WriteX(in i, 0, Pshufhw(ReadX(in i, 1).AsUInt16(), i.Immediate8).AsUInt64());")
for m, t in (("Psllw", "UInt16"), ("Pslld", "UInt32"), ("Psllq", "UInt64"), ("Psrlw", "UInt16"), ("Psrld", "UInt32"),
             ("Psrlq", "UInt64"), ("Psraw", "Int16"), ("Psrad", "Int32")):
    add(m, f"WriteX(in i, 0, {m}(ReadX(in i, 0){vt(t)}, ShiftCount(in i)).AsUInt64());")
for m in ("Pslldq", "Psrldq"):
    add(m, f"WriteX(in i, 0, {m}(ReadX(in i, 0).AsByte(), i.Immediate8).AsUInt64());")

for m in "Movaps Movups Movapd Movupd Movdqa Movdqu".split():
    add(m, "WriteX(in i, 0, ReadX(in i, 1));")
add("Movss", "MovsX(in i, 4);")
add("Movd", "MovdMovq(in i, 4);")
add("Movq", "MovdMovq(in i, 8);")
add("Cvtsi2sd", "CvtSi2F(in i, true);")
add("Cvtsi2ss", "CvtSi2F(in i, false);")
w("Cvtsd2si", "Write<@T>(in i, 0, Cvtsd2si<@T>(ReadX(in i, 1, 8).AsDouble()));", sizes=(4, 8))
w("Cvttsd2si", "Write<@T>(in i, 0, Cvttsd2si<@T>(ReadX(in i, 1, 8).AsDouble()));", sizes=(4, 8))
w("Cvtss2si", "Write<@T>(in i, 0, Cvtss2si<@T>(ReadX(in i, 1, 4).AsSingle()));", sizes=(4, 8))
w("Cvttss2si", "Write<@T>(in i, 0, Cvttss2si<@T>(ReadX(in i, 1, 4).AsSingle()));", sizes=(4, 8))
add("Cvtss2sd", "WriteX(in i, 0, Cvtss2sd(ReadX(in i, 0).AsDouble(), ReadX(in i, 1, 4).AsSingle()).AsUInt64());")
add("Cvtsd2ss", "WriteX(in i, 0, Cvtsd2ss(ReadX(in i, 0).AsSingle(), ReadX(in i, 1, 8).AsDouble()).AsUInt64());")
for m, meth, t, b in (("Comiss", "Comiss", "Single", 4), ("Ucomiss", "Ucomiss", "Single", 4),
                      ("Comisd", "Comisd", "Double", 8), ("Ucomisd", "Ucomisd", "Double", 8)):
    add(m, f"{meth}(ReadX(in i, 0){vt(t)}, ReadX(in i, 1, {b}){vt(t)});")
add("Movmskps", "WriteU(in i, 0, Movmskps(ReadX(in i, 1).AsSingle()));")
add("Movmskpd", "WriteU(in i, 0, Movmskpd(ReadX(in i, 1).AsDouble()));")
add("Pmovmskb", "WriteU(in i, 0, Pmovmskb(ReadX(in i, 1).AsByte()));")
add("Pextrw", "WriteU(in i, 0, Pextr(ReadX(in i, 1).AsUInt16(), i.Immediate8));")
add("Pinsrw", "WriteX(in i, 0, Pinsr(ReadX(in i, 0).AsUInt16(), (ushort)ReadU(in i, 1), i.Immediate8).AsUInt64());")
add("Pinsrb", "WriteX(in i, 0, Pinsr(ReadX(in i, 0).AsByte(), (byte)ReadU(in i, 1), i.Immediate8).AsUInt64());")
add("Ldmxcsr", "Ldmxcsr(Read<uint>(in i, 0));")
add("Stmxcsr", "Write<uint>(in i, 0, Stmxcsr());")

for base, op in (("Fadd", "Add"), ("Fsub", "Sub"), ("Fsubr", "Subr"), ("Fmul", "Mul"), ("Fdiv", "Div"), ("Fdivr", "Divr")):
    add(base, f"FpuArith(in i, FpuOp.{op});")
    add(base + "p", f"Fopp(FpuOp.{op}, StIdx(i.Op0Register));")
    add("Fi" + base[1:], f"FpuArith(in i, FpuOp.{op});")
add("Fld", "FpuLoad(in i);")
add("Fild", "FpuPush(ReadFpuMem(in i));")
add("Fst", "FpuStore(in i, false);")
add("Fstp", "FpuStore(in i, true);")
add("Fist", "FpuIntStore(in i, 0);")
add("Fistp", "FpuIntStore(in i, 1);")
add("Fisttp", "FpuIntStore(in i, 2);")
for m in ("Fcom", "Fucom", "Ficom"):
    add(m, "Fcom(FpuSrc(in i));")
for m in ("Fcomp", "Fucomp", "Ficomp"):
    add(m, "Fcomp(FpuSrc(in i));")
for m in ("Fcompp", "Fucompp"):
    add(m, "Fcompp();")
for m in ("Fcomi", "Fucomi"):
    add(m, "Fcomi(FpuReg(in i));")
for m in ("Fcomip", "Fucomip"):
    add(m, "Fcomip(FpuReg(in i));")
add("Fxch", "Fxch(FpuReg(in i));")
add("Ffree", "Ffree(StIdx(i.Op0Register));")
for m in "b e be u nb ne nbe nu".split():
    add(f"Fcmov{m}", f"Fcmov{m}(FpuReg(in i));")
for m in "Fldz Fld1 Fldpi Fldl2e Fldl2t Fldlg2 Fldln2 Fchs Fabs Fsqrt Frndint Fscale Fxtract Fprem Fprem1 Fsin Fcos Fsincos Fptan Fpatan F2xm1 Fyl2x Fyl2xp1 Fxam Ftst Fdecstp Fincstp Fnop".split():
    add(m, f"{m}();")
add("Fninit", "Fninit();")
add("Finit", "Fninit();")
add("Fnclex", "Fnclex();")
add("Fclex", "Fnclex();")
add("Fldcw", "Fldcw(Read<ushort>(in i, 0));")
for m in ("Fnstcw", "Fstcw"):
    add(m, "Write<ushort>(in i, 0, Fnstcw());")
for m in ("Fnstsw", "Fstsw"):
    add(m, "if (i.Op0Kind == OpKind.Register) Regs.Ax = Fnstsw(); else Write<ushort>(in i, 0, Fnstsw());")
for m in ("Fxsave", "Fxsave64"):
    add(m, "Fxsave(Addr(in i));")
for m in ("Fxrstor", "Fxrstor64"):
    add(m, "Fxrstor(Addr(in i));")

L = ["public partial class Cpu", "{", "    void Execute(in Instruction i)", "    {", "        switch (i.Mnemonic)", "        {"]
H = []
for m, stmts in cases.items():
    L.append(f"            case Mnemonic.{m}:")
    if len(stmts) == 1 and len(stmts[0]) < 90:
        L.append(f"                {stmts[0]}")
    else:
        L.append(f"                Do{m}(in i);")
        H.append(f"    [MethodImpl(MethodImplOptions.NoInlining)]")
        H.append(f"    void Do{m}(in Instruction i)")
        H.append("    {")
        H += [f"        {x}" for x in stmts]
        H.append("    }")
        H.append("")
    L.append("                break;")
L += ["            default:", "                throw new NotSupportedException(i.Mnemonic.ToString());", "        }", "    }", ""] + H + ["}"]
write("Cpu.Dispatch.g.cs", ["System.Runtime.CompilerServices", "System.Runtime.Intrinsics", "Iced.Intel"], L)
print(len(cases), "mnemonics")
