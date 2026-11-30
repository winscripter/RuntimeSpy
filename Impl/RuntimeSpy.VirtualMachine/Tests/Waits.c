// Compile with (i386, no CRT):
// gcc -m32 Waits.c -o Waits.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe Waits.c -o Waits64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: prints "All wait checks passed." and exits with code 0.
// Each failed check prints "FAIL <name>", and the exit code is the number of failures.
//
// Checks events, semaphores, named objects, handle access, WaitForSingleObject,
// WaitForMultipleObjects, SignalObjectAndWait, waits on the process and thread, and
// Sleep. The process has one thread, so a wait no thread could ever end raises
// STATUS_POSSIBLE_DEADLOCK instead of hanging; a vectored handler catches it and
// continues after the call, which then fails with ERROR_POSSIBLE_DEADLOCK.

#include <stddef.h> // size_t and wchar_t. Freestanding headers, so they need no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef long LONG;
typedef int BOOL;
typedef wchar_t WCHAR;

#define STD_OUTPUT_HANDLE ((DWORD)-11)
#define INFINITE 0xFFFFFFFF
#define WAIT_OBJECT_0 0x0
#define WAIT_TIMEOUT 0x102
#define WAIT_FAILED 0xFFFFFFFF

#define SYNCHRONIZE 0x00100000
#define EVENT_MODIFY_STATE 0x0002
#define EVENT_ALL_ACCESS 0x1F0003
#define SEMAPHORE_ALL_ACCESS 0x1F0003
#define DUPLICATE_SAME_ACCESS 0x2

#define ERROR_FILE_NOT_FOUND 2
#define ERROR_PATH_NOT_FOUND 3
#define ERROR_ACCESS_DENIED 5
#define ERROR_INVALID_HANDLE 6
#define ERROR_INVALID_PARAMETER 87
#define ERROR_ALREADY_EXISTS 183
#define ERROR_TOO_MANY_POSTS 298
#define ERROR_POSSIBLE_DEADLOCK 1131

#define STATUS_POSSIBLE_DEADLOCK 0xC0000194
#define EXCEPTION_CONTINUE_EXECUTION (-1)
#define EXCEPTION_CONTINUE_SEARCH 0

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
__declspec(dllimport) BOOL __stdcall CloseHandle(HANDLE hObject);
__declspec(dllimport) HANDLE __stdcall GetCurrentProcess(void);
__declspec(dllimport) HANDLE __stdcall GetCurrentThread(void);
__declspec(dllimport) BOOL __stdcall DuplicateHandle(HANDLE hSourceProcessHandle, HANDLE hSourceHandle, HANDLE hTargetProcessHandle, HANDLE *lpTargetHandle, DWORD dwDesiredAccess, BOOL bInheritHandle, DWORD dwOptions);
__declspec(dllimport) void *__stdcall AddVectoredExceptionHandler(DWORD First, VECTORED_HANDLER Handler);
__declspec(dllimport) DWORD __stdcall RemoveVectoredExceptionHandler(void *Handle);
__declspec(dllimport) HANDLE __stdcall CreateEventW(void *lpEventAttributes, BOOL bManualReset, BOOL bInitialState, const WCHAR *lpName);
__declspec(dllimport) HANDLE __stdcall OpenEventW(DWORD dwDesiredAccess, BOOL bInheritHandle, const WCHAR *lpName);
__declspec(dllimport) BOOL __stdcall SetEvent(HANDLE hEvent);
__declspec(dllimport) BOOL __stdcall ResetEvent(HANDLE hEvent);
__declspec(dllimport) HANDLE __stdcall CreateSemaphoreW(void *lpSemaphoreAttributes, LONG lInitialCount, LONG lMaximumCount, const WCHAR *lpName);
__declspec(dllimport) HANDLE __stdcall CreateSemaphoreExW(void *lpSemaphoreAttributes, LONG lInitialCount, LONG lMaximumCount, const WCHAR *lpName, DWORD dwFlags, DWORD dwDesiredAccess);
__declspec(dllimport) HANDLE __stdcall OpenSemaphoreW(DWORD dwDesiredAccess, BOOL bInheritHandle, const WCHAR *lpName);
__declspec(dllimport) BOOL __stdcall ReleaseSemaphore(HANDLE hSemaphore, LONG lReleaseCount, LONG *lpPreviousCount);
__declspec(dllimport) DWORD __stdcall WaitForSingleObject(HANDLE hHandle, DWORD dwMilliseconds);
__declspec(dllimport) DWORD __stdcall WaitForSingleObjectEx(HANDLE hHandle, DWORD dwMilliseconds, BOOL bAlertable);
__declspec(dllimport) DWORD __stdcall WaitForMultipleObjects(DWORD nCount, const HANDLE *lpHandles, BOOL bWaitAll, DWORD dwMilliseconds);
__declspec(dllimport) DWORD __stdcall WaitForMultipleObjectsEx(DWORD nCount, const HANDLE *lpHandles, BOOL bWaitAll, DWORD dwMilliseconds, BOOL bAlertable);
__declspec(dllimport) DWORD __stdcall SignalObjectAndWait(HANDLE hObjectToSignal, HANDLE hObjectToWaitOn, DWORD dwMilliseconds, BOOL bAlertable);
__declspec(dllimport) void __stdcall Sleep(DWORD dwMilliseconds);
__declspec(dllimport) DWORD __stdcall SleepEx(DWORD dwMilliseconds, BOOL bAlertable);
__declspec(dllimport) BOOL __stdcall SwitchToThread(void);
__declspec(dllimport) __attribute__((noreturn)) void __stdcall ExitProcess(unsigned int uExitCode);

