// Compile with (i386, no CRT):
// gcc -m32 CrtMath.c -o CrtMath.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe CrtMath.c -o CrtMath64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: prints "All CRT math checks passed." and exits with code
// 0. Each failed check prints "FAIL <name>", and the exit code is the number of failures.
//
// Checks the C runtime's math functions through each name the VM emulates them under
// (ucrtbase.dll, msvcrt.dll, api-ms-win-crt-math-l1-1-0.dll), that they're __cdecl on
// 32-bit (the stack pointer is where it was after many calls), and that each DLL exports
// only its own functions: no sqrt from kernel32, no Sleep from the C runtime, but Sleep
// from an api-ms-win-core-* API set.
//
// The functions are looked up with LoadLibrary and GetProcAddress, rather than imported,
// so the test doesn't depend on which DLL (or static copy) MinGW's import libraries pick.

#include <stddef.h> // size_t and wchar_t. Freestanding headers, so they need no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef int BOOL;

typedef double(__cdecl *UNARY)(double);
typedef double(__cdecl *BINARY)(double, double);
typedef double(__cdecl *TERNARY)(double, double, double);
typedef float(__cdecl *UNARY_F)(float);
typedef float(__cdecl *BINARY_F)(float, float);
typedef double(__cdecl *MODF)(double, double *);

#define STD_OUTPUT_HANDLE ((DWORD)-11)

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) HANDLE __stdcall LoadLibraryW(const wchar_t *lpLibFileName);
__declspec(dllimport) HANDLE __stdcall GetModuleHandleW(const wchar_t *lpModuleName);
__declspec(dllimport) void *__stdcall GetProcAddress(HANDLE hModule, const char *lpProcName);
__declspec(dllimport) __attribute__((noreturn)) void __stdcall ExitProcess(unsigned int uExitCode);

static HANDLE out;
static unsigned int failures;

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

static int near(double value, double expected) {
    double difference = value - expected;
    return difference < 1e-12 && difference > -1e-12;
}

static size_t stackPointer(void) {
    size_t sp;
#ifdef _WIN64
    __asm__ volatile("movq %%rsp, %0" : "=r"(sp));
#else
    __asm__ volatile("movl %%esp, %0" : "=r"(sp));
#endif
    return sp;
}

