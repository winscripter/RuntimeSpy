// Compile with (i386, no CRT), after ThreadDll.dll:
// gcc -m32 ThreadControl.c ThreadDll.dll -o ThreadControl.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe ThreadControl.c x64\ThreadDll.dll -o ThreadControl64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: ThreadDll.dll prints "All thread control checks passed."
// while the process exits, and the exit code is 0. Each failed check prints
// "FAIL <name>", and the exit code is the number of failures. The VM's disk must hold
// ThreadDll.dll next to the exe.
//
// Checks DLL_THREAD_ATTACH and DLL_THREAD_DETACH (with TLS callbacks, and
// DisableThreadLibraryCalls), each thread's own static TLS blocks, FLS callbacks when a
// thread exits, FlsFree and TlsFree across threads, CREATE_SUSPENDED, SuspendThread and
// ResumeThread, other threads' contexts, OpenThread, and ExitProcess ending the other
// threads and sending DLL_PROCESS_DETACH (which ThreadDll.dll checks).
//
// GCC's __thread uses emulated TLS on Windows, which the loader never sees, so the TLS
// directory is declared by hand: ld points the image's TLS directory at a symbol named
// _tls_used, as it does for the mingw-w64 CRT.

#include <stddef.h> // size_t and wchar_t. Freestanding headers, so they need no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef long LONG;
typedef int BOOL;
typedef DWORD(__stdcall *THREAD_START_ROUTINE)(void *);
typedef void(__stdcall *FLS_CALLBACK)(void *);
typedef DWORD(__stdcall *GET_THREAD_ID)(HANDLE);
typedef void(__stdcall *TLS_CALLBACK)(void *dllHandle, DWORD reason, void *reserved);

#define STD_OUTPUT_HANDLE ((DWORD)-11)
#define INFINITE 0xFFFFFFFF
#define WAIT_OBJECT_0 0
#define STILL_ACTIVE 259
#define CREATE_SUSPENDED 0x4
#define SYNCHRONIZE 0x00100000
#define DLL_PROCESS_DETACH 0
#define DLL_PROCESS_ATTACH 1
#define DLL_THREAD_ATTACH 2
#define ERROR_INVALID_PARAMETER 87
#define ERROR_SIGNAL_REFUSED 156

#ifdef _WIN64
#define CONTEXT_SIZE 0x4D0
#define CONTEXT_ARCH 0x00100000
#define FLAGS_AT 0x30
#define IP_AT 0xF8
#define START_AT 0x80 // Rcx
#define PARAMETER_AT 0x88 // Rdx
#else
#define CONTEXT_SIZE 0x2CC
#define CONTEXT_ARCH 0x00010000
#define FLAGS_AT 0x00
#define IP_AT 0xB8
#define START_AT 0xB0 // Eax
#define PARAMETER_AT 0xA4 // Ebx
#endif

#define CONTEXT_CONTROL (CONTEXT_ARCH | 0x01)
#define CONTEXT_INTEGER (CONTEXT_ARCH | 0x02)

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
__declspec(dllimport) HANDLE __stdcall CreateThread(void *lpThreadAttributes, size_t dwStackSize, THREAD_START_ROUTINE lpStartAddress, void *lpParameter,
                                                    DWORD dwCreationFlags, DWORD *lpThreadId);
