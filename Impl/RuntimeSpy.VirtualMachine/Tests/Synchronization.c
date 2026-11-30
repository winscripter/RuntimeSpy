// Compile with (i386, no CRT):
// gcc -m32 Synchronization.c -o Synchronization.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe Synchronization.c -o Synchronization64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: prints "All synchronization checks passed." and exits
// with code 0. Each failed check prints "FAIL <name>", and the exit code is the number
// of failures.
//
// Checks thread and process IDs, critical sections, SRW locks and condition variables,
// including their fields as Windows lays them out. The process has one thread, so a
// wait no thread could ever end raises STATUS_POSSIBLE_DEADLOCK instead of hanging;
// a vectored handler catches it and continues after the call.

#include <stddef.h> // size_t. A freestanding header, so it needs no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef long LONG;
typedef int BOOL;
typedef unsigned char BOOLEAN;

#define STD_OUTPUT_HANDLE ((DWORD)-11)
#define INFINITE 0xFFFFFFFF
#define ERROR_INVALID_PARAMETER 87
#define ERROR_TIMEOUT 1460
#define CRITICAL_SECTION_NO_DEBUG_INFO 0x01000000
#define CONDITION_VARIABLE_LOCKMODE_SHARED 0x1
#define STATUS_POSSIBLE_DEADLOCK 0xC0000194
#define STATUS_RESOURCE_NOT_OWNED 0xC0000264
#define EXCEPTION_NONCONTINUABLE 0x1
#define EXCEPTION_CONTINUE_EXECUTION (-1)
#define EXCEPTION_CONTINUE_SEARCH 0

// TEB.ClientId.
#ifdef _WIN64
#define TEB_UNIQUE_PROCESS 0x40
#define TEB_UNIQUE_THREAD 0x48
#else
#define TEB_UNIQUE_PROCESS 0x20
#define TEB_UNIQUE_THREAD 0x24
#endif

// RTL_CRITICAL_SECTION.
typedef struct {
    void *DebugInfo;
    LONG LockCount;
    LONG RecursionCount;
    HANDLE OwningThread;
    HANDLE LockSemaphore;
    size_t SpinCount;
} CRITICAL_SECTION;

typedef struct {
    void *Ptr;
} SRWLOCK, CONDITION_VARIABLE;

