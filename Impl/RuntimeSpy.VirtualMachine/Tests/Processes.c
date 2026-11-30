// Compile with (i386, no CRT):
// gcc -m32 Processes.c -o Processes.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe Processes.c -o Processes64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in a VirtualMachine: prints "All process checks passed." and exits
// with code 0. Each failed check prints "FAIL <name>", and the exit code is the number of
// failures. The VM's disk must hold Child.exe (see Child.c) at C:\Tests\Child.exe.
// In a SingleApplicationExecutor, its first CreateProcessW makes the VM throw
// VMProcessCreationException instead.
//
// Checks CreateProcessW (finding the program, exit codes, CREATE_SUSPENDED, returning
// from the entry point, crashing, redirected standard output, environments, current
// directories), process handles (waiting, GetExitCodeProcess, GetProcessId, OpenProcess,
// TerminateProcess), and processes talking through named events and named pipes.
//
// GetProcessId is newer than 32-bit MinGW's import library, so it's looked up with
// GetProcAddress.

#include <stddef.h> // size_t and wchar_t. Freestanding headers, so they need no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef int BOOL;
typedef DWORD(__stdcall *GET_PROCESS_ID)(HANDLE);

typedef struct {
    DWORD cb;
    wchar_t *lpReserved;
    wchar_t *lpDesktop;
    wchar_t *lpTitle;
    DWORD dwX;
    DWORD dwY;
    DWORD dwXSize;
    DWORD dwYSize;
    DWORD dwXCountChars;
    DWORD dwYCountChars;
    DWORD dwFillAttribute;
    DWORD dwFlags;
    unsigned short wShowWindow;
    unsigned short cbReserved2;
    unsigned char *lpReserved2;
    HANDLE hStdInput;
    HANDLE hStdOutput;
    HANDLE hStdError;
} STARTUPINFOW;

typedef struct {
    HANDLE hProcess;
    HANDLE hThread;
    DWORD dwProcessId;
    DWORD dwThreadId;
} PROCESS_INFORMATION;

#define STD_OUTPUT_HANDLE ((DWORD)-11)
#define INFINITE 0xFFFFFFFF
#define WAIT_OBJECT_0 0
#define WAIT_TIMEOUT 0x102
#define STILL_ACTIVE 259
#define CREATE_SUSPENDED 0x4
#define CREATE_UNICODE_ENVIRONMENT 0x400
#define STARTF_USESTDHANDLES 0x100
#define SYNCHRONIZE 0x00100000
#define PIPE_ACCESS_DUPLEX 0x3
#define ERROR_FILE_NOT_FOUND 2
#define ERROR_ACCESS_DENIED 5
#define ERROR_INVALID_PARAMETER 87
#define ERROR_DIRECTORY 267

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) BOOL __stdcall ReadFile(HANDLE hFile, void *lpBuffer, DWORD nNumberOfBytesToRead, DWORD *lpNumberOfBytesRead, void *lpOverlapped);
__declspec(dllimport) DWORD __stdcall GetLastError(void);
__declspec(dllimport) void __stdcall SetLastError(DWORD dwErrCode);
__declspec(dllimport) BOOL __stdcall CreateProcessW(const wchar_t *lpApplicationName, wchar_t *lpCommandLine, void *lpProcessAttributes, void *lpThreadAttributes,
                                                    BOOL bInheritHandles, DWORD dwCreationFlags, void *lpEnvironment, const wchar_t *lpCurrentDirectory,
                                                    STARTUPINFOW *lpStartupInfo, PROCESS_INFORMATION *lpProcessInformation);
