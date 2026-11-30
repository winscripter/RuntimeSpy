// Compile with (i386, no CRT):
// gcc -m32 Locks.c -o Locks.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe Locks.c -o Locks64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: prints "All lock checks passed." and exits with code 0.
// Each failed check prints "FAIL <name>", and the exit code is the number of failures.
//
// Checks locks between threads: critical sections (waiters in LockCount, handing a
// released one to the thread that waited longest, a counter that stays right under
// contention), SRW locks (shared holders together, a reader queuing behind a waiting
// writer), condition variables (producer and consumer, waking one or all, a timed-out
// sleeper waiting for its lock), mutexes (ownership, recursion, abandonment, names), and
// a deadlock between two threads, reported to the one that blocked last.

#include <stddef.h> // size_t and wchar_t. Freestanding headers, so they need no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef long LONG;
typedef int BOOL;
typedef DWORD(__stdcall *THREAD_START_ROUTINE)(void *);
typedef HANDLE(__stdcall *CREATE_MUTEX_EX_W)(void *, const wchar_t *, DWORD, DWORD);

#define STD_OUTPUT_HANDLE ((DWORD)-11)
#define INFINITE 0xFFFFFFFF
#define WAIT_OBJECT_0 0
#define WAIT_ABANDONED_0 0x80
#define WAIT_TIMEOUT 0x102
#define STILL_ACTIVE 259
#define SYNCHRONIZE 0x00100000
#define MUTEX_ALL_ACCESS 0x001F0001
#define CREATE_MUTEX_INITIAL_OWNER 0x1
#define ERROR_SUCCESS 0
#define ERROR_FILE_NOT_FOUND 2
#define ERROR_ALREADY_EXISTS 183
#define ERROR_NOT_OWNER 288
#define ERROR_TIMEOUT 1460
#define STATUS_POSSIBLE_DEADLOCK 0xC0000194
#define EXCEPTION_CONTINUE_EXECUTION (-1)
#define EXCEPTION_CONTINUE_SEARCH 0

typedef struct {
    void *DebugInfo;
    LONG LockCount;
    LONG RecursionCount;
    HANDLE OwningThread;
    HANDLE LockSemaphore;
    size_t SpinCount;
} CRITICAL_SECTION;

typedef struct {
    void *volatile Ptr;
} SRWLOCK;

typedef struct {
    void *volatile Ptr;
} CONDITION_VARIABLE;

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
__declspec(dllimport) HANDLE __stdcall CreateThread(void *lpThreadAttributes, size_t dwStackSize, THREAD_START_ROUTINE lpStartAddress, void *lpParameter,
                                                    DWORD dwCreationFlags, DWORD *lpThreadId);
