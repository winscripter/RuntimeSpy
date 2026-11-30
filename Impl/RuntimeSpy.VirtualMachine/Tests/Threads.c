// Compile with (i386, no CRT):
// gcc -m32 Threads.c -o Threads.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe Threads.c -o Threads64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: prints "All thread checks passed." and exits with code
// 0. Each failed check prints "FAIL <name>", and the exit code is the number of
// failures.
//
// Checks CreateThread, ExitThread, GetExitCodeThread, GetThreadId, waiting on threads,
// each thread's own ID, TEB, stack and last error, threads taking turns without waiting
// (preemption), SwitchToThread and Sleep(0), exceptions inside a thread, and the process
// living on after its main thread exits, until its last thread does.

#include <stddef.h> // size_t. A freestanding header, so it needs no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef long LONG;
typedef int BOOL;
typedef DWORD(__stdcall *THREAD_START_ROUTINE)(void *);

#define STD_OUTPUT_HANDLE ((DWORD)-11)
#define INFINITE 0xFFFFFFFF
#define WAIT_OBJECT_0 0
#define WAIT_TIMEOUT 0x102
#define STILL_ACTIVE 259
#define STACK_SIZE_PARAM_IS_A_RESERVATION 0x10000
#define DUPLICATE_SAME_ACCESS 0x2
#define EXCEPTION_CONTINUE_EXECUTION (-1)
#define EXCEPTION_CONTINUE_SEARCH 0
#define ERROR_INVALID_HANDLE 6

#ifdef _WIN64
#define TEB_STACK_BASE 0x08
#define TEB_STACK_LIMIT 0x10
#define TEB_SELF 0x30
#define TEB_THREAD_ID 0x48
#define TEB_DEALLOCATION_STACK 0x1478
#else
#define TEB_EXCEPTION_LIST 0x00
#define TEB_STACK_BASE 0x04
#define TEB_STACK_LIMIT 0x08
#define TEB_SELF 0x18
#define TEB_THREAD_ID 0x24
#define TEB_DEALLOCATION_STACK 0xE0C
#endif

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
typedef DWORD(__stdcall *GET_THREAD_ID)(HANDLE);

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) DWORD __stdcall GetLastError(void);
__declspec(dllimport) void __stdcall SetLastError(DWORD dwErrCode);
__declspec(dllimport) HANDLE __stdcall CreateThread(void *lpThreadAttributes, size_t dwStackSize, THREAD_START_ROUTINE lpStartAddress, void *lpParameter,
                                                    DWORD dwCreationFlags, DWORD *lpThreadId);
// Declared without noreturn on purpose: the checks make sure nothing after it runs.
__declspec(dllimport) void __stdcall ExitThread(DWORD dwExitCode);
__declspec(dllimport) BOOL __stdcall GetExitCodeThread(HANDLE hThread, DWORD *lpExitCode);
__declspec(dllimport) DWORD __stdcall GetCurrentThreadId(void);
__declspec(dllimport) HANDLE __stdcall GetCurrentThread(void);
__declspec(dllimport) HANDLE __stdcall GetCurrentProcess(void);
__declspec(dllimport) BOOL __stdcall DuplicateHandle(HANDLE hSourceProcessHandle, HANDLE hSourceHandle, HANDLE hTargetProcessHandle, HANDLE *lpTargetHandle,
                                                     DWORD dwDesiredAccess, BOOL bInheritHandle, DWORD dwOptions);
__declspec(dllimport) BOOL __stdcall CloseHandle(HANDLE hObject);
__declspec(dllimport) DWORD __stdcall WaitForSingleObject(HANDLE hHandle, DWORD dwMilliseconds);
__declspec(dllimport) DWORD __stdcall WaitForMultipleObjects(DWORD nCount, const HANDLE *lpHandles, BOOL bWaitAll, DWORD dwMilliseconds);
__declspec(dllimport) HANDLE __stdcall CreateEventW(void *lpEventAttributes, BOOL bManualReset, BOOL bInitialState, const unsigned short *lpName);
__declspec(dllimport) BOOL __stdcall SetEvent(HANDLE hEvent);
__declspec(dllimport) void __stdcall Sleep(DWORD dwMilliseconds);
__declspec(dllimport) BOOL __stdcall SwitchToThread(void);
__declspec(dllimport) void *__stdcall AddVectoredExceptionHandler(DWORD First, VECTORED_HANDLER Handler);
__declspec(dllimport) DWORD __stdcall RemoveVectoredExceptionHandler(void *Handle);
__declspec(dllimport) void __stdcall RaiseException(DWORD dwExceptionCode, DWORD dwExceptionFlags, DWORD nNumberOfArguments, const size_t *lpArguments);
__declspec(dllimport) HANDLE __stdcall GetModuleHandleW(const wchar_t *lpModuleName);
__declspec(dllimport) void *__stdcall GetProcAddress(HANDLE hModule, const char *lpProcName);

