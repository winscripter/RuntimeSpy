// Compile with (i386, no CRT):
// gcc -m32 Exceptions.c -o Exceptions.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe Exceptions.c -o Exceptions64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: prints "All exception checks passed." and exits with
// code 0. Each failed check prints "FAIL <name>", and the exit code is the number of
// failures. The frame-based (fs:[0]) checks, including RtlUnwind, only exist in the
// 32-bit build; Unwind.c tests unwinding on 64-bit.

#include <stddef.h> // size_t. A freestanding header, so it needs no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef long LONG;
typedef int BOOL;
typedef size_t ULONG_PTR;

#define STD_OUTPUT_HANDLE ((DWORD)-11)
#define MEM_COMMIT 0x1000
#define MEM_RESERVE 0x2000
#define PAGE_READONLY 0x02
#define PAGE_READWRITE 0x04

#define EXCEPTION_CONTINUE_EXECUTION (-1)
#define EXCEPTION_CONTINUE_SEARCH 0
#define STATUS_ACCESS_VIOLATION 0xC0000005
#define STATUS_BREAKPOINT 0x80000003

typedef struct _EXCEPTION_RECORD {
    DWORD ExceptionCode;
    DWORD ExceptionFlags;
    struct _EXCEPTION_RECORD *ExceptionRecord;
    void *ExceptionAddress;
    DWORD NumberParameters;
    ULONG_PTR ExceptionInformation[15];
} EXCEPTION_RECORD;

typedef struct {
    EXCEPTION_RECORD *ExceptionRecord;
    void *ContextRecord;
} EXCEPTION_POINTERS;

// The instruction pointer inside CONTEXT: Eip on i386, Rip on AMD64.
#ifdef _WIN64
#define CONTEXT_IP(context) (*(unsigned long long *)((char *)(context) + 0xF8))
#else
#define CONTEXT_IP(context) (*(unsigned long *)((char *)(context) + 0xB8))
#endif

typedef LONG(__stdcall *VECTORED_HANDLER)(EXCEPTION_POINTERS *);

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) void *__stdcall VirtualAlloc(void *lpAddress, size_t dwSize, DWORD flAllocationType, DWORD flProtect);
__declspec(dllimport) BOOL __stdcall VirtualProtect(void *lpAddress, size_t dwSize, DWORD flNewProtect, DWORD *lpflOldProtect);
__declspec(dllimport) void *__stdcall AddVectoredExceptionHandler(DWORD First, VECTORED_HANDLER Handler);
__declspec(dllimport) DWORD __stdcall RemoveVectoredExceptionHandler(void *Handle);
__declspec(dllimport) void __stdcall RaiseException(DWORD dwExceptionCode, DWORD dwExceptionFlags, DWORD nNumberOfArguments, const ULONG_PTR *lpArguments);
__declspec(dllimport) VECTORED_HANDLER __stdcall SetUnhandledExceptionFilter(VECTORED_HANDLER lpTopLevelExceptionFilter);
__declspec(dllimport) void __stdcall RtlUnwind(void *TargetFrame, void *TargetIp, EXCEPTION_RECORD *ExceptionRecord, void *ReturnValue);
__declspec(dllimport) __attribute__((noreturn)) void __stdcall ExitProcess(unsigned int uExitCode);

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

// --- A vectored handler fixes the cause of an access violation, and the write is retried.

static volatile char *readOnlyPage;
static int fixCalls;

static LONG __stdcall fixHandler(EXCEPTION_POINTERS *pointers) {
    EXCEPTION_RECORD *record = pointers->ExceptionRecord;
    DWORD old;

    if (record->ExceptionCode == STATUS_ACCESS_VIOLATION && record->NumberParameters == 2 &&
        record->ExceptionInformation[0] == 1 && record->ExceptionInformation[1] == (ULONG_PTR)(readOnlyPage + 0x20)) {
        fixCalls++;
        VirtualProtect((void *)readOnlyPage, 4096, PAGE_READWRITE, &old);
        return EXCEPTION_CONTINUE_EXECUTION;
    }

    return EXCEPTION_CONTINUE_SEARCH;
}

