// x86-64 only: table-based unwinding doesn't exist on 32-bit Windows.
// Compile with (no CRT, no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe Unwind.c -o Unwind64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: prints "All unwind checks passed." and exits with code
// 0. Each failed check prints "FAIL <name>", and the exit code is the number of failures.

#ifndef _WIN64
#error Unwind.c tests x64 table-based unwinding; build it with a 64-bit compiler.
#endif

#include <stddef.h> // size_t. A freestanding header, so it needs no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef unsigned long long DWORD64;
typedef int BOOL;
typedef size_t ULONG_PTR;

#define STD_OUTPUT_HANDLE ((DWORD)-11)
#define MEM_COMMIT 0x1000
#define MEM_RESERVE 0x2000
#define PAGE_READONLY 0x02
#define PAGE_READWRITE 0x04
#define STATUS_ACCESS_VIOLATION 0xC0000005

typedef struct {
    DWORD BeginAddress;
    DWORD EndAddress;
    DWORD UnwindData;
} RUNTIME_FUNCTION;

typedef struct _EXCEPTION_RECORD {
    DWORD ExceptionCode;
    DWORD ExceptionFlags;
    struct _EXCEPTION_RECORD *ExceptionRecord;
    void *ExceptionAddress;
    DWORD NumberParameters;
    ULONG_PTR ExceptionInformation[15];
} EXCEPTION_RECORD;

typedef struct {
    DWORD64 ControlPc;
    DWORD64 ImageBase;
    RUNTIME_FUNCTION *FunctionEntry;
    DWORD64 EstablisherFrame;
    DWORD64 TargetIp;
    void *ContextRecord;
    void *LanguageHandler;
    void *HandlerData;
    void *HistoryTable;
    DWORD ScopeIndex;
    DWORD Fill0;
} DISPATCHER_CONTEXT;

typedef struct {
    void *FloatingContext[16];
    DWORD64 *IntegerContext[16];
} KNONVOLATILE_CONTEXT_POINTERS;

// CONTEXT (AMD64) is 0x4D0 bytes and 16-byte aligned. Only a few fields are needed.
#define CONTEXT_SIZE 0x4D0
#define CONTEXT_RBX(context) (*(DWORD64 *)((char *)(context) + 0x90))
#define CONTEXT_RSP(context) (*(DWORD64 *)((char *)(context) + 0x98))
#define CONTEXT_RIP(context) (*(DWORD64 *)((char *)(context) + 0xF8))

// The linker places this at the image's base address.
extern char __ImageBase;

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) void *__stdcall VirtualAlloc(void *lpAddress, size_t dwSize, DWORD flAllocationType, DWORD flProtect);
__declspec(dllimport) BOOL __stdcall VirtualProtect(void *lpAddress, size_t dwSize, DWORD flNewProtect, DWORD *lpflOldProtect);
__declspec(dllimport) void __stdcall RtlCaptureContext(void *ContextRecord);
__declspec(dllimport) void *__stdcall RtlPcToFileHeader(void *PcValue, void **BaseOfImage);
__declspec(dllimport) RUNTIME_FUNCTION *__stdcall RtlLookupFunctionEntry(DWORD64 ControlPc, DWORD64 *ImageBase, void *HistoryTable);
__declspec(dllimport) void *__stdcall RtlVirtualUnwind(DWORD HandlerType, DWORD64 ImageBase, DWORD64 ControlPc, RUNTIME_FUNCTION *FunctionEntry,
                                                       void *ContextRecord, void **HandlerData, DWORD64 *EstablisherFrame, KNONVOLATILE_CONTEXT_POINTERS *ContextPointers);
__declspec(dllimport) void __stdcall RtlUnwindEx(void *TargetFrame, void *TargetIp, EXCEPTION_RECORD *ExceptionRecord, void *ReturnValue,
                                                  void *OriginalContext, void *HistoryTable);
__declspec(dllimport) __attribute__((noreturn)) void __stdcall ExitProcess(unsigned int uExitCode);

#define EXCEPTION_UNWINDING 0x2
#define EXCEPTION_TARGET_UNWIND 0x20

static HANDLE out;
static unsigned int failures;