__declspec(dllimport) BOOL __stdcall GetExitCodeThread(HANDLE hThread, DWORD *lpExitCode);
__declspec(dllimport) DWORD __stdcall GetCurrentThreadId(void);
__declspec(dllimport) BOOL __stdcall CloseHandle(HANDLE hObject);
__declspec(dllimport) DWORD __stdcall WaitForSingleObject(HANDLE hHandle, DWORD dwMilliseconds);
__declspec(dllimport) DWORD __stdcall WaitForMultipleObjects(DWORD nCount, const HANDLE *lpHandles, BOOL bWaitAll, DWORD dwMilliseconds);
__declspec(dllimport) HANDLE __stdcall CreateEventW(void *lpEventAttributes, BOOL bManualReset, BOOL bInitialState, const wchar_t *lpName);
__declspec(dllimport) BOOL __stdcall SetEvent(HANDLE hEvent);
__declspec(dllimport) void __stdcall Sleep(DWORD dwMilliseconds);
__declspec(dllimport) BOOL __stdcall SwitchToThread(void);
__declspec(dllimport) void __stdcall InitializeCriticalSection(CRITICAL_SECTION *lpCriticalSection);
__declspec(dllimport) void __stdcall EnterCriticalSection(CRITICAL_SECTION *lpCriticalSection);
__declspec(dllimport) BOOL __stdcall TryEnterCriticalSection(CRITICAL_SECTION *lpCriticalSection);
__declspec(dllimport) void __stdcall LeaveCriticalSection(CRITICAL_SECTION *lpCriticalSection);
__declspec(dllimport) void __stdcall DeleteCriticalSection(CRITICAL_SECTION *lpCriticalSection);
__declspec(dllimport) void __stdcall AcquireSRWLockExclusive(SRWLOCK *SRWLock);
__declspec(dllimport) void __stdcall AcquireSRWLockShared(SRWLOCK *SRWLock);
__declspec(dllimport) void __stdcall ReleaseSRWLockExclusive(SRWLOCK *SRWLock);
__declspec(dllimport) void __stdcall ReleaseSRWLockShared(SRWLOCK *SRWLock);
__declspec(dllimport) BOOL __stdcall SleepConditionVariableCS(CONDITION_VARIABLE *ConditionVariable, CRITICAL_SECTION *CriticalSection, DWORD dwMilliseconds);
__declspec(dllimport) BOOL __stdcall SleepConditionVariableSRW(CONDITION_VARIABLE *ConditionVariable, SRWLOCK *SRWLock, DWORD dwMilliseconds, DWORD Flags);
__declspec(dllimport) void __stdcall WakeConditionVariable(CONDITION_VARIABLE *ConditionVariable);
__declspec(dllimport) void __stdcall WakeAllConditionVariable(CONDITION_VARIABLE *ConditionVariable);
__declspec(dllimport) HANDLE __stdcall CreateMutexW(void *lpMutexAttributes, BOOL bInitialOwner, const wchar_t *lpName);
__declspec(dllimport) HANDLE __stdcall OpenMutexW(DWORD dwDesiredAccess, BOOL bInheritHandle, const wchar_t *lpName);
__declspec(dllimport) BOOL __stdcall ReleaseMutex(HANDLE hMutex);
__declspec(dllimport) void *__stdcall AddVectoredExceptionHandler(DWORD First, VECTORED_HANDLER Handler);
__declspec(dllimport) DWORD __stdcall RemoveVectoredExceptionHandler(void *Handle);
__declspec(dllimport) HANDLE __stdcall GetModuleHandleW(const wchar_t *lpModuleName);
__declspec(dllimport) void *__stdcall GetProcAddress(HANDLE hModule, const char *lpProcName);
__declspec(dllimport) __attribute__((noreturn)) void __stdcall ExitProcess(unsigned int uExitCode);

static HANDLE out;
static unsigned int failures;

static CRITICAL_SECTION cs;
static CRITICAL_SECTION cs2;
static SRWLOCK srw;
static CONDITION_VARIABLE condition;

static volatile int order[8];
static volatile int orderCount;
static volatile int counter;
static volatile int ownedWhileInside;
static volatile size_t sharedValueSeen;
static volatile int items;
static volatile int consumed;
static volatile int woken;
static volatile int wakeResultsOk = 1;
static volatile BOOL sleepResult;
static volatile DWORD sleepError;
static volatile int heldAfterSleep;
static volatile int mutexTaken;
static volatile DWORD deadlockThread;
static volatile size_t deadlockParameter;
static volatile int deadlockCount;
static volatile int gotBothLocks;
static HANDLE mutex;
static HANDLE event;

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

static int isSignaled(HANDLE handle) {
    return WaitForSingleObject(handle, INFINITE) == WAIT_OBJECT_0;
}

static DWORD exitCodeOf(HANDLE thread) {
    DWORD code = 0xDEADBEEF;
    GetExitCodeThread(thread, &code);
    return code;
}

static HANDLE start(THREAD_START_ROUTINE procedure, void *parameter) {
    return CreateThread(0, 0, procedure, parameter, 0, 0);
}

// Critical sections.

static DWORD __stdcall enterAndLog(void *parameter) {
    EnterCriticalSection(&cs);

    if (cs.OwningThread == (HANDLE)(size_t)GetCurrentThreadId() && cs.RecursionCount == 1)
        ownedWhileInside++;

    order[orderCount++] = (int)(size_t)parameter;
    LeaveCriticalSection(&cs);
    return 0;
}

static DWORD __stdcall incrementWithYields(void *parameter) {
    int i;

    for (i = 0; i < 100; i++) {
        int value;

        EnterCriticalSection(&cs);
        value = counter;

        // Give the others every chance to get in while it's held.
        SwitchToThread();
        counter = value + 1;
        LeaveCriticalSection(&cs);
    }

    return 0;
}