static HANDLE out;
static unsigned int failures;

static int deadlocks;
static size_t deadlockParameter;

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

static LONG __stdcall deadlockHandler(EXCEPTION_POINTERS *pointers) {
    EXCEPTION_RECORD *record = pointers->ExceptionRecord;

    if (record->ExceptionCode != STATUS_POSSIBLE_DEADLOCK)
        return EXCEPTION_CONTINUE_SEARCH;

    deadlocks++;
    deadlockParameter = record->NumberParameters > 0 ? record->ExceptionInformation[0] : (size_t)-1;
    return EXCEPTION_CONTINUE_EXECUTION;
}

static void resetDeadlocks(void) {
    deadlocks = 0;
    deadlockParameter = (size_t)-1;
}

// One STATUS_POSSIBLE_DEADLOCK was raised for this, and the call failed afterwards.
static int deadlocked(size_t waitedOn, DWORD result) {
    return deadlocks == 1 && deadlockParameter == waitedOn && result == WAIT_FAILED && GetLastError() == ERROR_POSSIBLE_DEADLOCK;
}

static void testEvents(void) {
    HANDLE manual;
    HANDLE automatic;
    DWORD result;

    SetLastError(5);
    manual = CreateEventW(0, 1, 0, 0);
    check(manual != 0 && GetLastError() == 0, "CreateEventW");
    check(WaitForSingleObject(manual, 0) == WAIT_TIMEOUT, "an unsignaled event times out");
    check(WaitForSingleObject(manual, 10) == WAIT_TIMEOUT, "an unsignaled event times out with a timeout");

    check(SetEvent(manual), "SetEvent");
    check(WaitForSingleObject(manual, 0) == WAIT_OBJECT_0 && WaitForSingleObjectEx(manual, 0, 1) == WAIT_OBJECT_0, "a manual-reset event stays signaled");
    check(WaitForSingleObject(manual, INFINITE) == WAIT_OBJECT_0, "INFINITE on a signaled event");
    check(ResetEvent(manual) && WaitForSingleObject(manual, 0) == WAIT_TIMEOUT, "ResetEvent");

    resetDeadlocks();
    result = WaitForSingleObject(manual, INFINITE);
    check(deadlocked((size_t)manual, result), "INFINITE on an unsignaled event raises STATUS_POSSIBLE_DEADLOCK");

    automatic = CreateEventW(0, 0, 1, 0);
    check(automatic != 0, "CreateEventW auto-reset");
    check(WaitForSingleObject(automatic, 0) == WAIT_OBJECT_0, "an auto-reset event starts signaled");
    check(WaitForSingleObject(automatic, 0) == WAIT_TIMEOUT, "an auto-reset event resets after one wait");

    SetLastError(0);
    check(!SetEvent((HANDLE)0x5678) && GetLastError() == ERROR_INVALID_HANDLE, "SetEvent of a bad handle");

    SetLastError(0);
    check(WaitForSingleObject((HANDLE)0x5678, 0) == WAIT_FAILED && GetLastError() == ERROR_INVALID_HANDLE, "waiting on a bad handle");

    check(CloseHandle(manual) && CloseHandle(automatic), "CloseHandle of events");

    SetLastError(0);
    check(WaitForSingleObject(manual, 0) == WAIT_FAILED && GetLastError() == ERROR_INVALID_HANDLE, "waiting on a closed handle");
}

