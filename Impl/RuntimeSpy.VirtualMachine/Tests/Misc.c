// Compile with (i386, no CRT):
// gcc -m32 Misc.c -o Misc.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe Misc.c -o Misc64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: prints "All miscellaneous checks passed." and exits with
// code 0. Each failed check prints "FAIL <name>", and the exit code is the number of
// failures. It also sends "Pullet says hi" and "Chirp!" to the debugger, which the
// test app checks.
//
// Checks EncodePointer, error modes, OutputDebugString, SLists, VirtualLock, memory
// counters, NUMA, thread priorities, the stack guarantee, XState and process queries.
// Functions newer than the 32-bit MinGW import library are looked up at run time.

#include <stddef.h> // size_t and wchar_t. Freestanding headers, so they need no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef int BOOL;
typedef unsigned short WORD;
typedef wchar_t WCHAR;
typedef unsigned long long ULONGLONG;

#define STD_OUTPUT_HANDLE ((DWORD)-11)
#define MEM_COMMIT 0x1000
#define MEM_RESERVE 0x2000
#define MEM_DECOMMIT 0x4000
#define PAGE_READWRITE 0x04
#define SEM_FAILCRITICALERRORS 0x0001
#define SEM_NOALIGNMENTFAULTEXCEPT 0x0004
#define STILL_ACTIVE 259
#define THREAD_MODE_BACKGROUND_BEGIN 0x00010000
#define THREAD_MODE_BACKGROUND_END 0x00020000
#define E_INVALIDARG 0x80070057

#define ERROR_INVALID_HANDLE 6
#define ERROR_INVALID_PARAMETER 87
#define ERROR_INSUFFICIENT_BUFFER 122
#define ERROR_NOT_LOCKED 158
#define ERROR_THREAD_MODE_ALREADY_BACKGROUND 400
#define ERROR_THREAD_MODE_NOT_BACKGROUND 401
#define ERROR_INVALID_ADDRESS 487

// SLIST_ENTRY and SLIST_HEADER: 16-byte aligned on x86-64.
typedef struct SLIST_ENTRY_ {
    struct SLIST_ENTRY_ *Next;
} __attribute__((aligned(sizeof(void *) * 2))) SLIST_ENTRY;

typedef struct {
    ULONGLONG Parts[sizeof(void *) == 8 ? 2 : 1];
} __attribute__((aligned(sizeof(void *) * 2))) SLIST_HEADER;

typedef struct {
    DWORD cb;
    DWORD PageFaultCount;
    size_t PeakWorkingSetSize;
    size_t WorkingSetSize;
    size_t QuotaPeakPagedPoolUsage;
    size_t QuotaPagedPoolUsage;
    size_t QuotaPeakNonPagedPoolUsage;
    size_t QuotaNonPagedPoolUsage;
    size_t PagefileUsage;
    size_t PeakPagefileUsage;
    size_t PrivateUsage;
} PROCESS_MEMORY_COUNTERS_EX;