static HANDLE out;
static volatile unsigned int failures;

// What a thread saw of itself.
typedef struct {
    volatile int ran;
    DWORD id;
    size_t tebId;
    size_t tebSelf;
    size_t base;
    size_t limit;
    size_t bottom;
    size_t local;
    size_t exceptionList;
    DWORD lastError;
} THREAD_INFO;

static THREAD_INFO info;
static THREAD_INFO reserved;
static THREAD_INFO committed;
static THREAD_INFO grown;

static volatile int afterExit;
static volatile LONG stop;
static volatile LONG spins;
static volatile int ran;
static volatile int woke;
static volatile int order[3];
static volatile int orderCount;
static volatile int handled;
static volatile DWORD handlerThread;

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

static void record(THREAD_INFO *target) {
    volatile int local = 0;

    target->ran = 1;
    target->id = GetCurrentThreadId();
    target->tebId = readTeb(TEB_THREAD_ID);
    target->tebSelf = readTeb(TEB_SELF);
    target->base = readTeb(TEB_STACK_BASE);
    target->limit = readTeb(TEB_STACK_LIMIT);
    target->bottom = readTeb(TEB_DEALLOCATION_STACK);
    target->local = (size_t)&local;
#ifndef _WIN64
    target->exceptionList = readTeb(TEB_EXCEPTION_LIST);
#endif
}

static int isSignaled(HANDLE handle) {
    return WaitForSingleObject(handle, INFINITE) == WAIT_OBJECT_0;
}

static DWORD exitCodeOf(HANDLE thread) {
    DWORD code = 0xDEADBEEF;
    GetExitCodeThread(thread, &code);
    return code;
}

// Thread procedures.

static DWORD __stdcall recordAndDouble(void *parameter) {
    record(&info);
    return (DWORD)(size_t)parameter * 2;
}

static void exitFromDeep(int depth) {
    if (depth == 0) {
        ExitThread(7);
        afterExit = 1;
        return;
    }

    exitFromDeep(depth - 1);
    afterExit = 1;
}

static DWORD __stdcall exitEarly(void *parameter) {
    exitFromDeep(3);
    afterExit = 1;
    return 1;
}

static DWORD __stdcall setOwnLastError(void *parameter) {
    SetLastError(222);
    Sleep(1);
    info.lastError = GetLastError();
    return 0;
}

static DWORD __stdcall recordOnly(void *parameter) {
    record((THREAD_INFO *)parameter);
    return 0;
}

// About 1 KiB of stack per level, touched every time, so the stack grows over its guard page.
static int recurse(int depth) {
    volatile char buffer[1024];

    buffer[0] = (char)depth;

    if (depth == 0) {
        grown.limit = readTeb(TEB_STACK_LIMIT);
        return 0;
    }

    return recurse(depth - 1) + buffer[0];
}

static DWORD __stdcall growStack(void *parameter) {
    record(&grown);
    recurse(100);
    return 11;
}

static DWORD __stdcall spinner(void *parameter) {
    while (!stop)
        spins++;

    return 0;
}

static DWORD __stdcall setRan(void *parameter) {
    ran = 1;
    return 0;
}

static DWORD __stdcall appendOrder(void *parameter) {
    order[orderCount++] = (int)(size_t)parameter;
    return (DWORD)(size_t)parameter * 2;
}

static DWORD __stdcall sleeper(void *parameter) {
    Sleep(50);
    woke = 1;
    return 5;
}

static DWORD __stdcall waitForEvent(void *event) {
    return WaitForSingleObject((HANDLE)event, INFINITE) == WAIT_OBJECT_0 ? 3 : 99;
}

