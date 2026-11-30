// Compile with (i386, no CRT):
// gcc -m32 ThreadLocal.c -o ThreadLocal.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe ThreadLocal.c -o ThreadLocal64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: prints "All thread-local storage checks passed." and
// exits with code 0. Each failed check prints "FAIL <name>", and the exit code is the
// number of failures.
//
// Checks dynamic TLS (TlsAlloc and friends, including the slots in the TEB), FLS
// (FlsAlloc and friends, including callbacks), and static TLS: this exe's own TLS
// directory and callbacks, and those of TlsDll.dll, which it loads at run time. The
// VM's disk must hold TlsDll.dll next to the exe.
//
// GCC's __thread uses emulated TLS on Windows, which the loader never sees, so the TLS
// directory is declared by hand: ld points the image's TLS directory at a symbol named
// _tls_used, as it does for the mingw-w64 CRT.

#include <stddef.h> // size_t and wchar_t. Freestanding headers, so they need no CRT.

typedef void *HANDLE;
typedef HANDLE HMODULE;
typedef unsigned long DWORD;
typedef int BOOL;
typedef wchar_t WCHAR;

#define STD_OUTPUT_HANDLE ((DWORD)-11)
#define DLL_PROCESS_DETACH 0
#define DLL_PROCESS_ATTACH 1
#define OUT_OF_INDEXES 0xFFFFFFFF
#define ERROR_INVALID_PARAMETER 87
#define ERROR_NO_MORE_ITEMS 259

// TEB fields, for checking that values are where Windows keeps them.
#ifdef _WIN64
#define TEB_THREAD_LOCAL_STORAGE_POINTER 0x58
#define TEB_TLS_SLOTS 0x1480
#define TEB_TLS_EXPANSION_SLOTS 0x1780
#else
#define TEB_THREAD_LOCAL_STORAGE_POINTER 0x2C
#define TEB_TLS_SLOTS 0xE10
#define TEB_TLS_EXPANSION_SLOTS 0xF94
#endif

typedef void(__stdcall *TLS_CALLBACK)(void *dllHandle, DWORD reason, void *reserved);
typedef void(__stdcall *FLS_CALLBACK)(void *data);

// IMAGE_TLS_DIRECTORY32 or IMAGE_TLS_DIRECTORY64: size_t has the size of a pointer.
typedef struct {
    size_t StartAddressOfRawData;
    size_t EndAddressOfRawData;
    size_t AddressOfIndex;
    size_t AddressOfCallBacks;
    DWORD SizeOfZeroFill;
    DWORD Characteristics;
} TLS_DIRECTORY;

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) DWORD __stdcall GetLastError(void);
__declspec(dllimport) void __stdcall SetLastError(DWORD dwErrCode);
__declspec(dllimport) HMODULE __stdcall GetModuleHandleW(const WCHAR *lpModuleName);
__declspec(dllimport) HMODULE __stdcall LoadLibraryW(const WCHAR *lpLibFileName);
__declspec(dllimport) BOOL __stdcall FreeLibrary(HMODULE hLibModule);
__declspec(dllimport) void *__stdcall GetProcAddress(HMODULE hModule, const char *lpProcName);
__declspec(dllimport) DWORD __stdcall TlsAlloc(void);
__declspec(dllimport) BOOL __stdcall TlsFree(DWORD dwTlsIndex);
__declspec(dllimport) void *__stdcall TlsGetValue(DWORD dwTlsIndex);
__declspec(dllimport) BOOL __stdcall TlsSetValue(DWORD dwTlsIndex, void *lpTlsValue);
__declspec(dllimport) DWORD __stdcall FlsAlloc(FLS_CALLBACK lpCallback);
__declspec(dllimport) BOOL __stdcall FlsFree(DWORD dwFlsIndex);
__declspec(dllimport) void *__stdcall FlsGetValue(DWORD dwFlsIndex);
__declspec(dllimport) BOOL __stdcall FlsSetValue(DWORD dwFlsIndex, void *lpFlsData);
__declspec(dllimport) __attribute__((noreturn)) void __stdcall ExitProcess(unsigned int uExitCode);

// TlsDll.dll's exports, looked up with GetProcAddress.
typedef const char *(*GET_EVENTS)(void);
typedef void (*SET_DETACH_LOG)(char *buffer);
typedef DWORD (*GET_TLS_INDEX)(void);
typedef int *(*GET_TLS_BLOCK)(void);

static void __stdcall tlsCallback1(void *dllHandle, DWORD reason, void *reserved);
static void __stdcall tlsCallback2(void *dllHandle, DWORD reason, void *reserved);

// Each thread's block: these two ints, then 16 zero bytes.
static int tlsTemplate[2] = { 0x11111111, 0x22222222 };
static DWORD tlsIndex = 0xDEAD;
static TLS_CALLBACK tlsCallbacks[] = { tlsCallback1, tlsCallback2, 0 };

const TLS_DIRECTORY _tls_used = {
    (size_t)&tlsTemplate[0],
    (size_t)&tlsTemplate[2],
    (size_t)&tlsIndex,
    (size_t)&tlsCallbacks[0],
    16,
    0,
};

