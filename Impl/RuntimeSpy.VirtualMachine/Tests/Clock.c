// Compile with (i386, no CRT):
// gcc -m32 Clock.c -o Clock.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe Clock.c -o Clock64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: prints "All clock and processor checks passed." and
// exits with code 0. Each failed check prints "FAIL <name>", and the exit code is the
// number of failures.
//
// Checks the VM's virtual clock (system time, tick counts, the performance counter,
// RDTSC, thread cycles; time passing in sleeps and timed-out waits) and the processor
// queries. The VM must start at its default time, 2026-01-01 00:00 UTC, with 5 minutes
// of uptime.

#include <stddef.h> // size_t. A freestanding header, so it needs no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef int BOOL;
typedef unsigned short WORD;
typedef unsigned long long ULONG64;

#define STD_OUTPUT_HANDLE ((DWORD)-11)
#define WAIT_TIMEOUT 0x102
#define ERROR_INVALID_HANDLE 6
#define ERROR_INVALID_PARAMETER 87

#define PF_COMPARE_EXCHANGE_DOUBLE 2
#define PF_XMMI_INSTRUCTIONS_AVAILABLE 6
#define PF_RDTSC_INSTRUCTION_AVAILABLE 8
#define PF_PAE_ENABLED 9
#define PF_XMMI64_INSTRUCTIONS_AVAILABLE 10
#define PF_NX_ENABLED 12
#define PF_SSE3_INSTRUCTIONS_AVAILABLE 13
#define PF_SSE4_2_INSTRUCTIONS_AVAILABLE 38
#define PF_AVX_INSTRUCTIONS_AVAILABLE 39

// 2026-01-01 00:00:00 UTC as a FILETIME, the VM's default start time.
#define START_FILETIME 134116992000000000ULL
#define FILETIME_TICKS_PER_SECOND 10000000ULL

#ifdef _WIN64
#define TEB_PEB 0x60
#else
#define TEB_PEB 0x30
#endif

typedef struct {
    WORD wYear;
    WORD wMonth;
    WORD wDayOfWeek;
    WORD wDay;
    WORD wHour;
    WORD wMinute;
    WORD wSecond;
    WORD wMilliseconds;
} SYSTEMTIME;

typedef struct {
    WORD Group;
    unsigned char Number;
    unsigned char Reserved;
} PROCESSOR_NUMBER;

