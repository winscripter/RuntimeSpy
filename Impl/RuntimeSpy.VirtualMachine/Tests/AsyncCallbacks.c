// Compile with (i386, no CRT):
// gcc -m32 AsyncCallbacks.c -o AsyncCallbacks.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe AsyncCallbacks.c -o AsyncCallbacks64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: prints "All async callback checks passed." and exits with
// code 0. Each failed check prints "FAIL <name>", and the exit code is the number of
// failures.
//
// Checks user-mode APCs (QueueUserAPC, alertable and non-alertable waits, APCs before a
// new thread's procedure) and thread-pool timers (one-shot, periodic, absolute due times,
// cancelling, closing, and waiting for a callback), which fire on the VM's clock.
//
// The thread-pool functions are Vista's, newer than 32-bit MinGW's import library, so
// they're looked up with GetProcAddress.

#include <stddef.h> // size_t and wchar_t. Freestanding headers, so they need no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef long LONG;
typedef int BOOL;
typedef DWORD(__stdcall *THREAD_START_ROUTINE)(void *);
typedef void(__stdcall *APC_FUNCTION)(size_t);
typedef void(__stdcall *TIMER_CALLBACK)(void *instance, void *context, void *timer);
typedef void *(__stdcall *CREATE_TIMER)(TIMER_CALLBACK, void *, void *);
typedef void(__stdcall *SET_TIMER)(void *, const long long *, DWORD, DWORD);
typedef BOOL(__stdcall *IS_TIMER_SET)(void *);
typedef void(__stdcall *WAIT_FOR_TIMER)(void *, BOOL);
typedef void(__stdcall *CLOSE_TIMER)(void *);

#define STD_OUTPUT_HANDLE ((DWORD)-11)
#define INFINITE 0xFFFFFFFF
#define WAIT_OBJECT_0 0
#define WAIT_IO_COMPLETION 0xC0
#define STILL_ACTIVE 259
#define CREATE_SUSPENDED 0x4
#define MILLISECOND (-10000LL) // A relative FILETIME of 1 ms.

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) HANDLE __stdcall CreateThread(void *lpThreadAttributes, size_t dwStackSize, THREAD_START_ROUTINE lpStartAddress, void *lpParameter,
                                                    DWORD dwCreationFlags, DWORD *lpThreadId);
__declspec(dllimport) DWORD __stdcall ResumeThread(HANDLE hThread);
__declspec(dllimport) BOOL __stdcall GetExitCodeThread(HANDLE hThread, DWORD *lpExitCode);
__declspec(dllimport) DWORD __stdcall GetCurrentThreadId(void);
__declspec(dllimport) HANDLE __stdcall GetCurrentThread(void);
__declspec(dllimport) BOOL __stdcall CloseHandle(HANDLE hObject);
__declspec(dllimport) DWORD __stdcall WaitForSingleObject(HANDLE hHandle, DWORD dwMilliseconds);
__declspec(dllimport) DWORD __stdcall WaitForSingleObjectEx(HANDLE hHandle, DWORD dwMilliseconds, BOOL bAlertable);
__declspec(dllimport) HANDLE __stdcall CreateEventW(void *lpEventAttributes, BOOL bManualReset, BOOL bInitialState, const wchar_t *lpName);
__declspec(dllimport) BOOL __stdcall SetEvent(HANDLE hEvent);
__declspec(dllimport) void __stdcall Sleep(DWORD dwMilliseconds);
__declspec(dllimport) DWORD __stdcall SleepEx(DWORD dwMilliseconds, BOOL bAlertable);
__declspec(dllimport) DWORD __stdcall QueueUserAPC(APC_FUNCTION pfnAPC, HANDLE hThread, size_t dwData);
__declspec(dllimport) DWORD __stdcall GetTickCount(void);
__declspec(dllimport) void __stdcall GetSystemTimeAsFileTime(long long *lpSystemTimeAsFileTime);
__declspec(dllimport) HANDLE __stdcall GetModuleHandleW(const wchar_t *lpModuleName);
__declspec(dllimport) void *__stdcall GetProcAddress(HANDLE hModule, const char *lpProcName);
__declspec(dllimport) __attribute__((noreturn)) void __stdcall ExitProcess(unsigned int uExitCode);

static HANDLE out;
static unsigned int failures;

static CREATE_TIMER createTimer;
static SET_TIMER setTimer;
static IS_TIMER_SET isTimerSet;
static WAIT_FOR_TIMER waitForTimer;
static CLOSE_TIMER closeTimer;

// What APCs and callbacks did, in order.
static volatile char log[32];
static volatile int logLength;
static volatile size_t apcSum;
static volatile DWORD apcThread;
static volatile DWORD waitResult;
static HANDLE event;

