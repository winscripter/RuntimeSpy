// Compile with (i386, no CRT):
// gcc -m32 FileIO.c -o FileIO.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe FileIO.c -o FileIO64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// On i386, C symbols get a leading underscore, so the entry symbol is _mainCRTStartup.
// With the wrong name, ld silently falls back to the start of .text, which here is a
// helper function rather than mainCRTStartup.
//
// Expected behavior in the VM: prints "All file I/O checks passed." and exits with
// code 0. Each failed check prints "FAIL <name>", and the exit code is the number of
// failures. The program leaves no files behind.

#include <stddef.h> // wchar_t. A freestanding header, so it needs no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef long LONG;
typedef int BOOL;
typedef wchar_t WCHAR;

#define INVALID_HANDLE_VALUE ((HANDLE)(LONG)-1)
#define STD_OUTPUT_HANDLE ((DWORD)-11)

#define GENERIC_READ 0x80000000UL
#define GENERIC_WRITE 0x40000000UL
#define FILE_SHARE_READ 0x1
#define CREATE_NEW 1
#define CREATE_ALWAYS 2
#define OPEN_EXISTING 3
#define FILE_ATTRIBUTE_NORMAL 0x80
#define FILE_BEGIN 0
#define FILE_CURRENT 1
#define FILE_END 2
#define INVALID_SET_FILE_POINTER ((DWORD)-1)

#define ERROR_FILE_NOT_FOUND 2
#define ERROR_PATH_NOT_FOUND 3
#define ERROR_ACCESS_DENIED 5
#define ERROR_INVALID_HANDLE 6
#define ERROR_FILE_EXISTS 80
#define ERROR_NEGATIVE_SEEK 131

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) BOOL __stdcall ReadFile(HANDLE hFile, void *lpBuffer, DWORD nNumberOfBytesToRead, DWORD *lpNumberOfBytesRead, void *lpOverlapped);
__declspec(dllimport) HANDLE __stdcall CreateFileW(const WCHAR *lpFileName, DWORD dwDesiredAccess, DWORD dwShareMode, void *lpSecurityAttributes, DWORD dwCreationDisposition, DWORD dwFlagsAndAttributes, HANDLE hTemplateFile);
__declspec(dllimport) HANDLE __stdcall CreateFileA(const char *lpFileName, DWORD dwDesiredAccess, DWORD dwShareMode, void *lpSecurityAttributes, DWORD dwCreationDisposition, DWORD dwFlagsAndAttributes, HANDLE hTemplateFile);
__declspec(dllimport) BOOL __stdcall CloseHandle(HANDLE hObject);
__declspec(dllimport) DWORD __stdcall GetFileSize(HANDLE hFile, DWORD *lpFileSizeHigh);
__declspec(dllimport) DWORD __stdcall SetFilePointer(HANDLE hFile, LONG lDistanceToMove, LONG *lpDistanceToMoveHigh, DWORD dwMoveMethod);
__declspec(dllimport) BOOL __stdcall FlushFileBuffers(HANDLE hFile);
__declspec(dllimport) BOOL __stdcall DeleteFileW(const WCHAR *lpFileName);
__declspec(dllimport) BOOL __stdcall DeleteFileA(const char *lpFileName);
__declspec(dllimport) DWORD __stdcall GetLastError(void);
__declspec(dllimport) __attribute__((noreturn)) void __stdcall ExitProcess(unsigned int uExitCode);

static HANDLE out;
static unsigned int failures;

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

static int equal(const char *a, const char *b, DWORD n) {
    for (DWORD i = 0; i < n; i++) {
        if (a[i] != b[i])
            return 0;
    }
    return 1;
}

void mainCRTStartup(void) {
    // "RuntimeSpy " is 11 bytes, "file I/O" is the remaining 8.
    static const char data[] = "RuntimeSpy file I/O";
    const DWORD dataLength = sizeof(data) - 1;
    char buffer[16];
    DWORD n;
    DWORD high;
    HANDLE f;

    out = GetStdHandle(STD_OUTPUT_HANDLE);

    // Create a new file with the wide API and write to it.
    f = CreateFileW(L"C:\\Test.txt", GENERIC_WRITE, 0, 0, CREATE_NEW, FILE_ATTRIBUTE_NORMAL, 0);
    check(f != INVALID_HANDLE_VALUE, "CreateFileW CREATE_NEW");
    check(WriteFile(f, data, dataLength, &n, 0) && n == dataLength, "WriteFile");
    check(FlushFileBuffers(f), "FlushFileBuffers");
    check(CloseHandle(f), "CloseHandle");

    // Creating it again with CREATE_NEW must fail.
    f = CreateFileW(L"C:\\Test.txt", GENERIC_WRITE, 0, 0, CREATE_NEW, FILE_ATTRIBUTE_NORMAL, 0);
    check(f == INVALID_HANDLE_VALUE && GetLastError() == ERROR_FILE_EXISTS, "CreateFileW CREATE_NEW on an existing file");

    // Reopen with the ANSI API, a relative path and different casing.
    f = CreateFileA("tEST.txt", GENERIC_READ, FILE_SHARE_READ, 0, OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL, 0);
    check(f != INVALID_HANDLE_VALUE, "CreateFileA OPEN_EXISTING (relative, case-insensitive)");

    high = 1234;
    check(GetFileSize(f, &high) == dataLength && high == 0, "GetFileSize");

    check(SetFilePointer(f, 11, 0, FILE_BEGIN) == 11, "SetFilePointer FILE_BEGIN");
    check(ReadFile(f, buffer, sizeof(buffer), &n, 0) && n == 8 && equal(buffer, "file I/O", 8), "ReadFile");
    check(ReadFile(f, buffer, sizeof(buffer), &n, 0) && n == 0, "ReadFile at end of file");

    check(SetFilePointer(f, -3, 0, FILE_END) == dataLength - 3, "SetFilePointer FILE_END");
    check(SetFilePointer(f, -100, 0, FILE_CURRENT) == INVALID_SET_FILE_POINTER && GetLastError() == ERROR_NEGATIVE_SEEK, "SetFilePointer before the start");

    check(!WriteFile(f, data, 1, &n, 0) && GetLastError() == ERROR_ACCESS_DENIED, "WriteFile on a read-only handle");

    check(CloseHandle(f), "CloseHandle (read handle)");
    check(!CloseHandle(f) && GetLastError() == ERROR_INVALID_HANDLE, "CloseHandle on a closed handle");

    // Delete it, again with different casing, then make sure it's gone.
    check(DeleteFileW(L"C:\\TEST.TXT"), "DeleteFileW");
    check(!DeleteFileA("C:\\Test.txt") && GetLastError() == ERROR_FILE_NOT_FOUND, "DeleteFileA on a missing file");

    f = CreateFileW(L"C:\\NoSuchDirectory\\File.txt", GENERIC_WRITE, 0, 0, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, 0);
    check(f == INVALID_HANDLE_VALUE && GetLastError() == ERROR_PATH_NOT_FOUND, "CreateFileW in a missing directory");

    if (failures == 0)
        print("All file I/O checks passed.\r\n");

    ExitProcess(failures);
}
