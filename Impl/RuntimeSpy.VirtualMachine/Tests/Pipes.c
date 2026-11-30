// Compile with (i386, no CRT):
// gcc -m32 Pipes.c -o Pipes.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe Pipes.c -o Pipes64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: prints "All pipe checks passed." and exits with code 0.
// Each failed check prints "FAIL <name>", and the exit code is the number of failures.
//
// Checks anonymous pipes, named pipes (connecting, byte and message modes, closing
// either end, disconnecting, WaitNamedPipe), overlapped I/O (pending operations, events,
// GetOverlappedResult, CancelIoEx, ReadFileEx with an alertable wait) and overlapped
// file I/O at an OVERLAPPED's offset.
//
// CancelIoEx is Vista's, newer than 32-bit MinGW's import library, so it's looked up
// with GetProcAddress.

#include <stddef.h> // size_t and wchar_t. Freestanding headers, so they need no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef int BOOL;
typedef DWORD(__stdcall *THREAD_START_ROUTINE)(void *);

typedef struct {
    size_t Internal;
    size_t InternalHigh;
    DWORD Offset;
    DWORD OffsetHigh;
    HANDLE hEvent;
} OVERLAPPED;

typedef void(__stdcall *COMPLETION_ROUTINE)(DWORD dwErrorCode, DWORD dwNumberOfBytesTransfered, OVERLAPPED *lpOverlapped);
typedef BOOL(__stdcall *CANCEL_IO_EX)(HANDLE, OVERLAPPED *);

#define STD_OUTPUT_HANDLE ((DWORD)-11)
#define INVALID_HANDLE_VALUE ((HANDLE)(size_t)-1)
#define INFINITE 0xFFFFFFFF
#define WAIT_OBJECT_0 0
#define WAIT_TIMEOUT 0x102
#define WAIT_IO_COMPLETION 0xC0
#define GENERIC_READ 0x80000000
#define GENERIC_WRITE 0x40000000
#define CREATE_ALWAYS 2
#define OPEN_EXISTING 3
#define FILE_CURRENT 1
#define FILE_FLAG_OVERLAPPED 0x40000000
#define PIPE_ACCESS_DUPLEX 0x3
#define PIPE_TYPE_BYTE 0x0
#define PIPE_TYPE_MESSAGE 0x4
#define PIPE_READMODE_MESSAGE 0x2
#define NMPWAIT_WAIT_FOREVER 0xFFFFFFFF
#define STATUS_PENDING 0x103

#define ERROR_FILE_NOT_FOUND 2
#define ERROR_HANDLE_EOF 38
#define ERROR_INVALID_PARAMETER 87
#define ERROR_BROKEN_PIPE 109
#define ERROR_SEM_TIMEOUT 121
#define ERROR_PIPE_BUSY 231
#define ERROR_NO_DATA 232
#define ERROR_PIPE_NOT_CONNECTED 233
#define ERROR_MORE_DATA 234
#define ERROR_PIPE_CONNECTED 535
#define ERROR_OPERATION_ABORTED 995
#define ERROR_IO_INCOMPLETE 996
#define ERROR_IO_PENDING 997
#define ERROR_NOT_FOUND 1168

#define PIPE_NAME L"\\\\.\\pipe\\pullet"
#define MESSAGE_PIPE_NAME L"\\\\.\\pipe\\pullet-messages"
#define OVERLAPPED_PIPE_NAME L"\\\\.\\pipe\\pullet-overlapped"
#define FILE_NAME L"C:\\Tests\\overlapped.bin"

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, OVERLAPPED *lpOverlapped);
__declspec(dllimport) BOOL __stdcall ReadFile(HANDLE hFile, void *lpBuffer, DWORD nNumberOfBytesToRead, DWORD *lpNumberOfBytesRead, OVERLAPPED *lpOverlapped);
__declspec(dllimport) BOOL __stdcall ReadFileEx(HANDLE hFile, void *lpBuffer, DWORD nNumberOfBytesToRead, OVERLAPPED *lpOverlapped, COMPLETION_ROUTINE lpCompletionRoutine);
__declspec(dllimport) HANDLE __stdcall CreateFileW(const wchar_t *lpFileName, DWORD dwDesiredAccess, DWORD dwShareMode, void *lpSecurityAttributes,
                                                   DWORD dwCreationDisposition, DWORD dwFlagsAndAttributes, HANDLE hTemplateFile);
