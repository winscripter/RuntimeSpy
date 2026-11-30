// Compile with (i386, no CRT):
// gcc -m32 FailFast.c -o FailFast.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe FailFast.c -o FailFast64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: the process ends with STATUS_STACK_BUFFER_OVERRUN
// (0xC0000409) and parameters 1 and 2, as an unhandled exception at 0x12345678, and
// prints nothing: RaiseFailFastException calls no handler and no filter, and doesn't
// return. RaiseFailFastException is newer than the 32-bit MinGW import library, so
// it's looked up at run time.

#include <stddef.h> // size_t and wchar_t. Freestanding headers, so they need no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef long LONG;
typedef int BOOL;

#define STD_OUTPUT_HANDLE ((DWORD)-11)
#define STATUS_STACK_BUFFER_OVERRUN 0xC0000409
#define EXCEPTION_NONCONTINUABLE 0x1

typedef struct EXCEPTION_RECORD_ {
    DWORD ExceptionCode;
    DWORD ExceptionFlags;
    struct EXCEPTION_RECORD_ *ExceptionRecord;
    void *ExceptionAddress;
    DWORD NumberParameters;
    size_t ExceptionInformation[15];
} EXCEPTION_RECORD;

typedef LONG(__stdcall *VECTORED_HANDLER)(void *);
typedef LONG(__stdcall *TOP_LEVEL_FILTER)(void *);
typedef void(__stdcall *RAISE_FAIL_FAST_EXCEPTION)(EXCEPTION_RECORD *, void *, DWORD);

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) HANDLE __stdcall GetModuleHandleW(const wchar_t *lpModuleName);
__declspec(dllimport) void *__stdcall GetProcAddress(HANDLE hModule, const char *lpProcName);
__declspec(dllimport) void *__stdcall AddVectoredExceptionHandler(DWORD First, VECTORED_HANDLER Handler);
__declspec(dllimport) TOP_LEVEL_FILTER __stdcall SetUnhandledExceptionFilter(TOP_LEVEL_FILTER lpTopLevelExceptionFilter);
__declspec(dllimport) __attribute__((noreturn)) void __stdcall ExitProcess(unsigned int uExitCode);

static HANDLE out;

static void print(const char *s) {
    DWORD n = 0;
    DWORD written;

    while (s[n] != 0)
        n++;

    WriteFile(out, s, n, &written, 0);
}

static LONG __stdcall vectoredHandler(void *pointers) {
    (void)pointers;
    print("FAIL a vectored handler ran\r\n");
    return 0;
}

static LONG __stdcall unhandledFilter(void *pointers) {
    (void)pointers;
    print("FAIL the unhandled exception filter ran\r\n");
    return 0;
}

void mainCRTStartup(void) {
    // Static, so it starts zeroed without a call to memset, which there's no CRT for.
    static EXCEPTION_RECORD record;
    RAISE_FAIL_FAST_EXCEPTION raiseFailFast;

    out = GetStdHandle(STD_OUTPUT_HANDLE);
    AddVectoredExceptionHandler(1, vectoredHandler);
    SetUnhandledExceptionFilter(unhandledFilter);

    raiseFailFast = (RAISE_FAIL_FAST_EXCEPTION)GetProcAddress(GetModuleHandleW(L"kernel32.dll"), "RaiseFailFastException");

    if (raiseFailFast == 0) {
        print("FAIL kernel32 lacks RaiseFailFastException\r\n");
        ExitProcess(1);
    }

    record.ExceptionCode = STATUS_STACK_BUFFER_OVERRUN;
    record.ExceptionFlags = EXCEPTION_NONCONTINUABLE;
    record.ExceptionAddress = (void *)0x12345678;
    record.NumberParameters = 2;
    record.ExceptionInformation[0] = 1;
    record.ExceptionInformation[1] = 2;

    raiseFailFast(&record, 0, 0);

    print("FAIL RaiseFailFastException returned\r\n");
    ExitProcess(2);
}