__declspec(dllimport) BOOL __stdcall GetExitCodeProcess(HANDLE hProcess, DWORD *lpExitCode);
__declspec(dllimport) BOOL __stdcall GetExitCodeThread(HANDLE hThread, DWORD *lpExitCode);
__declspec(dllimport) BOOL __stdcall TerminateProcess(HANDLE hProcess, unsigned int uExitCode);
__declspec(dllimport) HANDLE __stdcall OpenProcess(DWORD dwDesiredAccess, BOOL bInheritHandle, DWORD dwProcessId);
__declspec(dllimport) HANDLE __stdcall GetCurrentProcess(void);
__declspec(dllimport) DWORD __stdcall GetCurrentProcessId(void);
__declspec(dllimport) DWORD __stdcall ResumeThread(HANDLE hThread);
__declspec(dllimport) BOOL __stdcall CloseHandle(HANDLE hObject);
__declspec(dllimport) DWORD __stdcall WaitForSingleObject(HANDLE hHandle, DWORD dwMilliseconds);
__declspec(dllimport) HANDLE __stdcall CreateEventW(void *lpEventAttributes, BOOL bManualReset, BOOL bInitialState, const wchar_t *lpName);
__declspec(dllimport) BOOL __stdcall SetEvent(HANDLE hEvent);
__declspec(dllimport) BOOL __stdcall CreatePipe(HANDLE *hReadPipe, HANDLE *hWritePipe, void *lpPipeAttributes, DWORD nSize);
__declspec(dllimport) HANDLE __stdcall CreateNamedPipeW(const wchar_t *lpName, DWORD dwOpenMode, DWORD dwPipeMode, DWORD nMaxInstances, DWORD nOutBufferSize,
                                                        DWORD nInBufferSize, DWORD nDefaultTimeOut, void *lpSecurityAttributes);
__declspec(dllimport) BOOL __stdcall ConnectNamedPipe(HANDLE hNamedPipe, void *lpOverlapped);
__declspec(dllimport) BOOL __stdcall SetEnvironmentVariableW(const wchar_t *lpName, const wchar_t *lpValue);
__declspec(dllimport) void __stdcall Sleep(DWORD dwMilliseconds);
__declspec(dllimport) HANDLE __stdcall GetModuleHandleW(const wchar_t *lpModuleName);
__declspec(dllimport) void *__stdcall GetProcAddress(HANDLE hModule, const char *lpProcName);
__declspec(dllimport) __attribute__((noreturn)) void __stdcall ExitProcess(unsigned int uExitCode);

static HANDLE out;
static unsigned int failures;
static GET_PROCESS_ID getProcessId;

static STARTUPINFOW startup;
static PROCESS_INFORMATION info;
static wchar_t commandLine[128];
static char received[128];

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
    while (*b != 0) {
        if (*a++ != *b++)
            return 0;
    }

    return *a == 0;
}

// Starts a child with a command line (copied, since CreateProcessW may change it).
static BOOL start(const wchar_t *application, const wchar_t *command, DWORD flags, void *environment, const wchar_t *directory, HANDLE output) {
    int i;

    for (i = 0; command[i] != 0 && i < 127; i++)
        commandLine[i] = command[i];

    commandLine[i] = 0;
    startup.cb = sizeof(startup);
    startup.dwFlags = output != 0 ? STARTF_USESTDHANDLES : 0;
    startup.hStdInput = 0;
    startup.hStdOutput = output;
    startup.hStdError = output;
    info.hProcess = 0;
    info.hThread = 0;
    info.dwProcessId = 0;
    info.dwThreadId = 0;
    return CreateProcessW(application, commandLine, 0, 0, output != 0, flags, environment, directory, &startup, &info);
}

static DWORD exitCodeOf(HANDLE process) {
    DWORD code = 0xDEADBEEF;
    GetExitCodeProcess(process, &code);
    return code;
}

static DWORD threadExitCodeOf(HANDLE thread) {
    DWORD code = 0xDEADBEEF;
    GetExitCodeThread(thread, &code);
    return code;
}

static void closeChild(void) {
    CloseHandle(info.hProcess);
    CloseHandle(info.hThread);
}

// Runs a child to its end and returns its exit code.
static DWORD run(const wchar_t *command) {
    DWORD code;

    if (!start(0, command, 0, 0, 0, 0))
        return 0xFFFFFFFF;

    WaitForSingleObject(info.hProcess, INFINITE);
    code = exitCodeOf(info.hProcess);
    closeChild();
    return code;
}

