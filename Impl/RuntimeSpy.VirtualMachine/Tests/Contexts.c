// Compile with (i386, no CRT):
// gcc -m32 Contexts.c -o Contexts.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe Contexts.c -o Contexts64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: prints "All context checks passed." and exits with code
// 0. Each failed check prints "FAIL <name>", and the exit code is the number of failures.
//
// Checks GetThreadContext, SetThreadContext (and on x86-64 RtlRestoreContext) resuming
// at a captured state, InitializeContext, CopyContext and the XState functions. CONTEXT
// is used as raw bytes at its fields' offsets. Functions newer than the 32-bit MinGW
// import library are looked up at run time.

#include <stddef.h> // size_t and wchar_t. Freestanding headers, so they need no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef int BOOL;
typedef unsigned short WORD;
typedef unsigned char BYTE;
typedef unsigned long long ULONGLONG;

#define STD_OUTPUT_HANDLE ((DWORD)-11)
#define ERROR_INVALID_HANDLE 6
#define ERROR_NOT_SUPPORTED 50
#define ERROR_INVALID_PARAMETER 87
#define ERROR_INSUFFICIENT_BUFFER 122

#ifdef _WIN64
#define CONTEXT_SIZE 0x4D0
#define CONTEXT_ARCH 0x00100000
#define OTHER_ARCH 0x00010000
#define FLAGS_AT 0x30
#define IP_AT 0xF8
#define SP_AT 0x98
#define AX_AT 0x78
#define XMM0_AT 0x1A0
#define LEGACY_AREA_AT 0x100
#define LEGACY_SECTION 0x08 // CONTEXT_FLOATING_POINT
#define XMM_BYTES 256
#else
#define CONTEXT_SIZE 0x2CC
#define CONTEXT_ARCH 0x00010000
#define OTHER_ARCH 0x00100000
#define FLAGS_AT 0x00
#define IP_AT 0xB8
#define SP_AT 0xC4
#define AX_AT 0xB0
#define XMM0_AT (0xCC + 0xA0)
#define LEGACY_AREA_AT 0xCC
#define LEGACY_SECTION 0x28 // CONTEXT_FLOATING_POINT | CONTEXT_EXTENDED_REGISTERS
#define XMM_BYTES 128
#endif

#define CONTEXT_CONTROL (CONTEXT_ARCH | 0x01)
#define CONTEXT_INTEGER (CONTEXT_ARCH | 0x02)
#define CONTEXT_SEGMENTS (CONTEXT_ARCH | 0x04)
#define CONTEXT_XSTATE (CONTEXT_ARCH | 0x40)
#define CONTEXT_LEGACY (CONTEXT_ARCH | LEGACY_SECTION)

typedef BOOL(__stdcall *INITIALIZE_CONTEXT)(void *Buffer, DWORD ContextFlags, void **Context, DWORD *ContextLength);
typedef BOOL(__stdcall *COPY_CONTEXT)(void *Destination, DWORD ContextFlags, void *Source);
typedef void *(__stdcall *LOCATE_XSTATE_FEATURE)(void *Context, DWORD FeatureId, DWORD *Length);
typedef BOOL(__stdcall *GET_XSTATE_FEATURES_MASK)(void *Context, ULONGLONG *FeatureMask);
typedef BOOL(__stdcall *SET_XSTATE_FEATURES_MASK)(void *Context, ULONGLONG FeatureMask);
typedef ULONGLONG(__stdcall *GET_ENABLED_XSTATE_FEATURES)(void);

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) DWORD __stdcall GetLastError(void);
__declspec(dllimport) void __stdcall SetLastError(DWORD dwErrCode);
__declspec(dllimport) HANDLE __stdcall GetModuleHandleW(const wchar_t *lpModuleName);
__declspec(dllimport) void *__stdcall GetProcAddress(HANDLE hModule, const char *lpProcName);
__declspec(dllimport) HANDLE __stdcall GetCurrentThread(void);
__declspec(dllimport) BOOL __stdcall GetThreadContext(HANDLE hThread, void *lpContext);
__declspec(dllimport) BOOL __stdcall SetThreadContext(HANDLE hThread, const void *lpContext);
#ifdef _WIN64
__declspec(dllimport) void __stdcall RtlCaptureContext(void *ContextRecord);
__declspec(dllimport) void __stdcall RtlRestoreContext(void *ContextRecord, void *ExceptionRecord);
#endif
__declspec(dllimport) __attribute__((noreturn)) void __stdcall ExitProcess(unsigned int uExitCode);

static HANDLE out;
static unsigned int failures;

// CONTEXT must be 16-byte aligned on x86-64.
static BYTE context[CONTEXT_SIZE] __attribute__((aligned(16)));
static BYTE other[CONTEXT_SIZE] __attribute__((aligned(16)));
static BYTE raw[CONTEXT_SIZE + 64];
static volatile int passes;