__declspec(dllimport) BOOL __stdcall DeleteFileW(const wchar_t *lpFileName);
__declspec(dllimport) DWORD __stdcall SetFilePointer(HANDLE hFile, long lDistanceToMove, long *lpDistanceToMoveHigh, DWORD dwMoveMethod);
__declspec(dllimport) BOOL __stdcall CloseHandle(HANDLE hObject);
__declspec(dllimport) DWORD __stdcall GetLastError(void);
__declspec(dllimport) void __stdcall SetLastError(DWORD dwErrCode);
__declspec(dllimport) BOOL __stdcall CreatePipe(HANDLE *hReadPipe, HANDLE *hWritePipe, void *lpPipeAttributes, DWORD nSize);
__declspec(dllimport) HANDLE __stdcall CreateNamedPipeW(const wchar_t *lpName, DWORD dwOpenMode, DWORD dwPipeMode, DWORD nMaxInstances, DWORD nOutBufferSize,
                                                        DWORD nInBufferSize, DWORD nDefaultTimeOut, void *lpSecurityAttributes);
__declspec(dllimport) BOOL __stdcall ConnectNamedPipe(HANDLE hNamedPipe, OVERLAPPED *lpOverlapped);
__declspec(dllimport) BOOL __stdcall DisconnectNamedPipe(HANDLE hNamedPipe);
__declspec(dllimport) BOOL __stdcall WaitNamedPipeW(const wchar_t *lpNamedPipeName, DWORD nTimeOut);
__declspec(dllimport) BOOL __stdcall SetNamedPipeHandleState(HANDLE hNamedPipe, DWORD *lpMode, DWORD *lpMaxCollectionCount, DWORD *lpCollectDataTimeout);
__declspec(dllimport) BOOL __stdcall PeekNamedPipe(HANDLE hNamedPipe, void *lpBuffer, DWORD nBufferSize, DWORD *lpBytesRead, DWORD *lpTotalBytesAvail,
                                                   DWORD *lpBytesLeftThisMessage);
__declspec(dllimport) BOOL __stdcall GetOverlappedResult(HANDLE hFile, OVERLAPPED *lpOverlapped, DWORD *lpNumberOfBytesTransferred, BOOL bWait);
__declspec(dllimport) HANDLE __stdcall CreateEventW(void *lpEventAttributes, BOOL bManualReset, BOOL bInitialState, const wchar_t *lpName);
__declspec(dllimport) DWORD __stdcall WaitForSingleObject(HANDLE hHandle, DWORD dwMilliseconds);
__declspec(dllimport) HANDLE __stdcall CreateThread(void *lpThreadAttributes, size_t dwStackSize, THREAD_START_ROUTINE lpStartAddress, void *lpParameter,
                                                    DWORD dwCreationFlags, DWORD *lpThreadId);
__declspec(dllimport) void __stdcall Sleep(DWORD dwMilliseconds);
__declspec(dllimport) DWORD __stdcall SleepEx(DWORD dwMilliseconds, BOOL bAlertable);
__declspec(dllimport) HANDLE __stdcall GetModuleHandleW(const wchar_t *lpModuleName);
__declspec(dllimport) void *__stdcall GetProcAddress(HANDLE hModule, const char *lpProcName);
__declspec(dllimport) __attribute__((noreturn)) void __stdcall ExitProcess(unsigned int uExitCode);

static HANDLE out;
static unsigned int failures;

static char buffer[32];
static OVERLAPPED overlapped;
static OVERLAPPED routineOverlapped;
static volatile int clientOk;
static volatile int clientBusy;
static volatile int routineCalls;
static volatile DWORD routineError;
static volatile DWORD routineBytes;
static volatile OVERLAPPED *routineGot;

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

static int same(const char *a, const char *b, DWORD n) {
    DWORD i;

    for (i = 0; i < n; i++) {
        if (a[i] != b[i])
            return 0;
    }

    return 1;
}

static void clearOverlapped(OVERLAPPED *o, HANDLE event) {
    o->Internal = 0;
    o->InternalHigh = 0;
    o->Offset = 0;
    o->OffsetHigh = 0;
    o->hEvent = event;
}

static HANDLE openClient(const wchar_t *name) {
    return CreateFileW(name, GENERIC_READ | GENERIC_WRITE, 0, 0, OPEN_EXISTING, 0, 0);
}

static HANDLE createPipe(const wchar_t *name, DWORD openMode, DWORD pipeMode) {
    return CreateNamedPipeW(name, openMode, pipeMode, 1, 4096, 4096, 0, 0);
}

// Thread procedures.