// Runs a child with its standard output to a pipe, and reads all it wrote.
static void runRedirected(const wchar_t *command, void *environment, DWORD flags, const wchar_t *directory) {
    HANDLE reader;
    HANDLE writer;
    DWORD total = 0;
    DWORD n;

    received[0] = 0;

    if (!CreatePipe(&reader, &writer, 0, 0))
        return;

    if (start(0, command, flags, environment, directory, writer)) {
        // Once the child exits, its end closes too, so reading stops at its last write.
        CloseHandle(writer);

        while (total < sizeof(received) - 1 && ReadFile(reader, received + total, sizeof(received) - 1 - total, &n, 0))
            total += n;

        received[total] = 0;
        WaitForSingleObject(info.hProcess, INFINITE);
        closeChild();
    } else {
        CloseHandle(writer);
    }

    CloseHandle(reader);
}

static void testExitCodes(void) {
    check(start(0, L"Child.exe exit 42", 0, 0, 0, 0), "CreateProcessW finds a program in the creator's directory");
    check(info.hProcess != 0 && info.hThread != 0 && info.dwProcessId != 0 && info.dwProcessId % 4 == 0 && info.dwThreadId % 4 == 0 &&
          info.dwProcessId != GetCurrentProcessId() && info.dwThreadId != info.dwProcessId,
          "PROCESS_INFORMATION has handles and new IDs");
    check(WaitForSingleObject(info.hProcess, INFINITE) == WAIT_OBJECT_0 && exitCodeOf(info.hProcess) == 42, "waiting for a process, and its exit code");
    check(WaitForSingleObject(info.hThread, 0) == WAIT_OBJECT_0 && threadExitCodeOf(info.hThread) == 42, "its main thread ended with the process's exit code");
    check(getProcessId != 0 && getProcessId(info.hProcess) == info.dwProcessId, "GetProcessId of a process handle");
    closeChild();

    check(start(L"C:\\Tests\\Child.exe", L"Child exit 1", 0, 0, 0, 0), "CreateProcessW with an application name");
    WaitForSingleObject(info.hProcess, INFINITE);
    check(exitCodeOf(info.hProcess) == 1, "the application name is what runs");
    closeChild();

    check(run(L"Child exit 2") == 2, "\".exe\" is added to a name without an extension");
    check(run(L"\"C:\\Tests\\Child.exe\" exit 4") == 4, "a quoted path on the command line");
    check(run(L"Child return") == 3, "returning from the entry point exits with what it returned");
    check(run(L"Child crash") == 0xC0000005, "a process that crashes exits with the exception's code");

    SetLastError(0);
    check(!start(0, L"NoSuchProgram", 0, 0, 0, 0) && GetLastError() == ERROR_FILE_NOT_FOUND, "CreateProcessW of a program that doesn't exist");

    check(exitCodeOf(GetCurrentProcess()) == STILL_ACTIVE, "GetExitCodeProcess of the calling process");
    check(getProcessId != 0 && getProcessId(GetCurrentProcess()) == GetCurrentProcessId(), "GetProcessId of the current-process pseudo-handle");
}

static void testSuspended(void) {
    check(start(0, L"Child exit 5", CREATE_SUSPENDED, 0, 0, 0), "CREATE_SUSPENDED");
    Sleep(1);
    check(exitCodeOf(info.hProcess) == STILL_ACTIVE, "a process created suspended doesn't run");
    check(ResumeThread(info.hThread) == 1, "ResumeThread of its main thread");
    check(WaitForSingleObject(info.hProcess, INFINITE) == WAIT_OBJECT_0 && exitCodeOf(info.hProcess) == 5, "once resumed, it runs");
    closeChild();
}

