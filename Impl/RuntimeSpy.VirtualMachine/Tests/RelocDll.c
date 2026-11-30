// A DLL for DllHost.c, which loads it at run time from C:\Libs through PATH.
// Compile with (i386, no CRT):
// gcc -m32 -shared RelocDll.c -o RelocDll.dll -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_DllMain@12 -Wl,--image-base,0x10000000
// And for x86-64 (no decoration on the entry symbol), into the x64 folder:
// C:\msys64\ucrt64\bin\gcc.exe -shared RelocDll.c -o x64\RelocDll.dll -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,DllMain -Wl,--image-base,0x10000000
//
// It asks for the same base address as TestDll.dll, which is already loaded there,
// so it's always relocated.
//
// Its DllMain fails if the environment variable RELOCDLL_FAIL is set, so that the
// host can check what a failed DLL_PROCESS_ATTACH does.

typedef unsigned long DWORD;
typedef int BOOL;
typedef void *HANDLE;
typedef unsigned short WCHAR;

#define DLL_PROCESS_DETACH 0
#define DLL_PROCESS_ATTACH 1

__declspec(dllimport) DWORD __stdcall GetEnvironmentVariableW(const WCHAR *lpName, WCHAR *lpBuffer, DWORD nSize);

static int *detachCounter;

__declspec(dllexport) int relocValue = 7;
__declspec(dllexport) int *relocPointer = &relocValue;

// Compiled code that reaches relocValue through an absolute address on i386; on
// x86-64 it's RIP-relative, and relocPointer is what checks the relocation.
__declspec(dllexport) int *GetPointerToValue(void) {
    return &relocValue;
}

// DllMain increments *counter on DLL_PROCESS_DETACH.
__declspec(dllexport) void SetDetachCounter(int *counter) {
    detachCounter = counter;
}

BOOL __stdcall DllMain(HANDLE instance, DWORD reason, void *reserved) {
    (void)instance;
    (void)reserved;

    if (reason == DLL_PROCESS_ATTACH) {
        static const WCHAR name[] = { 'R', 'E', 'L', 'O', 'C', 'D', 'L', 'L', '_', 'F', 'A', 'I', 'L', 0 };
        WCHAR value[8];

        if (GetEnvironmentVariableW(name, value, 8) != 0)
            return 0;
    }

    if (reason == DLL_PROCESS_DETACH && detachCounter != 0)
        (*detachCounter)++;

    return 1;
}