static LONG __stdcall handler(EXCEPTION_POINTERS *pointers) {
    if (pointers->ExceptionRecord->ExceptionCode != 0xE0000002)
        return EXCEPTION_CONTINUE_SEARCH;

    handled++;
    handlerThread = GetCurrentThreadId();
    return EXCEPTION_CONTINUE_EXECUTION;
}

static DWORD __stdcall raiseInThread(void *parameter) {
    RaiseException(0xE0000002, 0, 0, 0);
    return 9;
}

// Checks.

static void testCreateAndWait(void) {
    DWORD id = 0;
    DWORD code = 0;
    GET_THREAD_ID getThreadId = (GET_THREAD_ID)GetProcAddress(GetModuleHandleW(L"kernel32.dll"), "GetThreadId");
    HANDLE thread = CreateThread(0, 0, recordAndDouble, (void *)21, 0, &id);

    check(thread != 0 && id != 0 && id != GetCurrentThreadId(), "CreateThread returns a handle and a new thread ID");
    check(GetExitCodeThread(thread, &code) && code == STILL_ACTIVE && !info.ran, "a new thread hasn't run yet: STILL_ACTIVE");
    check(WaitForSingleObject(thread, INFINITE) == WAIT_OBJECT_0 && info.ran, "waiting for a thread ends once it exits");
    check(exitCodeOf(thread) == 42, "a thread's exit code is its procedure's return value");
    check(info.id == id && info.tebId == id, "a thread runs with its own ID, also in its TEB");
    check(info.tebSelf != readTeb(TEB_SELF), "a thread has its own TEB");
    check(info.bottom < info.limit && info.limit <= info.local && info.local < info.base && info.base != readTeb(TEB_STACK_BASE),
          "a thread runs on its own stack");
#ifndef _WIN64
    check(info.exceptionList == 0xFFFFFFFF, "a new thread's exception handler chain is empty");
#endif
    check(getThreadId != 0 && getThreadId(thread) == id, "GetThreadId of a thread handle");
    check(getThreadId != 0 && getThreadId(GetCurrentThread()) == GetCurrentThreadId(), "GetThreadId of the current-thread pseudo-handle");
    check(WaitForSingleObject(thread, 0) == WAIT_OBJECT_0, "an exited thread stays signaled");
    check(CloseHandle(thread), "a thread handle can be closed after the thread exited");

    SetLastError(0);
    check(!GetExitCodeThread(thread, &code) && GetLastError() == ERROR_INVALID_HANDLE, "a closed thread handle is invalid");
}

static void testExitThread(void) {
    HANDLE thread = CreateThread(0, 0, exitEarly, 0, 0, 0);

    check(isSignaled(thread) && exitCodeOf(thread) == 7 && !afterExit, "ExitThread ends the thread at once, with its exit code");
    CloseHandle(thread);
}

static void testLastError(void) {
    HANDLE thread = CreateThread(0, 0, setOwnLastError, 0, 0, 0);

    SetLastError(111);
    WaitForSingleObject(thread, INFINITE);
    check(GetLastError() == 111 && info.lastError == 222, "each thread has its own last error");
    CloseHandle(thread);
}

static void testStacks(void) {
    size_t mainReserve = readTeb(TEB_STACK_BASE) - readTeb(TEB_DEALLOCATION_STACK);
    HANDLE thread = CreateThread(0, 256 * 1024, recordOnly, &reserved, STACK_SIZE_PARAM_IS_A_RESERVATION, 0);

    check(isSignaled(thread) && reserved.base - reserved.bottom == 256 * 1024, "STACK_SIZE_PARAM_IS_A_RESERVATION sets the reservation");
    CloseHandle(thread);

    thread = CreateThread(0, 64 * 1024, recordOnly, &committed, 0, 0);
    check(isSignaled(thread) && committed.base - committed.limit == 64 * 1024 && committed.base - committed.bottom == mainReserve,
          "a stack size without the flag is what's committed, with the default reservation");
    CloseHandle(thread);

    thread = CreateThread(0, 0, growStack, 0, 0, 0);
    check(isSignaled(thread) && exitCodeOf(thread) == 11 && grown.limit <= grown.base - 100 * 1024 && grown.limit > grown.bottom,
          "a thread's stack grows over its guard page");
    CloseHandle(thread);
}

