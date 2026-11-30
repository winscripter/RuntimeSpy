// Compile with (i386, no CRT):
// gcc -m32 PathsAndHandles.c -o PathsAndHandles.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe PathsAndHandles.c -o PathsAndHandles64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: prints "All path and handle checks passed." and exits
// with code 0. Each failed check prints "FAIL <name>", and the exit code is the number
// of failures. The program leaves no files behind.

#include <stddef.h> // wchar_t. A freestanding header, so it needs no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef long LONG;
typedef int BOOL;
typedef wchar_t WCHAR;

#define FALSE 0
#define INVALID_HANDLE_VALUE ((HANDLE)(LONG)-1)
#define STD_OUTPUT_HANDLE ((DWORD)-11)

#define GENERIC_READ 0x80000000UL
#define GENERIC_WRITE 0x40000000UL
#define CREATE_NEW 1
#define FILE_ATTRIBUTE_NORMAL 0x80
#define FILE_BEGIN 0
#define FILE_CURRENT 1
#define DUPLICATE_CLOSE_SOURCE 0x1
#define DUPLICATE_SAME_ACCESS 0x2

#define ERROR_ACCESS_DENIED 5
#define ERROR_INVALID_HANDLE 6
#define ERROR_SHARING_VIOLATION 32
#define ERROR_INVALID_NAME 123

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) BOOL __stdcall ReadFile(HANDLE hFile, void *lpBuffer, DWORD nNumberOfBytesToRead, DWORD *lpNumberOfBytesRead, void *lpOverlapped);
__declspec(dllimport) HANDLE __stdcall CreateFileW(const WCHAR *lpFileName, DWORD dwDesiredAccess, DWORD dwShareMode, void *lpSecurityAttributes, DWORD dwCreationDisposition, DWORD dwFlagsAndAttributes, HANDLE hTemplateFile);
__declspec(dllimport) BOOL __stdcall CloseHandle(HANDLE hObject);
__declspec(dllimport) DWORD __stdcall SetFilePointer(HANDLE hFile, LONG lDistanceToMove, LONG *lpDistanceToMoveHigh, DWORD dwMoveMethod);
__declspec(dllimport) BOOL __stdcall DeleteFileW(const WCHAR *lpFileName);
__declspec(dllimport) DWORD __stdcall GetLastError(void);
__declspec(dllimport) DWORD __stdcall GetFullPathNameW(const WCHAR *lpFileName, DWORD nBufferLength, WCHAR *lpBuffer, WCHAR **lpFilePart);
__declspec(dllimport) BOOL __stdcall DuplicateHandle(HANDLE hSourceProcessHandle, HANDLE hSourceHandle, HANDLE hTargetProcessHandle, HANDLE *lpTargetHandle, DWORD dwDesiredAccess, BOOL bInheritHandle, DWORD dwOptions);
__declspec(dllimport) HANDLE __stdcall GetCurrentProcess(void);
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

static int wequal(const WCHAR *a, const WCHAR *b) {
    DWORD i = 0;
    while (a[i] != 0 && a[i] == b[i])
        i++;
    return a[i] == b[i];
}

static void testGetFullPathName(void) {
    WCHAR buffer[64];
    WCHAR *filePart;
    DWORD n;

    // Relative path with "..", and a trailing dot that Windows strips.
    filePart = 0;
    n = GetFullPathNameW(L"dir\\..\\file.txt.", 64, buffer, &filePart);
    check(n == 11 && wequal(buffer, L"C:\\file.txt"), "GetFullPathNameW normalizes");
    check(filePart == buffer + 3, "GetFullPathNameW lpFilePart points at the name");

    // Forward slashes; a trailing separator is kept and leaves no file part.
    filePart = buffer;
    n = GetFullPathNameW(L"C:/Dir/Sub/", 64, buffer, &filePart);
    check(n == 11 && wequal(buffer, L"C:\\Dir\\Sub\\"), "GetFullPathNameW keeps a trailing separator");
    check(filePart == 0, "GetFullPathNameW lpFilePart is NULL for a directory");

    // Wildcards are fine here, unlike in CreateFile.
    n = GetFullPathNameW(L"C:\\*.txt", 64, buffer, 0);
    check(n == 8 && wequal(buffer, L"C:\\*.txt"), "GetFullPathNameW accepts wildcards");

    // Too small: returns the size needed including the terminator, writes nothing.
    buffer[0] = L'X';
    n = GetFullPathNameW(L"abc", 4, buffer, 0);
    check(n == 7 && buffer[0] == L'X', "GetFullPathNameW reports the size needed");

    // Exactly big enough.
    n = GetFullPathNameW(L"abc", 7, buffer, 0);
    check(n == 6 && wequal(buffer, L"C:\\abc"), "GetFullPathNameW with an exact-size buffer");

    n = GetFullPathNameW(L"", 64, buffer, 0);
    check(n == 0 && GetLastError() == ERROR_INVALID_NAME, "GetFullPathNameW on an empty path");
}