static void testFixAndRetry(void) {
    void *handle;

    readOnlyPage = VirtualAlloc(0, 4096, MEM_RESERVE | MEM_COMMIT, PAGE_READONLY);
    handle = AddVectoredExceptionHandler(1, fixHandler);
    check(handle != 0, "AddVectoredExceptionHandler");

    readOnlyPage[0x20] = 7; // Faults once; the handler makes the page writable.

    check(fixCalls == 1 && readOnlyPage[0x20] == 7, "a vectored handler fixes an access violation and the write is retried");
    check(RemoveVectoredExceptionHandler(handle) != 0, "RemoveVectoredExceptionHandler");
    check(RemoveVectoredExceptionHandler(handle) == 0, "RemoveVectoredExceptionHandler twice");
}

// --- RaiseException passes its code, flags and parameters, and returns when continued.

static DWORD raisedCode;
static DWORD raisedFlags;
static DWORD raisedCount;
static ULONG_PTR raisedFirst;
static ULONG_PTR raisedSecond;

static LONG __stdcall raiseHandler(EXCEPTION_POINTERS *pointers) {
    EXCEPTION_RECORD *record = pointers->ExceptionRecord;

    if (record->ExceptionCode != 0xE0001234)
        return EXCEPTION_CONTINUE_SEARCH;

    raisedCode = record->ExceptionCode;
    raisedFlags = record->ExceptionFlags;
    raisedCount = record->NumberParameters;
    raisedFirst = record->ExceptionInformation[0];
    raisedSecond = record->ExceptionInformation[1];
    return EXCEPTION_CONTINUE_EXECUTION;
}

static void testRaiseException(void) {
    ULONG_PTR arguments[2];
    void *handle = AddVectoredExceptionHandler(1, raiseHandler);

    arguments[0] = 0x11;
    arguments[1] = 0x22;
    RaiseException(0xE0001234, 0, 2, arguments);

    check(raisedCode == 0xE0001234 && raisedFlags == 0, "RaiseException code and flags");
    check(raisedCount == 2 && raisedFirst == 0x11 && raisedSecond == 0x22, "RaiseException parameters");
    RemoveVectoredExceptionHandler(handle);
}

// --- Handlers run in registration order, and CONTINUE_SEARCH moves on to the next one.

static int sequence;

static LONG __stdcall searchingHandler(EXCEPTION_POINTERS *pointers) {
    if (pointers->ExceptionRecord->ExceptionCode != 0xE0000001)
        return EXCEPTION_CONTINUE_SEARCH;

    sequence = (sequence * 10) + 1;
    return EXCEPTION_CONTINUE_SEARCH;
}

static LONG __stdcall handlingHandler(EXCEPTION_POINTERS *pointers) {
    if (pointers->ExceptionRecord->ExceptionCode != 0xE0000001)
        return EXCEPTION_CONTINUE_SEARCH;

    sequence = (sequence * 10) + 2;
    return EXCEPTION_CONTINUE_EXECUTION;
}

static void testHandlerOrder(void) {
    // handlingHandler goes last; searchingHandler is put in front of it.
    void *last = AddVectoredExceptionHandler(0, handlingHandler);
    void *first = AddVectoredExceptionHandler(1, searchingHandler);

    sequence = 0;
    RaiseException(0xE0000001, 0, 0, 0);
    check(sequence == 12, "vectored handlers run in order, and CONTINUE_SEARCH moves on");

    RemoveVectoredExceptionHandler(first);
    RemoveVectoredExceptionHandler(last);
}

// --- An exception raised inside a handler is dispatched as a nested exception.

static int outerCalls;
static int innerCalls;

static LONG __stdcall outerHandler(EXCEPTION_POINTERS *pointers) {
    if (pointers->ExceptionRecord->ExceptionCode != 0xE0000A00)
        return EXCEPTION_CONTINUE_SEARCH;

    outerCalls++;
    RaiseException(0xE0000B00, 0, 0, 0);
    return EXCEPTION_CONTINUE_EXECUTION;
}