__declspec(dllimport) BOOL __stdcall GetExitCodeThread(HANDLE hThread, DWORD *lpExitCode);
__declspec(dllimport) DWORD __stdcall GetCurrentThreadId(void);
__declspec(dllimport) HANDLE __stdcall GetCurrentThread(void);
__declspec(dllimport) HANDLE __stdcall OpenThread(DWORD dwDesiredAccess, BOOL bInheritHandle, DWORD dwThreadId);
__declspec(dllimport) DWORD __stdcall SuspendThread(HANDLE hThread);
__declspec(dllimport) DWORD __stdcall ResumeThread(HANDLE hThread);
__declspec(dllimport) BOOL __stdcall GetThreadContext(HANDLE hThread, void *lpContext);
__declspec(dllimport) BOOL __stdcall SetThreadContext(HANDLE hThread, const void *lpContext);
__declspec(dllimport) BOOL __stdcall CloseHandle(HANDLE hObject);
__declspec(dllimport) DWORD __stdcall WaitForSingleObject(HANDLE hHandle, DWORD dwMilliseconds);
__declspec(dllimport) HANDLE __stdcall CreateEventW(void *lpEventAttributes, BOOL bManualReset, BOOL bInitialState, const wchar_t *lpName);
__declspec(dllimport) BOOL __stdcall SetEvent(HANDLE hEvent);
__declspec(dllimport) void __stdcall Sleep(DWORD dwMilliseconds);
__declspec(dllimport) DWORD __stdcall TlsAlloc(void);
__declspec(dllimport) BOOL __stdcall TlsFree(DWORD dwTlsIndex);
__declspec(dllimport) void *__stdcall TlsGetValue(DWORD dwTlsIndex);
__declspec(dllimport) BOOL __stdcall TlsSetValue(DWORD dwTlsIndex, void *lpTlsValue);
__declspec(dllimport) DWORD __stdcall FlsAlloc(FLS_CALLBACK lpCallback);
__declspec(dllimport) BOOL __stdcall FlsFree(DWORD dwFlsIndex);
__declspec(dllimport) BOOL __stdcall FlsSetValue(DWORD dwFlsIndex, void *lpFlsData);
__declspec(dllimport) HANDLE __stdcall GetModuleHandleW(const wchar_t *lpModuleName);
__declspec(dllimport) void *__stdcall GetProcAddress(HANDLE hModule, const char *lpProcName);
__declspec(dllimport) void __stdcall ExitProcess(unsigned int uExitCode);

// ThreadDll.dll's exports.
__declspec(dllimport) void Record(char c);
__declspec(dllimport) const char *GetEvents(void);
__declspec(dllimport) void ClearEvents(void);
__declspec(dllimport) int *GetTlsBlock(void);
__declspec(dllimport) BOOL DisableCalls(void);
__declspec(dllimport) void SetExitChecks(const char *message, HANDLE thread);

// The exe's own TLS directory, for its TLS callback: 'E' and 'e' for the process, 'X'
// and 'x' for threads, logged into ThreadDll.dll's log.
static void __stdcall exeTlsCallback(void *dllHandle, DWORD reason, void *reserved);

static int exeTlsTemplate[1] = { 1 };
static DWORD exeTlsIndex;
static TLS_CALLBACK exeTlsCallbacks[] = { exeTlsCallback, 0 };

const TLS_DIRECTORY _tls_used = {
    (size_t)&exeTlsTemplate[0],
    (size_t)&exeTlsTemplate[1],
    (size_t)&exeTlsIndex,
    (size_t)&exeTlsCallbacks[0],
    0,
    0,
};

static HANDLE out;
static volatile unsigned int failures;

static volatile int ran;
static volatile LONG stop;
static volatile LONG spins;
static volatile int afterSuspend;
static DWORD flsIndex;
static volatile int flsCalls;
static volatile size_t flsSum;
static volatile DWORD flsThread;
static DWORD tlsIndex;
static void *volatile tlsAfterFree;
static int *volatile threadBlock;
static volatile int threadBlockInitial;
static unsigned char context[CONTEXT_SIZE] __attribute__((aligned(16)));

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

static int same(const char *a, const char *b) {
    while (*a != 0 && *a == *b) {
        a++;
        b++;
    }

    return *a == *b;
}

static int isSignaled(HANDLE handle) {
    return WaitForSingleObject(handle, INFINITE) == WAIT_OBJECT_0;
}

static DWORD exitCodeOf(HANDLE thread) {
    DWORD code = 0xDEADBEEF;
    GetExitCodeThread(thread, &code);
    return code;
}