static volatile int fired;
static volatile DWORD firedAt;
static volatile DWORD callbackThread;
static volatile void *callbackContext;
static volatile void *callbackTimer;
static volatile void *callbackInstance;
static volatile int slowStarted;
static volatile int slowFinished;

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

static void record(char c) {
    if (logLength < 31) {
        log[logLength++] = c;
        log[logLength] = 0;
    }
}

static void clearLog(void) {
    logLength = 0;
    log[0] = 0;
}

static int logIs(const char *expected) {
    int i;

    for (i = 0; expected[i] != 0; i++) {
        if (log[i] != expected[i])
            return 0;
    }

    return log[i] == 0;
}

static int isSignaled(HANDLE handle) {
    return WaitForSingleObject(handle, INFINITE) == WAIT_OBJECT_0;
}

static DWORD exitCodeOf(HANDLE thread) {
    DWORD code = 0xDEADBEEF;
    GetExitCodeThread(thread, &code);
    return code;
}

// APCs.

static void __stdcall apc(size_t argument) {
    record((char)('0' + argument));
    apcSum += argument;
    apcThread = GetCurrentThreadId();
}

static DWORD __stdcall sleepAlertably(void *parameter) {
    waitResult = SleepEx(INFINITE, 1);
    return 0;
}

static DWORD __stdcall waitAlertably(void *parameter) {
    waitResult = WaitForSingleObjectEx(event, INFINITE, 1);
    return 0;
}

static DWORD __stdcall waitNotAlertably(void *parameter) {
    waitResult = WaitForSingleObject(event, INFINITE);
    return SleepEx(0, 1);
}

static DWORD __stdcall recordProcedure(void *parameter) {
    record('P');
    return 0;
}

static void testApcs(void) {
    DWORD id = 0;
    HANDLE thread;

    clearLog();
    check(QueueUserAPC(apc, GetCurrentThread(), 1) && QueueUserAPC(apc, GetCurrentThread(), 2), "QueueUserAPC to the calling thread");
    Sleep(1);
    check(logLength == 0, "a wait that isn't alertable leaves APCs queued");
    check(SleepEx(0, 1) == WAIT_IO_COMPLETION && logIs("12") && apcThread == GetCurrentThreadId(), "an alertable wait runs the queued APCs in order");
    check(SleepEx(0, 1) == 0, "an alertable wait with no APCs queued doesn't end early");

    apcSum = 0;
    thread = CreateThread(0, 0, sleepAlertably, 0, 0, &id);
    Sleep(1);
    check(exitCodeOf(thread) == STILL_ACTIVE, "a thread sleeps alertably");
    check(QueueUserAPC(apc, thread, 7), "QueueUserAPC to another thread");
    check(isSignaled(thread) && waitResult == WAIT_IO_COMPLETION && apcSum == 7 && apcThread == id,
          "an APC wakes a thread sleeping alertably, and runs on it");
    CloseHandle(thread);

    event = CreateEventW(0, 0, 0, 0);
    apcSum = 0;
    thread = CreateThread(0, 0, waitAlertably, 0, 0, &id);
    Sleep(1);
    QueueUserAPC(apc, thread, 3);
    check(isSignaled(thread) && waitResult == WAIT_IO_COMPLETION && apcSum == 3 && apcThread == id,
          "an APC ends an alertable WaitForSingleObjectEx with WAIT_IO_COMPLETION");
    CloseHandle(thread);

    apcSum = 0;
    thread = CreateThread(0, 0, waitNotAlertably, 0, 0, &id);
    Sleep(1);
    QueueUserAPC(apc, thread, 4);
    Sleep(1);
    check(apcSum == 0 && exitCodeOf(thread) == STILL_ACTIVE, "an APC doesn't end a wait that isn't alertable");
    SetEvent(event);
    check(isSignaled(thread) && waitResult == WAIT_OBJECT_0 && exitCodeOf(thread) == WAIT_IO_COMPLETION && apcSum == 4,
          "the APC runs at the thread's next alertable wait");
    CloseHandle(thread);

    SetEvent(event);
    QueueUserAPC(apc, GetCurrentThread(), 5);
    apcSum = 0;
    check(WaitForSingleObjectEx(event, 0, 1) == WAIT_OBJECT_0 && apcSum == 0, "a signaled object ends an alertable wait before a queued APC does");
    check(SleepEx(0, 1) == WAIT_IO_COMPLETION && apcSum == 5, "the APC runs at the next alertable wait");

    clearLog();
    thread = CreateThread(0, 0, recordProcedure, 0, CREATE_SUSPENDED, 0);
    QueueUserAPC(apc, thread, 9);
    ResumeThread(thread);
    check(isSignaled(thread) && logIs("9P"), "APCs queued to a thread before it starts run before its procedure");
    check(QueueUserAPC(apc, thread, 1) == 0, "QueueUserAPC to a thread that has exited fails");
    CloseHandle(thread);
    CloseHandle(event);
}

