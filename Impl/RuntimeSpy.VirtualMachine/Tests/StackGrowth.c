// Compile with (i386, no CRT):
// gcc -m32 StackGrowth.c -o StackGrowth.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe StackGrowth.c -o StackGrowth64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: prints "All stack growth checks passed." and exits with
// code 0. Each failed check prints "FAIL <name>", and the exit code is the number of
// failures.
//
// Checks that the stack is reserved but only its top is committed, with a guard page
// below that it grows over (TEB.StackLimit following), and PAGE_GUARD on pages of the
// program's own: a one-shot STATUS_GUARD_PAGE_VIOLATION.

#include <stddef.h> // size_t. A freestanding header, so it needs no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef long LONG;
typedef int BOOL;

#define STD_OUTPUT_HANDLE ((DWORD)-11)
#define MEM_COMMIT 0x1000
#define MEM_RESERVE 0x2000
#define PAGE_NOACCESS 0x01
#define PAGE_READWRITE 0x04
#define PAGE_GUARD 0x100
#define STATUS_GUARD_PAGE_VIOLATION 0x80000001
#define EXCEPTION_CONTINUE_EXECUTION (-1)
#define EXCEPTION_CONTINUE_SEARCH 0
#define ERROR_INVALID_PARAMETER 87

#ifdef _WIN64
#define TEB_STACK_BASE 0x08
#define TEB_STACK_LIMIT 0x10
#define TEB_DEALLOCATION_STACK 0x1478
#else
#define TEB_STACK_BASE 0x04
#define TEB_STACK_LIMIT 0x08
#define TEB_DEALLOCATION_STACK 0xE0C
#endif

typedef struct {
    void *BaseAddress;
    void *AllocationBase;
    DWORD AllocationProtect;
#ifdef _WIN64
    DWORD PartitionId;
#endif
    size_t RegionSize;
    DWORD State;
    DWORD Protect;
    DWORD Type;
} MEMORY_BASIC_INFORMATION;

typedef struct {
    DWORD ExceptionCode;
    DWORD ExceptionFlags;
    void *ExceptionRecord;
    void *ExceptionAddress;
    DWORD NumberParameters;
    size_t ExceptionInformation[15];
} EXCEPTION_RECORD;

typedef struct {
    EXCEPTION_RECORD *ExceptionRecord;
    void *ContextRecord;
} EXCEPTION_POINTERS;

typedef LONG(__stdcall *VECTORED_HANDLER)(EXCEPTION_POINTERS *);

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) DWORD __stdcall GetLastError(void);
__declspec(dllimport) void __stdcall SetLastError(DWORD dwErrCode);
__declspec(dllimport) void *__stdcall VirtualAlloc(void *lpAddress, size_t dwSize, DWORD flAllocationType, DWORD flProtect);
__declspec(dllimport) BOOL __stdcall VirtualProtect(void *lpAddress, size_t dwSize, DWORD flNewProtect, DWORD *lpflOldProtect);
__declspec(dllimport) size_t __stdcall VirtualQuery(const void *lpAddress, MEMORY_BASIC_INFORMATION *lpBuffer, size_t dwLength);
__declspec(dllimport) void *__stdcall AddVectoredExceptionHandler(DWORD First, VECTORED_HANDLER Handler);
__declspec(dllimport) DWORD __stdcall RemoveVectoredExceptionHandler(void *Handle);
__declspec(dllimport) void __stdcall RaiseException(DWORD dwExceptionCode, DWORD dwExceptionFlags, DWORD nNumberOfArguments, const size_t *lpArguments);
__declspec(dllimport) __attribute__((noreturn)) void __stdcall ExitProcess(unsigned int uExitCode);

static HANDLE out;
static unsigned int failures;

static int guardFaults;
static size_t guardAccess;
static size_t guardAddress;
static int raisedCaught;
static size_t deepestLimit;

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

static size_t readTeb(size_t offset) {
    size_t value;
#ifdef _WIN64
    __asm__ volatile("movq %%gs:(%1), %0" : "=r"(value) : "r"(offset));
#else
    __asm__ volatile("movl %%fs:(%1), %0" : "=r"(value) : "r"(offset));
#endif
    return value;
}

static MEMORY_BASIC_INFORMATION query(size_t address) {
    MEMORY_BASIC_INFORMATION info;
    VirtualQuery((void *)address, &info, sizeof(info));
    return info;
}

