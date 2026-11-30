// A DLL with static TLS, for ThreadLocal.c, which loads it at run time.
// Compile with (i386, no CRT):
// gcc -m32 -shared TlsDll.c -o TlsDll.dll -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_DllMain@12
// And for x86-64 (no decoration on the entry symbol), into the x64 folder:
// C:\msys64\ucrt64\bin\gcc.exe -shared TlsDll.c -o x64\TlsDll.dll -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,DllMain
//
// GCC's __thread uses emulated TLS on Windows, which the loader never sees, so the TLS
// directory is declared by hand: ld points the image's TLS directory at a symbol named
// _tls_used, as it does for the mingw-w64 CRT.
//
// It logs what the loader calls: 'T' for its TLS callback and 'D' for DllMain with
// DLL_PROCESS_ATTACH, 't' and 'd' with DLL_PROCESS_DETACH.

#include <stddef.h> // size_t. A freestanding header, so it needs no CRT.

typedef unsigned long DWORD;
typedef int BOOL;
typedef void *HANDLE;

#define DLL_PROCESS_DETACH 0
#define DLL_PROCESS_ATTACH 1

typedef void(__stdcall *TLS_CALLBACK)(void *dllHandle, DWORD reason, void *reserved);

// IMAGE_TLS_DIRECTORY32 or IMAGE_TLS_DIRECTORY64: size_t has the size of a pointer.
typedef struct {
    size_t StartAddressOfRawData;
    size_t EndAddressOfRawData;
    size_t AddressOfIndex;
    size_t AddressOfCallBacks;
    DWORD SizeOfZeroFill;
    DWORD Characteristics;
} TLS_DIRECTORY;

static void __stdcall tlsCallback(void *dllHandle, DWORD reason, void *reserved);

// Each thread's block: this one int, then 8 zero bytes.
static int tlsTemplate[1] = { 0x33333333 };
static DWORD tlsIndex = 0xDEAD;
static TLS_CALLBACK tlsCallbacks[] = { tlsCallback, 0 };

const TLS_DIRECTORY _tls_used = {
    (size_t)&tlsTemplate[0],
    (size_t)&tlsTemplate[1],
    (size_t)&tlsIndex,
    (size_t)&tlsCallbacks[0],
    8,
    0,
};

static char events[16];
static char *logBuffer = events;
static int logLength;

static void record(char c) {
    if (logLength < 15) {
        logBuffer[logLength++] = c;
        logBuffer[logLength] = 0;
    }
}

static void __stdcall tlsCallback(void *dllHandle, DWORD reason, void *reserved) {
    (void)dllHandle;
    (void)reserved;
    record(reason == DLL_PROCESS_ATTACH ? 'T' : reason == DLL_PROCESS_DETACH ? 't' : '?');
}

// What has been logged since loading, as a NUL-terminated string.
__declspec(dllexport) const char *GetEvents(void) {
    return events;
}

// Logs from now on into the caller's buffer (at least 16 bytes), which outlives the DLL.
__declspec(dllexport) void SetDetachLog(char *buffer) {
    logBuffer = buffer;
    logLength = 0;
    logBuffer[0] = 0;
}

__declspec(dllexport) DWORD GetTlsIndex(void) {
    return tlsIndex;
}

// This DLL's block for the calling thread: TEB.ThreadLocalStoragePointer[tlsIndex].
__declspec(dllexport) int *GetTlsBlock(void) {
    void **blocks;
#ifdef _WIN64
    __asm__ volatile("movq %%gs:0x58, %0" : "=r"(blocks));
#else
    __asm__ volatile("movl %%fs:0x2C, %0" : "=r"(blocks));
#endif
    return (int *)blocks[tlsIndex];
}

BOOL __stdcall DllMain(HANDLE instance, DWORD reason, void *reserved) {
    (void)instance;
    (void)reserved;

    if (reason == DLL_PROCESS_ATTACH)
        record('D');
    else if (reason == DLL_PROCESS_DETACH)
        record('d');

    return 1;
}