static DWORD length(const char *s) {
    DWORD n = 0;
    while (s[n] != 0)
        n++;
    return n;
}

static void print(const char *s) {
    DWORD written;
    WriteFile(out, s, length(s), &written, 0);
}

static void check(int ok, const char *name) {
    if (!ok) {
        failures++;
        print("FAIL ");
        print(name);
        print("\r\n");
    }
}

// Start address of the function containing an instruction address, from its unwind data.
static DWORD64 functionStart(DWORD64 pc) {
    DWORD64 base = 0;
    RUNTIME_FUNCTION *entry = RtlLookupFunctionEntry(pc, &base, 0);
    return entry != 0 ? base + entry->BeginAddress : 0;
}

// --- RtlPcToFileHeader finds the image an address belongs to.

static void testPcToFileHeader(void) {
    void *base = (void *)1;

    check(RtlPcToFileHeader((void *)testPcToFileHeader, &base) == &__ImageBase && base == &__ImageBase, "RtlPcToFileHeader on code in the image");
    check(RtlPcToFileHeader((void *)0x12345, &base) == 0 && base == 0, "RtlPcToFileHeader outside any image");
}

// --- RtlCaptureContext describes the moment right after it returns.

static __attribute__((aligned(16))) unsigned char capturedContext[CONTEXT_SIZE];

static void testCaptureContext(void) {
    char local;
    DWORD64 rsp;

    RtlCaptureContext(capturedContext);
    rsp = CONTEXT_RSP(capturedContext);

    check(functionStart(CONTEXT_RIP(capturedContext)) == (DWORD64)testCaptureContext, "RtlCaptureContext's Rip is in its caller");
    check(rsp <= (DWORD64)&local && (DWORD64)&local - rsp < 4096, "RtlCaptureContext's Rsp is the caller's stack");
}

// --- RtlLookupFunctionEntry and RtlVirtualUnwind walk up the call stack.

static __attribute__((aligned(16))) unsigned char walkContext[CONTEXT_SIZE];
static DWORD64 walked[4];

static void __attribute__((noinline)) level3(void) {
    DWORD64 base;
    DWORD64 frame;
    void *data;
    int i;

    // Walk from here, while the callers' frames are still on the stack.
    RtlCaptureContext(walkContext);

    for (i = 0; i < 4; i++) {
        DWORD64 pc = CONTEXT_RIP(walkContext);
        RUNTIME_FUNCTION *entry = RtlLookupFunctionEntry(pc, &base, 0);

        if (entry == 0)
            break;

        walked[i] = base + entry->BeginAddress;
        RtlVirtualUnwind(0, base, pc, entry, walkContext, &data, &frame, 0);
    }
}

static void __attribute__((noinline)) level2(void) {
    level3();
}

static void __attribute__((noinline)) level1(void) {
    level2();
}

static void testStackWalk(void) {
    level1();

    check(walked[0] == (DWORD64)level3, "the walk starts in the function that captured the context");
    check(walked[1] == (DWORD64)level2 && walked[2] == (DWORD64)level1, "RtlVirtualUnwind steps from callee to caller");
    check(walked[3] == (DWORD64)testStackWalk, "the walk reaches the outermost caller");
}

// --- A frame's language handler (.seh_handler) gets exceptions raised in that frame.
//
// guarded(target) saves RBX, sets it to 0x1234 and writes 1 to *target. Its unwind
// data names languageHandler as its exception handler.

void guarded(volatile char *target);
int languageHandler(EXCEPTION_RECORD *record, void *establisherFrame, void *context, DISPATCHER_CONTEXT *dispatcherContext);
void testLanguageHandler(void);

__asm__(
    ".text\n"
    ".globl guarded\n"
    ".def guarded; .scl 2; .type 32; .endef\n"
    ".seh_proc guarded\n"
    "guarded:\n"
    "    pushq %rbx\n"
    "    .seh_pushreg %rbx\n"
    "    subq $32, %rsp\n"
    "    .seh_stackalloc 32\n"
    "    .seh_endprologue\n"
    "    .seh_handler languageHandler, @except\n"
    "    movq $0x1234, %rbx\n"
    "    movb $1, (%rcx)\n"
    "    addq $32, %rsp\n"
    "    popq %rbx\n"
    "    ret\n"
    "    .seh_endproc\n");

