// x86-64 only: function tables don't exist on 32-bit Windows. Compile with:
// C:\msys64\ucrt64\bin\gcc.exe FunctionTables.c -o FunctionTables64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: prints "All function table checks passed." and exits
// with code 0. Each failed check prints "FAIL <name>", and the exit code is the number
// of failures.
//
// Generates a function at run time, as a JIT compiler would: it sets up a frame, runs
// INT3 and returns. Its unwind data names a language handler, and is registered first
// with RtlAddFunctionTable, then through a callback with RtlInstallFunctionTableCallback.
// Each time, the breakpoint must reach the handler through that data, and
// RtlLookupFunctionEntry must find it.

#include <stddef.h> // size_t. A freestanding header, so it needs no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef int BOOL;
typedef unsigned char BYTE;
typedef unsigned long long ULONGLONG;

#define STD_OUTPUT_HANDLE ((DWORD)-11)
#define MEM_COMMIT 0x1000
#define MEM_RESERVE 0x2000
#define PAGE_EXECUTE_READWRITE 0x40
#define STATUS_BREAKPOINT 0x80000003
#define ExceptionContinueExecution 0

// Where things go in the generated code's buffer.
#define FUNCTION_AT 0x00
#define FUNCTION_END 0x0A
#define STUB_AT 0x40
#define UNWIND_INFO_AT 0x80

typedef struct {
    DWORD BeginAddress;
    DWORD EndAddress;
    DWORD UnwindData;
} RUNTIME_FUNCTION;

typedef struct {
    DWORD ExceptionCode;
} EXCEPTION_RECORD_HEAD;

// DISPATCHER_CONTEXT, up to the fields checked here.
typedef struct {
    ULONGLONG ControlPc;
    ULONGLONG ImageBase;
    RUNTIME_FUNCTION *FunctionEntry;
} DISPATCHER_CONTEXT_HEAD;

typedef RUNTIME_FUNCTION *(*GET_RUNTIME_FUNCTION_CALLBACK)(ULONGLONG ControlPc, void *Context);

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) void *__stdcall VirtualAlloc(void *lpAddress, size_t dwSize, DWORD flAllocationType, DWORD flProtect);
__declspec(dllimport) BYTE __stdcall RtlAddFunctionTable(RUNTIME_FUNCTION *FunctionTable, DWORD EntryCount, ULONGLONG BaseAddress);
__declspec(dllimport) BYTE __stdcall RtlDeleteFunctionTable(RUNTIME_FUNCTION *FunctionTable);
__declspec(dllimport) BYTE __stdcall RtlInstallFunctionTableCallback(ULONGLONG TableIdentifier, ULONGLONG BaseAddress, DWORD Length, GET_RUNTIME_FUNCTION_CALLBACK Callback,
    void *Context, const void *OutOfProcessCallbackDll);
__declspec(dllimport) RUNTIME_FUNCTION *__stdcall RtlLookupFunctionEntry(ULONGLONG ControlPc, ULONGLONG *ImageBase, void *HistoryTable);
__declspec(dllimport) __attribute__((noreturn)) void __stdcall ExitProcess(unsigned int uExitCode);

static HANDLE out;
static unsigned int failures;

static RUNTIME_FUNCTION function = { FUNCTION_AT, FUNCTION_END, UNWIND_INFO_AT };
static BYTE *code;

static int handlerCalls;
static DWORD handlerCode;
static ULONGLONG handlerImageBase;
static RUNTIME_FUNCTION *handlerEntry;

static int callbackCalls;
static ULONGLONG callbackPc;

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

// The generated function's language handler: records what it got, steps over the INT3
// in the CONTEXT and continues execution.
static int languageHandler(EXCEPTION_RECORD_HEAD *record, void *establisherFrame, BYTE *context, DISPATCHER_CONTEXT_HEAD *dispatcherContext) {
    (void)establisherFrame;

    handlerCalls++;
    handlerCode = record->ExceptionCode;
    handlerImageBase = dispatcherContext->ImageBase;
    handlerEntry = dispatcherContext->FunctionEntry;

    *(ULONGLONG *)(context + 0xF8) += 1; // Rip, past the one-byte INT3.
    return ExceptionContinueExecution;
}

static RUNTIME_FUNCTION *lookupCallback(ULONGLONG controlPc, void *context) {
    callbackCalls++;
    callbackPc = controlPc;
    return (RUNTIME_FUNCTION *)context;
}

