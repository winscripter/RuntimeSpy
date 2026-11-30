// Compile with (i386, no CRT):
// gcc -m32 Heap.c -o Heap.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe Heap.c -o Heap64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: prints "All heap checks passed." and exits with code 0.
// Each failed check prints "FAIL <name>", and the exit code is the number of failures.
// The VM must have 8 MiB of RAM, so that a 1 GiB block fails.

#include <stddef.h> // size_t. A freestanding header, so it needs no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef long LONG;
typedef int BOOL;

#define STD_OUTPUT_HANDLE ((DWORD)-11)

#define HEAP_GENERATE_EXCEPTIONS 0x4
#define HEAP_ZERO_MEMORY 0x8
#define HEAP_REALLOC_IN_PLACE_ONLY 0x10

#define ERROR_INVALID_PARAMETER 87
#define STATUS_NO_MEMORY 0xC0000017
#define EXCEPTION_CONTINUE_EXECUTION (-1)
#define EXCEPTION_CONTINUE_SEARCH 0

// MEMORY_ALLOCATION_ALIGNMENT: 8 bytes on i386, 16 on AMD64.
#define ALIGNMENT (sizeof(void *) == 8 ? 16 : 8)

typedef struct {
    DWORD ExceptionCode;
} EXCEPTION_RECORD_HEAD;

typedef struct {
    EXCEPTION_RECORD_HEAD *ExceptionRecord;
    void *ContextRecord;
} EXCEPTION_POINTERS;

typedef LONG(__stdcall *VECTORED_HANDLER)(EXCEPTION_POINTERS *);

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) DWORD __stdcall GetLastError(void);
__declspec(dllimport) HANDLE __stdcall GetProcessHeap(void);
__declspec(dllimport) HANDLE __stdcall HeapCreate(DWORD flOptions, size_t dwInitialSize, size_t dwMaximumSize);
__declspec(dllimport) BOOL __stdcall HeapDestroy(HANDLE hHeap);
__declspec(dllimport) void *__stdcall HeapAlloc(HANDLE hHeap, DWORD dwFlags, size_t dwBytes);
__declspec(dllimport) BOOL __stdcall HeapFree(HANDLE hHeap, DWORD dwFlags, void *lpMem);
__declspec(dllimport) void *__stdcall HeapReAlloc(HANDLE hHeap, DWORD dwFlags, void *lpMem, size_t dwBytes);
__declspec(dllimport) size_t __stdcall HeapSize(HANDLE hHeap, DWORD dwFlags, const void *lpMem);
__declspec(dllimport) void *__stdcall AddVectoredExceptionHandler(DWORD First, VECTORED_HANDLER Handler);
__declspec(dllimport) DWORD __stdcall RemoveVectoredExceptionHandler(void *Handle);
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

static void fill(unsigned char *p, size_t n, unsigned char value) {
    for (size_t i = 0; i < n; i++)
        p[i] = value;
}

static int allEqual(const unsigned char *p, size_t n, unsigned char value) {
    for (size_t i = 0; i < n; i++) {
        if (p[i] != value)
            return 0;
    }
    return 1;
}

static int aligned(const void *p) {
    return ((size_t)p % ALIGNMENT) == 0;
}

static void testProcessHeap(void) {
    HANDLE heap = GetProcessHeap();
    unsigned char *block;

    check(heap != 0 && GetProcessHeap() == heap, "GetProcessHeap");

    block = HeapAlloc(heap, 0, 100);
    check(block != 0 && aligned(block), "HeapAlloc returns an aligned block");

    fill(block, 100, 0x5A);
    check(allEqual(block, 100, 0x5A), "a block can be written and read");
    check(HeapSize(heap, 0, block) == 100, "HeapSize");
    check(HeapFree(heap, 0, block), "HeapFree");

    check(HeapFree(heap, 0, 0), "HeapFree on NULL succeeds");
    check(!HeapFree(heap, 0, (void *)0x12345678) && GetLastError() == ERROR_INVALID_PARAMETER, "HeapFree on something that isn't a block");

    block = HeapAlloc(heap, 0, 0);
    check(block != 0 && HeapSize(heap, 0, block) == 0, "a zero-size block is valid");
    HeapFree(heap, 0, block);

    check(!HeapDestroy(heap), "the process heap can't be destroyed");
}

static void testZeroMemory(void) {
    HANDLE heap = HeapCreate(0, 0, 0);
    unsigned char *first;
    unsigned char *second;

    check(heap != 0 && heap != GetProcessHeap(), "HeapCreate");

    first = HeapAlloc(heap, 0, 256);
    fill(first, 256, 0xAA);
    HeapFree(heap, 0, first);

    second = HeapAlloc(heap, HEAP_ZERO_MEMORY, 256);
    check(second == first, "a freed block is reused");
    check(allEqual(second, 256, 0), "HEAP_ZERO_MEMORY zeroes a reused block");

    check(HeapDestroy(heap), "HeapDestroy");
}