static void testNamedObjects(void) {
    HANDLE first = CreateEventW(0, 1, 0, L"PulletReady");
    HANDLE second;
    HANDLE syncOnly;
    HANDLE modifyOnly;
    HANDLE semaphore;

    check(first != 0 && GetLastError() == 0, "CreateEventW with a new name");

    second = CreateEventW(0, 0, 1, L"PulletReady");
    check(second != 0 && second != first && GetLastError() == ERROR_ALREADY_EXISTS, "CreateEventW with an existing name");
    check(WaitForSingleObject(second, 0) == WAIT_TIMEOUT, "the existing event keeps its state");

    SetEvent(first);
    check(WaitForSingleObject(second, 0) == WAIT_OBJECT_0 && WaitForSingleObject(second, 0) == WAIT_OBJECT_0, "both handles refer to the same manual-reset event");

    syncOnly = OpenEventW(SYNCHRONIZE, 0, L"PulletReady");
    check(syncOnly != 0 && WaitForSingleObject(syncOnly, 0) == WAIT_OBJECT_0, "OpenEventW with SYNCHRONIZE");

    SetLastError(0);
    check(!SetEvent(syncOnly) && GetLastError() == ERROR_ACCESS_DENIED, "SetEvent needs EVENT_MODIFY_STATE");

    modifyOnly = OpenEventW(EVENT_MODIFY_STATE, 0, L"Local\\PulletReady");
    check(modifyOnly != 0 && ResetEvent(modifyOnly), "OpenEventW with EVENT_MODIFY_STATE, through Local\\");

    SetLastError(0);
    check(WaitForSingleObject(modifyOnly, 0) == WAIT_FAILED && GetLastError() == ERROR_ACCESS_DENIED, "waiting needs SYNCHRONIZE");

    SetLastError(0);
    check(OpenEventW(EVENT_ALL_ACCESS, 0, L"pulletready") == 0 && GetLastError() == ERROR_FILE_NOT_FOUND, "names are case-sensitive");

    SetLastError(0);
    check(OpenEventW(EVENT_ALL_ACCESS, 0, L"Global\\PulletReady") == 0 && GetLastError() == ERROR_FILE_NOT_FOUND, "Global\\ is another namespace");

    SetLastError(0);
    check(CreateEventW(0, 1, 0, L"Coop\\Pullet") == 0 && GetLastError() == ERROR_PATH_NOT_FOUND, "a backslash in a name");

    SetLastError(0);
    check(OpenEventW(EVENT_ALL_ACCESS, 0, 0) == 0 && GetLastError() == ERROR_INVALID_PARAMETER, "OpenEventW without a name");

    // The name goes away with the last handle.
    CloseHandle(first);
    CloseHandle(second);
    CloseHandle(syncOnly);
    {
        HANDLE reopened = OpenEventW(SYNCHRONIZE, 0, L"PulletReady");
        check(reopened != 0, "a named event lives while a handle is open");
        CloseHandle(reopened);
    }

    CloseHandle(modifyOnly);

    SetLastError(0);
    check(OpenEventW(SYNCHRONIZE, 0, L"PulletReady") == 0 && GetLastError() == ERROR_FILE_NOT_FOUND, "a named event goes away with its last handle");

    // A name belongs to one object, whatever its type.
    semaphore = CreateSemaphoreW(0, 0, 1, L"PulletCount");
    check(semaphore != 0, "CreateSemaphoreW with a name");

    SetLastError(0);
    check(CreateEventW(0, 1, 0, L"PulletCount") == 0 && GetLastError() == ERROR_INVALID_HANDLE, "CreateEventW with a semaphore's name");

    SetLastError(0);
    check(OpenEventW(SYNCHRONIZE, 0, L"PulletCount") == 0 && GetLastError() == ERROR_INVALID_HANDLE, "OpenEventW of a semaphore");

    SetLastError(0);
    check(!SetEvent(semaphore) && GetLastError() == ERROR_INVALID_HANDLE, "SetEvent of a semaphore");

    {
        HANDLE opened = OpenSemaphoreW(SEMAPHORE_ALL_ACCESS, 0, L"PulletCount");
        check(opened != 0 && ReleaseSemaphore(opened, 1, 0) && WaitForSingleObject(semaphore, 0) == WAIT_OBJECT_0, "OpenSemaphoreW");
        CloseHandle(opened);
    }

    CloseHandle(semaphore);
}