// GetSystemTimePreciseAsFileTime is from Windows 8, newer than the 32-bit MinGW import
// library, so it's looked up at run time, as programs that support older Windows do.
typedef void(__stdcall *GET_SYSTEM_TIME_PRECISE_AS_FILE_TIME)(ULONG64 *lpSystemTimeAsFileTime);

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) DWORD __stdcall GetLastError(void);
__declspec(dllimport) void __stdcall SetLastError(DWORD dwErrCode);
__declspec(dllimport) BOOL __stdcall CloseHandle(HANDLE hObject);
__declspec(dllimport) HANDLE __stdcall GetCurrentThread(void);
__declspec(dllimport) HANDLE __stdcall CreateEventW(void *lpEventAttributes, BOOL bManualReset, BOOL bInitialState, const wchar_t *lpName);
__declspec(dllimport) DWORD __stdcall WaitForSingleObject(HANDLE hHandle, DWORD dwMilliseconds);
__declspec(dllimport) void __stdcall Sleep(DWORD dwMilliseconds);
__declspec(dllimport) void __stdcall GetSystemTimeAsFileTime(ULONG64 *lpSystemTimeAsFileTime);
__declspec(dllimport) HANDLE __stdcall GetModuleHandleW(const wchar_t *lpModuleName);
__declspec(dllimport) void *__stdcall GetProcAddress(HANDLE hModule, const char *lpProcName);
__declspec(dllimport) void __stdcall GetSystemTime(SYSTEMTIME *lpSystemTime);
__declspec(dllimport) void __stdcall GetLocalTime(SYSTEMTIME *lpSystemTime);
__declspec(dllimport) DWORD __stdcall GetTickCount(void);
__declspec(dllimport) ULONG64 __stdcall GetTickCount64(void);
__declspec(dllimport) BOOL __stdcall QueryPerformanceCounter(long long *lpPerformanceCount);
__declspec(dllimport) BOOL __stdcall QueryPerformanceFrequency(long long *lpFrequency);
__declspec(dllimport) BOOL __stdcall QueryThreadCycleTime(HANDLE ThreadHandle, ULONG64 *CycleTime);
__declspec(dllimport) BOOL __stdcall IsProcessorFeaturePresent(DWORD ProcessorFeature);
__declspec(dllimport) DWORD __stdcall GetCurrentProcessorNumber(void);
__declspec(dllimport) void __stdcall GetCurrentProcessorNumberEx(PROCESSOR_NUMBER *ProcNumber);
__declspec(dllimport) WORD __stdcall GetActiveProcessorGroupCount(void);
__declspec(dllimport) BOOL __stdcall GetNumaProcessorNodeEx(PROCESSOR_NUMBER *Processor, WORD *NodeNumber);
__declspec(dllimport) BOOL __stdcall GetThreadIdealProcessorEx(HANDLE hThread, PROCESSOR_NUMBER *lpIdealProcessor);
__declspec(dllimport) BOOL __stdcall SetThreadIdealProcessorEx(HANDLE hThread, PROCESSOR_NUMBER *lpIdealProcessor, PROCESSOR_NUMBER *lpPreviousIdealProcessor);
__declspec(dllimport) BOOL __stdcall IsDebuggerPresent(void);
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

static ULONG64 rdtsc(void) {
    DWORD low;
    DWORD high;
    __asm__ volatile("rdtsc" : "=a"(low), "=d"(high));
    return ((ULONG64)high << 32) | low;
}

static void cpuid(DWORD leaf, DWORD *eax, DWORD *ebx, DWORD *ecx, DWORD *edx) {
    __asm__ volatile("cpuid" : "=a"(*eax), "=b"(*ebx), "=c"(*ecx), "=d"(*edx) : "a"(leaf), "c"(0));
}

static void *readTeb(size_t offset) {
    void *value;
#ifdef _WIN64
    __asm__ volatile("movq %%gs:(%1), %0" : "=r"(value) : "r"(offset));
#else
    __asm__ volatile("movl %%fs:(%1), %0" : "=r"(value) : "r"(offset));
#endif
    return value;
}

static void testStartTime(void) {
    ULONG64 fileTime = 0;
    ULONG64 precise = 0;
    SYSTEMTIME st;
    SYSTEMTIME local;
    ULONG64 ticks = GetTickCount64();

    GetSystemTimeAsFileTime(&fileTime);
    check(fileTime >= START_FILETIME && fileTime < START_FILETIME + FILETIME_TICKS_PER_SECOND, "the VM starts at its start time, not the host's");

    {
        GET_SYSTEM_TIME_PRECISE_AS_FILE_TIME getPrecise =
            (GET_SYSTEM_TIME_PRECISE_AS_FILE_TIME)GetProcAddress(GetModuleHandleW(L"kernel32.dll"), "GetSystemTimePreciseAsFileTime");

        check(getPrecise != 0, "GetSystemTimePreciseAsFileTime exists");

        if (getPrecise != 0) {
            getPrecise(&precise);
            check(precise >= fileTime && precise < fileTime + FILETIME_TICKS_PER_SECOND, "GetSystemTimePreciseAsFileTime");
        }
    }

    GetSystemTime(&st);
    check(st.wYear == 2026 && st.wMonth == 1 && st.wDay == 1 && st.wDayOfWeek == 4 && st.wHour == 0 && st.wMinute == 0 && st.wSecond == 0,
          "GetSystemTime: Thursday, January 1, 2026");

    GetLocalTime(&local);
    check(local.wYear == st.wYear && local.wMonth == st.wMonth && local.wDay == st.wDay && local.wHour == st.wHour, "the VM's time zone is UTC");

    check(ticks >= 5 * 60 * 1000 && ticks < 5 * 60 * 1000 + 1000, "the system has been up 5 minutes");

    {
        // In this order, so the second can only be later.
        DWORD narrow = GetTickCount();
        ULONG64 wide = GetTickCount64();
        check((DWORD)wide - narrow <= 1, "GetTickCount");
    }
}

