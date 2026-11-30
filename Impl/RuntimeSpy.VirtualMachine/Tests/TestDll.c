// A DLL for DllHost.c, which imports it statically. Compile with (i386, no CRT):
// gcc -m32 -shared TestDll.c -o TestDll.dll -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_DllMain@12 -Wl,--image-base,0x10000000
// And for x86-64 (no decoration on the entry symbol), into the x64 folder:
// C:\msys64\ucrt64\bin\gcc.exe -shared TestDll.c -o x64\TestDll.dll -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,DllMain -Wl,--image-base,0x10000000
//
// RelocDll.dll asks for the same base address, so whichever loads second must be
// relocated. TestDll loads first, with the executable.

typedef unsigned long DWORD;
typedef int BOOL;
typedef void *HANDLE;

#define DLL_PROCESS_DETACH 0
#define DLL_PROCESS_ATTACH 1

__declspec(dllimport) void __stdcall SetLastError(DWORD dwErrCode);

static int attachCount;

// Data exports. exportedPointer holds an absolute address, so it needs a base
// relocation if the DLL doesn't load at its preferred base.
__declspec(dllexport) int exportedValue = 42;
__declspec(dllexport) int *exportedPointer = &exportedValue;

__declspec(dllexport) int AddNumbers(int a, int b) {
    return a + b;
}

// How many times DllMain ran with DLL_PROCESS_ATTACH: exactly once, before the
// executable's entry point.
__declspec(dllexport) int GetAttachCount(void) {
    return attachCount;
}

// Calls kernel32 from inside the DLL: the DLL's own imports must be bound too.
__declspec(dllexport) void SetErrorTo(DWORD error) {
    SetLastError(error);
}

BOOL __stdcall DllMain(HANDLE instance, DWORD reason, void *reserved) {
    (void)instance;
    (void)reserved;

    if (reason == DLL_PROCESS_ATTACH)
        attachCount++;

    return 1;
}