typedef BOOL(__stdcall *CTRL_HANDLER)(DWORD);
typedef ULONGLONG(__stdcall *GET_ENABLED_XSTATE_FEATURES)(void);
typedef BOOL(__stdcall *K32_GET_PROCESS_MEMORY_INFO)(HANDLE, PROCESS_MEMORY_COUNTERS_EX *, DWORD);
typedef BOOL(__stdcall *SET_THREAD_ERROR_MODE)(DWORD, DWORD *);
typedef DWORD(__stdcall *GET_THREAD_ERROR_MODE)(void);
typedef DWORD(__stdcall *WER_REGISTER)(const WCHAR *, void *);

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) DWORD __stdcall GetLastError(void);
__declspec(dllimport) void __stdcall SetLastError(DWORD dwErrCode);
__declspec(dllimport) HANDLE __stdcall GetModuleHandleW(const WCHAR *lpModuleName);
__declspec(dllimport) void *__stdcall GetProcAddress(HANDLE hModule, const char *lpProcName);
__declspec(dllimport) HANDLE __stdcall GetCurrentProcess(void);
__declspec(dllimport) HANDLE __stdcall GetCurrentThread(void);
__declspec(dllimport) void *__stdcall VirtualAlloc(void *lpAddress, size_t dwSize, DWORD flAllocationType, DWORD flProtect);
__declspec(dllimport) BOOL __stdcall VirtualFree(void *lpAddress, size_t dwSize, DWORD dwFreeType);
__declspec(dllimport) void *__stdcall EncodePointer(void *Ptr);
__declspec(dllimport) void *__stdcall DecodePointer(void *Ptr);
__declspec(dllimport) unsigned int __stdcall SetErrorMode(unsigned int uMode);
__declspec(dllimport) unsigned int __stdcall GetErrorMode(void);
__declspec(dllimport) void __stdcall OutputDebugStringW(const WCHAR *lpOutputString);
__declspec(dllimport) void __stdcall OutputDebugStringA(const char *lpOutputString);
__declspec(dllimport) void __stdcall InitializeSListHead(SLIST_HEADER *ListHead);
__declspec(dllimport) SLIST_ENTRY *__stdcall InterlockedPushEntrySList(SLIST_HEADER *ListHead, SLIST_ENTRY *ListEntry);
__declspec(dllimport) SLIST_ENTRY *__stdcall InterlockedPopEntrySList(SLIST_HEADER *ListHead);
__declspec(dllimport) SLIST_ENTRY *__stdcall InterlockedFlushSList(SLIST_HEADER *ListHead);
__declspec(dllimport) WORD __stdcall QueryDepthSList(SLIST_HEADER *ListHead);
__declspec(dllimport) BOOL __stdcall VirtualLock(void *lpAddress, size_t dwSize);
__declspec(dllimport) BOOL __stdcall VirtualUnlock(void *lpAddress, size_t dwSize);
__declspec(dllimport) void *__stdcall VirtualAllocExNuma(HANDLE hProcess, void *lpAddress, size_t dwSize, DWORD flAllocationType, DWORD flProtect, DWORD nndPreferred);
__declspec(dllimport) BOOL __stdcall GetNumaHighestNodeNumber(DWORD *HighestNodeNumber);
__declspec(dllimport) int __stdcall GetThreadPriority(HANDLE hThread);
__declspec(dllimport) BOOL __stdcall SetThreadPriority(HANDLE hThread, int nPriority);
__declspec(dllimport) BOOL __stdcall SetThreadStackGuarantee(DWORD *StackSizeInBytes);
__declspec(dllimport) BOOL __stdcall TerminateProcess(HANDLE hProcess, unsigned int uExitCode);
__declspec(dllimport) BOOL __stdcall GetExitCodeProcess(HANDLE hProcess, DWORD *lpExitCode);
__declspec(dllimport) BOOL __stdcall IsProcessInJob(HANDLE ProcessHandle, HANDLE JobHandle, BOOL *Result);
__declspec(dllimport) BOOL __stdcall FlushInstructionCache(HANDLE hProcess, const void *lpBaseAddress, size_t dwSize);
__declspec(dllimport) void __stdcall FlushProcessWriteBuffers(void);
__declspec(dllimport) BOOL __stdcall SetConsoleCtrlHandler(CTRL_HANDLER HandlerRoutine, BOOL Add);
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

static void *kernel32(const char *name) {
    void *function = GetProcAddress(GetModuleHandleW(L"kernel32.dll"), name);

    if (function == 0) {
        print("FAIL kernel32 lacks ");
        print(name);
        print("\r\n");
        failures++;
    }

    return function;
}

static BOOL __stdcall ctrlHandler(DWORD type) {
    (void)type;
    return 1;
}