// What the TLS callbacks saw. They run before the entry point, so they can't print.
static char callbackOrder[8];
static int callbackCount;
static int callbackArgumentsOk = 1;

static HANDLE out;
static unsigned int failures;

static int flsCallbackCalls;
static void *flsCallbackData;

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

static int equal(const char *a, const char *b) {
    size_t i = 0;

    while (a[i] != 0 && a[i] == b[i])
        i++;

    return a[i] == b[i];
}

// Reads a pointer-sized field of the TEB, through FS (32-bit) or GS (64-bit).
static void *readTeb(size_t offset) {
    void *value;
#ifdef _WIN64
    __asm__ volatile("movq %%gs:(%1), %0" : "=r"(value) : "r"(offset));
#else
    __asm__ volatile("movl %%fs:(%1), %0" : "=r"(value) : "r"(offset));
#endif
    return value;
}

static void record(void *dllHandle, DWORD reason, void *reserved, char name) {
    // Called for the exe, before its entry point, with lpReserved non-NULL since it's
    // part of the process's startup.
    if (dllHandle != GetModuleHandleW(0) || reason != DLL_PROCESS_ATTACH || reserved == 0)
        callbackArgumentsOk = 0;

    if (callbackCount < 7)
        callbackOrder[callbackCount++] = name;
}

static void __stdcall tlsCallback1(void *dllHandle, DWORD reason, void *reserved) {
    record(dllHandle, reason, reserved, '1');
}

static void __stdcall tlsCallback2(void *dllHandle, DWORD reason, void *reserved) {
    record(dllHandle, reason, reserved, '2');
}

static void __stdcall flsCallback(void *data) {
    flsCallbackCalls++;
    flsCallbackData = data;
}

static void testStaticTls(void) {
    void **blocks = (void **)readTeb(TEB_THREAD_LOCAL_STORAGE_POINTER);
    int *block;

    check(callbackCount == 2 && equal(callbackOrder, "12"), "TLS callbacks ran in order before the entry point");
    check(callbackArgumentsOk, "TLS callback arguments");
    check(tlsIndex != 0xDEAD, "the loader wrote the TLS index");
    check(blocks != 0, "TEB.ThreadLocalStoragePointer");

    if (blocks == 0 || tlsIndex == 0xDEAD)
        return;

    block = (int *)blocks[tlsIndex];
    check(block != 0 && block != tlsTemplate, "the exe has its own TLS block");

    if (block == 0)
        return;

    check(block[0] == 0x11111111 && block[1] == 0x22222222, "TLS block initialized from the template");
    check(block[2] == 0 && block[3] == 0 && block[4] == 0 && block[5] == 0, "TLS block zero fill");

    block[0] = 42;
    check(tlsTemplate[0] == 0x11111111, "the TLS template is a copy");
}

static void testDllStaticTls(void) {
    void **blocks = (void **)readTeb(TEB_THREAD_LOCAL_STORAGE_POINTER);
    char detachLog[16];
    HMODULE dll = LoadLibraryW(L"TlsDll.dll");
    DWORD index;

    check(dll != 0, "LoadLibraryW of a DLL with static TLS");

    if (dll == 0 || blocks == 0)
        return;

    {
        GET_EVENTS getEvents = (GET_EVENTS)GetProcAddress(dll, "GetEvents");
        SET_DETACH_LOG setDetachLog = (SET_DETACH_LOG)GetProcAddress(dll, "SetDetachLog");
        GET_TLS_INDEX getIndex = (GET_TLS_INDEX)GetProcAddress(dll, "GetTlsIndex");
        GET_TLS_BLOCK getBlock = (GET_TLS_BLOCK)GetProcAddress(dll, "GetTlsBlock");

        if (getEvents == 0 || setDetachLog == 0 || getIndex == 0 || getBlock == 0) {
            check(0, "TlsDll exports");
            return;
        }

        check(equal(getEvents(), "TD"), "the DLL's TLS callback runs before its DllMain");

        index = getIndex();
        check(index != 0xDEAD && index != tlsIndex, "the DLL has its own TLS index");
        check(getBlock() != 0 && getBlock() == (int *)blocks[index], "the DLL's TLS block is in the TEB's array");

        if (getBlock() != 0)
            check(getBlock()[0] == 0x33333333 && getBlock()[1] == 0 && getBlock()[2] == 0, "the DLL's TLS block contents");

        setDetachLog(detachLog);
    }

    check(FreeLibrary(dll), "FreeLibrary of a DLL with static TLS");
    check(equal(detachLog, "td"), "on unload, the TLS callback runs before DllMain");
    check(blocks[index] == 0, "unloading frees the DLL's TLS slot");
    check(((int *)blocks[tlsIndex])[0] == 42, "the exe's TLS block is untouched");

    // Loading again gets a fresh block, in the slot that was freed.
    dll = LoadLibraryW(L"TlsDll.dll");
    check(dll != 0, "LoadLibraryW of a DLL with static TLS, again");

    if (dll != 0) {
        GET_TLS_BLOCK getBlock = (GET_TLS_BLOCK)GetProcAddress(dll, "GetTlsBlock");
        GET_TLS_INDEX getIndex = (GET_TLS_INDEX)GetProcAddress(dll, "GetTlsIndex");

        check(getIndex != 0 && getIndex() == index, "a freed TLS index is reused");
        check(getBlock != 0 && getBlock() != 0 && getBlock()[0] == 0x33333333, "a reloaded DLL's TLS block is fresh");
        check(FreeLibrary(dll), "FreeLibrary again");
    }
}