// Spends a few thousand instructions: a performance count is 100 instructions long.
static void spin(void) {
    volatile int i;

    for (i = 0; i < 1000; i++) {
    }
}

static void testTimePasses(void) {
    long long frequency = 0;
    long long before = 0;
    long long after = 0;
    ULONG64 ticks;
    ULONG64 fileTimeBefore = 0;
    ULONG64 fileTimeAfter = 0;
    ULONG64 tsc;
    HANDLE event;

    check(QueryPerformanceFrequency(&frequency) && frequency == 10000000, "QueryPerformanceFrequency is 10 MHz");

    QueryPerformanceCounter(&before);
    spin();
    QueryPerformanceCounter(&after);
    check(before > 0 && after > before, "the performance counter moves as instructions run");

    // Sleeping lets the VM's clock move on by that much, and no more.
    ticks = GetTickCount64();
    GetSystemTimeAsFileTime(&fileTimeBefore);
    QueryPerformanceCounter(&before);
    tsc = rdtsc();

    Sleep(1500);

    QueryPerformanceCounter(&after);
    GetSystemTimeAsFileTime(&fileTimeAfter);
    check(GetTickCount64() - ticks >= 1500 && GetTickCount64() - ticks < 1510, "Sleep moves GetTickCount64 on");
    check(after - before >= 15000000 && after - before < 15100000, "Sleep moves the performance counter on");
    check(fileTimeAfter - fileTimeBefore >= 15000000 && fileTimeAfter - fileTimeBefore < 15100000, "Sleep moves the system time on");
    check(rdtsc() - tsc >= 1500000000ULL, "Sleep moves the time-stamp counter on: 1 GHz");

    // A wait that times out took its timeout.
    event = CreateEventW(0, 1, 0, 0);
    ticks = GetTickCount64();
    check(WaitForSingleObject(event, 250) == WAIT_TIMEOUT && GetTickCount64() - ticks >= 250, "a timed-out wait moves the clock on");
    CloseHandle(event);

    tsc = rdtsc();
    check(rdtsc() > tsc, "RDTSC counts up");
}

static void testThreadCycles(void) {
    ULONG64 before = 0;
    ULONG64 after = 0;

    check(QueryThreadCycleTime(GetCurrentThread(), &before) && before > 0, "QueryThreadCycleTime");

    // Sleeping isn't running.
    Sleep(1000);
    QueryThreadCycleTime(GetCurrentThread(), &after);
    check(after > before && after - before < 1000000, "sleeping doesn't count as thread cycles");

    SetLastError(0);
    check(!QueryThreadCycleTime((HANDLE)0x5678, &after) && GetLastError() == ERROR_INVALID_HANDLE, "QueryThreadCycleTime of a bad handle");
}