static LONG __stdcall innerHandler(EXCEPTION_POINTERS *pointers) {
    if (pointers->ExceptionRecord->ExceptionCode != 0xE0000B00)
        return EXCEPTION_CONTINUE_SEARCH;

    innerCalls++;
    return EXCEPTION_CONTINUE_EXECUTION;
}

static void testNestedException(void) {
    void *outer = AddVectoredExceptionHandler(0, outerHandler);
    void *inner = AddVectoredExceptionHandler(0, innerHandler);

    RaiseException(0xE0000A00, 0, 0, 0);
    check(outerCalls == 1 && innerCalls == 1, "an exception raised inside a handler is dispatched and continued");

    RemoveVectoredExceptionHandler(outer);
    RemoveVectoredExceptionHandler(inner);
}

// --- INT3 raises STATUS_BREAKPOINT at its own address; the handler steps over it.

static int breakpointCalls;
static void *breakpointAddress;

static LONG __stdcall breakpointHandler(EXCEPTION_POINTERS *pointers) {
    if (pointers->ExceptionRecord->ExceptionCode != STATUS_BREAKPOINT)
        return EXCEPTION_CONTINUE_SEARCH;

    breakpointCalls++;
    breakpointAddress = pointers->ExceptionRecord->ExceptionAddress;
    CONTEXT_IP(pointers->ContextRecord) += 1; // INT3 is one byte long.
    return EXCEPTION_CONTINUE_EXECUTION;
}

static void testBreakpoint(void) {
    void *handle = AddVectoredExceptionHandler(1, breakpointHandler);

    __asm__ volatile("int3");

    check(breakpointCalls == 1, "INT3 raises STATUS_BREAKPOINT and the handler steps over it");
    check(breakpointAddress != 0 && *(unsigned char *)breakpointAddress == 0xCC, "the breakpoint's address is the INT3 itself");
    RemoveVectoredExceptionHandler(handle);
}

#ifndef _WIN64
// --- 32-bit only: a frame-based handler registered at fs:[0], called after vectored handlers.

typedef struct REGISTRATION {
    struct REGISTRATION *Next;
    void *Handler;
} REGISTRATION;

static int frameCalls;
static void *frameSeen;

static int __cdecl frameHandler(EXCEPTION_RECORD *record, void *frame, void *context, void *dispatcherContext) {
    (void)context;
    (void)dispatcherContext;

    if (record->ExceptionCode != 0xE0000F00)
        return 1; // ExceptionContinueSearch

    frameCalls++;
    frameSeen = frame;
    sequence = (sequence * 10) + 2;
    return 0; // ExceptionContinueExecution
}

static LONG __stdcall spyHandler(EXCEPTION_POINTERS *pointers) {
    if (pointers->ExceptionRecord->ExceptionCode == 0xE0000F00)
        sequence = (sequence * 10) + 1;

    return EXCEPTION_CONTINUE_SEARCH;
}

static void testFrameChain(void) {
    REGISTRATION registration;
    void *spy = AddVectoredExceptionHandler(1, spyHandler);

    registration.Handler = (void *)frameHandler;

    // Link the record into the chain: registration.Next = fs:[0]; fs:[0] = &registration.
    __asm__ volatile(
        "movl %%fs:0, %%eax\n\t"
        "movl %%eax, (%0)\n\t"
        "movl %0, %%fs:0"
        :
        : "r"(&registration)
        : "eax", "memory");

    sequence = 0;
    RaiseException(0xE0000F00, 0, 0, 0);

    // Unlink it again: fs:[0] = registration.Next.
    __asm__ volatile("movl %0, %%fs:0" : : "r"(registration.Next) : "memory");

    check(frameCalls == 1 && frameSeen == &registration, "a frame-based handler at fs:[0] handles an exception");
    check(sequence == 12, "vectored handlers run before frame-based handlers");
    RemoveVectoredExceptionHandler(spy);
}

// --- 32-bit only: RtlUnwind calls the handlers of the records before the target with
// EXCEPTION_UNWINDING, unlinks them, and returns to its caller with EAX set.