// The last error lives in the TEB (LastErrorValue), as on Windows.
static void testLastErrorInTeb(void) {
    unsigned char *teb;
    DWORD *lastError;

#ifdef _WIN64
    __asm__ volatile("movq %%gs:0x30, %0" : "=r"(teb));
    lastError = (DWORD *)(teb + 0x68);
#else
    __asm__ volatile("movl %%fs:0x18, %0" : "=r"(teb));
    lastError = (DWORD *)(teb + 0x34);
#endif

    SetLastError(1234);
    check(*lastError == 1234, "SetLastError writes TEB.LastErrorValue");

    *lastError = 4321;
    check(GetLastError() == 4321, "GetLastError reads TEB.LastErrorValue");
}

static void testPointers(void) {
    int value;
    void *encoded = EncodePointer(&value);

    check(encoded != (void *)&value && DecodePointer(encoded) == (void *)&value, "EncodePointer and DecodePointer");
    check(EncodePointer(0) != 0 && DecodePointer(EncodePointer(0)) == 0, "EncodePointer(NULL)");
}

static void testErrorModes(void) {
    SET_THREAD_ERROR_MODE setThreadErrorMode = (SET_THREAD_ERROR_MODE)kernel32("SetThreadErrorMode");
    GET_THREAD_ERROR_MODE getThreadErrorMode = (GET_THREAD_ERROR_MODE)kernel32("GetThreadErrorMode");
    DWORD old = 0xFFFF;

    check(SetErrorMode(SEM_FAILCRITICALERRORS) == 0 && GetErrorMode() == SEM_FAILCRITICALERRORS, "SetErrorMode");

    SetErrorMode(SEM_NOALIGNMENTFAULTEXCEPT);
    SetErrorMode(0);
    check(GetErrorMode() == SEM_NOALIGNMENTFAULTEXCEPT, "SEM_NOALIGNMENTFAULTEXCEPT can't be cleared");

    if (setThreadErrorMode == 0 || getThreadErrorMode == 0)
        return;

    check(setThreadErrorMode(SEM_FAILCRITICALERRORS, &old) && old == 0 && getThreadErrorMode() == SEM_FAILCRITICALERRORS, "SetThreadErrorMode");

    SetLastError(0);
    check(!setThreadErrorMode(SEM_NOALIGNMENTFAULTEXCEPT, 0) && GetLastError() == ERROR_INVALID_PARAMETER, "SetThreadErrorMode of a process-only flag");
}

static void testSList(void) {
    static SLIST_HEADER header;
    static SLIST_ENTRY a, b, c;
    SLIST_ENTRY *flushed;

    InitializeSListHead(&header);
    check(QueryDepthSList(&header) == 0 && InterlockedPopEntrySList(&header) == 0, "an empty SList");

    check(InterlockedPushEntrySList(&header, &a) == 0, "InterlockedPushEntrySList onto an empty list");
    InterlockedPushEntrySList(&header, &b);
    check(InterlockedPushEntrySList(&header, &c) == &b && QueryDepthSList(&header) == 3, "InterlockedPushEntrySList");

    // Where Windows keeps the first entry and the depth.
    if (sizeof(void *) == 8)
        check(header.Parts[1] == (ULONGLONG)(size_t)&c && (WORD)header.Parts[0] == 3, "the 64-bit SLIST_HEADER layout");
    else
        check((DWORD)header.Parts[0] == (DWORD)(size_t)&c && (WORD)(header.Parts[0] >> 32) == 3, "the 32-bit SLIST_HEADER layout");

    check(InterlockedPopEntrySList(&header) == &c && QueryDepthSList(&header) == 2, "InterlockedPopEntrySList");

    flushed = InterlockedFlushSList(&header);
    check(flushed == &b && flushed->Next == &a && a.Next == 0, "InterlockedFlushSList returns the chain");
    check(QueryDepthSList(&header) == 0 && InterlockedPopEntrySList(&header) == 0 && InterlockedFlushSList(&header) == 0, "a flushed SList is empty");
}

