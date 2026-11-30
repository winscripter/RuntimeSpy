// Compile with (i386, no CRT):
// gcc -m32 AccessViolation.c -o AccessViolation.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe AccessViolation.c -o AccessViolation64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: an access violation writing 0x00500010. Exit codes 1 to
// 3 mean a step before the fault failed; exit code 4 means the write didn't fault.

#include <stddef.h> // size_t. A freestanding header, so it needs no CRT.

typedef unsigned long DWORD;
typedef int BOOL;

#define MEM_COMMIT 0x1000
#define MEM_RESERVE 0x2000
#define PAGE_READONLY 0x02
#define PAGE_READWRITE 0x04

__declspec(dllimport) void *__stdcall VirtualAlloc(void *lpAddress, size_t dwSize, DWORD flAllocationType, DWORD flProtect);
__declspec(dllimport) BOOL __stdcall VirtualProtect(void *lpAddress, size_t dwSize, DWORD flNewProtect, DWORD *lpflOldProtect);
__declspec(dllimport) __attribute__((noreturn)) void __stdcall ExitProcess(unsigned int uExitCode);

void mainCRTStartup(void) {
    volatile char *page = VirtualAlloc((void *)0x00500000, 4096, MEM_RESERVE | MEM_COMMIT, PAGE_READWRITE);
    DWORD old;

    if (page != (volatile char *)0x00500000)
        ExitProcess(1);

    page[0x10] = 1;

    if (!VirtualProtect((void *)page, 4096, PAGE_READONLY, &old))
        ExitProcess(2);

    if (page[0x10] != 1)
        ExitProcess(3);

    page[0x10] = 2; // Must fault: the page is read-only now.

    ExitProcess(4);
}