static size_t readContext(int offset) {
    return *(size_t *)(context + offset);
}

static void writeContext(int offset, size_t value) {
    *(size_t *)(context + offset) = value;
}

static void __stdcall exeTlsCallback(void *dllHandle, DWORD reason, void *reserved) {
    (void)dllHandle;
    (void)reserved;
    Record(reason == DLL_PROCESS_ATTACH ? 'E' : reason == DLL_PROCESS_DETACH ? 'e' : reason == DLL_THREAD_ATTACH ? 'X' : 'x');
}

static void __stdcall flsCallback(void *data) {
    flsCalls++;
    flsSum += (size_t)data;
    flsThread = GetCurrentThreadId();
    Record('F');
}

// Thread procedures.

static DWORD __stdcall recordAndSetFls(void *parameter) {
    Record('R');
    FlsSetValue(flsIndex, (void *)0x1234);
    return 0;
}

static DWORD __stdcall recordOnly(void *parameter) {
    Record('R');
    return 0;
}

static DWORD __stdcall useTls(void *parameter) {
    int *block = GetTlsBlock();

    threadBlock = block;
    threadBlockInitial = *block;
    *block = 222;
    return 0;
}

static DWORD __stdcall setRan(void *parameter) {
    ran = 1;
    return 0;
}

static DWORD __stdcall returnParameter(void *parameter) {
    return (DWORD)(size_t)parameter;
}

static DWORD __stdcall spinner(void *parameter) {
    while (!stop)
        spins++;

    return 0;
}

static DWORD __stdcall suspendSelf(void *parameter) {
    SuspendThread(GetCurrentThread());
    afterSuspend = 1;
    return 4;
}

static DWORD __stdcall waitForEvent(void *event) {
    return WaitForSingleObject((HANDLE)event, INFINITE) == WAIT_OBJECT_0 ? 3 : 99;
}

static DWORD __stdcall holdValues(void *event) {
    TlsSetValue(tlsIndex, (void *)5);
    FlsSetValue(flsIndex, (void *)0x55);
    WaitForSingleObject((HANDLE)event, INFINITE);
    tlsAfterFree = TlsGetValue(tlsIndex);
    return 0;
}

// Checks.

static void testNotifications(void) {
    DWORD id = 0;
    HANDLE thread;

    flsIndex = FlsAlloc(flsCallback);
    ClearEvents();

    thread = CreateThread(0, 0, recordAndSetFls, 0, 0, &id);
    check(isSignaled(thread), "a thread that notifies the DLLs exits");
    check(same(GetEvents(), "TBXRFtbx"), "a thread notifies the DLLs when it starts and exits: TLS callbacks, DllMain, the exe's TLS callbacks");
    check(flsCalls == 1 && flsSum == 0x1234 && flsThread == id, "a thread's FLS callbacks run on it when it exits, before DLL_THREAD_DETACH");
    CloseHandle(thread);

    FlsFree(flsIndex);
    check(flsCalls == 1, "an exited thread's FLS values are gone");
}

static void testStaticTls(void) {
    int *mine = GetTlsBlock();
    HANDLE thread;

    *mine = 111;
    thread = CreateThread(0, 0, useTls, 0, 0, 0);
    check(isSignaled(thread) && threadBlock != 0 && threadBlock != mine, "each thread has its own static TLS block");
    check(threadBlockInitial == 0x22222222 && *mine == 111, "a thread's static TLS block starts as the image's template");
    CloseHandle(thread);
}

