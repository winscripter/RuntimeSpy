// A DLL with static TLS that logs the loader's notifications, for ThreadControl.c, which
// imports it.
// Compile with (i386, no CRT):
// gcc -m32 -shared ThreadDll.c -o ThreadDll.dll -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_DllMain@12
// And for x86-64 (no decoration on the entry symbol), into the x64 folder:
// C:\msys64\ucrt64\bin\gcc.exe -shared ThreadDll.c -o x64\ThreadDll.dll -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,DllMain
//
// GCC's __thread uses emulated TLS on Windows, which the loader never sees, so the TLS
// directory is declared by hand: ld points the image's TLS directory at a symbol named
// _tls_used, as it does for the mingw-w64 CRT.
//
// The log has one letter per call. Its TLS callback logs 'P' (DLL_PROCESS_ATTACH), 'p'
// (DLL_PROCESS_DETACH), 'T' (DLL_THREAD_ATTACH) and 't' (DLL_THREAD_DETACH); DllMain logs
// 'A', 'a', 'B' and 'b'. The exe logs into it too, through Record.
//
// On DLL_PROCESS_DETACH from ExitProcess, it checks what the exe asked it to (see
// SetExitChecks) and prints the exe's message, or why it doesn't: by then the exe can't
// print anything itself.

#include <stddef.h> // size_t. A freestanding header, so it needs no CRT.

typedef unsigned long DWORD;
typedef int BOOL;
typedef void *HANDLE;

#define DLL_PROCESS_DETACH 0
#define DLL_PROCESS_ATTACH 1
#define DLL_THREAD_ATTACH 2
#define DLL_THREAD_DETACH 3
#define STD_OUTPUT_HANDLE ((DWORD)-11)
#define WAIT_OBJECT_0 0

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

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) BOOL __stdcall DisableThreadLibraryCalls(HANDLE hLibModule);
__declspec(dllimport) DWORD __stdcall WaitForSingleObject(HANDLE hHandle, DWORD dwMilliseconds);

static void __stdcall tlsCallback(void *dllHandle, DWORD reason, void *reserved);

// Each thread's block: this one int, then 4 zero bytes.
static int tlsTemplate[1] = { 0x22222222 };
static DWORD tlsIndex = 0xDEAD;
static TLS_CALLBACK tlsCallbacks[] = { tlsCallback, 0 };

const TLS_DIRECTORY _tls_used = {
    (size_t)&tlsTemplate[0],
    (size_t)&tlsTemplate[1],
    (size_t)&tlsIndex,
    (size_t)&tlsCallbacks[0],
    4,
    0,
};

static HANDLE self;
static char events[64];
static int eventCount;

// Set by SetExitChecks.
static const char *exitMessage;
static int markedAt = -1;
static HANDLE endedThread;

static DWORD length(const char *s) {
    DWORD n = 0;
    while (s[n] != 0)
        n++;
    return n;
}

static void print(const char *s) {
    DWORD written;
    WriteFile(GetStdHandle(STD_OUTPUT_HANDLE), s, length(s), &written, 0);
}

static int same(const char *a, const char *b) {
    while (*a != 0 && *a == *b) {
        a++;
        b++;
    }

    return *a == *b;
}

__declspec(dllexport) void Record(char c) {
    if (eventCount < 63) {
        events[eventCount++] = c;
        events[eventCount] = 0;
    }
}

// What has been logged since the last ClearEvents, as a NUL-terminated string.
__declspec(dllexport) const char *GetEvents(void) {
    return events;
}

__declspec(dllexport) void ClearEvents(void) {
    eventCount = 0;
    events[0] = 0;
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

__declspec(dllexport) BOOL DisableCalls(void) {
    return DisableThreadLibraryCalls(self);
}

// On DLL_PROCESS_DETACH from ExitProcess, prints message if the log since now holds just
// this DLL's own 'p' (no thread said goodbye), and thread, which was running, has ended.
__declspec(dllexport) void SetExitChecks(const char *message, HANDLE thread) {
    exitMessage = message;
    markedAt = eventCount;
    endedThread = thread;
}

static void __stdcall tlsCallback(void *dllHandle, DWORD reason, void *reserved) {
    (void)dllHandle;
    (void)reserved;
    Record(reason == DLL_PROCESS_ATTACH ? 'P' : reason == DLL_PROCESS_DETACH ? 'p' : reason == DLL_THREAD_ATTACH ? 'T' : 't');
}

BOOL __stdcall DllMain(HANDLE instance, DWORD reason, void *reserved) {
    self = instance;
    Record(reason == DLL_PROCESS_ATTACH ? 'A' : reason == DLL_PROCESS_DETACH ? 'a' : reason == DLL_THREAD_ATTACH ? 'B' : 'b');

    if (reason == DLL_PROCESS_DETACH && exitMessage != 0) {
        if (reserved == 0)
            print("FAIL ExitProcess's DLL_PROCESS_DETACH has lpReserved non-NULL\r\n");
        else if (markedAt < 0 || !same(events + markedAt, "pa"))
            print("FAIL ExitProcess ends the other threads without DLL_THREAD_DETACH\r\n");
        else if (WaitForSingleObject(endedThread, 0) != WAIT_OBJECT_0)
            print("FAIL threads ExitProcess ended are signaled\r\n");
        else
            print(exitMessage);
    }

    return 1;
}
