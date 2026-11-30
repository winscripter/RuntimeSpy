// Compile with (i386, no CRT):
// gcc -m32 StackOverflow.c -o StackOverflow.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe StackOverflow.c -o StackOverflow64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: recursion without end runs the stack out, which must
// crash the process with STATUS_STACK_OVERFLOW (0xC00000FD), a write fault, as on
// Windows. Nothing handles it.

typedef unsigned long DWORD;

__declspec(dllimport) __attribute__((noreturn)) void __stdcall ExitProcess(unsigned int uExitCode);

static int recurse(int depth) {
    volatile char buffer[1024];

    buffer[0] = (char)depth;
    return recurse(depth + 1) + buffer[0];
}

void mainCRTStartup(void) {
    recurse(0);
    ExitProcess(1);
}