static void testVirtualLock(void) {
    char *block = (char *)VirtualAlloc(0, 64 * 1024, MEM_RESERVE | MEM_COMMIT, PAGE_READWRITE);
    char *reserved = (char *)VirtualAlloc(0, 64 * 1024, MEM_RESERVE, PAGE_READWRITE);

    if (block == 0 || reserved == 0) {
        check(0, "VirtualAlloc for VirtualLock");
        return;
    }

    SetLastError(0);
    check(!VirtualUnlock(block, 4096) && GetLastError() == ERROR_NOT_LOCKED, "VirtualUnlock of unlocked pages");
    check(VirtualLock(block, 8192) && VirtualUnlock(block, 8192), "VirtualLock and VirtualUnlock");

    SetLastError(0);
    check(!VirtualUnlock(block, 4096) && GetLastError() == ERROR_NOT_LOCKED, "VirtualUnlock twice");

    SetLastError(0);
    check(!VirtualLock(reserved, 4096) && GetLastError() == ERROR_INVALID_ADDRESS, "VirtualLock of pages that aren't committed");

    // Decommitting a locked page unlocks it.
    VirtualLock(block, 4096);
    VirtualFree(block, 4096, MEM_DECOMMIT);
    VirtualAlloc(block, 4096, MEM_COMMIT, PAGE_READWRITE);
    SetLastError(0);
    check(!VirtualUnlock(block, 4096) && GetLastError() == ERROR_NOT_LOCKED, "decommitting drops the lock");
}

static void testMemoryInfo(void) {
    K32_GET_PROCESS_MEMORY_INFO getInfo = (K32_GET_PROCESS_MEMORY_INFO)kernel32("K32GetProcessMemoryInfo");
    PROCESS_MEMORY_COUNTERS_EX before;
    PROCESS_MEMORY_COUNTERS_EX after;
    DWORD node = 99;
    void *numa;

    check(GetNumaHighestNodeNumber(&node) && node == 0, "GetNumaHighestNodeNumber");

    if (getInfo != 0) {
        check(getInfo(GetCurrentProcess(), &before, sizeof(before)) && before.cb == sizeof(before) && before.WorkingSetSize > 0 &&
                  before.PeakWorkingSetSize >= before.WorkingSetSize && before.PrivateUsage == before.PagefileUsage,
              "K32GetProcessMemoryInfo");
    }

    numa = VirtualAllocExNuma(GetCurrentProcess(), 0, 64 * 1024, MEM_RESERVE | MEM_COMMIT, PAGE_READWRITE, 0);
    check(numa != 0, "VirtualAllocExNuma");

    if (getInfo != 0) {
        getInfo(GetCurrentProcess(), &after, sizeof(after));
        check(after.WorkingSetSize - before.WorkingSetSize == 64 * 1024, "committing 64 KiB grows the working set by 64 KiB");

        SetLastError(0);
        check(!getInfo(GetCurrentProcess(), &after, 4) && GetLastError() == ERROR_INSUFFICIENT_BUFFER, "K32GetProcessMemoryInfo with a small structure");
    }

    SetLastError(0);
    check(VirtualAllocExNuma(GetCurrentProcess(), 0, 64 * 1024, MEM_RESERVE | MEM_COMMIT, PAGE_READWRITE, 1) == 0 && GetLastError() == ERROR_INVALID_PARAMETER,
          "VirtualAllocExNuma on a node that doesn't exist");
}