static void testTlsAndFlsAcrossThreads(void) {
    HANDLE event = CreateEventW(0, 0, 0, 0);
    HANDLE thread;
    DWORD self = GetCurrentThreadId();

    tlsIndex = TlsAlloc();
    flsIndex = FlsAlloc(flsCallback);
    flsCalls = 0;
    flsSum = 0;

    thread = CreateThread(0, 0, holdValues, event, 0, 0);
    Sleep(1);
    FlsSetValue(flsIndex, (void *)0x66);

    check(FlsFree(flsIndex) && flsCalls == 2 && flsSum == 0x55 + 0x66 && flsThread == self, "FlsFree calls the callback for every thread's value, on the caller");
    check(TlsFree(tlsIndex), "TlsFree while another thread has a value");

    SetEvent(event);
    check(isSignaled(thread) && tlsAfterFree == 0, "TlsFree clears the value in every thread");
    check(flsCalls == 2, "FlsFree's values aren't called back again when a thread exits");

    CloseHandle(thread);
    CloseHandle(event);
}

static void testSuspendedCreation(void) {
    HANDLE thread;

    ran = 0;
    ClearEvents();
    thread = CreateThread(0, 0, setRan, 0, CREATE_SUSPENDED, 0);
    Sleep(1);

    check(thread != 0 && !ran && GetEvents()[0] == 0 && exitCodeOf(thread) == STILL_ACTIVE, "CREATE_SUSPENDED: the thread doesn't start");
    check(SuspendThread(thread) == 1, "SuspendThread returns the previous suspend count");
    check(ResumeThread(thread) == 2 && ResumeThread(thread) == 1, "ResumeThread returns the previous suspend count");
    check(isSignaled(thread) && ran, "a resumed thread starts");
    check(same(GetEvents(), "TBXtbx"), "a thread created suspended notifies the DLLs once it starts");
    CloseHandle(thread);
}

static void testSuspendRunning(void) {
    HANDLE thread;
    LONG before;

    stop = 0;
    spins = 0;
    thread = CreateThread(0, 0, spinner, 0, 0, 0);
    Sleep(1);
    check(spins != 0, "a spinning thread runs while another sleeps");

    check(SuspendThread(thread) == 0, "SuspendThread on a thread waiting for its turn");
    before = spins;
    Sleep(1);
    check(spins == before, "a suspended thread doesn't run");

    check(ResumeThread(thread) == 1, "ResumeThread on a suspended spinning thread");
    Sleep(1);
    check(spins != before, "a resumed thread runs again");

    stop = 1;
    check(isSignaled(thread), "the spinning thread exits");
    CloseHandle(thread);
}

static void testSelfSuspend(void) {
    HANDLE thread = CreateThread(0, 0, suspendSelf, 0, 0, 0);

    Sleep(1);
    check(!afterSuspend && exitCodeOf(thread) == STILL_ACTIVE, "a thread can suspend itself");
    check(ResumeThread(thread) == 1 && isSignaled(thread) && afterSuspend && exitCodeOf(thread) == 4, "a thread that suspended itself goes on once resumed");
    CloseHandle(thread);
}

static void testSuspendLimit(void) {
    HANDLE thread = CreateThread(0, 0, setRan, 0, CREATE_SUSPENDED, 0);
    int ok = 1;
    DWORD i;

    for (i = 1; i < 127; i++)
        ok &= SuspendThread(thread) == i;

    SetLastError(0);
    check(ok && SuspendThread(thread) == 0xFFFFFFFF && GetLastError() == ERROR_SIGNAL_REFUSED, "a thread can be suspended 127 times at most");

    for (i = 127; i > 0; i--)
        ok &= ResumeThread(thread) == i;

    check(ok && isSignaled(thread), "a thread suspended 127 times runs once resumed as often");
    CloseHandle(thread);
}