// Thread-pool timers.

static void __stdcall timerCallback(void *instance, void *context, void *timer) {
    fired++;
    firedAt = GetTickCount();
    callbackThread = GetCurrentThreadId();
    callbackContext = context;
    callbackTimer = timer;
    callbackInstance = instance;
    record((char)(size_t)context);
}

static void __stdcall slowCallback(void *instance, void *context, void *timer) {
    slowStarted = 1;
    Sleep(20);
    slowFinished = 1;
}

static void setRelative(void *timer, int milliseconds, DWORD period) {
    long long due = milliseconds * MILLISECOND;
    setTimer(timer, &due, period, 0);
}

static void testTimers(void) {
    void *timer;
    void *other;
    DWORD setAt;
    long long due;

    timer = createTimer(timerCallback, (void *)'a', 0);
    check(timer != 0 && !isTimerSet(timer), "CreateThreadpoolTimer");

    setAt = GetTickCount();
    setRelative(timer, 10, 0);
    check(isTimerSet(timer), "IsThreadpoolTimerSet of a set timer");
    Sleep(5);
    check(fired == 0, "a timer doesn't fire before it's due");
    Sleep(10);
    check(fired == 1 && firedAt - setAt >= 10 && firedAt - setAt <= 11, "a timer fires once it's due, on the VM's clock");
    check(callbackThread != 0 && callbackThread != GetCurrentThreadId(), "a timer's callback runs on a thread-pool thread");
    check(callbackContext == (void *)'a' && callbackTimer == timer && callbackInstance != 0, "a timer's callback gets the context and the timer");
    check(!isTimerSet(timer), "a one-shot timer isn't set after it fired");

    fired = 0;
    setRelative(timer, 10, 10);
    Sleep(55);
    check(fired == 5, "a periodic timer fires every period");
    setTimer(timer, 0, 0, 0);
    Sleep(30);
    check(fired == 5 && !isTimerSet(timer), "setting a timer to NULL cancels it");

    fired = 0;
    GetSystemTimeAsFileTime(&due);
    due += 10 * 10000;
    setTimer(timer, &due, 0, 0);
    Sleep(5);
    check(fired == 0, "a timer due at an absolute time doesn't fire early");
    Sleep(10);
    check(fired == 1, "a timer due at an absolute time fires then");

    clearLog();
    other = createTimer(timerCallback, (void *)'b', 0);
    setRelative(timer, 20, 0);
    setRelative(other, 10, 0);
    Sleep(30);
    check(logIs("ba"), "timers fire in the order they're due");

    fired = 0;
    setRelative(other, 10, 0);
    closeTimer(other);
    Sleep(20);
    check(fired == 0, "closing a timer cancels it");
    closeTimer(timer);

    timer = createTimer(slowCallback, 0, 0);
    due = 0;
    setTimer(timer, &due, 0, 0);
    Sleep(1);
    check(slowStarted && !slowFinished, "a timer due at time 0 fires at once");
    waitForTimer(timer, 0);
    check(slowFinished, "WaitForThreadpoolTimerCallbacks waits for the running callback");
    closeTimer(timer);
}

void mainCRTStartup(void) {
    HANDLE kernel32 = GetModuleHandleW(L"kernel32.dll");

    out = GetStdHandle(STD_OUTPUT_HANDLE);

    createTimer = (CREATE_TIMER)GetProcAddress(kernel32, "CreateThreadpoolTimer");
    setTimer = (SET_TIMER)GetProcAddress(kernel32, "SetThreadpoolTimer");
    isTimerSet = (IS_TIMER_SET)GetProcAddress(kernel32, "IsThreadpoolTimerSet");
    waitForTimer = (WAIT_FOR_TIMER)GetProcAddress(kernel32, "WaitForThreadpoolTimerCallbacks");
    closeTimer = (CLOSE_TIMER)GetProcAddress(kernel32, "CloseThreadpoolTimer");

    testApcs();

    if (createTimer != 0 && setTimer != 0 && isTimerSet != 0 && waitForTimer != 0 && closeTimer != 0)
        testTimers();
    else
        check(0, "the thread-pool timer functions exist");

    if (failures == 0)
        print("All async callback checks passed.\r\n");

    ExitProcess(failures);
}