static DWORD __stdcall writeLater(void *pipe) {
    DWORD n;

    Sleep(5);
    return WriteFile((HANDLE)pipe, "later", 5, &n, 0);
}

static DWORD __stdcall pingClient(void *parameter) {
    char reply[8];
    DWORD n = 0;
    HANDLE pipe = openClient(PIPE_NAME);
    HANDLE second = openClient(PIPE_NAME);

    clientBusy = second == INVALID_HANDLE_VALUE && GetLastError() == ERROR_PIPE_BUSY;

    if (pipe == INVALID_HANDLE_VALUE)
        return 0;

    WriteFile(pipe, "ping", 4, &n, 0);
    clientOk = ReadFile(pipe, reply, sizeof(reply), &n, 0) && n == 4 && same(reply, "pong", 4);
    CloseHandle(pipe);
    return 0;
}

static DWORD __stdcall connectLater(void *server) {
    Sleep(5);
    return ConnectNamedPipe((HANDLE)server, 0);
}

static void __stdcall completion(DWORD error, DWORD bytes, OVERLAPPED *o) {
    routineCalls++;
    routineError = error;
    routineBytes = bytes;
    routineGot = o;
}

// Checks.

static void testAnonymousPipes(void) {
    HANDLE reader;
    HANDLE writer;
    HANDLE thread;
    DWORD n = 0;
    DWORD available = 0;

    check(CreatePipe(&reader, &writer, 0, 0), "CreatePipe");
    check(WriteFile(writer, "hello", 5, &n, 0) && n == 5, "writing to an anonymous pipe");
    check(PeekNamedPipe(reader, 0, 0, 0, &available, 0) && available == 5, "PeekNamedPipe tells what's there to read");
    check(ReadFile(reader, buffer, 3, &n, 0) && n == 3 && same(buffer, "hel", 3), "reading part of what was written");

    thread = CreateThread(0, 0, writeLater, writer, 0, 0);
    check(ReadFile(reader, buffer, 2, &n, 0) && n == 2 && same(buffer, "lo", 2), "reading the rest");
    check(ReadFile(reader, buffer, sizeof(buffer), &n, 0) && n == 5 && same(buffer, "later", 5), "a read waits for another thread to write");
    WaitForSingleObject(thread, INFINITE);
    CloseHandle(thread);

    WriteFile(writer, "!", 1, &n, 0);
    CloseHandle(writer);
    check(ReadFile(reader, buffer, sizeof(buffer), &n, 0) && n == 1, "what was written stays readable after the writer closed");
    SetLastError(0);
    check(!ReadFile(reader, buffer, sizeof(buffer), &n, 0) && GetLastError() == ERROR_BROKEN_PIPE && n == 0, "then reads fail with ERROR_BROKEN_PIPE");
    CloseHandle(reader);

    CreatePipe(&reader, &writer, 0, 0);
    CloseHandle(reader);
    SetLastError(0);
    check(!WriteFile(writer, "x", 1, &n, 0) && GetLastError() == ERROR_NO_DATA, "writing after the reader closed fails with ERROR_NO_DATA");
    CloseHandle(writer);
}