static void testDuplicateFileHandles(void) {
    HANDLE process = GetCurrentProcess();
    HANDLE file, duplicate, readOnly, moved, other;
    char buffer[8];
    DWORD n;

    file = CreateFileW(L"C:\\Dup.txt", GENERIC_READ | GENERIC_WRITE, 0, 0, CREATE_NEW, FILE_ATTRIBUTE_NORMAL, 0);
    check(file != INVALID_HANDLE_VALUE, "CreateFileW");
    check(WriteFile(file, "abc", 3, &n, 0) && n == 3, "WriteFile");

    check(DuplicateHandle(process, file, process, &duplicate, 0, FALSE, DUPLICATE_SAME_ACCESS) && duplicate != file, "DuplicateHandle DUPLICATE_SAME_ACCESS");
    check(SetFilePointer(duplicate, 0, 0, FILE_CURRENT) == 3, "duplicates share the file pointer");

    check(CloseHandle(file), "CloseHandle (original)");
    check(SetFilePointer(duplicate, 0, 0, FILE_BEGIN) == 0 && ReadFile(duplicate, buffer, sizeof(buffer), &n, 0) && n == 3 && equal(buffer, "abc", 3),
          "the file stays open while a duplicate exists");

    check(DuplicateHandle(process, duplicate, process, &readOnly, GENERIC_READ, FALSE, 0), "DuplicateHandle with less access");
    check(!WriteFile(readOnly, "x", 1, &n, 0) && GetLastError() == ERROR_ACCESS_DENIED, "WriteFile through a read-only duplicate");
    check(!DuplicateHandle(process, readOnly, process, &other, GENERIC_WRITE, FALSE, 0) && GetLastError() == ERROR_ACCESS_DENIED, "DuplicateHandle can't add access");

    check(DuplicateHandle(process, readOnly, process, &moved, 0, FALSE, DUPLICATE_SAME_ACCESS | DUPLICATE_CLOSE_SOURCE), "DuplicateHandle DUPLICATE_CLOSE_SOURCE");
    check(!CloseHandle(readOnly) && GetLastError() == ERROR_INVALID_HANDLE, "DUPLICATE_CLOSE_SOURCE closed the source");

    check(!DeleteFileW(L"C:\\Dup.txt") && GetLastError() == ERROR_SHARING_VIOLATION, "DeleteFileW while duplicates are open");
    check(CloseHandle(duplicate) && CloseHandle(moved), "CloseHandle (duplicates)");
    check(DeleteFileW(L"C:\\Dup.txt"), "DeleteFileW after the last handle closed");
}

static void testDuplicateProcessHandles(void) {
    HANDLE process = GetCurrentProcess();
    HANDLE real, output, ignored;

    check(DuplicateHandle(process, process, process, &real, 0, FALSE, DUPLICATE_SAME_ACCESS) && real != process, "duplicate the current-process pseudo-handle");
    check(DuplicateHandle(real, out, real, &output, 0, FALSE, DUPLICATE_SAME_ACCESS), "DuplicateHandle through a real process handle");
    check(CloseHandle(output) && CloseHandle(real), "CloseHandle (process and output duplicates)");
    check(CloseHandle(process), "CloseHandle on the pseudo-handle");

    check(!DuplicateHandle(process, (HANDLE)0x1230, process, &ignored, 0, FALSE, DUPLICATE_SAME_ACCESS) && GetLastError() == ERROR_INVALID_HANDLE, "DuplicateHandle with an invalid source");
}

void mainCRTStartup(void) {
    out = GetStdHandle(STD_OUTPUT_HANDLE);

    testGetFullPathName();
    testDuplicateFileHandles();
    testDuplicateProcessHandles();

    if (failures == 0)
        print("All path and handle checks passed.\r\n");

    ExitProcess(failures);
}