static volatile char *page;
static int languageCalls;
static int dispatcherContextOk;
static int registersOk;
static int unwindOk;
static __attribute__((aligned(16))) unsigned char unwoundContext[CONTEXT_SIZE];

int languageHandler(EXCEPTION_RECORD *record, void *establisherFrame, void *context, DISPATCHER_CONTEXT *dispatcherContext) {
    KNONVOLATILE_CONTEXT_POINTERS pointers;
    DWORD64 frame = 0;
    void *data;
    DWORD old;
    int i;

    if (record->ExceptionCode != STATUS_ACCESS_VIOLATION)
        return 1; // ExceptionContinueSearch

    languageCalls++;

    dispatcherContextOk = dispatcherContext->ImageBase == (DWORD64)&__ImageBase
        && dispatcherContext->ImageBase + dispatcherContext->FunctionEntry->BeginAddress == (DWORD64)guarded
        && dispatcherContext->EstablisherFrame == (DWORD64)establisherFrame
        && dispatcherContext->ContextRecord == context
        && dispatcherContext->LanguageHandler == (void *)languageHandler
        && dispatcherContext->ControlPc == (DWORD64)record->ExceptionAddress;

    // The CONTEXT is the faulting frame's: guarded had set RBX to 0x1234.
    registersOk = CONTEXT_RBX(context) == 0x1234;

    // Unwinding guarded restores the caller's RBX from where guarded pushed it.
    for (i = 0; i < CONTEXT_SIZE; i++)
        unwoundContext[i] = ((unsigned char *)context)[i];

    for (i = 0; i < 16; i++)
        pointers.IntegerContext[i] = 0;

    RtlVirtualUnwind(0, dispatcherContext->ImageBase, dispatcherContext->ControlPc, dispatcherContext->FunctionEntry,
                     unwoundContext, &data, &frame, &pointers);

    unwindOk = frame == (DWORD64)establisherFrame
        && pointers.IntegerContext[3] != 0
        && *pointers.IntegerContext[3] == CONTEXT_RBX(unwoundContext)
        && functionStart(CONTEXT_RIP(unwoundContext)) == (DWORD64)testLanguageHandler;

    // Fix the cause and retry the write.
    VirtualProtect((void *)page, 4096, PAGE_READWRITE, &old);
    return 0; // ExceptionContinueExecution
}

void testLanguageHandler(void) {
    page = VirtualAlloc(0, 4096, MEM_RESERVE | MEM_COMMIT, PAGE_READONLY);
    guarded(page);

    check(languageCalls == 1 && page[0] == 1, "a frame's language handler handles an exception and execution continues");
    check(dispatcherContextOk, "the language handler gets a correct DISPATCHER_CONTEXT");
    check(registersOk, "the language handler sees the faulting frame's registers");
    check(unwindOk, "RtlVirtualUnwind restores nonvolatile registers and reports where from");
}

// --- RtlUnwindEx: an exception handler unwinds to its own frame and resumes there.
//
// outerFunction(target) saves RBX, sets it to 0x5555 and calls middleFunction(target),
// which saves RBX, sets it to 0x6666 and writes to *target. middleFunction has an unwind
// handler (finallyHandler, like a __finally); outerFunction has an exception handler
// (exceptHandler, like an __except) that unwinds to outerFunction's frame and resumes at
// outerContinuation. outerContinuation returns 0x42 (from RtlUnwindEx's return value) if
// RBX is 0x5555 again, as unwinding middleFunction must restore it, and 0xBAD otherwise.
// outerFunction returns 0 if no exception happened.

long long outerFunction(volatile char *target);
void outerContinuation(void);
int exceptHandler(EXCEPTION_RECORD *record, void *establisherFrame, void *context, DISPATCHER_CONTEXT *dispatcherContext);
int finallyHandler(EXCEPTION_RECORD *record, void *establisherFrame, void *context, DISPATCHER_CONTEXT *dispatcherContext);