static void testCriticalSections(void) {
    HANDLE threads[3];
    int i;

    InitializeCriticalSection(&cs);
    EnterCriticalSection(&cs);
    threads[0] = start(enterAndLog, (void *)1);
    threads[1] = start(enterAndLog, (void *)2);
    Sleep(1);

    check(cs.LockCount == -10 && exitCodeOf(threads[0]) == STILL_ACTIVE && exitCodeOf(threads[1]) == STILL_ACTIVE,
          "threads wait for a critical section another thread owns, each counted in LockCount");
    check(TryEnterCriticalSection(&cs) && cs.RecursionCount == 2, "TryEnterCriticalSection by the owner while others wait");
    LeaveCriticalSection(&cs);
    LeaveCriticalSection(&cs);

    check(WaitForMultipleObjects(2, threads, 1, INFINITE) == WAIT_OBJECT_0, "the waiting threads get the critical section");
    check(orderCount == 2 && order[0] == 1 && order[1] == 2, "a released critical section goes to the thread that waited longest");
    check(ownedWhileInside == 2, "a thread that got the critical section owns it");
    check(cs.LockCount == -1 && cs.RecursionCount == 0 && cs.OwningThread == 0, "the critical section is free afterwards, with no waiters");
    CloseHandle(threads[0]);
    CloseHandle(threads[1]);

    for (i = 0; i < 3; i++)
        threads[i] = start(incrementWithYields, 0);

    check(WaitForMultipleObjects(3, threads, 1, INFINITE) == WAIT_OBJECT_0 && counter == 300, "a critical section keeps a counter right under contention");

    for (i = 0; i < 3; i++)
        CloseHandle(threads[i]);

    DeleteCriticalSection(&cs);
}

// SRW locks.

static DWORD __stdcall writeAndLog(void *parameter) {
    AcquireSRWLockExclusive(&srw);
    order[orderCount++] = 'W';
    ReleaseSRWLockExclusive(&srw);
    return 0;
}

static DWORD __stdcall readAndLog(void *parameter) {
    AcquireSRWLockShared(&srw);
    order[orderCount++] = 'R';
    ReleaseSRWLockShared(&srw);
    return 0;
}

static DWORD __stdcall readAlongside(void *parameter) {
    AcquireSRWLockShared(&srw);
    sharedValueSeen = (size_t)srw.Ptr;
    ReleaseSRWLockShared(&srw);
    return 0;
}

static void testSrwLocks(void) {
    HANDLE threads[2];

    orderCount = 0;
    AcquireSRWLockShared(&srw);
    threads[0] = start(readAlongside, 0);
    check(isSignaled(threads[0]) && sharedValueSeen == 0x21, "two threads hold an SRW lock shared together");
    CloseHandle(threads[0]);

    threads[0] = start(writeAndLog, 0);
    Sleep(1);
    threads[1] = start(readAndLog, 0);
    Sleep(1);

    check(exitCodeOf(threads[0]) == STILL_ACTIVE && exitCodeOf(threads[1]) == STILL_ACTIVE && srw.Ptr == (void *)0x11,
          "a writer waits for a reader, and a new reader queues behind the waiting writer");

    ReleaseSRWLockShared(&srw);
    check(WaitForMultipleObjects(2, threads, 1, INFINITE) == WAIT_OBJECT_0 && orderCount == 2 && order[0] == 'W' && order[1] == 'R',
          "a released SRW lock goes to the waiting writer first, then to the reader");
    check(srw.Ptr == 0, "the SRW lock is free afterwards");
    CloseHandle(threads[0]);
    CloseHandle(threads[1]);
}

// Condition variables.

static DWORD __stdcall consume(void *parameter) {
    EnterCriticalSection(&cs);

    while (consumed < 5) {
        while (items == 0) {
            if (!SleepConditionVariableCS(&condition, &cs, INFINITE))
                wakeResultsOk = 0;
        }

        items--;
        consumed++;
    }

    LeaveCriticalSection(&cs);
    return 0;
}

static DWORD __stdcall sleepUntilWoken(void *parameter) {
    AcquireSRWLockExclusive(&srw);

    if (!SleepConditionVariableSRW(&condition, &srw, INFINITE, 0) || srw.Ptr != (void *)1)
        wakeResultsOk = 0;

    woken++;
    ReleaseSRWLockExclusive(&srw);
    return 0;
}

static DWORD __stdcall sleepWithTimeout(void *parameter) {
    AcquireSRWLockExclusive(&srw);
    sleepResult = SleepConditionVariableSRW(&condition, &srw, 10, 0);
    sleepError = GetLastError();
    heldAfterSleep = srw.Ptr == (void *)1;
    ReleaseSRWLockExclusive(&srw);
    return 0;
}