static void testManyBlocks(void) {
    HANDLE heap = GetProcessHeap();
    static unsigned char *blocks[64];
    int intact = 1;
    int i;

    // Blocks of different sizes, each filled with its own number: none may overlap.
    for (i = 0; i < 64; i++) {
        blocks[i] = HeapAlloc(heap, 0, (size_t)(i * 24) + 1);
        fill(blocks[i], (size_t)(i * 24) + 1, (unsigned char)i);
    }

    for (i = 0; i < 64; i++)
        intact &= allEqual(blocks[i], (size_t)(i * 24) + 1, (unsigned char)i);

    check(intact, "64 blocks don't overlap");

    // Free every other block and reuse the space; the others must stay intact.
    for (i = 0; i < 64; i += 2)
        HeapFree(heap, 0, blocks[i]);

    for (i = 0; i < 64; i += 2) {
        blocks[i] = HeapAlloc(heap, 0, 40);
        fill(blocks[i], 40, 0xEE);
    }

    intact = 1;

    for (i = 1; i < 64; i += 2)
        intact &= allEqual(blocks[i], (size_t)(i * 24) + 1, (unsigned char)i);

    check(intact, "reusing freed space leaves other blocks intact");

    for (i = 0; i < 64; i++)
        HeapFree(heap, 0, blocks[i]);
}

static void testReAlloc(void) {
    HANDLE heap = HeapCreate(0, 0, 0);
    unsigned char *a = HeapAlloc(heap, 0, 32);
    unsigned char *b = HeapAlloc(heap, 0, 32);
    unsigned char *moved;
    int i;

    for (i = 0; i < 32; i++)
        a[i] = (unsigned char)(i + 1);

    check(HeapReAlloc(heap, HEAP_REALLOC_IN_PLACE_ONLY, a, 4096) == 0 && a[31] == 32, "HEAP_REALLOC_IN_PLACE_ONLY fails when the next block is in use");
    check(HeapReAlloc(heap, 0, a, 16) == a && HeapSize(heap, 0, a) == 16, "shrinking stays in place");

    HeapFree(heap, 0, b);
    check(HeapReAlloc(heap, HEAP_REALLOC_IN_PLACE_ONLY, a, 64) == a, "growing into free space stays in place");

    moved = HeapReAlloc(heap, HEAP_ZERO_MEMORY, a, 100000);
    check(moved != 0 && HeapSize(heap, 0, moved) == 100000, "HeapReAlloc grows a block");

    if (moved != 0) {
        int kept = 1;

        for (i = 0; i < 16; i++)
            kept &= moved[i] == (unsigned char)(i + 1);

        check(kept, "HeapReAlloc keeps the contents");
        check(allEqual(moved + 64, 100000 - 64, 0), "HEAP_ZERO_MEMORY zeroes the bytes added by HeapReAlloc");
    }

    check(HeapDestroy(heap), "HeapDestroy (with blocks left)");
}

static void testFixedSizeHeap(void) {
    HANDLE heap = HeapCreate(0, 0, 64 * 1024);

    check(heap != 0, "HeapCreate with a maximum size");
    check(HeapAlloc(heap, 0, 1024 * 1024) == 0, "a fixed-size heap doesn't grow");
    check(HeapAlloc(heap, 0, 1024) != 0, "a fixed-size heap allocates within its size");
    HeapDestroy(heap);
}

static void testLargeBlock(void) {
    HANDLE heap = GetProcessHeap();
    unsigned char *block = HeapAlloc(heap, 0, 2 * 1024 * 1024);

    check(block != 0 && aligned(block), "a 2 MiB block");

    if (block != 0) {
        block[0] = 1;
        block[2 * 1024 * 1024 - 1] = 2;
        check(block[0] == 1 && block[2 * 1024 * 1024 - 1] == 2 && HeapSize(heap, 0, block) == 2 * 1024 * 1024, "a large block is usable to its end");
        check(HeapFree(heap, 0, block), "HeapFree (large block)");
    }
}

static int noMemoryCalls;

static LONG __stdcall noMemoryHandler(EXCEPTION_POINTERS *pointers) {
    if (pointers->ExceptionRecord->ExceptionCode != STATUS_NO_MEMORY)
        return EXCEPTION_CONTINUE_SEARCH;

    noMemoryCalls++;
    return EXCEPTION_CONTINUE_EXECUTION;
}

static void testOutOfMemory(void) {
    HANDLE heap = GetProcessHeap();
    void *handler = AddVectoredExceptionHandler(1, noMemoryHandler);

    check(HeapAlloc(heap, 0, (size_t)1 << 30) == 0 && noMemoryCalls == 0, "a block bigger than the VM's memory fails quietly");
    check(HeapAlloc(heap, HEAP_GENERATE_EXCEPTIONS, (size_t)1 << 30) == 0 && noMemoryCalls == 1, "HEAP_GENERATE_EXCEPTIONS raises STATUS_NO_MEMORY");

    RemoveVectoredExceptionHandler(handler);
}

void mainCRTStartup(void) {
    out = GetStdHandle(STD_OUTPUT_HANDLE);

    testProcessHeap();
    testZeroMemory();
    testManyBlocks();
    testReAlloc();
    testFixedSizeHeap();
    testLargeBlock();
    testOutOfMemory();

    if (failures == 0)
        print("All heap checks passed.\r\n");

    ExitProcess(failures);
}