static void testProcessorFeatures(void) {
    DWORD eax;
    DWORD ebx;
    DWORD ecx;
    DWORD edx;

    cpuid(1, &eax, &ebx, &ecx, &edx);

    check(IsProcessorFeaturePresent(PF_XMMI_INSTRUCTIONS_AVAILABLE) == ((edx >> 25) & 1), "PF_XMMI matches CPUID");
    check(IsProcessorFeaturePresent(PF_XMMI64_INSTRUCTIONS_AVAILABLE) == ((edx >> 26) & 1), "PF_XMMI64 matches CPUID");
    check(IsProcessorFeaturePresent(PF_COMPARE_EXCHANGE_DOUBLE) == ((edx >> 8) & 1), "PF_COMPARE_EXCHANGE_DOUBLE matches CPUID");
    check(IsProcessorFeaturePresent(PF_RDTSC_INSTRUCTION_AVAILABLE) == ((edx >> 4) & 1), "PF_RDTSC matches CPUID");
    check(IsProcessorFeaturePresent(PF_SSE3_INSTRUCTIONS_AVAILABLE) == (ecx & 1), "PF_SSE3 matches CPUID");
    check(IsProcessorFeaturePresent(PF_SSE4_2_INSTRUCTIONS_AVAILABLE) == ((ecx >> 20) & 1), "PF_SSE4_2 matches CPUID");
    check(IsProcessorFeaturePresent(PF_AVX_INSTRUCTIONS_AVAILABLE) == ((ecx >> 28) & 1), "PF_AVX matches CPUID");
    check(IsProcessorFeaturePresent(PF_XMMI64_INSTRUCTIONS_AVAILABLE), "SSE2 is there");
    check(IsProcessorFeaturePresent(PF_NX_ENABLED) && IsProcessorFeaturePresent(PF_PAE_ENABLED), "NX and PAE are on");
    check(!IsProcessorFeaturePresent(1000), "an unknown feature isn't there");
}

static void testProcessors(void) {
    PROCESSOR_NUMBER number;
    PROCESSOR_NUMBER previous;
    WORD node = 1234;

    check(GetCurrentProcessorNumber() == 0, "GetCurrentProcessorNumber");

    number.Group = 0xFFFF;
    number.Number = 0xFF;
    number.Reserved = 0xFF;
    GetCurrentProcessorNumberEx(&number);
    check(number.Group == 0 && number.Number == 0 && number.Reserved == 0, "GetCurrentProcessorNumberEx");

    check(GetActiveProcessorGroupCount() == 1, "GetActiveProcessorGroupCount");
    check(GetNumaProcessorNodeEx(&number, &node) && node == 0, "GetNumaProcessorNodeEx");

    number.Number = 1;
    SetLastError(0);
    check(!GetNumaProcessorNodeEx(&number, &node) && node == 0xFFFF && GetLastError() == ERROR_INVALID_PARAMETER, "GetNumaProcessorNodeEx of a processor that doesn't exist");

    number.Group = 0xFFFF;
    check(GetThreadIdealProcessorEx(GetCurrentThread(), &number) && number.Group == 0 && number.Number == 0, "GetThreadIdealProcessorEx");

    previous.Group = 0xFFFF;
    check(SetThreadIdealProcessorEx(GetCurrentThread(), &number, &previous) && previous.Group == 0 && previous.Number == 0, "SetThreadIdealProcessorEx");

    number.Number = 3;
    SetLastError(0);
    check(!SetThreadIdealProcessorEx(GetCurrentThread(), &number, 0) && GetLastError() == ERROR_INVALID_PARAMETER, "SetThreadIdealProcessorEx to a processor that doesn't exist");

    SetLastError(0);
    check(!GetThreadIdealProcessorEx((HANDLE)0x5678, &number) && GetLastError() == ERROR_INVALID_HANDLE, "GetThreadIdealProcessorEx of a bad handle");
}

static void testDebugger(void) {
    unsigned char *peb = (unsigned char *)readTeb(TEB_PEB);

    check(!IsDebuggerPresent(), "no debugger is attached");
    check(peb != 0 && peb[2] == 0, "IsDebuggerPresent matches PEB.BeingDebugged");
}

void mainCRTStartup(void) {
    out = GetStdHandle(STD_OUTPUT_HANDLE);

    // First, while the clock is still close to the start time.
    testStartTime();
    testTimePasses();
    testThreadCycles();
    testProcessorFeatures();
    testProcessors();
    testDebugger();

    if (failures == 0)
        print("All clock and processor checks passed.\r\n");

    ExitProcess(failures);
}