__asm__(
    ".text\n"
    ".globl outerFunction\n"
    ".def outerFunction; .scl 2; .type 32; .endef\n"
    ".seh_proc outerFunction\n"
    "outerFunction:\n"
    "    pushq %rbx\n"
    "    .seh_pushreg %rbx\n"
    "    subq $32, %rsp\n"
    "    .seh_stackalloc 32\n"
    "    .seh_endprologue\n"
    "    .seh_handler exceptHandler, @except\n"
    "    movq $0x5555, %rbx\n"
    "    call middleFunction\n"
    "    movl $0, %eax\n"
    "    jmp outerDone\n"
    ".globl outerContinuation\n"
    "outerContinuation:\n"
    "    cmpq $0x5555, %rbx\n"
    "    je outerDone\n"
    "    movl $0xBAD, %eax\n"
    "outerDone:\n"
    "    addq $32, %rsp\n"
    "    popq %rbx\n"
    "    ret\n"
    "    .seh_endproc\n"
    "\n"
    ".globl middleFunction\n"
    ".def middleFunction; .scl 2; .type 32; .endef\n"
    ".seh_proc middleFunction\n"
    "middleFunction:\n"
    "    pushq %rbx\n"
    "    .seh_pushreg %rbx\n"
    "    subq $32, %rsp\n"
    "    .seh_stackalloc 32\n"
    "    .seh_endprologue\n"
    "    .seh_handler finallyHandler, @unwind\n"
    "    movq $0x6666, %rbx\n"
    "    movb $1, (%rcx)\n"
    "    addq $32, %rsp\n"
    "    popq %rbx\n"
    "    ret\n"
    "    .seh_endproc\n");

static int exceptCalls;
static int finallyCalls;
static DWORD finallyFlags;
static DWORD64 finallyTargetIp;
static __attribute__((aligned(16))) unsigned char originalContext[CONTEXT_SIZE];

int exceptHandler(EXCEPTION_RECORD *record, void *establisherFrame, void *context, DISPATCHER_CONTEXT *dispatcherContext) {
    (void)context;
    (void)dispatcherContext;

    if ((record->ExceptionFlags & EXCEPTION_UNWINDING) != 0 || record->ExceptionCode != STATUS_ACCESS_VIOLATION)
        return 1; // ExceptionContinueSearch

    exceptCalls++;
    RtlUnwindEx(establisherFrame, (void *)outerContinuation, record, (void *)0x42, originalContext, 0);
    return 1; // Not reached: RtlUnwindEx resumes at outerContinuation.
}

int finallyHandler(EXCEPTION_RECORD *record, void *establisherFrame, void *context, DISPATCHER_CONTEXT *dispatcherContext) {
    (void)establisherFrame;
    (void)context;

    if ((record->ExceptionFlags & EXCEPTION_UNWINDING) != 0) {
        finallyCalls++;
        finallyFlags = record->ExceptionFlags;
        finallyTargetIp = dispatcherContext->TargetIp;
    }

    return 1; // ExceptionContinueSearch
}

static void testUnwindToTarget(void) {
    volatile char *target = VirtualAlloc(0, 4096, MEM_RESERVE | MEM_COMMIT, PAGE_READONLY);
    long long result = outerFunction(target);

    check(result != 0, "the write in middleFunction raises an exception");
    check(result != 0xBAD, "unwinding restores the target frame's nonvolatile registers");
    check(result == 0x42, "RtlUnwindEx resumes at the target address with the return value");
    check(exceptCalls == 1, "the exception handler runs once");
    check(finallyCalls == 1 && (finallyFlags & EXCEPTION_UNWINDING) != 0 && (finallyFlags & EXCEPTION_TARGET_UNWIND) == 0,
          "an intermediate frame's unwind handler runs with EXCEPTION_UNWINDING");
    check(finallyTargetIp == (DWORD64)outerContinuation, "unwind handlers see the target in DISPATCHER_CONTEXT.TargetIp");
    check(functionStart(CONTEXT_RIP(originalContext)) == (DWORD64)exceptHandler, "RtlUnwindEx captures its caller's context");
}

void mainCRTStartup(void) {
    out = GetStdHandle(STD_OUTPUT_HANDLE);

    testPcToFileHeader();
    testCaptureContext();
    testStackWalk();
    testLanguageHandler();
    testUnwindToTarget();

    if (failures == 0)
        print("All unwind checks passed.\r\n");

    ExitProcess(failures);
}
