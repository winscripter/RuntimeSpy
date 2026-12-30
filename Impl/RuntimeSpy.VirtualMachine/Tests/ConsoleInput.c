// Compile with (i386, no CRT):
// gcc -m32 ConsoleInput.c -o ConsoleInput.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe ConsoleInput.c -o ConsoleInput64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: prints "All console input checks passed." and exits with code 0.
// Each failed check prints "FAIL <name>", and the exit code is the number of failures.
//
// Checks reading the console with ReadFile, ReadConsoleW and the C runtime's fgets, fgetc
// and fread. It needs a host that types the lines the checks below expect, each once the
// program waits for it (see RunConsoleInputTest in the test app); "Ready" says it's about to.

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

__declspec(dllimport) BOOL __stdcall ReadConsoleW(HANDLE hConsoleInput, void *lpBuffer, DWORD nNumberOfCharsToRead, DWORD *lpNumberOfCharsRead, void *pInputControl);
__declspec(dllimport) HANDLE __stdcall LoadLibraryA(const char *lpLibFileName);
__declspec(dllimport) void *__stdcall GetProcAddress(HANDLE hModule, const char *lpProcName);

typedef void *(__cdecl *ACRT_IOB_FUNC)(unsigned int index);
typedef char *(__cdecl *FGETS)(char *str, int numChars, void *stream);
typedef int(__cdecl *FGETC)(void *stream);
typedef size_t(__cdecl *FREAD)(void *buffer, size_t size, size_t count, void *stream);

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

void mainCRTStartup(void) {
    HANDLE input = GetStdHandle(STD_INPUT_HANDLE);
    char buffer[64];
    wchar_t wide[64];
    DWORD read = 99;

    // The host types "first" only after this.
    print("Ready\r\n");
    check(ReadFile(input, buffer, sizeof(buffer), &read, NULL) && read == 7 && same(buffer, "first\r\n", 7), "ReadFile a line");

    // What doesn't fit stays for the next read, which stops at the line's end though "third" is there too.
    check(ReadFile(input, buffer, 3, &read, NULL) && read == 3 && same(buffer, "sec", 3), "ReadFile part of a line");
    check(ReadFile(input, buffer, sizeof(buffer), &read, NULL) && read == 5 && same(buffer, "ond\r\n", 5), "ReadFile the rest of a line");
    check(ReadFile(input, buffer, sizeof(buffer), &read, NULL) && read == 7 && same(buffer, "third\r\n", 7), "ReadFile a line typed ahead");

    // An e with an acute accent, then a chick, which is two UTF-16 units. Read one at a time.
    static const wchar_t expected[] = { 0xE9, 0xD83D, 0xDC24, '\r', '\n' };

    for (int i = 0; i < 5; i++)
        check(ReadConsoleW(input, wide, 1, &read, NULL) && read == 1 && wide[0] == expected[i], "ReadConsoleW one character at a time");

    check(ReadConsoleW(input, wide, 64, &read, NULL) && read == 4 && wide[0] == 'o' && wide[1] == 'k' && wide[2] == '\r' && wide[3] == '\n', "ReadConsoleW a line");
    check(!ReadConsoleW(GetStdHandle(STD_OUTPUT_HANDLE), wide, 1, &read, NULL) && GetLastError() == 6, "ReadConsoleW on an output handle");

    // Ctrl+Z: the read succeeds with nothing, and the next one reads on.
    check(ReadFile(input, buffer, sizeof(buffer), &read, NULL) && read == 0, "ReadFile after Ctrl+Z");

    HANDLE crt = LoadLibraryA("ucrtbase.dll");
    ACRT_IOB_FUNC iob = (ACRT_IOB_FUNC)GetProcAddress(crt, "__acrt_iob_func");
    FGETS fgets = (FGETS)GetProcAddress(crt, "fgets");
    FGETC fgetc = (FGETC)GetProcAddress(crt, "fgetc");
    FREAD fread = (FREAD)GetProcAddress(crt, "fread");
    check(iob != NULL && fgets != NULL && fgetc != NULL && fread != NULL, "finding the C runtime's functions");

    if (failures == 0) {
        void *standardInput = iob(0);

        // Text mode: "\r\n" is one character.
        check(fgets(buffer, sizeof(buffer), standardInput) == buffer && same(buffer, "fgets\n", 7), "fgets a line");
        check(fgetc(standardInput) == 'x' && fgetc(standardInput) == '\n', "fgetc");
        check(fread(buffer, 1, 6, standardInput) == 6 && same(buffer, "ab\ncd\n", 6), "fread across lines");
        check(fgetc(standardInput) == -1, "fgetc after Ctrl+Z");
    }

    if (failures == 0)
        print("All console input checks passed.\r\n");

    ExitProcess(failures);
}
