// Compile with (i386, no CRT):
// gcc -m32 HelloWorld.c -o HelloWorld.exe -nostdlib -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe HelloWorld.c -o HelloWorld64.exe -nostdlib -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: writes "Hello, world!\r\n" to standard output,
// then exits with code 0.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef int BOOL;

#define STD_OUTPUT_HANDLE ((DWORD)-11)

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) __attribute__((noreturn)) void __stdcall ExitProcess(unsigned int uExitCode);

void mainCRTStartup(void) {
    static const char message[] = "Hello, world!\r\n";
    DWORD written;

    HANDLE out = GetStdHandle(STD_OUTPUT_HANDLE);
    WriteFile(out, message, sizeof(message) - 1, &written, 0);
    ExitProcess(0);
}