static void testConditionVariables(void) {
    HANDLE threads[3];
    int i;

    InitializeCriticalSection(&cs);
    threads[0] = start(consume, 0);

    for (i = 0; i < 5; i++) {
        Sleep(1);
        EnterCriticalSection(&cs);
        items++;
        WakeConditionVariable(&condition);
        LeaveCriticalSection(&cs);
    }

    check(isSignaled(threads[0]) && consumed == 5 && items == 0 && wakeResultsOk, "a consumer sleeps until a producer wakes it");
    CloseHandle(threads[0]);
    DeleteCriticalSection(&cs);

    for (i = 0; i < 3; i++)
        threads[i] = start(sleepUntilWoken, 0);

    Sleep(1);
    check(woken == 0 && srw.Ptr == 0, "sleepers release their lock while they sleep");

    AcquireSRWLockExclusive(&srw);
    WakeConditionVariable(&condition);
    ReleaseSRWLockExclusive(&srw);
    Sleep(1);
    check(woken == 1, "WakeConditionVariable wakes one sleeper");

    WakeAllConditionVariable(&condition);
    check(WaitForMultipleObjects(3, threads, 1, INFINITE) == WAIT_OBJECT_0 && woken == 3 && wakeResultsOk,
          "WakeAllConditionVariable wakes the others, each holding the lock again");

    for (i = 0; i < 3; i++)
        CloseHandle(threads[i]);

    threads[0] = start(sleepWithTimeout, 0);
    Sleep(1);
    AcquireSRWLockExclusive(&srw);
    Sleep(20);
    check(exitCodeOf(threads[0]) == STILL_ACTIVE, "a sleeper that timed out waits for its lock");
    ReleaseSRWLockExclusive(&srw);
    check(isSignaled(threads[0]) && !sleepResult && sleepError == ERROR_TIMEOUT && heldAfterSleep,
          "a sleeper that timed out returns FALSE with ERROR_TIMEOUT, holding its lock");
    CloseHandle(threads[0]);
}

// Mutexes.

static DWORD __stdcall takeAndHold(void *parameter) {
    if (WaitForSingleObject(mutex, INFINITE) == WAIT_OBJECT_0)
        mutexTaken = 1;

    WaitForSingleObject(event, INFINITE);
    return ReleaseMutex(mutex) ? 1 : 0;
}

static DWORD __stdcall takeAndExit(void *parameter) {
    return WaitForSingleObject(mutex, INFINITE);
}

static DWORD __stdcall tryOwned(void *parameter) {
    return WaitForSingleObject((HANDLE)parameter, 0);
}

static void testMutexes(void) {
    CREATE_MUTEX_EX_W createMutexEx = (CREATE_MUTEX_EX_W)GetProcAddress(GetModuleHandleW(L"kernel32.dll"), "CreateMutexExW");
    HANDLE thread;
    HANDLE named;
    HANDLE again;
    HANDLE opened;

    mutex = CreateMutexW(0, 1, 0);
    event = CreateEventW(0, 0, 0, 0);
    check(mutex != 0 && WaitForSingleObject(mutex, 0) == WAIT_OBJECT_0, "the owner of a mutex can take it again");
    check(ReleaseMutex(mutex) && ReleaseMutex(mutex), "a mutex is released as often as it was taken");
    SetLastError(0);
    check(!ReleaseMutex(mutex) && GetLastError() == ERROR_NOT_OWNER, "releasing a mutex nobody owns fails with ERROR_NOT_OWNER");

    WaitForSingleObject(mutex, 0);
    thread = start(takeAndHold, 0);
    Sleep(1);
    check(!mutexTaken && exitCodeOf(thread) == STILL_ACTIVE, "a thread waits for a mutex another thread owns");
    ReleaseMutex(mutex);
    Sleep(1);
    SetLastError(0);
    check(mutexTaken && !ReleaseMutex(mutex) && GetLastError() == ERROR_NOT_OWNER, "a released mutex goes to the waiting thread");
    check(WaitForSingleObject(mutex, 0) == WAIT_TIMEOUT, "a mutex another thread owns isn't signaled");
    SetEvent(event);
    check(isSignaled(thread) && exitCodeOf(thread) == 1, "the other thread releases the mutex it took");
    CloseHandle(thread);

    thread = start(takeAndExit, 0);
    check(isSignaled(thread) && exitCodeOf(thread) == WAIT_OBJECT_0, "a thread exits owning a mutex");
    check(WaitForSingleObject(mutex, 0) == WAIT_ABANDONED_0, "waiting for an abandoned mutex returns WAIT_ABANDONED and takes it");
    check(ReleaseMutex(mutex) && WaitForSingleObject(mutex, 0) == WAIT_OBJECT_0 && ReleaseMutex(mutex), "an abandoned mutex works normally afterwards");
    CloseHandle(thread);
    CloseHandle(mutex);
    CloseHandle(event);

    SetLastError(0xDEAD);
    named = CreateMutexW(0, 0, L"PulletMutex");
    check(named != 0 && GetLastError() == ERROR_SUCCESS, "CreateMutexW with a name");
    again = CreateMutexW(0, 1, L"PulletMutex");
    check(again != 0 && GetLastError() == ERROR_ALREADY_EXISTS, "CreateMutexW of an existing name opens it");
    check(WaitForSingleObject(named, 0) == WAIT_OBJECT_0 && ReleaseMutex(again), "both handles refer to the same mutex, not owned at first");
    opened = OpenMutexW(SYNCHRONIZE, 0, L"PulletMutex");
    check(opened != 0, "OpenMutexW");
    SetLastError(0);
    check(OpenMutexW(SYNCHRONIZE, 0, L"NoSuchMutex") == 0 && GetLastError() == ERROR_FILE_NOT_FOUND, "OpenMutexW of a name that doesn't exist");
    CloseHandle(named);
    CloseHandle(again);
    CloseHandle(opened);

    if (createMutexEx != 0) {
        HANDLE owned = createMutexEx(0, 0, CREATE_MUTEX_INITIAL_OWNER, MUTEX_ALL_ACCESS);

        thread = start(tryOwned, owned);
        check(owned != 0 && isSignaled(thread) && exitCodeOf(thread) == WAIT_TIMEOUT, "CreateMutexExW with CREATE_MUTEX_INITIAL_OWNER");
        check(ReleaseMutex(owned), "the creator owns it");
        CloseHandle(thread);
        CloseHandle(owned);
    } else {
        check(0, "CreateMutexExW exists");
    }
}

