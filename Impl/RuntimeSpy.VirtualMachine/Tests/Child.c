// A program that Processes.c starts, which does what its command line's second word says.
// The TestApp installs it as C:\Tests\Child.exe, 32-bit or 64-bit like the parent.
// Compile with (i386, no CRT):
// gcc -m32 Child.c -o Child.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe Child.c -o Child64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
//   exit N   Exits with code N.
//   return   Returns 3 from its entry point.
//   crash    Writes to address 0.
//   echo     Writes its command line to standard output.
//   env      Writes the PULLET environment variable to standard output.
//   cwd      Writes its current directory to standard output.
//   signal   Waits for the event PulletGo, then sets PulletDone and exits with 7.
//   pipe     Writes "child" to the named pipe \\.\pipe\pullet-family.
//   wait     Sleeps until it's terminated.

#include <stddef.h> // wchar_t. A freestanding header, so it needs no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef int BOOL;

#define STD_OUTPUT_HANDLE ((DWORD)-11)
#define INFINITE 0xFFFFFFFF
#define GENERIC_WRITE 0x40000000
#define OPEN_EXISTING 3
#define SYNCHRONIZE 0x00100000
#define EVENT_MODIFY_STATE 0x0002

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) wchar_t *__stdcall GetCommandLineW(void);
__declspec(dllimport) DWORD __stdcall GetEnvironmentVariableW(const wchar_t *lpName, wchar_t *lpBuffer, DWORD nSize);
__declspec(dllimport) DWORD __stdcall GetCurrentDirectoryW(DWORD nBufferLength, wchar_t *lpBuffer);
__declspec(dllimport) HANDLE __stdcall OpenEventW(DWORD dwDesiredAccess, BOOL bInheritHandle, const wchar_t *lpName);
__declspec(dllimport) BOOL __stdcall SetEvent(HANDLE hEvent);
__declspec(dllimport) DWORD __stdcall WaitForSingleObject(HANDLE hHandle, DWORD dwMilliseconds);
__declspec(dllimport) HANDLE __stdcall CreateFileW(const wchar_t *lpFileName, DWORD dwDesiredAccess, DWORD dwShareMode, void *lpSecurityAttributes,
                                                   DWORD dwCreationDisposition, DWORD dwFlagsAndAttributes, HANDLE hTemplateFile);
__declspec(dllimport) void __stdcall Sleep(DWORD dwMilliseconds);
__declspec(dllimport) __attribute__((noreturn)) void __stdcall ExitProcess(unsigned int uExitCode);

static wchar_t text[64];

// Writes a wide string to standard output, a byte per character.
static void writeOut(const wchar_t *s) {
    char narrow[128];
    DWORD n = 0;
    DWORD written;

    while (s[n] != 0 && n < sizeof(narrow)) {
        narrow[n] = (char)s[n];
        n++;
    }

    WriteFile(GetStdHandle(STD_OUTPUT_HANDLE), narrow, n, &written, 0);
}

// The word after the one at s, skipping a quoted first word whole.
static const wchar_t *nextWord(const wchar_t *s) {
    if (*s == '"') {
        s++;

        while (*s != 0 && *s != '"')
            s++;

        if (*s == '"')
            s++;
    } else {
        while (*s != 0 && *s != ' ')
            s++;
    }

    while (*s == ' ')
        s++;

    return s;
}

static int is(const wchar_t *word, const char *name) {
    while (*name != 0) {
        if (*word++ != *name++)
            return 0;
    }

    return *word == 0 || *word == ' ';
}

int mainCRTStartup(void) {
    const wchar_t *line = GetCommandLineW();
    const wchar_t *word = nextWord(line);

    if (is(word, "exit")) {
        const wchar_t *digits = nextWord(word);
        unsigned int code = 0;

        while (*digits >= '0' && *digits <= '9')
            code = (code * 10) + (unsigned int)(*digits++ - '0');

        ExitProcess(code);
    }

    if (is(word, "return"))
        return 3;

    if (is(word, "crash"))
        *(volatile int *)0 = 1;

    if (is(word, "echo")) {
        writeOut(line);
        ExitProcess(0);
    }

    if (is(word, "env")) {
        if (GetEnvironmentVariableW(L"PULLET", text, 64) == 0)
            writeOut(L"(none)");
        else
            writeOut(text);

        ExitProcess(0);
    }

    if (is(word, "cwd")) {
        GetCurrentDirectoryW(64, text);
        writeOut(text);
        ExitProcess(0);
    }

    if (is(word, "signal")) {
        HANDLE go = OpenEventW(SYNCHRONIZE, 0, L"PulletGo");
        HANDLE done = OpenEventW(EVENT_MODIFY_STATE, 0, L"PulletDone");

        if (go == 0 || done == 0)
            ExitProcess(98);

        WaitForSingleObject(go, INFINITE);
        SetEvent(done);
        ExitProcess(7);
    }

    if (is(word, "pipe")) {
        HANDLE pipe = CreateFileW(L"\\\\.\\pipe\\pullet-family", GENERIC_WRITE, 0, 0, OPEN_EXISTING, 0, 0);
        DWORD written;

        if (pipe == (HANDLE)(size_t)-1)
            ExitProcess(97);

        WriteFile(pipe, "child", 5, &written, 0);
        ExitProcess(0);
    }

    if (is(word, "wait")) {
        Sleep(INFINITE);
        ExitProcess(96);
    }

    ExitProcess(99);
}