// Checks the math functions one DLL exports.
static void testLibrary(const wchar_t *name, const char *label) {
    HANDLE dll = LoadLibraryW(name);
    UNARY sqrtF;
    UNARY ceilF;
    UNARY roundF;
    UNARY cbrtF;
    UNARY log2F;
    UNARY log10F;
    BINARY powF;
    BINARY fmodF;
    BINARY atan2F;
    TERNARY fmaF;
    UNARY_F sinfF;
    UNARY_F cosfF;
    UNARY_F roundfF;
    BINARY_F powfF;
    MODF modfF;
    double whole = 0;
    double sum = 0;
    size_t before;
    size_t after;
    int i;

    if (dll == 0) {
        failures++;
        print("FAIL LoadLibrary of ");
        print(label);
        print("\r\n");
        return;
    }

    sqrtF = (UNARY)GetProcAddress(dll, "sqrt");
    ceilF = (UNARY)GetProcAddress(dll, "ceil");
    roundF = (UNARY)GetProcAddress(dll, "round");
    cbrtF = (UNARY)GetProcAddress(dll, "cbrt");
    log2F = (UNARY)GetProcAddress(dll, "log2");
    log10F = (UNARY)GetProcAddress(dll, "log10");
    powF = (BINARY)GetProcAddress(dll, "pow");
    fmodF = (BINARY)GetProcAddress(dll, "fmod");
    atan2F = (BINARY)GetProcAddress(dll, "atan2");
    fmaF = (TERNARY)GetProcAddress(dll, "fma");
    sinfF = (UNARY_F)GetProcAddress(dll, "sinf");
    cosfF = (UNARY_F)GetProcAddress(dll, "cosf");
    roundfF = (UNARY_F)GetProcAddress(dll, "roundf");
    powfF = (BINARY_F)GetProcAddress(dll, "powf");
    modfF = (MODF)GetProcAddress(dll, "modf");

    if (sqrtF == 0 || ceilF == 0 || roundF == 0 || cbrtF == 0 || log2F == 0 || log10F == 0 || powF == 0 || fmodF == 0 || atan2F == 0 || fmaF == 0 ||
        sinfF == 0 || cosfF == 0 || roundfF == 0 || powfF == 0 || modfF == 0) {
        failures++;
        print("FAIL GetProcAddress of the math functions from ");
        print(label);
        print("\r\n");
        return;
    }

    check(sqrtF(16.0) == 4.0 && near(sqrtF(2.0) * sqrtF(2.0), 2.0), "sqrt");
    check(powF(2.0, 10.0) == 1024.0 && powfF(3.0f, 2.0f) == 9.0f, "pow and powf");
    check(fmodF(7.0, 3.0) == 1.0 && fmodF(-7.0, 3.0) == -1.0, "fmod keeps the dividend's sign");
    check(near(atan2F(1.0, 1.0) * 4.0, 3.14159265358979323846), "atan2");
    check(ceilF(1.5) == 2.0 && ceilF(-1.5) == -1.0, "ceil");
    check(roundF(2.5) == 3.0 && roundF(-2.5) == -3.0 && roundfF(0.5f) == 1.0f, "round and roundf round halves away from zero");
    check(cbrtF(27.0) == 3.0 && cbrtF(-8.0) == -2.0, "cbrt");
    check(log2F(8.0) == 3.0 && near(log10F(1000.0), 3.0), "log2 and log10");
    check(fmaF(2.0, 3.0, 4.0) == 10.0, "fma");
    check(sinfF(0.0f) == 0.0f && cosfF(0.0f) == 1.0f, "sinf and cosf");
    check(modfF(3.25, &whole) == 0.25 && whole == 3.0, "modf splits a number and stores the whole part");

    // __cdecl: the caller pops the arguments, so after any number of calls the stack
    // pointer is where it was. A callee that popped them too would move it.
    before = stackPointer();

    for (i = 0; i < 1000; i++)
        sum += powF(1.0, 2.0) + fmaF(1.0, 1.0, 1.0) + modfF(1.5, &whole);

    after = stackPointer();
    // Each round adds pow(1, 2) + fma(1, 1, 1) + modf(1.5): 1 + 2 + 0.5.
    check(before == after, "the math functions are __cdecl: the caller pops the arguments");
    check(sum == 3500.0, "the math functions give the same results when called many times");
}

void mainCRTStartup(void) {
    HANDLE kernel32;
    HANDLE ucrtbase;
    HANDLE coreSynch;

    out = GetStdHandle(STD_OUTPUT_HANDLE);

    testLibrary(L"ucrtbase.dll", "ucrtbase.dll");
    testLibrary(L"msvcrt.dll", "msvcrt.dll");
    testLibrary(L"api-ms-win-crt-math-l1-1-0.dll", "api-ms-win-crt-math-l1-1-0.dll");

    kernel32 = GetModuleHandleW(L"kernel32.dll");
    ucrtbase = GetModuleHandleW(L"ucrtbase.dll");
    coreSynch = LoadLibraryW(L"api-ms-win-core-synch-l1-2-0.dll");

    check(GetProcAddress(kernel32, "sqrt") == 0, "kernel32 doesn't export the C runtime's sqrt");
    check(ucrtbase != 0 && GetProcAddress(ucrtbase, "Sleep") == 0, "the C runtime doesn't export kernel32's Sleep");
    check(coreSynch != 0 && GetProcAddress(coreSynch, "Sleep") != 0, "an api-ms-win-core-* API set exports kernel32's functions");
    check(GetProcAddress(LoadLibraryW(L"api-ms-win-crt-math-l1-1-0.dll"), "Sleep") == 0, "the math API set doesn't export Sleep");
    check(GetProcAddress(LoadLibraryW(L"api-ms-win-crt-math-l1-1-0.dll"), "malloc") != 0, "a C runtime API set exports the whole C runtime (clrjit imports _fdopen from the math set)");

    if (failures == 0)
        print("All CRT math checks passed.\r\n");

    ExitProcess(failures);
}