typedef struct EXCEPTION_RECORD_ {
    DWORD ExceptionCode;
    DWORD ExceptionFlags;
    struct EXCEPTION_RECORD_ *ExceptionRecord;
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
__declspec(dllimport) void *__stdcall AddVectoredExceptionHandler(DWORD First, VECTORED_HANDLER Handler);
__declspec(dllimport) DWORD __stdcall RemoveVectoredExceptionHandler(void *Handle);
__declspec(dllimport) DWORD __stdcall GetCurrentThreadId(void);
__declspec(dllimport) HANDLE __stdcall GetCurrentThread(void);
__declspec(dllimport) DWORD __stdcall GetCurrentProcessId(void);
__declspec(dllimport) void __stdcall InitializeCriticalSection(CRITICAL_SECTION *lpCriticalSection);
__declspec(dllimport) BOOL __stdcall InitializeCriticalSectionAndSpinCount(CRITICAL_SECTION *lpCriticalSection, DWORD dwSpinCount);
__declspec(dllimport) BOOL __stdcall InitializeCriticalSectionEx(CRITICAL_SECTION *lpCriticalSection, DWORD dwSpinCount, DWORD Flags);
__declspec(dllimport) void __stdcall DeleteCriticalSection(CRITICAL_SECTION *lpCriticalSection);
__declspec(dllimport) void __stdcall EnterCriticalSection(CRITICAL_SECTION *lpCriticalSection);
__declspec(dllimport) BOOL __stdcall TryEnterCriticalSection(CRITICAL_SECTION *lpCriticalSection);
__declspec(dllimport) void __stdcall LeaveCriticalSection(CRITICAL_SECTION *lpCriticalSection);
__declspec(dllimport) DWORD __stdcall SetCriticalSectionSpinCount(CRITICAL_SECTION *lpCriticalSection, DWORD dwSpinCount);
__declspec(dllimport) void __stdcall InitializeSRWLock(SRWLOCK *SRWLock);
__declspec(dllimport) void __stdcall AcquireSRWLockExclusive(SRWLOCK *SRWLock);
__declspec(dllimport) BOOLEAN __stdcall TryAcquireSRWLockExclusive(SRWLOCK *SRWLock);
__declspec(dllimport) void __stdcall AcquireSRWLockShared(SRWLOCK *SRWLock);
__declspec(dllimport) BOOLEAN __stdcall TryAcquireSRWLockShared(SRWLOCK *SRWLock);
__declspec(dllimport) void __stdcall ReleaseSRWLockExclusive(SRWLOCK *SRWLock);
__declspec(dllimport) void __stdcall ReleaseSRWLockShared(SRWLOCK *SRWLock);
__declspec(dllimport) void __stdcall InitializeConditionVariable(CONDITION_VARIABLE *ConditionVariable);
__declspec(dllimport) void __stdcall WakeConditionVariable(CONDITION_VARIABLE *ConditionVariable);
__declspec(dllimport) void __stdcall WakeAllConditionVariable(CONDITION_VARIABLE *ConditionVariable);
__declspec(dllimport) BOOL __stdcall SleepConditionVariableSRW(CONDITION_VARIABLE *ConditionVariable, SRWLOCK *SRWLock, DWORD dwMilliseconds, DWORD Flags);
__declspec(dllimport) BOOL __stdcall SleepConditionVariableCS(CONDITION_VARIABLE *ConditionVariable, CRITICAL_SECTION *CriticalSection, DWORD dwMilliseconds);
__declspec(dllimport) __attribute__((noreturn)) void __stdcall ExitProcess(unsigned int uExitCode);

static HANDLE out;
static unsigned int failures;

// What the vectored handler caught last.
static DWORD caughtCode;
static DWORD caughtFlags;
static DWORD caughtParameterCount;
static size_t caughtParameter;
static int caughtCount;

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

static void *readTeb(size_t offset) {
    void *value;
#ifdef _WIN64
    __asm__ volatile("movq %%gs:(%1), %0" : "=r"(value) : "r"(offset));
#else
    __asm__ volatile("movl %%fs:(%1), %0" : "=r"(value) : "r"(offset));
#endif
    return value;
}

// Catches the two exceptions the lock APIs raise, and continues after the call. A
// vectored handler may continue even a noncontinuable exception.
static LONG __stdcall lockExceptionHandler(EXCEPTION_POINTERS *pointers) {
    EXCEPTION_RECORD *record = pointers->ExceptionRecord;

    if (record->ExceptionCode != STATUS_POSSIBLE_DEADLOCK && record->ExceptionCode != STATUS_RESOURCE_NOT_OWNED)
        return EXCEPTION_CONTINUE_SEARCH;

    caughtCode = record->ExceptionCode;
    caughtFlags = record->ExceptionFlags;
    caughtParameterCount = record->NumberParameters;
    caughtParameter = record->NumberParameters > 0 ? record->ExceptionInformation[0] : 0;
    caughtCount++;
    return EXCEPTION_CONTINUE_EXECUTION;
}

static void resetCaught(void) {
    caughtCode = 0;
    caughtFlags = 0;
    caughtParameterCount = 0;
    caughtParameter = 0;
    caughtCount = 0;
}

static int caughtDeadlock(void *lock) {
    return caughtCount == 1 && caughtCode == STATUS_POSSIBLE_DEADLOCK && (caughtFlags & EXCEPTION_NONCONTINUABLE) != 0 &&
           caughtParameterCount == 1 && caughtParameter == (size_t)lock;
}

static int caughtNotOwned(void) {
    return caughtCount == 1 && caughtCode == STATUS_RESOURCE_NOT_OWNED;
}

static void testIds(void) {
    DWORD thread = GetCurrentThreadId();
    DWORD process = GetCurrentProcessId();

    check(thread != 0 && (size_t)readTeb(TEB_UNIQUE_THREAD) == thread, "GetCurrentThreadId matches TEB.ClientId");
    check(process != 0 && (size_t)readTeb(TEB_UNIQUE_PROCESS) == process, "GetCurrentProcessId matches TEB.ClientId");
    check(thread != process && thread % 4 == 0 && process % 4 == 0, "IDs look like Windows IDs");
    check(GetCurrentThread() == (HANDLE)(size_t)-2, "GetCurrentThread is the pseudo-handle");
}

static void testCriticalSections(void) {
    CRITICAL_SECTION cs;
    HANDLE me = (HANDLE)(size_t)GetCurrentThreadId();

    InitializeCriticalSection(&cs);
    check(cs.DebugInfo == (void *)(size_t)-1 && cs.LockCount == -1 && cs.RecursionCount == 0 && cs.OwningThread == 0 && cs.LockSemaphore == 0,
          "InitializeCriticalSection fields");

    EnterCriticalSection(&cs);
    check(cs.LockCount == -2 && cs.RecursionCount == 1 && cs.OwningThread == me, "EnterCriticalSection fields");

    EnterCriticalSection(&cs);
    check(cs.LockCount == -2 && cs.RecursionCount == 2, "EnterCriticalSection is recursive");
    check(TryEnterCriticalSection(&cs) && cs.RecursionCount == 3, "TryEnterCriticalSection by the owner");

    LeaveCriticalSection(&cs);
    LeaveCriticalSection(&cs);
    check(cs.LockCount == -2 && cs.RecursionCount == 1 && cs.OwningThread == me, "LeaveCriticalSection keeps it until the last leave");

    LeaveCriticalSection(&cs);
    check(cs.LockCount == -1 && cs.RecursionCount == 0 && cs.OwningThread == 0, "the last LeaveCriticalSection frees it");

    LeaveCriticalSection(&cs);
    check(cs.LockCount == -1 && cs.RecursionCount == 0, "LeaveCriticalSection of a free one changes nothing");

    check(TryEnterCriticalSection(&cs) && cs.OwningThread == me && cs.RecursionCount == 1, "TryEnterCriticalSection of a free one");
    LeaveCriticalSection(&cs);

    // As if another thread held it.
    cs.LockCount = -2;
    cs.RecursionCount = 1;
    cs.OwningThread = (HANDLE)(size_t)(GetCurrentThreadId() + 4);
    check(!TryEnterCriticalSection(&cs) && cs.RecursionCount == 1, "TryEnterCriticalSection of one another thread holds");

    resetCaught();
    EnterCriticalSection(&cs);
    check(caughtDeadlock(&cs), "EnterCriticalSection of one another thread holds raises STATUS_POSSIBLE_DEADLOCK");
    check(cs.OwningThread != me, "a deadlocked EnterCriticalSection doesn't take it");

    DeleteCriticalSection(&cs);
    check(cs.DebugInfo == 0 && cs.LockCount == 0 && cs.RecursionCount == 0 && cs.OwningThread == 0 && cs.SpinCount == 0, "DeleteCriticalSection zeroes it");

    // A deleted (or never initialized) one reads as held by thread 0.
    resetCaught();
    EnterCriticalSection(&cs);
    check(caughtDeadlock(&cs), "EnterCriticalSection of a deleted one raises STATUS_POSSIBLE_DEADLOCK");

    // One processor: spin counts are ignored and stored as 0.
    check(InitializeCriticalSectionAndSpinCount(&cs, 4000) && cs.LockCount == -1 && (cs.SpinCount & 0x00FFFFFF) == 0, "InitializeCriticalSectionAndSpinCount");
    check(SetCriticalSectionSpinCount(&cs, 100) == 0, "SetCriticalSectionSpinCount");
    DeleteCriticalSection(&cs);

    check(InitializeCriticalSectionEx(&cs, 4000, CRITICAL_SECTION_NO_DEBUG_INFO) && cs.LockCount == -1, "InitializeCriticalSectionEx");
    EnterCriticalSection(&cs);
    check(cs.OwningThread == me, "a critical section from InitializeCriticalSectionEx works");
    LeaveCriticalSection(&cs);
    DeleteCriticalSection(&cs);

    SetLastError(0);
    check(!InitializeCriticalSectionEx(&cs, 0x01000000, 0) && GetLastError() == ERROR_INVALID_PARAMETER, "InitializeCriticalSectionEx with a bad spin count");

    SetLastError(0);
    check(!InitializeCriticalSectionEx(&cs, 0, 0x1) && GetLastError() == ERROR_INVALID_PARAMETER, "InitializeCriticalSectionEx with bad flags");
}

static void testSrwLocks(void) {
    SRWLOCK lock = { 0 }; // SRWLOCK_INIT: no InitializeSRWLock needed.

    AcquireSRWLockExclusive(&lock);
    check(lock.Ptr == (void *)1, "AcquireSRWLockExclusive of a zero-initialized lock");
    check(!TryAcquireSRWLockExclusive(&lock), "TryAcquireSRWLockExclusive of a held lock");
    check(!TryAcquireSRWLockShared(&lock), "TryAcquireSRWLockShared of an exclusively held lock");

    // Not recursive: acquiring it again deadlocks.
    resetCaught();
    AcquireSRWLockExclusive(&lock);
    check(caughtDeadlock(&lock), "AcquireSRWLockExclusive of a held lock raises STATUS_POSSIBLE_DEADLOCK");

    resetCaught();
    AcquireSRWLockShared(&lock);
    check(caughtDeadlock(&lock), "AcquireSRWLockShared of an exclusively held lock raises STATUS_POSSIBLE_DEADLOCK");

    resetCaught();
    ReleaseSRWLockShared(&lock);
    check(caughtNotOwned() && lock.Ptr == (void *)1, "ReleaseSRWLockShared of an exclusively held lock raises STATUS_RESOURCE_NOT_OWNED");

    ReleaseSRWLockExclusive(&lock);
    check(lock.Ptr == 0, "ReleaseSRWLockExclusive");

    resetCaught();
    ReleaseSRWLockExclusive(&lock);
    check(caughtNotOwned(), "ReleaseSRWLockExclusive of a free lock raises STATUS_RESOURCE_NOT_OWNED");

    // Shared acquisitions stack; the count is in the bits above the flags.
    AcquireSRWLockShared(&lock);
    check(lock.Ptr == (void *)0x11, "AcquireSRWLockShared");
    check(TryAcquireSRWLockShared(&lock) && lock.Ptr == (void *)0x21, "TryAcquireSRWLockShared of a shared lock");
    check(!TryAcquireSRWLockExclusive(&lock), "TryAcquireSRWLockExclusive of a shared lock");

    resetCaught();
    AcquireSRWLockExclusive(&lock);
    check(caughtDeadlock(&lock), "AcquireSRWLockExclusive of a shared lock raises STATUS_POSSIBLE_DEADLOCK");

    resetCaught();
    ReleaseSRWLockExclusive(&lock);
    check(caughtNotOwned() && lock.Ptr == (void *)0x21, "ReleaseSRWLockExclusive of a shared lock raises STATUS_RESOURCE_NOT_OWNED");

    ReleaseSRWLockShared(&lock);
    check(lock.Ptr == (void *)0x11, "ReleaseSRWLockShared drops one acquisition");
    ReleaseSRWLockShared(&lock);
    check(lock.Ptr == 0, "the last ReleaseSRWLockShared frees it");

    lock.Ptr = (void *)0x1234;
    InitializeSRWLock(&lock);
    check(lock.Ptr == 0, "InitializeSRWLock");
    check(TryAcquireSRWLockExclusive(&lock) && lock.Ptr == (void *)1, "TryAcquireSRWLockExclusive of a free lock");
    ReleaseSRWLockExclusive(&lock);
}

static void testConditionVariables(void) {
    CONDITION_VARIABLE condition = { 0 };
    SRWLOCK lock = { 0 };
    CRITICAL_SECTION cs;

    InitializeConditionVariable(&condition);
    check(condition.Ptr == 0, "InitializeConditionVariable");

    // Nobody sleeps, so waking does nothing.
    WakeConditionVariable(&condition);
    WakeAllConditionVariable(&condition);
    check(condition.Ptr == 0, "waking a condition variable with no sleepers");

    // No thread can wake it, so a timeout elapses, and the lock is held again afterwards.
    AcquireSRWLockExclusive(&lock);
    SetLastError(0);
    check(!SleepConditionVariableSRW(&condition, &lock, 10, 0) && GetLastError() == ERROR_TIMEOUT, "SleepConditionVariableSRW times out");
    check(lock.Ptr == (void *)1, "SleepConditionVariableSRW holds the lock again afterwards");

    resetCaught();
    SleepConditionVariableSRW(&condition, &lock, INFINITE, 0);
    check(caughtDeadlock(&condition) && lock.Ptr == (void *)1, "SleepConditionVariableSRW without a timeout raises STATUS_POSSIBLE_DEADLOCK");
    ReleaseSRWLockExclusive(&lock);

    AcquireSRWLockShared(&lock);
    SetLastError(0);
    check(!SleepConditionVariableSRW(&condition, &lock, 0, CONDITION_VARIABLE_LOCKMODE_SHARED) && GetLastError() == ERROR_TIMEOUT && lock.Ptr == (void *)0x11,
          "SleepConditionVariableSRW with a shared lock");
    ReleaseSRWLockShared(&lock);

    SetLastError(0);
    check(!SleepConditionVariableSRW(&condition, &lock, 0, 0x2) && GetLastError() == ERROR_INVALID_PARAMETER, "SleepConditionVariableSRW with bad flags");

    // Sleeping releases the lock, so it must be held.
    resetCaught();
    SleepConditionVariableSRW(&condition, &lock, 0, 0);
    check(caughtNotOwned(), "SleepConditionVariableSRW with a free lock raises STATUS_RESOURCE_NOT_OWNED");

    InitializeCriticalSection(&cs);
    EnterCriticalSection(&cs);
    SetLastError(0);
    check(!SleepConditionVariableCS(&condition, &cs, 5) && GetLastError() == ERROR_TIMEOUT, "SleepConditionVariableCS times out");
    check(cs.RecursionCount == 1 && cs.OwningThread == (HANDLE)(size_t)GetCurrentThreadId(), "SleepConditionVariableCS holds the critical section again afterwards");

    resetCaught();
    SleepConditionVariableCS(&condition, &cs, INFINITE);
    check(caughtDeadlock(&condition), "SleepConditionVariableCS without a timeout raises STATUS_POSSIBLE_DEADLOCK");

    LeaveCriticalSection(&cs);
    DeleteCriticalSection(&cs);
}

void mainCRTStartup(void) {
    void *handler;

    out = GetStdHandle(STD_OUTPUT_HANDLE);
    handler = AddVectoredExceptionHandler(1, lockExceptionHandler);

    testIds();
    testCriticalSections();
    testSrwLocks();
    testConditionVariables();

    RemoveVectoredExceptionHandler(handler);

    if (failures == 0)
        print("All synchronization checks passed.\r\n");

    ExitProcess(failures);
}