// A deadlock between two threads.

static LONG __stdcall deadlockHandler(EXCEPTION_POINTERS *pointers) {
    EXCEPTION_RECORD *record = pointers->ExceptionRecord;

    if (record->ExceptionCode != STATUS_POSSIBLE_DEADLOCK)
        return EXCEPTION_CONTINUE_SEARCH;

    deadlockCount++;
    deadlockThread = GetCurrentThreadId();
    deadlockParameter = record->ExceptionInformation[0];
    return EXCEPTION_CONTINUE_EXECUTION;
}

static DWORD __stdcall lockOneThenTwo(void *parameter) {
    EnterCriticalSection(&cs);
    Sleep(1);
    EnterCriticalSection(&cs2);
    gotBothLocks = 1;
    LeaveCriticalSection(&cs2);
    LeaveCriticalSection(&cs);
    return 0;
}

static DWORD __stdcall lockTwoThenOne(void *parameter) {
    EnterCriticalSection(&cs2);
    Sleep(1);

    // Deadlocks: it blocks last, so it's told, and gives up on the lock.
    EnterCriticalSection(&cs);
    LeaveCriticalSection(&cs2);
    return 0;
}

static void testDeadlock(void) {
    void *handler = AddVectoredExceptionHandler(1, deadlockHandler);
    HANDLE threads[2];
    DWORD second = 0;

    InitializeCriticalSection(&cs);
    InitializeCriticalSection(&cs2);
    threads[0] = start(lockOneThenTwo, 0);
    threads[1] = CreateThread(0, 0, lockTwoThenOne, 0, 0, &second);

    check(WaitForMultipleObjects(2, threads, 1, INFINITE) == WAIT_OBJECT_0, "threads in a deadlock get out of it");
    check(deadlockCount == 1 && deadlockThread == second && deadlockParameter == (size_t)&cs,
          "a deadlock between threads is reported to the thread that blocked last, for the lock it waits for");
    check(gotBothLocks, "the other thread gets both locks once the reported one gives up");
    check(cs.LockCount == -1 && cs2.LockCount == -1 && cs.OwningThread == 0 && cs2.OwningThread == 0, "both critical sections are free afterwards");

    CloseHandle(threads[0]);
    CloseHandle(threads[1]);
    DeleteCriticalSection(&cs);
    DeleteCriticalSection(&cs2);
    RemoveVectoredExceptionHandler(handler);
}

void mainCRTStartup(void) {
    out = GetStdHandle(STD_OUTPUT_HANDLE);

    testCriticalSections();
    testSrwLocks();
    testConditionVariables();
    testMutexes();
    testDeadlock();

    if (failures == 0)
        print("All lock checks passed.\r\n");

    ExitProcess(failures);
}