static void testDynamicTls(void) {
    static DWORD indices[1100];
    int value;
    int count = 0;
    DWORD first = TlsAlloc();
    DWORD expansion = OUT_OF_INDEXES;
    void **expansionSlots;
    int k;

    check(first != OUT_OF_INDEXES && first != 0, "TlsAlloc");

    if (first == OUT_OF_INDEXES)
        return;

    SetLastError(5);
    check(TlsGetValue(first) == 0 && GetLastError() == 0, "a new TLS index is NULL, and TlsGetValue clears the last error");

    check(TlsSetValue(first, &value) && TlsGetValue(first) == &value, "TlsSetValue and TlsGetValue");
    check(first >= 64 || readTeb(TEB_TLS_SLOTS + first * sizeof(void *)) == &value, "TLS values live in TEB.TlsSlots");

    // Use up the 64 TEB slots, and get into the expansion slots.
    while (count < 1100) {
        DWORD index = TlsAlloc();

        if (index == OUT_OF_INDEXES)
            break;

        indices[count++] = index;

        if (index >= 64 && expansion == OUT_OF_INDEXES)
            expansion = index;
    }

    check(count == 1088 - 2 && GetLastError() == ERROR_NO_MORE_ITEMS, "TlsAlloc runs out after 1088 indices");
    check(expansion != OUT_OF_INDEXES, "TlsAlloc hands out expansion slots");

    if (expansion != OUT_OF_INDEXES) {
        check(TlsSetValue(expansion, &count) && TlsGetValue(expansion) == &count, "an expansion slot holds a value");

        expansionSlots = (void **)readTeb(TEB_TLS_EXPANSION_SLOTS);
        check(expansionSlots != 0 && expansionSlots[expansion - 64] == &count, "expansion values live in TEB.TlsExpansionSlots");
    }

    for (k = 0; k < count; k++)
        TlsFree(indices[k]);

    check(TlsFree(first), "TlsFree");

    SetLastError(0);
    check(!TlsFree(first) && GetLastError() == ERROR_INVALID_PARAMETER, "TlsFree of a free index");

    SetLastError(0);
    check(TlsGetValue(5000) == 0 && GetLastError() == ERROR_INVALID_PARAMETER, "TlsGetValue out of range");

    SetLastError(0);
    check(!TlsSetValue(5000, &value) && GetLastError() == ERROR_INVALID_PARAMETER, "TlsSetValue out of range");

    // The lowest free index comes back first, and freeing cleared its value.
    check(TlsAlloc() == first && TlsGetValue(first) == 0, "TlsAlloc reuses a freed index, with a NULL value");
    TlsFree(first);
}

static void testFls(void) {
    int data;
    DWORD index = FlsAlloc(flsCallback);

    check(index != OUT_OF_INDEXES && index != 0, "FlsAlloc");

    if (index == OUT_OF_INDEXES)
        return;

    check(FlsGetValue(index) == 0, "a new FLS index is NULL");
    check(FlsSetValue(index, &data) && FlsGetValue(index) == &data, "FlsSetValue and FlsGetValue");

    // The callback runs with the value before FlsFree returns.
    check(FlsFree(index), "FlsFree");
    check(flsCallbackCalls == 1 && flsCallbackData == &data, "FlsFree runs the callback");

    SetLastError(0);
    check(!FlsFree(index) && GetLastError() == ERROR_INVALID_PARAMETER, "FlsFree of a free index");

    SetLastError(0);
    check(FlsGetValue(index) == 0 && GetLastError() == ERROR_INVALID_PARAMETER, "FlsGetValue of a free index");

    SetLastError(0);
    check(!FlsSetValue(index, &data) && GetLastError() == ERROR_INVALID_PARAMETER, "FlsSetValue of a free index");

    // No callback for a NULL value.
    index = FlsAlloc(flsCallback);
    check(index != OUT_OF_INDEXES && FlsFree(index) && flsCallbackCalls == 1, "FlsFree skips the callback for NULL");

    // No callback at all.
    index = FlsAlloc(0);
    check(index != OUT_OF_INDEXES && FlsSetValue(index, &data) && FlsFree(index) && flsCallbackCalls == 1, "FLS without a callback");
}

void mainCRTStartup(void) {
    out = GetStdHandle(STD_OUTPUT_HANDLE);

    testStaticTls();
    testDllStaticTls();
    testDynamicTls();
    testFls();

    if (failures == 0)
        print("All thread-local storage checks passed.\r\n");

    ExitProcess(failures);
}
