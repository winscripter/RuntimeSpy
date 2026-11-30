// Compile with (i386, no CRT):
// gcc -m32 DebugBreak.c -o DebugBreak.exe -nostdlib -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe DebugBreak.c -o DebugBreak64.exe -nostdlib -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console

__declspec(dllimport) void __stdcall DebugBreak(void);

void mainCRTStartup(void) {
    DebugBreak();

    for (;;) {
        // Should never reach here during normal debugging.
    }
}