static void testPreemption(void) {
    HANDLE thread = CreateThread(0, 0, spinner, 0, 0, 0);
    volatile int i;

    // Neither thread ever waits, so only running out of its quantum lets the other run.
    for (i = 0; spins == 0 && i < 10000000; i++)
        ;

    check(spins != 0, "threads that never wait take turns");

    stop = 1;
    check(isSignaled(thread), "a spinning thread sees another thread's write");
    CloseHandle(thread);
}

static void testYield(void) {
    HANDLE thread;

    check(!SwitchToThread(), "SwitchToThread with no other thread ready");

    thread = CreateThread(0, 0, setRan, 0, 0, 0);
    check(SwitchToThread() && ran, "SwitchToThread lets a ready thread run");
    CloseHandle(thread);

    ran = 0;
    thread = CreateThread(0, 0, setRan, 0, 0, 0);
    Sleep(0);
    check(ran, "Sleep(0) lets a ready thread run");
    CloseHandle(thread);
}

static void testSeveralThreads(void) {
    HANDLE threads[3];
    int i;

    for (i = 0; i < 3; i++)
        threads[i] = CreateThread(0, 0, appendOrder, (void *)(size_t)(i + 1), 0, 0);

    check(WaitForMultipleObjects(3, threads, 1, INFINITE) == WAIT_OBJECT_0, "waiting for several threads to exit");
    check(exitCodeOf(threads[0]) == 2 && exitCodeOf(threads[1]) == 4 && exitCodeOf(threads[2]) == 6, "each thread has its own exit code");
    check(orderCount == 3 && order[0] == 1 && order[1] == 2 && order[2] == 3, "threads run in the order they became ready");

    for (i = 0; i < 3; i++)
        CloseHandle(threads[i]);
}

static void testBlockedThreads(void) {
    HANDLE event = CreateEventW(0, 0, 0, 0);
    HANDLE thread = CreateThread(0, 0, sleeper, 0, 0, 0);

    check(WaitForSingleObject(thread, 10) == WAIT_TIMEOUT && !woke, "a wait for a sleeping thread times out");
    check(isSignaled(thread) && woke && exitCodeOf(thread) == 5, "a sleeping thread wakes and exits");
    CloseHandle(thread);

    thread = CreateThread(0, 0, waitForEvent, event, 0, 0);
    Sleep(1);
    check(exitCodeOf(thread) == STILL_ACTIVE, "a thread waiting for an event stays blocked");
    SetEvent(event);
    check(isSignaled(thread) && exitCodeOf(thread) == 3, "another thread's SetEvent wakes it");
    CloseHandle(thread);
    CloseHandle(event);
}

static void testExceptions(void) {
    void *vectored = AddVectoredExceptionHandler(1, handler);
    DWORD id = 0;
    HANDLE thread = CreateThread(0, 0, raiseInThread, 0, 0, &id);

    check(isSignaled(thread) && exitCodeOf(thread) == 9 && handled == 1 && handlerThread == id, "an exception in a thread is dispatched on that thread");
    CloseHandle(thread);
    RemoveVectoredExceptionHandler(vectored);
}

// Runs once the main thread has exited: the process lives on until its last thread
// exits, whose exit code becomes the process's.
static DWORD __stdcall finish(void *mainThread) {
    check(isSignaled((HANDLE)mainThread) && exitCodeOf((HANDLE)mainThread) == 77, "the main thread can exit while another thread runs");

    if (failures == 0)
        print("All thread checks passed.\r\n");

    return failures;
}

void mainCRTStartup(void) {
    HANDLE mainThread = 0;

    out = GetStdHandle(STD_OUTPUT_HANDLE);

    testCreateAndWait();
    testExitThread();
    testLastError();
    testStacks();
    testPreemption();
    testYield();
    testSeveralThreads();
    testBlockedThreads();
    testExceptions();

    check(DuplicateHandle(GetCurrentProcess(), GetCurrentThread(), GetCurrentProcess(), &mainThread, 0, 0, DUPLICATE_SAME_ACCESS),
          "DuplicateHandle of the current-thread pseudo-handle");
    CreateThread(0, 0, finish, mainThread, 0, 0);
    ExitThread(77);
    print("FAIL the main thread goes on after ExitThread\r\n");
}