static LONG __stdcall handler(EXCEPTION_POINTERS *pointers) {
    EXCEPTION_RECORD *record = pointers->ExceptionRecord;

    if (record->ExceptionCode == STATUS_GUARD_PAGE_VIOLATION) {
        // The guard is gone now, so continuing retries the access, which succeeds.
        guardFaults++;
        guardAccess = record->ExceptionInformation[0];
        guardAddress = record->ExceptionInformation[1];
        return EXCEPTION_CONTINUE_EXECUTION;
    }

    if (record->ExceptionCode == 0xE0000001) {
        raisedCaught++;
        return EXCEPTION_CONTINUE_EXECUTION;
    }

    return EXCEPTION_CONTINUE_SEARCH;
}

// About 1 KiB of stack per level, touched every time, so the stack grows a page at a
// time over its guard page.
static int recurse(int depth) {
    volatile char buffer[1024];

    buffer[0] = (char)depth;

    if (depth == 0) {
        deepestLimit = readTeb(TEB_STACK_LIMIT);

        // Dispatching writes its structures below the stack pointer, which grows the
        // stack further if it reaches the guard page.
        RaiseException(0xE0000001, 0, 0, 0);
        return 0;
    }

    return recurse(depth - 1) + buffer[0];
}

static void testStackGrowth(void) {
    size_t base = readTeb(TEB_STACK_BASE);
    size_t limit = readTeb(TEB_STACK_LIMIT);
    size_t bottom = readTeb(TEB_DEALLOCATION_STACK);
    MEMORY_BASIC_INFORMATION guard = query(limit - 1);
    MEMORY_BASIC_INFORMATION reserved = query(limit - 4096 - 1);

    check(bottom < limit && limit < base, "DeallocationStack < StackLimit < StackBase");
    check(base - bottom >= 1024 * 1024, "the whole stack is reserved");
    check(base - limit < 256 * 1024, "only the stack's top is committed");
    check(guard.State == MEM_COMMIT && guard.Protect == (PAGE_READWRITE | PAGE_GUARD), "a guard page is below the committed stack");
    check(reserved.State == MEM_RESERVE, "below the guard page, the stack is only reserved");

    recurse(400);

    check(deepestLimit <= limit - 400 * 1024 && deepestLimit > bottom, "the stack grew over its guard page");
    check(readTeb(TEB_STACK_LIMIT) <= deepestLimit, "a grown stack stays grown");
    check(query(readTeb(TEB_STACK_LIMIT) - 1).Protect == (PAGE_READWRITE | PAGE_GUARD), "the guard page moved down");
    check(raisedCaught == 1, "an exception deep in the stack is dispatched");
}

static void testGuardPages(void) {
    volatile char *page = (volatile char *)VirtualAlloc(0, 4096, MEM_RESERVE | MEM_COMMIT, PAGE_READWRITE | PAGE_GUARD);
    DWORD old = 0;
    DWORD written;
    char value;

    check(page != 0 && query((size_t)page).Protect == (PAGE_READWRITE | PAGE_GUARD), "VirtualAlloc with PAGE_GUARD");

    if (page == 0)
        return;

    // An API reading the page fails, and the guard stays.
    check(!WriteFile(out, (const void *)page, 1, &written, 0) && query((size_t)page).Protect == (PAGE_READWRITE | PAGE_GUARD),
          "an API can't read a guard page");

    value = page[0];
    check(guardFaults == 1 && guardAccess == 0 && guardAddress == (size_t)page && value == 0, "reading a guard page raises STATUS_GUARD_PAGE_VIOLATION once");

    value = page[1];
    check(guardFaults == 1 && query((size_t)page).Protect == PAGE_READWRITE, "the guard is gone after it fired");

    check(VirtualProtect((void *)page, 4096, PAGE_READWRITE | PAGE_GUARD, &old) && old == PAGE_READWRITE, "VirtualProtect with PAGE_GUARD");

    page[2] = 7;
    check(guardFaults == 2 && guardAccess == 1 && page[2] == 7, "writing a guard page raises STATUS_GUARD_PAGE_VIOLATION, then works");

    SetLastError(0);
    check(VirtualAlloc(0, 4096, MEM_RESERVE | MEM_COMMIT, PAGE_NOACCESS | PAGE_GUARD) == 0 && GetLastError() == ERROR_INVALID_PARAMETER,
          "PAGE_GUARD with PAGE_NOACCESS");
}

void mainCRTStartup(void) {
    void *vectored;

    out = GetStdHandle(STD_OUTPUT_HANDLE);
    vectored = AddVectoredExceptionHandler(1, handler);

    testStackGrowth();
    testGuardPages();

    RemoveVectoredExceptionHandler(vectored);

    if (failures == 0)
        print("All stack growth checks passed.\r\n");

    ExitProcess(failures);
}
