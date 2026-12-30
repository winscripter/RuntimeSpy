// Compile with (i386, no CRT):
// gcc -m32 HostPipes.c -o HostPipes.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe HostPipes.c -o HostPipes64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: prints "All host pipe checks passed." and exits with code 0.
// Each failed check prints "FAIL <name>", and the exit code is the number of failures.
//
// Checks named pipes whose other end is outside the VM: as a server the host connects to,
// and as a client of a server the host created. It needs a host that plays the other side
// (see RunHostPipesTest in the test app). The timeouts only work if they take real time.

#include <stddef.h> // size_t and wchar_t. Freestanding headers, so they need no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef int BOOL;

#define STD_INPUT_HANDLE ((DWORD)-10)
#define STD_OUTPUT_HANDLE ((DWORD)-11)

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) BOOL __stdcall ReadFile(HANDLE hFile, void *lpBuffer, DWORD nNumberOfBytesToRead, DWORD *lpNumberOfBytesRead, void *lpOverlapped);
__declspec(dllimport) DWORD __stdcall GetLastError(void);
__declspec(dllimport) __attribute__((noreturn)) void __stdcall ExitProcess(unsigned int uExitCode);

typedef struct {
    size_t Internal;
    size_t InternalHigh;
    DWORD Offset;
    DWORD OffsetHigh;
    HANDLE hEvent;
} OVERLAPPED;

#define INVALID_HANDLE_VALUE ((HANDLE)(size_t)-1)
#define WAIT_OBJECT_0 0
#define WAIT_TIMEOUT 0x102
#define GENERIC_READ 0x80000000
#define GENERIC_WRITE 0x40000000
#define OPEN_EXISTING 3
#define FILE_FLAG_OVERLAPPED 0x40000000
#define PIPE_ACCESS_DUPLEX 0x3
#define PIPE_TYPE_MESSAGE 0x4
#define PIPE_READMODE_MESSAGE 0x2
#define ERROR_BROKEN_PIPE 109
#define ERROR_IO_PENDING 997

__declspec(dllimport) HANDLE __stdcall CreateNamedPipeW(const wchar_t *lpName, DWORD dwOpenMode, DWORD dwPipeMode, DWORD nMaxInstances, DWORD nOutBufferSize,
                                                        DWORD nInBufferSize, DWORD nDefaultTimeOut, void *lpSecurityAttributes);
__declspec(dllimport) BOOL __stdcall ConnectNamedPipe(HANDLE hNamedPipe, OVERLAPPED *lpOverlapped);
__declspec(dllimport) BOOL __stdcall WaitNamedPipeW(const wchar_t *lpNamedPipeName, DWORD nTimeOut);
__declspec(dllimport) HANDLE __stdcall CreateFileW(const wchar_t *lpFileName, DWORD dwDesiredAccess, DWORD dwShareMode, void *lpSecurityAttributes,
                                                   DWORD dwCreationDisposition, DWORD dwFlagsAndAttributes, HANDLE hTemplateFile);
__declspec(dllimport) HANDLE __stdcall CreateEventW(void *lpEventAttributes, BOOL bManualReset, BOOL bInitialState, const wchar_t *lpName);
__declspec(dllimport) DWORD __stdcall WaitForSingleObject(HANDLE hHandle, DWORD dwMilliseconds);
__declspec(dllimport) BOOL __stdcall GetOverlappedResult(HANDLE hFile, OVERLAPPED *lpOverlapped, DWORD *lpNumberOfBytesTransferred, BOOL bWait);
__declspec(dllimport) BOOL __stdcall CancelIo(HANDLE hFile);
__declspec(dllimport) BOOL __stdcall CloseHandle(HANDLE hObject);

static unsigned int failures;

static void print(const char *text) {
    DWORD length = 0;
    DWORD written;

    while (text[length] != 0)
        length++;

    WriteFile(GetStdHandle(STD_OUTPUT_HANDLE), text, length, &written, NULL);
}

