// Compile with:
// gcc -m32 vminit.c -o vminit32.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// C:\msys64\ucrt64\bin\gcc.exe vminit.c -o vminit64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console

__declspec(dllimport) __attribute__((noreturn)) void __stdcall ExitProcess(unsigned int uExitCode);

void mainCRTStartup(void) {
    ExitProcess(123456789);
}