static void testThread(void) {
    GET_ENABLED_XSTATE_FEATURES getXState = (GET_ENABLED_XSTATE_FEATURES)kernel32("GetEnabledXStateFeatures");
    DWORD guarantee;

    check(GetThreadPriority(GetCurrentThread()) == 0, "the thread starts at normal priority");
    check(SetThreadPriority(GetCurrentThread(), 2) && GetThreadPriority(GetCurrentThread()) == 2, "SetThreadPriority");

    SetLastError(0);
    check(!SetThreadPriority(GetCurrentThread(), 7) && GetLastError() == ERROR_INVALID_PARAMETER, "SetThreadPriority to an invalid priority");

    check(SetThreadPriority(GetCurrentThread(), THREAD_MODE_BACKGROUND_BEGIN), "background mode");

    SetLastError(0);
    check(!SetThreadPriority(GetCurrentThread(), THREAD_MODE_BACKGROUND_BEGIN) && GetLastError() == ERROR_THREAD_MODE_ALREADY_BACKGROUND, "background mode twice");
    check(SetThreadPriority(GetCurrentThread(), THREAD_MODE_BACKGROUND_END), "leaving background mode");

    SetLastError(0);
    check(!SetThreadPriority(GetCurrentThread(), THREAD_MODE_BACKGROUND_END) && GetLastError() == ERROR_THREAD_MODE_NOT_BACKGROUND, "leaving background mode twice");

    SetLastError(0);
    check(GetThreadPriority((HANDLE)0x5678) == 0x7FFFFFFF && GetLastError() == ERROR_INVALID_HANDLE, "GetThreadPriority of a bad handle");

    guarantee = 16 * 1024;
    check(SetThreadStackGuarantee(&guarantee) && guarantee == 0, "SetThreadStackGuarantee");

    guarantee = 8 * 1024;
    check(SetThreadStackGuarantee(&guarantee) && guarantee == 16 * 1024, "SetThreadStackGuarantee returns the previous size");

    guarantee = 0;
    check(SetThreadStackGuarantee(&guarantee) && guarantee == 16 * 1024, "the stack guarantee can't shrink");

    if (getXState != 0)
        check(getXState() == 3, "GetEnabledXStateFeatures: x87 and SSE");
}

static void testProcess(void) {
    WER_REGISTER werRegister = (WER_REGISTER)kernel32("WerRegisterRuntimeExceptionModule");
    WER_REGISTER werUnregister = (WER_REGISTER)kernel32("WerUnregisterRuntimeExceptionModule");
    DWORD exitCode = 0;
    BOOL inJob = 1;

    check(GetExitCodeProcess(GetCurrentProcess(), &exitCode) && exitCode == STILL_ACTIVE, "GetExitCodeProcess of a running process");
    check(IsProcessInJob(GetCurrentProcess(), 0, &inJob) && !inJob, "IsProcessInJob");
    check(FlushInstructionCache(GetCurrentProcess(), 0, 0), "FlushInstructionCache");
    FlushProcessWriteBuffers();

    SetLastError(0);
    check(!TerminateProcess((HANDLE)0x5678, 1) && GetLastError() == ERROR_INVALID_HANDLE, "TerminateProcess of a bad handle");

    check(SetConsoleCtrlHandler(ctrlHandler, 1) && SetConsoleCtrlHandler(ctrlHandler, 0), "SetConsoleCtrlHandler");

    SetLastError(0);
    check(!SetConsoleCtrlHandler(ctrlHandler, 0) && GetLastError() == ERROR_INVALID_PARAMETER, "removing a handler that isn't registered");
    check(SetConsoleCtrlHandler(0, 1), "SetConsoleCtrlHandler(NULL, TRUE)");

    if (werRegister != 0 && werUnregister != 0) {
        check(werRegister(L"C:\\Tests\\Wer.dll", 0) == 0 && werUnregister(L"C:\\Tests\\Wer.dll", 0) == 0, "WerRegisterRuntimeExceptionModule");
        check(werRegister(0, 0) == E_INVALIDARG, "WerRegisterRuntimeExceptionModule without a path");
    }
}

void mainCRTStartup(void) {
    out = GetStdHandle(STD_OUTPUT_HANDLE);

    testLastErrorInTeb();
    testPointers();
    testErrorModes();
    OutputDebugStringW(L"Pullet says hi");
    OutputDebugStringA("Chirp!");
    testSList();
    testVirtualLock();
    testMemoryInfo();
    testThread();
    testProcess();

    if (failures == 0)
        print("All miscellaneous checks passed.\r\n");

    ExitProcess(failures);
}