static DWORD length(const char *s) {
    DWORD n = 0;
    while (s[n] != 0)
        n++;
    return n;
}

static void print(const char *s) {
    DWORD written;
    WriteFile(out, s, length(s), &written, 0);
}

static void check(int ok, const char *name) {
    if (!ok) {
        failures++;
        print("FAIL ");
        print(name);
        print("\r\n");
    }
}

static void *kernel32(const char *name) {
    void *function = GetProcAddress(GetModuleHandleW(L"kernel32.dll"), name);

    if (function == 0) {
        print("FAIL kernel32 lacks ");
        print(name);
        print("\r\n");
        failures++;
    }

    return function;
}

static void fill(BYTE *bytes, BYTE value) {
    for (int i = 0; i < CONTEXT_SIZE; i++)
        bytes[i] = value;
}

static DWORD flagsOf(BYTE *bytes) {
    return *(DWORD *)(bytes + FLAGS_AT);
}

static void setFlags(BYTE *bytes, DWORD flags) {
    *(DWORD *)(bytes + FLAGS_AT) = flags;
}

static size_t pointerAt(BYTE *bytes, int offset) {
    return *(size_t *)(bytes + offset);
}

static int isPattern(BYTE *bytes, int offset, int count, BYTE value) {
    for (int i = 0; i < count; i++) {
        if (bytes[offset + i] != value)
            return 0;
    }

    return 1;
}

static void testGetThreadContext(void) {
    volatile int marker = 0;
    size_t image = (size_t)GetModuleHandleW(0);
    size_t sp;
    size_t ip;

    fill(context, 0xAB);
    setFlags(context, CONTEXT_CONTROL | CONTEXT_SEGMENTS | CONTEXT_LEGACY);
    check(GetThreadContext(GetCurrentThread(), context), "GetThreadContext");

    sp = pointerAt(context, SP_AT);
    ip = pointerAt(context, IP_AT);
    check(sp <= (size_t)&marker && (size_t)&marker - sp < 4096, "the stack pointer is the caller's");
    check(ip >= image && ip < image + 0x100000, "the instruction pointer is in the caller");
    check(flagsOf(context) == (CONTEXT_CONTROL | CONTEXT_SEGMENTS | CONTEXT_LEGACY), "ContextFlags stays as asked");

#ifdef _WIN64
    check(*(WORD *)(context + 0x3A) == 0x2B, "CONTEXT_SEGMENTS: SegDs");
#else
    check(*(DWORD *)(context + 0x90) == 0x53, "CONTEXT_SEGMENTS: SegFs");
#endif

    check(!isPattern(context, XMM0_AT, 16, 0xAB), "the floating-point section holds the XMM registers");
    check(isPattern(context, AX_AT, sizeof(size_t), 0xAB), "sections that weren't asked for are left alone");

    setFlags(context, 0x1);
    SetLastError(0);
    check(!GetThreadContext(GetCurrentThread(), context) && GetLastError() == ERROR_INVALID_PARAMETER, "ContextFlags without the architecture bit");

    setFlags(context, CONTEXT_XSTATE);
    SetLastError(0);
    check(!GetThreadContext(GetCurrentThread(), context) && GetLastError() == ERROR_NOT_SUPPORTED, "CONTEXT_XSTATE isn't supported");

    setFlags(context, CONTEXT_CONTROL);
    SetLastError(0);
    check(!GetThreadContext((HANDLE)0x5678, context) && GetLastError() == ERROR_INVALID_HANDLE, "GetThreadContext of a bad handle");
}

static void testSetThreadContext(void) {
    // Like longjmp: capture the state after GetThreadContext returns, then go back to it
    // once. The second time through, passes is 2.
    passes = 0;
    setFlags(context, CONTEXT_CONTROL | CONTEXT_INTEGER);
    GetThreadContext(GetCurrentThread(), context);
    passes++;

    if (passes == 1) {
        SetThreadContext(GetCurrentThread(), context);
        check(0, "SetThreadContext returned instead of resuming");
    }

    check(passes == 2, "SetThreadContext resumes at the captured state");

    setFlags(context, CONTEXT_CONTROL);
    SetLastError(0);
    check(!SetThreadContext((HANDLE)0x5678, context) && GetLastError() == ERROR_INVALID_HANDLE, "SetThreadContext of a bad handle");

    // Without CONTEXT_CONTROL, the call returns as usual.
    setFlags(context, CONTEXT_SEGMENTS);
    check(SetThreadContext(GetCurrentThread(), context), "SetThreadContext without CONTEXT_CONTROL returns");

#ifdef _WIN64
    passes = 0;
    RtlCaptureContext(context);
    passes++;

    if (passes == 1) {
        RtlRestoreContext(context, 0);
        check(0, "RtlRestoreContext returned");
    }

    check(passes == 2, "RtlRestoreContext resumes at the captured state");
#endif
}