static void testRedirection(void) {
    static const wchar_t environment[] = L"PULLET=chirp\0OTHER=1\0";

    runRedirected(L"Child echo hello", 0, 0, 0);
    check(same(received, "Child echo hello"), "a child's standard output redirected to a pipe, with its command line");

    runRedirected(L"Child env", (void *)environment, CREATE_UNICODE_ENVIRONMENT, 0);
    check(same(received, "chirp"), "a child gets the environment block it's given");

    SetEnvironmentVariableW(L"PULLET", L"inherited");
    runRedirected(L"Child env", 0, 0, 0);
    check(same(received, "inherited"), "a child gets a copy of its creator's environment");

    runRedirected(L"Child cwd", 0, 0, L"C:\\Tests");
    check(same(received, "C:\\Tests"), "a child gets the current directory it's given");

    SetLastError(0);
    check(!start(0, L"Child exit 0", 0, 0, L"C:\\NoSuchDirectory", 0) && GetLastError() == ERROR_DIRECTORY, "CreateProcessW with a current directory that doesn't exist");
}

static void testTermination(void) {
    HANDLE opened;

    check(start(0, L"Child wait", 0, 0, 0, 0), "starting a child that waits forever");
    Sleep(1);
    check(exitCodeOf(info.hProcess) == STILL_ACTIVE, "it's still running");

    opened = OpenProcess(SYNCHRONIZE, 0, info.dwProcessId);
    check(opened != 0, "OpenProcess by ID");
    check(TerminateProcess(info.hProcess, 9), "TerminateProcess of another process");
    check(WaitForSingleObject(opened, INFINITE) == WAIT_OBJECT_0 && exitCodeOf(info.hProcess) == 9, "it ends with the exit code given");
    check(WaitForSingleObject(info.hThread, 0) == WAIT_OBJECT_0 && threadExitCodeOf(info.hThread) == 9, "its threads end too");
    SetLastError(0);
    check(!TerminateProcess(info.hProcess, 10) && GetLastError() == ERROR_ACCESS_DENIED, "TerminateProcess of a process that has exited");
    CloseHandle(opened);
    closeChild();

    SetLastError(0);
    check(OpenProcess(SYNCHRONIZE, 0, info.dwProcessId) == 0 && GetLastError() == ERROR_INVALID_PARAMETER, "OpenProcess of a process that has exited");
}

static void testSharedObjects(void) {
    HANDLE go = CreateEventW(0, 1, 0, L"PulletGo");
    HANDLE done = CreateEventW(0, 1, 0, L"PulletDone");
    HANDLE server;
    DWORD n = 0;

    check(start(0, L"Child signal", 0, 0, 0, 0), "starting a child that opens named events");
    Sleep(1);
    check(WaitForSingleObject(done, 0) == WAIT_TIMEOUT, "the child waits for its creator's event");
    SetEvent(go);
    check(WaitForSingleObject(done, INFINITE) == WAIT_OBJECT_0, "a child sets an event its creator waits for");
    check(WaitForSingleObject(info.hProcess, INFINITE) == WAIT_OBJECT_0 && exitCodeOf(info.hProcess) == 7, "named events are shared between processes");
    closeChild();
    CloseHandle(go);
    CloseHandle(done);

    server = CreateNamedPipeW(L"\\\\.\\pipe\\pullet-family", PIPE_ACCESS_DUPLEX, 0, 1, 4096, 4096, 0, 0);
    check(start(0, L"Child pipe", 0, 0, 0, 0), "starting a child that connects to a named pipe");
    check(ConnectNamedPipe(server, 0) || GetLastError() == 535, "the child connects to its creator's pipe");
    check(ReadFile(server, received, sizeof(received), &n, 0) && n == 5 && received[0] == 'c' && received[4] == 'd', "the creator reads what the child wrote");
    WaitForSingleObject(info.hProcess, INFINITE);
    check(exitCodeOf(info.hProcess) == 0, "named pipes are shared between processes");
    closeChild();
    CloseHandle(server);
}

void mainCRTStartup(void) {
    out = GetStdHandle(STD_OUTPUT_HANDLE);
    getProcessId = (GET_PROCESS_ID)GetProcAddress(GetModuleHandleW(L"kernel32.dll"), "GetProcessId");

    testExitCodes();
    testSuspended();
    testRedirection();
    testTermination();
    testSharedObjects();

    if (failures == 0)
        print("All process checks passed.\r\n");

    ExitProcess(failures);
}