static void generateCode(void) {
    static const BYTE instructions[] = {
        0x48, 0x83, 0xEC, 0x28, // sub rsp, 0x28
        0xCC,                   // int3
        0x48, 0x83, 0xC4, 0x28, // add rsp, 0x28
        0xC3,                   // ret
    };

    // UNWIND_INFO: version 1 with UNW_FLAG_EHANDLER, a 4-byte prolog, one unwind code
    // (at offset 4, UWOP_ALLOC_SMALL of 0x28), padding to an even count, then the
    // handler's RVA.
    static const BYTE unwindInfo[] = { 0x09, 0x04, 0x01, 0x00, 0x04, 0x42, 0x00, 0x00, STUB_AT, 0x00, 0x00, 0x00 };

    ULONGLONG handler = (ULONGLONG)(size_t)languageHandler;

    for (size_t i = 0; i < sizeof(instructions); i++)
        code[FUNCTION_AT + i] = instructions[i];

    for (size_t i = 0; i < sizeof(unwindInfo); i++)
        code[UNWIND_INFO_AT + i] = unwindInfo[i];

    // The handler's RVA is relative to the buffer, so a stub there jumps to it:
    // mov rax, languageHandler; jmp rax.
    code[STUB_AT] = 0x48;
    code[STUB_AT + 1] = 0xB8;

    for (int i = 0; i < 8; i++)
        code[STUB_AT + 2 + i] = (BYTE)(handler >> (8 * i));

    code[STUB_AT + 10] = 0xFF;
    code[STUB_AT + 11] = 0xE0;
}

static void callGeneratedFunction(void) {
    ((void (*)(void))(code + FUNCTION_AT))();
}

static void testFunctionTable(void) {
    ULONGLONG base = 0;

    check(RtlAddFunctionTable(&function, 1, (ULONGLONG)(size_t)code), "RtlAddFunctionTable");
    check(RtlLookupFunctionEntry((ULONGLONG)(size_t)code + 5, &base, 0) == &function && base == (ULONGLONG)(size_t)code, "RtlLookupFunctionEntry finds the entry");

    callGeneratedFunction();
    check(handlerCalls == 1 && handlerCode == STATUS_BREAKPOINT, "the breakpoint reaches the generated function's language handler");
    check(handlerImageBase == (ULONGLONG)(size_t)code && handlerEntry == &function, "the handler's DISPATCHER_CONTEXT names the table");

    check(RtlDeleteFunctionTable(&function), "RtlDeleteFunctionTable");
    check(RtlLookupFunctionEntry((ULONGLONG)(size_t)code + 5, &base, 0) == 0, "a deleted table is gone");
    check(!RtlDeleteFunctionTable(&function), "RtlDeleteFunctionTable twice");
    check(!RtlAddFunctionTable(&function, 0, (ULONGLONG)(size_t)code), "RtlAddFunctionTable of an empty table");
}

static void testCallbackTable(void) {
    ULONGLONG identifier = (ULONGLONG)(size_t)code | 3;
    ULONGLONG base = 0;

    check(!RtlInstallFunctionTableCallback((ULONGLONG)(size_t)code, (ULONGLONG)(size_t)code, 0x1000, lookupCallback, &function, 0),
          "a callback table's identifier needs its two low bits set");
    check(RtlInstallFunctionTableCallback(identifier, (ULONGLONG)(size_t)code, 0x1000, lookupCallback, &function, 0), "RtlInstallFunctionTableCallback");

    callGeneratedFunction();
    check(handlerCalls == 2 && handlerEntry == &function, "dispatching asks the callback and reaches the handler");
    check(callbackCalls >= 1 && callbackPc >= (ULONGLONG)(size_t)code && callbackPc < (ULONGLONG)(size_t)code + FUNCTION_END,
          "the callback gets an address in the generated function");

    callbackCalls = 0;
    check(RtlLookupFunctionEntry((ULONGLONG)(size_t)code + 6, &base, 0) == &function && base == (ULONGLONG)(size_t)code && callbackCalls == 1,
          "RtlLookupFunctionEntry asks the callback");

    check(RtlDeleteFunctionTable((RUNTIME_FUNCTION *)(size_t)identifier), "RtlDeleteFunctionTable of a callback table");
    check(RtlLookupFunctionEntry((ULONGLONG)(size_t)code + 6, &base, 0) == 0, "a deleted callback table is gone");
}

void mainCRTStartup(void) {
    out = GetStdHandle(STD_OUTPUT_HANDLE);
    code = (BYTE *)VirtualAlloc(0, 64 * 1024, MEM_RESERVE | MEM_COMMIT, PAGE_EXECUTE_READWRITE);

    if (code == 0) {
        print("FAIL VirtualAlloc for the generated code\r\n");
        ExitProcess(1);
    }

    generateCode();
    testFunctionTable();
    testCallbackTable();

    if (failures == 0)
        print("All function table checks passed.\r\n");

    ExitProcess(failures);
}