static void testSemaphores(void) {
    HANDLE semaphore = CreateSemaphoreW(0, 2, 3, 0);
    HANDLE syncOnly;
    LONG previous = -1;

    check(semaphore != 0, "CreateSemaphoreW");
    check(WaitForSingleObject(semaphore, 0) == WAIT_OBJECT_0 && WaitForSingleObject(semaphore, 0) == WAIT_OBJECT_0, "each wait takes one");
    check(WaitForSingleObject(semaphore, 0) == WAIT_TIMEOUT, "a semaphore at 0 times out");

    check(ReleaseSemaphore(semaphore, 1, &previous) && previous == 0, "ReleaseSemaphore");

    SetLastError(0);
    previous = -1;
    check(!ReleaseSemaphore(semaphore, 3, &previous) && GetLastError() == ERROR_TOO_MANY_POSTS && previous == -1, "ReleaseSemaphore past the maximum");

    check(ReleaseSemaphore(semaphore, 2, &previous) && previous == 1, "ReleaseSemaphore up to the maximum");

    SetLastError(0);
    check(!ReleaseSemaphore(semaphore, 0, 0) && GetLastError() == ERROR_INVALID_PARAMETER, "ReleaseSemaphore of 0");

    SetLastError(0);
    check(CreateSemaphoreW(0, 4, 3, 0) == 0 && GetLastError() == ERROR_INVALID_PARAMETER, "CreateSemaphoreW above its maximum");

    SetLastError(0);
    check(CreateSemaphoreW(0, -1, 3, 0) == 0 && GetLastError() == ERROR_INVALID_PARAMETER, "CreateSemaphoreW below 0");

    SetLastError(0);
    check(CreateSemaphoreW(0, 0, 0, 0) == 0 && GetLastError() == ERROR_INVALID_PARAMETER, "CreateSemaphoreW with a maximum of 0");

    syncOnly = CreateSemaphoreExW(0, 1, 1, 0, 0, SYNCHRONIZE);
    check(syncOnly != 0 && WaitForSingleObject(syncOnly, 0) == WAIT_OBJECT_0, "CreateSemaphoreExW");

    SetLastError(0);
    check(!ReleaseSemaphore(syncOnly, 1, 0) && GetLastError() == ERROR_ACCESS_DENIED, "ReleaseSemaphore needs SEMAPHORE_MODIFY_STATE");

    SetLastError(0);
    check(CreateSemaphoreExW(0, 0, 1, 0, 1, SEMAPHORE_ALL_ACCESS) == 0 && GetLastError() == ERROR_INVALID_PARAMETER, "CreateSemaphoreExW with flags");

    CloseHandle(syncOnly);
    CloseHandle(semaphore);
}