static void testNamedPipes(void) {
    HANDLE server;
    HANDLE client;
    HANDLE thread;
    DWORD n = 0;
    DWORD available = 0;
    DWORD left = 0;
    DWORD mode;

    SetLastError(0);
    check(openClient(PIPE_NAME) == INVALID_HANDLE_VALUE && GetLastError() == ERROR_FILE_NOT_FOUND, "CreateFile of a pipe that doesn't exist");

    server = createPipe(PIPE_NAME, PIPE_ACCESS_DUPLEX, PIPE_TYPE_BYTE);
    check(server != INVALID_HANDLE_VALUE, "CreateNamedPipeW");
    SetLastError(0);
    check(createPipe(PIPE_NAME, PIPE_ACCESS_DUPLEX, PIPE_TYPE_BYTE) == INVALID_HANDLE_VALUE && GetLastError() == ERROR_PIPE_BUSY,
          "no more instances than the pipe allows");

    thread = CreateThread(0, 0, pingClient, 0, 0, 0);
    check(ConnectNamedPipe(server, 0), "ConnectNamedPipe waits for a client");
    check(ReadFile(server, buffer, sizeof(buffer), &n, 0) && n == 4 && same(buffer, "ping", 4), "the server reads what the client wrote");
    check(WriteFile(server, "pong", 4, &n, 0) && n == 4, "the server writes to the client");
    SetLastError(0);
    check(!ReadFile(server, buffer, sizeof(buffer), &n, 0) && GetLastError() == ERROR_BROKEN_PIPE, "after the client closes, the server's reads fail with ERROR_BROKEN_PIPE");
    WaitForSingleObject(thread, INFINITE);
    CloseHandle(thread);
    check(clientOk && clientBusy, "the client connects, writes and reads; a second client finds the pipe busy");

    SetLastError(0);
    check(!WriteFile(server, "x", 1, &n, 0) && GetLastError() == ERROR_NO_DATA, "the server's writes after the client closed fail with ERROR_NO_DATA");
    SetLastError(0);
    check(!ConnectNamedPipe(server, 0) && GetLastError() == ERROR_NO_DATA, "ConnectNamedPipe before DisconnectNamedPipe fails with ERROR_NO_DATA");
    check(DisconnectNamedPipe(server), "DisconnectNamedPipe");
    SetLastError(0);
    check(openClient(PIPE_NAME) == INVALID_HANDLE_VALUE && GetLastError() == ERROR_PIPE_BUSY, "a disconnected instance takes no client until ConnectNamedPipe");

    // A client connects while ConnectNamedPipe waits on another thread.
    thread = CreateThread(0, 0, connectLater, server, 0, 0);
    check(WaitNamedPipeW(PIPE_NAME, NMPWAIT_WAIT_FOREVER), "WaitNamedPipe waits until an instance listens");
    client = openClient(PIPE_NAME);
    check(client != INVALID_HANDLE_VALUE && WaitForSingleObject(thread, INFINITE) == WAIT_OBJECT_0, "the client connects to the listening instance");
    CloseHandle(thread);

    SetLastError(0);
    check(!WaitNamedPipeW(PIPE_NAME, 10) && GetLastError() == ERROR_SEM_TIMEOUT, "WaitNamedPipe times out while every instance is busy");

    DisconnectNamedPipe(server);
    SetLastError(0);
    check(!ReadFile(client, buffer, 1, &n, 0) && GetLastError() == ERROR_PIPE_NOT_CONNECTED, "a disconnected client's reads fail with ERROR_PIPE_NOT_CONNECTED");
    CloseHandle(client);
    CloseHandle(server);

    // The server closes first: the client reads what's left.
    server = createPipe(PIPE_NAME, PIPE_ACCESS_DUPLEX, PIPE_TYPE_BYTE);
    client = openClient(PIPE_NAME);
    SetLastError(0);
    check(!ConnectNamedPipe(server, 0) && GetLastError() == ERROR_PIPE_CONNECTED, "ConnectNamedPipe after a client connected fails with ERROR_PIPE_CONNECTED");
    WriteFile(server, "bye", 3, &n, 0);
    CloseHandle(server);
    check(ReadFile(client, buffer, sizeof(buffer), &n, 0) && n == 3, "after the server closes, the client reads what's left");
    SetLastError(0);
    check(!ReadFile(client, buffer, sizeof(buffer), &n, 0) && GetLastError() == ERROR_BROKEN_PIPE, "then its reads fail with ERROR_BROKEN_PIPE");
    SetLastError(0);
    check(!WriteFile(client, "x", 1, &n, 0) && GetLastError() == ERROR_NO_DATA, "and its writes with ERROR_NO_DATA");
    CloseHandle(client);
    SetLastError(0);
    check(openClient(PIPE_NAME) == INVALID_HANDLE_VALUE && GetLastError() == ERROR_FILE_NOT_FOUND, "a pipe's name goes with its last instance");

    // Messages.
    server = createPipe(MESSAGE_PIPE_NAME, PIPE_ACCESS_DUPLEX, PIPE_TYPE_MESSAGE | PIPE_READMODE_MESSAGE);
    client = openClient(MESSAGE_PIPE_NAME);
    WriteFile(client, "abc", 3, &n, 0);
    WriteFile(client, "defgh", 5, &n, 0);
    check(PeekNamedPipe(server, 0, 0, 0, &available, &left) && available == 8 && left == 3, "PeekNamedPipe of a message pipe");
    check(ReadFile(server, buffer, 4, &n, 0) && n == 3 && same(buffer, "abc", 3), "a message read returns one message");
    SetLastError(0);
    check(!ReadFile(server, buffer, 4, &n, 0) && GetLastError() == ERROR_MORE_DATA && n == 4 && same(buffer, "defg", 4),
          "a message longer than the buffer fails with ERROR_MORE_DATA, with what fits");
    check(ReadFile(server, buffer, 4, &n, 0) && n == 1 && buffer[0] == 'h', "the rest of the message comes next");

    WriteFile(server, "12", 2, &n, 0);
    WriteFile(server, "345", 3, &n, 0);
    check(ReadFile(client, buffer, sizeof(buffer), &n, 0) && n == 5 && same(buffer, "12345", 5), "a client in byte read mode reads across messages");
    mode = PIPE_READMODE_MESSAGE;
    check(SetNamedPipeHandleState(client, &mode, 0, 0), "SetNamedPipeHandleState to message read mode");
    WriteFile(server, "ab", 2, &n, 0);
    WriteFile(server, "cd", 2, &n, 0);
    check(ReadFile(client, buffer, sizeof(buffer), &n, 0) && n == 2 && same(buffer, "ab", 2), "then it reads a message at a time");
    CloseHandle(client);
    CloseHandle(server);

    server = createPipe(PIPE_NAME, PIPE_ACCESS_DUPLEX, PIPE_TYPE_BYTE);
    SetLastError(0);
    check(!SetNamedPipeHandleState(server, &mode, 0, 0) && GetLastError() == ERROR_INVALID_PARAMETER, "a byte pipe can't read messages");
    CloseHandle(server);
}