static void testInitializeAndCopyContext(void) {
    INITIALIZE_CONTEXT initializeContext = (INITIALIZE_CONTEXT)kernel32("InitializeContext");
    COPY_CONTEXT copyContext = (COPY_CONTEXT)kernel32("CopyContext");
    void *initialized = 0;
    DWORD size = 0;

    if (initializeContext != 0) {
        SetLastError(0);
        check(!initializeContext(0, CONTEXT_CONTROL, &initialized, &size) && GetLastError() == ERROR_INSUFFICIENT_BUFFER && size >= CONTEXT_SIZE,
              "InitializeContext asks for the size");

        size = sizeof(raw);
        check(initializeContext(raw + 1, CONTEXT_CONTROL | CONTEXT_INTEGER, &initialized, &size) && initialized != 0, "InitializeContext");
        check((size_t)initialized % (sizeof(void *) == 8 ? 16 : 4) == 0 && (BYTE *)initialized > raw && (BYTE *)initialized + CONTEXT_SIZE <= raw + sizeof(raw),
              "InitializeContext aligns the CONTEXT inside the buffer");
        check(initialized != 0 && flagsOf((BYTE *)initialized) == (CONTEXT_CONTROL | CONTEXT_INTEGER), "InitializeContext sets ContextFlags");

        size = sizeof(raw);
        SetLastError(0);
        check(!initializeContext(raw, CONTEXT_XSTATE, &initialized, &size) && GetLastError() == ERROR_NOT_SUPPORTED, "InitializeContext with CONTEXT_XSTATE");

        size = sizeof(raw);
        SetLastError(0);
        check(!initializeContext(raw, OTHER_ARCH | 0x1, &initialized, &size) && GetLastError() == ERROR_INVALID_PARAMETER, "InitializeContext for another architecture");
    }

    if (copyContext != 0) {
        fill(context, 0x11);
        fill(other, 0x22);
        setFlags(context, CONTEXT_CONTROL);
        setFlags(other, CONTEXT_ARCH);

        // Only what the source has is copied.
        check(copyContext(other, CONTEXT_CONTROL | CONTEXT_INTEGER, context), "CopyContext");
        check(isPattern(other, IP_AT, sizeof(size_t), 0x11) && isPattern(other, SP_AT, sizeof(size_t), 0x11), "CopyContext copies the control registers");
        check(isPattern(other, AX_AT, sizeof(size_t), 0x22), "CopyContext skips what the source doesn't have");
        check(flagsOf(other) == CONTEXT_CONTROL, "CopyContext adds the copied sections to ContextFlags");
    }
}

static void testXState(void) {
    GET_ENABLED_XSTATE_FEATURES getEnabled = (GET_ENABLED_XSTATE_FEATURES)kernel32("GetEnabledXStateFeatures");
    LOCATE_XSTATE_FEATURE locate = (LOCATE_XSTATE_FEATURE)kernel32("LocateXStateFeature");
    GET_XSTATE_FEATURES_MASK getMask = (GET_XSTATE_FEATURES_MASK)kernel32("GetXStateFeaturesMask");
    SET_XSTATE_FEATURES_MASK setMask = (SET_XSTATE_FEATURES_MASK)kernel32("SetXStateFeaturesMask");
    ULONGLONG mask = 99;
    DWORD size = 0;

    if (getEnabled == 0 || locate == 0 || getMask == 0 || setMask == 0)
        return;

    check(getEnabled() == 3, "only the legacy x87 and SSE state");

    setFlags(context, CONTEXT_LEGACY);
    check(locate(context, 1, &size) == context + XMM0_AT && size == XMM_BYTES, "LocateXStateFeature finds the XMM registers");
    check(locate(context, 0, &size) == context + LEGACY_AREA_AT && size == 160, "LocateXStateFeature finds the x87 state");
    check(locate(context, 2, &size) == 0, "LocateXStateFeature of AVX");

    check(getMask(context, &mask) && mask == 3, "GetXStateFeaturesMask");
    check(setMask(context, 0) && (flagsOf(context) & LEGACY_SECTION) == 0, "SetXStateFeaturesMask clears the floating-point section");
    check(locate(context, 1, &size) == 0, "LocateXStateFeature without the floating-point section");
    check(getMask(context, &mask) && mask == 0, "GetXStateFeaturesMask without it");

    SetLastError(0);
    check(!setMask(context, 4) && GetLastError() == ERROR_INVALID_PARAMETER, "SetXStateFeaturesMask of AVX");
}

void mainCRTStartup(void) {
    out = GetStdHandle(STD_OUTPUT_HANDLE);

    testGetThreadContext();
    testSetThreadContext();
    testInitializeAndCopyContext();
    testXState();

    if (failures == 0)
        print("All context checks passed.\r\n");

    ExitProcess(failures);
}