static void testMultipleObjects(void) {
    HANDLE manual = CreateEventW(0, 1, 0, 0);
    HANDLE automatic = CreateEventW(0, 0, 1, 0);
    HANDLE semaphore = CreateSemaphoreW(0, 1, 1, 0);
    HANDLE objects[3];
    HANDLE twice[2];
    DWORD result;

    objects[0] = manual;
    objects[1] = automatic;
    objects[2] = semaphore;

    // Any: the lowest signaled one wins, and only it is consumed.
    check(WaitForMultipleObjects(3, objects, 0, 0) == WAIT_OBJECT_0 + 1, "WaitForMultipleObjects any");
    check(WaitForMultipleObjects(3, objects, 0, 0) == WAIT_OBJECT_0 + 2, "WaitForMultipleObjects any, again");
    check(WaitForMultipleObjects(3, objects, 0, 0) == WAIT_TIMEOUT, "WaitForMultipleObjects any, none signaled");

    // All: nothing is consumed until all are signaled.
    SetEvent(automatic);
    ReleaseSemaphore(semaphore, 1, 0);
    check(WaitForMultipleObjects(3, objects, 1, 0) == WAIT_TIMEOUT, "WaitForMultipleObjects all, one unsignaled");
    check(WaitForSingleObject(semaphore, 0) == WAIT_OBJECT_0, "a timed-out wait for all consumes nothing");
    ReleaseSemaphore(semaphore, 1, 0);

    SetEvent(manual);
    check(WaitForMultipleObjectsEx(3, objects, 1, 0, 1) == WAIT_OBJECT_0, "WaitForMultipleObjects all");
    check(WaitForSingleObject(automatic, 0) == WAIT_TIMEOUT && WaitForSingleObject(semaphore, 0) == WAIT_TIMEOUT, "a wait for all consumes them all");
    check(WaitForSingleObject(manual, 0) == WAIT_OBJECT_0, "a manual-reset event stays signaled after a wait for all");

    twice[0] = manual;
    twice[1] = manual;
    check(WaitForMultipleObjects(2, twice, 0, 0) == WAIT_OBJECT_0, "the same handle twice, waiting for any");

    SetLastError(0);
    check(WaitForMultipleObjects(2, twice, 1, 0) == WAIT_FAILED && GetLastError() == ERROR_INVALID_PARAMETER, "the same handle twice, waiting for all");

    SetLastError(0);
    check(WaitForMultipleObjects(0, objects, 0, 0) == WAIT_FAILED && GetLastError() == ERROR_INVALID_PARAMETER, "WaitForMultipleObjects of 0 handles");

    SetLastError(0);
    check(WaitForMultipleObjects(65, objects, 0, 0) == WAIT_FAILED && GetLastError() == ERROR_INVALID_PARAMETER, "WaitForMultipleObjects of 65 handles");

    objects[1] = (HANDLE)0x5678;
    SetLastError(0);
    check(WaitForMultipleObjects(3, objects, 0, 0) == WAIT_FAILED && GetLastError() == ERROR_INVALID_HANDLE, "WaitForMultipleObjects with a bad handle");
    objects[1] = automatic;

    ResetEvent(manual);
    resetDeadlocks();
    result = WaitForMultipleObjects(3, objects, 0, INFINITE);
    check(deadlocked((size_t)objects, result), "WaitForMultipleObjects INFINITE raises STATUS_POSSIBLE_DEADLOCK");

    // SignalObjectAndWait signals first, so waiting on what was signaled succeeds.
    check(SignalObjectAndWait(automatic, automatic, 0, 0) == WAIT_OBJECT_0 && WaitForSingleObject(automatic, 0) == WAIT_TIMEOUT, "SignalObjectAndWait on the same event");
    check(SignalObjectAndWait(manual, automatic, 0, 0) == WAIT_TIMEOUT && WaitForSingleObject(manual, 0) == WAIT_OBJECT_0, "SignalObjectAndWait signals even if the wait times out");
    check(SignalObjectAndWait(semaphore, semaphore, 0, 0) == WAIT_OBJECT_0, "SignalObjectAndWait on a semaphore");

    ReleaseSemaphore(semaphore, 1, 0);
    SetLastError(0);
    check(SignalObjectAndWait(semaphore, manual, 0, 0) == WAIT_FAILED && GetLastError() == ERROR_TOO_MANY_POSTS, "SignalObjectAndWait on a full semaphore");

    CloseHandle(manual);
    CloseHandle(automatic);
    CloseHandle(semaphore);
}

static void testProcessAndThread(void) {
    HANDLE process = GetCurrentProcess();
    HANDLE thread = 0;
    DWORD result;

    // A process or thread is signaled once it ends, so never while it waits on itself.
    check(WaitForSingleObject(process, 0) == WAIT_TIMEOUT, "waiting on the process");
    check(WaitForSingleObject(GetCurrentThread(), 0) == WAIT_TIMEOUT, "waiting on the thread");

    resetDeadlocks();
    result = WaitForSingleObject(GetCurrentThread(), INFINITE);
    check(deadlocked((size_t)GetCurrentThread(), result), "waiting forever on the thread raises STATUS_POSSIBLE_DEADLOCK");

    check(DuplicateHandle(process, GetCurrentThread(), process, &thread, 0, 0, DUPLICATE_SAME_ACCESS) && thread != 0 && thread != GetCurrentThread(),
          "DuplicateHandle of the thread pseudo-handle");
    check(WaitForSingleObject(thread, 0) == WAIT_TIMEOUT, "waiting on a real thread handle");
    check(CloseHandle(thread), "CloseHandle of a thread handle");
    check(CloseHandle(GetCurrentThread()), "CloseHandle of the thread pseudo-handle");
}

static void testSleep(void) {
    Sleep(0);
    Sleep(10);
    check(SleepEx(5, 1) == 0, "SleepEx");
    check(!SwitchToThread(), "SwitchToThread finds no other thread");

    resetDeadlocks();
    Sleep(INFINITE);
    check(deadlocks == 1 && deadlockParameter == 0, "Sleep(INFINITE) raises STATUS_POSSIBLE_DEADLOCK");
}

void mainCRTStartup(void) {
    void *handler;

    out = GetStdHandle(STD_OUTPUT_HANDLE);
    handler = AddVectoredExceptionHandler(1, deadlockHandler);

    testEvents();
    testNamedObjects();
    testSemaphores();
    testMultipleObjects();
    testProcessAndThread();
    testSleep();

    RemoveVectoredExceptionHandler(handler);

    if (failures == 0)
        print("All wait checks passed.\r\n");

    ExitProcess(failures);
}