static void check(BOOL ok, const char *name) {
    if (ok)
        return;

    failures++;
    print("FAIL ");
    print(name);
    print("\r\n");
}

static BOOL same(const char *left, const char *right, DWORD count) {
    for (DWORD i = 0; i < count; i++) {
        if (left[i] != right[i])
            return 0;
    }

    return 1;
}

static char block[4096];

static void testServer(void) {
    char buffer[64];
    DWORD count = 0;
    HANDLE pipe = CreateNamedPipeW(L"\\\\.\\pipe\\pullet-host", PIPE_ACCESS_DUPLEX, PIPE_TYPE_MESSAGE | PIPE_READMODE_MESSAGE, 1, 4096, 4096, 0, NULL);
    check(pipe != INVALID_HANDLE_VALUE, "CreateNamedPipeW");

    // Waits for the host, with no timeout: not a deadlock.
    check(ConnectNamedPipe(pipe, NULL), "ConnectNamedPipe");
    check(ReadFile(pipe, buffer, sizeof(buffer), &count, NULL) && count == 4 && same(buffer, "ping", 4), "ReadFile the host's message");
    check(ReadFile(pipe, buffer, sizeof(buffer), &count, NULL) && count == 5 && same(buffer, "ping2", 5), "ReadFile the host's second message");
    check(WriteFile(pipe, "pong", 4, &count, NULL) && count == 4, "WriteFile an answer");

    // Far more than the pipe holds, so writes wait for the host to read.
    for (int i = 0; i < 16; i++) {
        for (int j = 0; j < 4096; j++)
            block[j] = (char)i;

        check(WriteFile(pipe, block, sizeof(block), &count, NULL) && count == sizeof(block), "WriteFile a block");
    }

    // The host closes its end.
    check(!ReadFile(pipe, buffer, sizeof(buffer), &count, NULL) && GetLastError() == ERROR_BROKEN_PIPE, "ReadFile after the host closed its end");
    CloseHandle(pipe);
}

static void testClient(void) {
    char buffer[64];
    DWORD count = 0;
    OVERLAPPED overlapped = { 0 };
    check(WaitNamedPipeW(L"\\\\.\\pipe\\host-server", 5000), "WaitNamedPipeW");

    HANDLE pipe = CreateFileW(L"\\\\.\\pipe\\host-server", GENERIC_READ | GENERIC_WRITE, 0, NULL, OPEN_EXISTING, FILE_FLAG_OVERLAPPED, NULL);
    check(pipe != INVALID_HANDLE_VALUE, "CreateFileW on the host's pipe");
    overlapped.hEvent = CreateEventW(NULL, 1, 0, NULL);

    // The host answers after 100 ms. If time didn't pass for real, the wait would time out first.
    check(WriteFile(pipe, "hello", 5, &count, &overlapped), "WriteFile to the host");
    check(!ReadFile(pipe, buffer, sizeof(buffer), NULL, &overlapped) && GetLastError() == ERROR_IO_PENDING, "ReadFile starts");
    check(WaitForSingleObject(overlapped.hEvent, 10000) == WAIT_OBJECT_0, "waiting for the host's answer");
    check(GetOverlappedResult(pipe, &overlapped, &count, 0) && count == 5 && same(buffer, "world", 5), "the host's answer");

    // It says nothing more until the program closes its end.
    check(!ReadFile(pipe, buffer, sizeof(buffer), NULL, &overlapped) && GetLastError() == ERROR_IO_PENDING, "ReadFile starts again");
    check(WaitForSingleObject(overlapped.hEvent, 50) == WAIT_TIMEOUT, "waiting for nothing");
    check(CancelIo(pipe), "CancelIo");
    CloseHandle(overlapped.hEvent);
    CloseHandle(pipe);
}

void mainCRTStartup(void) {
    testServer();
    testClient();

    if (failures == 0)
        print("All host pipe checks passed.\r\n");

    ExitProcess(failures);
}