static void testContexts(void) {
    HANDLE thread = CreateThread(0, 0, returnParameter, (void *)5, CREATE_SUSPENDED, 0);
    HANDLE event = CreateEventW(0, 0, 0, 0);
    size_t image = (size_t)GetModuleHandleW(0);

    *(DWORD *)(context + FLAGS_AT) = CONTEXT_CONTROL | CONTEXT_INTEGER;
    check(GetThreadContext(thread, context) && readContext(START_AT) == (size_t)returnParameter && readContext(PARAMETER_AT) == 5,
          "a new suspended thread's context has its procedure and argument, as RtlUserThreadStart gets them");

    writeContext(PARAMETER_AT, 77);
    check(SetThreadContext(thread, context), "SetThreadContext on a suspended thread");
    ResumeThread(thread);
    check(isSignaled(thread) && exitCodeOf(thread) == 77, "a thread runs with the context set while it was suspended");
    CloseHandle(thread);

    thread = CreateThread(0, 0, waitForEvent, event, 0, 0);
    Sleep(1);
    SuspendThread(thread);
    *(DWORD *)(context + FLAGS_AT) = CONTEXT_CONTROL | CONTEXT_INTEGER;
    check(GetThreadContext(thread, context) && readContext(IP_AT) > image && readContext(IP_AT) < image + 0x100000,
          "a waiting thread's context is in its code, where its wait returns to");

    ResumeThread(thread);
    SetEvent(event);
    check(isSignaled(thread) && exitCodeOf(thread) == 3, "a thread whose context was read goes on");
    CloseHandle(thread);
    CloseHandle(event);
}

static void testOpenThread(void) {
    GET_THREAD_ID getThreadId = (GET_THREAD_ID)GetProcAddress(GetModuleHandleW(L"kernel32.dll"), "GetThreadId");
    HANDLE event = CreateEventW(0, 0, 0, 0);
    DWORD id = 0;
    HANDLE thread = CreateThread(0, 0, waitForEvent, event, 0, &id);
    HANDLE opened = OpenThread(SYNCHRONIZE, 0, id);
    HANDLE self = OpenThread(SYNCHRONIZE, 0, GetCurrentThreadId());

    check(opened != 0 && getThreadId != 0 && getThreadId(opened) == id, "OpenThread opens a thread by its ID");
    check(self != 0 && getThreadId != 0 && getThreadId(self) == GetCurrentThreadId(), "OpenThread opens the calling thread");

    SetEvent(event);
    check(WaitForSingleObject(opened, INFINITE) == WAIT_OBJECT_0, "a handle from OpenThread can be waited on");

    CloseHandle(opened);
    CloseHandle(self);
    CloseHandle(thread);
    CloseHandle(event);

    SetLastError(0);
    check(OpenThread(SYNCHRONIZE, 0, id) == 0 && GetLastError() == ERROR_INVALID_PARAMETER, "OpenThread of a thread that has exited");
}

static void testDisableThreadLibraryCalls(void) {
    HANDLE thread;

    check(DisableCalls(), "DisableThreadLibraryCalls");
    ClearEvents();
    thread = CreateThread(0, 0, recordOnly, 0, 0, 0);
    check(isSignaled(thread) && same(GetEvents(), "XRx"), "after DisableThreadLibraryCalls, only the exe's TLS callbacks hear of threads");
    CloseHandle(thread);
}

void mainCRTStartup(void) {
    HANDLE spinning;

    out = GetStdHandle(STD_OUTPUT_HANDLE);

    check(same(GetEvents(), "PAE"), "the DLL and then the exe are initialized before the entry point");

    testNotifications();
    testStaticTls();
    testTlsAndFlsAcrossThreads();
    testSuspendedCreation();
    testSuspendRunning();
    testSelfSuspend();
    testSuspendLimit();
    testContexts();
    testOpenThread();
    testDisableThreadLibraryCalls();

    // ExitProcess ends these at once: one running, one that never started. ThreadDll.dll
    // checks that neither said goodbye, and prints the result.
    stop = 0;
    spinning = CreateThread(0, 0, spinner, 0, 0, 0);
    CreateThread(0, 0, setRan, 0, CREATE_SUSPENDED, 0);
    Sleep(1);

    SetExitChecks(failures == 0 ? "All thread control checks passed.\r\n" : 0, spinning);
    ExitProcess(failures);
}