static void testOverlappedPipes(void) {
    CANCEL_IO_EX cancelIoEx = (CANCEL_IO_EX)GetProcAddress(GetModuleHandleW(L"kernel32.dll"), "CancelIoEx");
    HANDLE event = CreateEventW(0, 1, 1, 0);
    HANDLE server = createPipe(OVERLAPPED_PIPE_NAME, PIPE_ACCESS_DUPLEX | FILE_FLAG_OVERLAPPED, PIPE_TYPE_BYTE);
    HANDLE client;
    HANDLE thread;
    DWORD n = 0;

    clearOverlapped(&overlapped, event);
    SetLastError(0);
    check(!ConnectNamedPipe(server, &overlapped) && GetLastError() == ERROR_IO_PENDING, "an overlapped ConnectNamedPipe is pending");
    check(overlapped.Internal == STATUS_PENDING && WaitForSingleObject(event, 0) == WAIT_TIMEOUT, "a pending operation's OVERLAPPED says STATUS_PENDING, its event reset");
    SetLastError(0);
    check(!GetOverlappedResult(server, &overlapped, &n, 0) && GetLastError() == ERROR_IO_INCOMPLETE, "GetOverlappedResult of a pending operation");

    client = openClient(OVERLAPPED_PIPE_NAME);
    check(WaitForSingleObject(event, 0) == WAIT_OBJECT_0 && GetOverlappedResult(server, &overlapped, &n, 0) && overlapped.Internal == 0,
          "a client connecting completes it, signaling the event");

    SetLastError(0);
    check(!ReadFile(server, buffer, sizeof(buffer), 0, &overlapped) && GetLastError() == ERROR_IO_PENDING, "an overlapped read with nothing to read is pending");
    WriteFile(client, "data!", 5, &n, 0);
    check(WaitForSingleObject(event, 0) == WAIT_OBJECT_0 && GetOverlappedResult(server, &overlapped, &n, 0) && n == 5 && same(buffer, "data!", 5),
          "data arriving completes it");

    WriteFile(client, "now", 3, &n, 0);
    n = 0;
    check(ReadFile(server, buffer, sizeof(buffer), &n, &overlapped) && n == 3 && overlapped.InternalHigh == 3 && WaitForSingleObject(event, 0) == WAIT_OBJECT_0,
          "an overlapped read that can complete at once returns TRUE, and signals the event");
    check(WriteFile(server, "hi", 2, 0, &overlapped) && overlapped.InternalHigh == 2, "an overlapped write that fits completes at once");
    check(ReadFile(client, buffer, sizeof(buffer), &n, 0) && n == 2, "the client reads it");

    ReadFile(server, buffer, sizeof(buffer), 0, &overlapped);
    thread = CreateThread(0, 0, writeLater, client, 0, 0);
    check(GetOverlappedResult(server, &overlapped, &n, 1) && n == 5 && same(buffer, "later", 5), "GetOverlappedResult waits for the operation");
    WaitForSingleObject(thread, INFINITE);
    CloseHandle(thread);

    if (cancelIoEx != 0) {
        ReadFile(server, buffer, sizeof(buffer), 0, &overlapped);
        check(cancelIoEx(server, &overlapped), "CancelIoEx of a pending read");
        SetLastError(0);
        check(!GetOverlappedResult(server, &overlapped, &n, 0) && GetLastError() == ERROR_OPERATION_ABORTED && WaitForSingleObject(event, 0) == WAIT_OBJECT_0,
              "a cancelled operation completes with ERROR_OPERATION_ABORTED");
        SetLastError(0);
        check(!cancelIoEx(server, 0) && GetLastError() == ERROR_NOT_FOUND, "CancelIoEx with nothing pending fails with ERROR_NOT_FOUND");
    } else {
        check(0, "CancelIoEx exists");
    }

    SetLastError(0);
    check(!ReadFile(server, buffer, sizeof(buffer), &n, 0) && GetLastError() == ERROR_INVALID_PARAMETER, "an overlapped handle needs an OVERLAPPED");

    clearOverlapped(&routineOverlapped, 0);
    check(ReadFileEx(server, buffer, sizeof(buffer), &routineOverlapped, completion), "ReadFileEx starts a read");
    thread = CreateThread(0, 0, writeLater, client, 0, 0);
    check(SleepEx(INFINITE, 1) == WAIT_IO_COMPLETION && routineCalls == 1 && routineError == 0 && routineBytes == 5 && routineGot == &routineOverlapped,
          "its completion routine runs in an alertable wait once it completes");
    WaitForSingleObject(thread, INFINITE);
    CloseHandle(thread);

    ReadFile(server, buffer, sizeof(buffer), 0, &overlapped);
    CloseHandle(client);
    SetLastError(0);
    check(!GetOverlappedResult(server, &overlapped, &n, 0) && GetLastError() == ERROR_BROKEN_PIPE, "a pending read fails with ERROR_BROKEN_PIPE when the client closes");

    CloseHandle(server);
    CloseHandle(event);
}