static void linkFrame(REGISTRATION *registration) {
    __asm__ volatile(
        "movl %%fs:0, %%eax\n\t"
        "movl %%eax, (%0)\n\t"
        "movl %0, %%fs:0"
        :
        : "r"(registration)
        : "eax", "memory");
}

static void unlinkFrame(REGISTRATION *registration) {
    __asm__ volatile("movl %0, %%fs:0" : : "r"(registration->Next) : "memory");
}

static int innerUnwinds;
static DWORD innerUnwindFlags;
static int outerAfterUnwind;
static void *headAfterUnwind;
static unsigned long unwindEax;

static int __cdecl innerFrameHandler(EXCEPTION_RECORD *record, void *frame, void *context, void *dispatcherContext) {
    (void)frame;
    (void)context;
    (void)dispatcherContext;

    if ((record->ExceptionFlags & 0x2) != 0) { // EXCEPTION_UNWINDING
        innerUnwinds++;
        innerUnwindFlags = record->ExceptionFlags;
    }

    return 1; // ExceptionContinueSearch
}

static int __cdecl outerFrameHandler(EXCEPTION_RECORD *record, void *frame, void *context, void *dispatcherContext) {
    unsigned long eax;

    (void)context;
    (void)dispatcherContext;

    if (record->ExceptionCode != 0xE0000C00 || (record->ExceptionFlags & 0x2) != 0)
        return 1; // ExceptionContinueSearch

    RtlUnwind(frame, 0, record, (void *)0x77);

    // RtlUnwind is void, but it returns with EAX set to the return value.
    __asm__ volatile("" : "=a"(eax));
    unwindEax = eax;

    outerAfterUnwind = 1;
    __asm__ volatile("movl %%fs:0, %0" : "=r"(headAfterUnwind));
    return 0; // ExceptionContinueExecution
}

// The inner record lives in this deeper frame, below the outer one, as on a real stack.
static void __attribute__((noinline)) raiseWithInnerFrame(void) {
    REGISTRATION inner;

    inner.Handler = (void *)innerFrameHandler;
    linkFrame(&inner);
    RaiseException(0xE0000C00, 0, 0, 0);

    // The unwind has already unlinked the inner record.
}

static void testFrameUnwind(void) {
    REGISTRATION outer;

    outer.Handler = (void *)outerFrameHandler;
    linkFrame(&outer);
    raiseWithInnerFrame();
    unlinkFrame(&outer);

    check(innerUnwinds == 1 && (innerUnwindFlags & 0x2) != 0, "RtlUnwind calls the inner record's handler with EXCEPTION_UNWINDING");
    check(headAfterUnwind == &outer, "RtlUnwind unlinks the records before the target");
    check(outerAfterUnwind == 1 && unwindEax == 0x77, "RtlUnwind returns to its caller with EAX set to the return value");
}
#endif

// --- The unhandled exception filter sees exceptions nothing else handles.

static int filterCalls;

static LONG __stdcall unhandledFilter(EXCEPTION_POINTERS *pointers) {
    if (pointers->ExceptionRecord->ExceptionCode != 0xE0000FFF)
        return EXCEPTION_CONTINUE_SEARCH;

    filterCalls++;
    return EXCEPTION_CONTINUE_EXECUTION;
}

static void testUnhandledFilter(void) {
    check(SetUnhandledExceptionFilter(unhandledFilter) == 0, "SetUnhandledExceptionFilter returns the previous filter (none)");

    RaiseException(0xE0000FFF, 0, 0, 0);
    check(filterCalls == 1, "the unhandled exception filter continues an exception nothing handled");

    check(SetUnhandledExceptionFilter(0) == unhandledFilter, "SetUnhandledExceptionFilter returns the previous filter");
}

void mainCRTStartup(void) {
    out = GetStdHandle(STD_OUTPUT_HANDLE);

    testFixAndRetry();
    testRaiseException();
    testHandlerOrder();
    testNestedException();
    testBreakpoint();
#ifndef _WIN64
    testFrameChain();
    testFrameUnwind();
#endif
    testUnhandledFilter();

    if (failures == 0)
        print("All exception checks passed.\r\n");

    ExitProcess(failures);
}