static void testOverlappedFiles(void) {
    HANDLE event = CreateEventW(0, 1, 0, 0);
    HANDLE file = CreateFileW(FILE_NAME, GENERIC_READ | GENERIC_WRITE, 0, 0, CREATE_ALWAYS, FILE_FLAG_OVERLAPPED, 0);
    DWORD n = 0;

    check(file != INVALID_HANDLE_VALUE, "CreateFileW with FILE_FLAG_OVERLAPPED");

    clearOverlapped(&overlapped, event);
    overlapped.Offset = 4;
    check(WriteFile(file, "WXYZ", 4, &n, &overlapped) && n == 4 && WaitForSingleObject(event, 0) == WAIT_OBJECT_0 && GetOverlappedResult(file, &overlapped, &n, 0) && n == 4,
          "an overlapped write to a file completes at once, at the OVERLAPPED's offset");

    overlapped.Offset = 0;
    check(ReadFile(file, buffer, 8, &n, &overlapped) && n == 8 && buffer[0] == 0 && same(buffer + 4, "WXYZ", 4), "an overlapped read of a file at an offset");

    overlapped.Offset = 8;
    SetLastError(0);
    check(!ReadFile(file, buffer, 4, &n, &overlapped) && GetLastError() == ERROR_HANDLE_EOF, "an overlapped read at the end of a file fails with ERROR_HANDLE_EOF");
    SetLastError(0);
    check(!ReadFile(file, buffer, 4, &n, 0) && GetLastError() == ERROR_INVALID_PARAMETER, "an overlapped file handle needs an OVERLAPPED");
    CloseHandle(file);

    file = CreateFileW(FILE_NAME, GENERIC_READ, 0, 0, OPEN_EXISTING, 0, 0);
    overlapped.Offset = 5;
    check(ReadFile(file, buffer, 2, &n, &overlapped) && n == 2 && same(buffer, "XY", 2) && SetFilePointer(file, 0, 0, FILE_CURRENT) == 7,
          "a synchronous handle reads at an OVERLAPPED's offset, and its file pointer moves past it");
    overlapped.Offset = 8;
    check(ReadFile(file, buffer, 2, &n, &overlapped) && n == 0, "a synchronous handle reads 0 bytes at the end of a file");
    CloseHandle(file);

    check(DeleteFileW(FILE_NAME), "deleting the file");
    CloseHandle(event);
}

void mainCRTStartup(void) {
    out = GetStdHandle(STD_OUTPUT_HANDLE);

    testAnonymousPipes();
    testNamedPipes();
    testOverlappedPipes();
    testOverlappedFiles();

    if (failures == 0)
        print("All pipe checks passed.\r\n");

    ExitProcess(failures);
}
