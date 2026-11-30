// Compile with (i386, no CRT), after building TestDll.dll, which it links against:
// gcc -m32 DllHost.c TestDll.dll -o DllHost.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol), against x64\TestDll.dll:
// C:\msys64\ucrt64\bin\gcc.exe DllHost.c x64\TestDll.dll -o DllHost64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: prints "All DLL checks passed." and exits with code 0.
// Each failed check prints "FAIL <name>", and the exit code is the number of failures.
//
// The VM's disk must hold the exe in C:\Tests, TestDll.dll next to it and
// RelocDll.dll in C:\Libs, which isn't on the default PATH. The command line must
// end with " --pullet".

#include <stddef.h> // size_t and wchar_t. Freestanding headers, so they need no CRT.

typedef void *HANDLE;
typedef HANDLE HMODULE;
typedef unsigned long DWORD;
typedef int BOOL;
typedef wchar_t WCHAR;

#define STD_OUTPUT_HANDLE ((DWORD)-11)

#define GET_MODULE_HANDLE_EX_FLAG_PIN 0x1
#define GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT 0x2
#define GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS 0x4

#define ERROR_MOD_NOT_FOUND 126
#define ERROR_PROC_NOT_FOUND 127
#define ERROR_INSUFFICIENT_BUFFER 122
#define ERROR_ENVVAR_NOT_FOUND 203
#define ERROR_DLL_INIT_FAILED 1114

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) DWORD __stdcall GetLastError(void);
__declspec(dllimport) void __stdcall SetLastError(DWORD dwErrCode);
__declspec(dllimport) HMODULE __stdcall LoadLibraryW(const WCHAR *lpLibFileName);
__declspec(dllimport) HMODULE __stdcall LoadLibraryA(const char *lpLibFileName);
__declspec(dllimport) BOOL __stdcall FreeLibrary(HMODULE hLibModule);
__declspec(dllimport) void *__stdcall GetProcAddress(HMODULE hModule, const char *lpProcName);
__declspec(dllimport) HMODULE __stdcall GetModuleHandleW(const WCHAR *lpModuleName);
__declspec(dllimport) BOOL __stdcall GetModuleHandleExW(DWORD dwFlags, const WCHAR *lpModuleName, HMODULE *phModule);
__declspec(dllimport) DWORD __stdcall GetModuleFileNameW(HMODULE hModule, WCHAR *lpFilename, DWORD nSize);
__declspec(dllimport) BOOL __stdcall DisableThreadLibraryCalls(HMODULE hLibModule);
__declspec(dllimport) DWORD __stdcall GetEnvironmentVariableW(const WCHAR *lpName, WCHAR *lpBuffer, DWORD nSize);
__declspec(dllimport) BOOL __stdcall SetEnvironmentVariableW(const WCHAR *lpName, const WCHAR *lpValue);
__declspec(dllimport) WCHAR *__stdcall GetEnvironmentStringsW(void);
__declspec(dllimport) BOOL __stdcall FreeEnvironmentStringsW(WCHAR *penv);
__declspec(dllimport) WCHAR *__stdcall GetCommandLineW(void);
__declspec(dllimport) __attribute__((noreturn)) void __stdcall ExitProcess(unsigned int uExitCode);

// From TestDll.dll, imported statically.
__declspec(dllimport) int AddNumbers(int a, int b);
__declspec(dllimport) int GetAttachCount(void);
__declspec(dllimport) void SetErrorTo(DWORD error);
__declspec(dllimport) extern int exportedValue;
__declspec(dllimport) extern int *exportedPointer;

// Types of RelocDll.dll's exports, which are looked up with GetProcAddress.
typedef int *(*GET_POINTER_TO_VALUE)(void);
typedef void (*SET_DETACH_COUNTER)(int *counter);
typedef DWORD(__stdcall *GET_LAST_ERROR)(void);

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

static size_t wideLength(const WCHAR *s) {
    size_t n = 0;
    while (s[n] != 0)
        n++;
    return n;
}

static int wideEqual(const WCHAR *a, const WCHAR *b) {
    size_t i = 0;

    while (a[i] != 0 && a[i] == b[i])
        i++;

    return a[i] == b[i];
}

static int wideStartsWith(const WCHAR *s, const WCHAR *prefix) {
    for (size_t i = 0; prefix[i] != 0; i++) {
        if (s[i] != prefix[i])
            return 0;
    }

    return 1;
}

static int wideEndsWith(const WCHAR *s, const WCHAR *suffix) {
    size_t n = wideLength(s);
    size_t m = wideLength(suffix);
    return n >= m && wideEqual(s + n - m, suffix);
}

static void wideCopy(WCHAR *destination, const WCHAR *source) {
    size_t i = 0;

    do {
        destination[i] = source[i];
    } while (source[i++] != 0);
}

// Whether a GetEnvironmentStringsW block contains this exact "NAME=VALUE" entry.
static int blockContains(const WCHAR *block, const WCHAR *entry) {
    while (*block != 0) {
        if (wideEqual(block, entry))
            return 1;

        block += wideLength(block) + 1;
    }

    return 0;
}

static void testStaticImports(void) {
    check(AddNumbers(2, 3) == 5, "static function import");
    check(exportedValue == 42, "static data import");
    check(exportedPointer == &exportedValue && *exportedPointer == 42, "pointer in DLL data");
    check(GetAttachCount() == 1, "DllMain ran once before the entry point");

    // The DLL's own import of SetLastError.
    SetErrorTo(4321);
    check(GetLastError() == 4321, "DLL calls kernel32");
}

static void testModuleHandles(void) {
    HMODULE testDll = GetModuleHandleW(L"TestDll.dll");
    HMODULE exe = GetModuleHandleW(0);
    HMODULE kernel32 = GetModuleHandleW(L"kernel32.dll");
    HMODULE found;
    WCHAR path[64];

    check(testDll != 0, "GetModuleHandleW finds TestDll");
    check(GetModuleHandleW(L"testdll") == testDll, "GetModuleHandleW ignores case and adds .dll");
    check(exe != 0 && exe != testDll, "GetModuleHandleW(NULL) is the exe");
    check(kernel32 != 0, "GetModuleHandleW finds kernel32");
    check(LoadLibraryW(L"KERNEL32") == kernel32, "LoadLibraryW of kernel32 is the loaded one");

    SetLastError(0);
    check(GetModuleHandleW(L"NotLoaded.dll") == 0 && GetLastError() == ERROR_MOD_NOT_FOUND, "GetModuleHandleW of an unloaded DLL");

    found = 0;
    check(GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT, (const WCHAR *)(void *)AddNumbers, &found) &&
              found == testDll,
          "GetModuleHandleExW from an address in the DLL");

    found = 0;
    check(GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT, (const WCHAR *)(void *)check, &found) &&
              found == exe,
          "GetModuleHandleExW from an address in the exe");

    found = testDll;
    check(!GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS, (const WCHAR *)16, &found) && found == 0 && GetLastError() == ERROR_MOD_NOT_FOUND,
          "GetModuleHandleExW from an address in no module");

    // Adds a reference, which FreeLibrary drops again; the static one keeps it loaded.
    check(GetModuleHandleExW(0, L"TestDll.dll", &found) && found == testDll, "GetModuleHandleExW by name");
    check(FreeLibrary(testDll) && GetModuleHandleW(L"TestDll.dll") == testDll, "FreeLibrary keeps a statically imported DLL");

    check(GetModuleFileNameW(testDll, path, 64) == 20 && wideEqual(path, L"C:\\Tests\\TestDll.dll"), "GetModuleFileNameW of the DLL");
    check(GetModuleFileNameW(0, path, 64) != 0 && wideStartsWith(path, L"C:\\Tests\\DllHost") && wideEndsWith(path, L".exe"), "GetModuleFileNameW of the exe");

    SetLastError(0);
    check(GetModuleFileNameW(testDll, path, 4) == 4 && GetLastError() == ERROR_INSUFFICIENT_BUFFER && wideEqual(path, L"C:\\"), "GetModuleFileNameW truncates");

    check(DisableThreadLibraryCalls(testDll), "DisableThreadLibraryCalls");
}

static void testGetProcAddress(void) {
    HMODULE testDll = GetModuleHandleW(L"TestDll.dll");
    HMODULE kernel32 = GetModuleHandleW(L"kernel32.dll");
    void *byOrdinal = GetProcAddress(testDll, (const char *)1);
    GET_LAST_ERROR getLastError;

    check(GetProcAddress(testDll, "AddNumbers") == (void *)AddNumbers, "GetProcAddress of a function");
    check(GetProcAddress(testDll, "exportedValue") == (void *)&exportedValue, "GetProcAddress of data");

    // ld numbers exports from 1 in name order, but any export will do.
    check(byOrdinal != 0 && (byOrdinal == (void *)AddNumbers || byOrdinal == (void *)GetAttachCount || byOrdinal == (void *)SetErrorTo ||
                             byOrdinal == (void *)&exportedValue || byOrdinal == (void *)&exportedPointer),
          "GetProcAddress by ordinal");

    SetLastError(0);
    check(GetProcAddress(testDll, (const char *)1000) == 0 && GetLastError() == ERROR_PROC_NOT_FOUND, "GetProcAddress of a missing ordinal");

    SetLastError(0);
    check(GetProcAddress(testDll, "NoSuchExport") == 0 && GetLastError() == ERROR_PROC_NOT_FOUND, "GetProcAddress of a missing name");

    // kernel32's functions are implemented by the VM, and still have addresses.
    getLastError = (GET_LAST_ERROR)GetProcAddress(kernel32, "GetLastError");
    check(getLastError != 0, "GetProcAddress in kernel32");

    if (getLastError != 0) {
        SetLastError(1234);
        check(getLastError() == 1234, "calling through GetProcAddress");
    }

    SetLastError(0);
    check(GetProcAddress(kernel32, "NotAKernel32Function") == 0 && GetLastError() == ERROR_PROC_NOT_FOUND, "GetProcAddress of a missing kernel32 function");
}

static void testDynamicLoading(void) {
    static const WCHAR libs[] = L";C:\\Libs";
    HMODULE testDll = GetModuleHandleW(L"TestDll.dll");
    WCHAR path[256];
    DWORD n;
    HMODULE reloc;
    HMODULE again;
    int detaches = 0;

    // Not in the exe's folder, the system folders or the current directory.
    SetLastError(0);
    check(LoadLibraryW(L"RelocDll") == 0 && GetLastError() == ERROR_MOD_NOT_FOUND, "LoadLibraryW of a DLL that isn't on the search path");

    // Add C:\Libs to PATH.
    n = GetEnvironmentVariableW(L"PATH", path, 256);
    check(n != 0 && n + sizeof(libs) / sizeof(WCHAR) <= 256, "GetEnvironmentVariableW(PATH)");

    if (n == 0 || n + sizeof(libs) / sizeof(WCHAR) > 256)
        return;

    wideCopy(path + n, libs);
    check(SetEnvironmentVariableW(L"PATH", path), "SetEnvironmentVariableW(PATH)");

    // RelocDll's DllMain fails while RELOCDLL_FAIL is set.
    check(SetEnvironmentVariableW(L"RELOCDLL_FAIL", L"1"), "SetEnvironmentVariableW");
    SetLastError(0);
    check(LoadLibraryW(L"RelocDll") == 0 && GetLastError() == ERROR_DLL_INIT_FAILED, "LoadLibraryW fails when DllMain fails");
    check(GetModuleHandleW(L"RelocDll.dll") == 0, "a DLL whose DllMain failed is unloaded");
    check(SetEnvironmentVariableW(L"RELOCDLL_FAIL", 0), "SetEnvironmentVariableW removes");

    reloc = LoadLibraryW(L"RelocDll");
    check(reloc != 0, "LoadLibraryW through PATH");

    if (reloc == 0)
        return;

    {
        int *value = (int *)GetProcAddress(reloc, "relocValue");
        int **pointer = (int **)GetProcAddress(reloc, "relocPointer");
        GET_POINTER_TO_VALUE getPointer = (GET_POINTER_TO_VALUE)GetProcAddress(reloc, "GetPointerToValue");
        SET_DETACH_COUNTER setCounter = (SET_DETACH_COUNTER)GetProcAddress(reloc, "SetDetachCounter");

        check((size_t)reloc != 0x10000000 && reloc != testDll, "RelocDll was relocated");
        check(value != 0 && *value == 7, "relocated DLL data");
        check(pointer != 0 && *pointer == value, "relocated pointer in DLL data");
        check(getPointer != 0 && getPointer() == value, "relocated DLL code");

        if (setCounter != 0)
            setCounter(&detaches);
    }

    check(GetModuleFileNameW(reloc, path, 256) != 0 && wideEqual(path, L"C:\\Libs\\RelocDll.dll"), "GetModuleFileNameW of a DLL found through PATH");

    // A second load adds a reference: the first FreeLibrary keeps it, the second unloads it.
    again = LoadLibraryA("relocdll.DLL");
    check(again == reloc, "LoadLibraryA of a loaded DLL");
    check(FreeLibrary(reloc) && GetModuleHandleW(L"RelocDll") == reloc && detaches == 0, "FreeLibrary drops one reference");
    check(FreeLibrary(reloc) && detaches == 1, "the last FreeLibrary runs DLL_PROCESS_DETACH");
    check(GetModuleHandleW(L"RelocDll") == 0, "the last FreeLibrary unloads");
    check(!FreeLibrary(reloc), "FreeLibrary of an unloaded DLL fails");

    // Loading again runs DLL_PROCESS_ATTACH again. Pinned, it's never unloaded.
    reloc = LoadLibraryW(L"C:\\Libs\\RelocDll.dll");
    check(reloc != 0, "LoadLibraryW by full path");

    if (reloc != 0) {
        HMODULE pinned = 0;
        check(GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_PIN, L"RelocDll.dll", &pinned) && pinned == reloc, "GetModuleHandleExW pins");
        check(FreeLibrary(reloc) && GetModuleHandleW(L"RelocDll.dll") == reloc, "a pinned DLL stays loaded");
    }

    check(!FreeLibrary((HMODULE)0x12345), "FreeLibrary of a bogus handle fails");
}

static void testEnvironment(void) {
    WCHAR value[32];
    WCHAR *block;

    check(GetEnvironmentVariableW(L"SystemRoot", value, 32) == 10 && wideEqual(value, L"C:\\Windows"), "GetEnvironmentVariableW");
    check(GetEnvironmentVariableW(L"SYSTEMROOT", value, 4) == 11, "GetEnvironmentVariableW with a small buffer returns the size needed");

    SetLastError(0);
    check(GetEnvironmentVariableW(L"NoSuchVariable", value, 32) == 0 && GetLastError() == ERROR_ENVVAR_NOT_FOUND, "GetEnvironmentVariableW of a missing variable");

    check(SetEnvironmentVariableW(L"PULLET", L"chirp"), "SetEnvironmentVariableW of a new variable");
    check(GetEnvironmentVariableW(L"pullet", value, 32) == 5 && wideEqual(value, L"chirp"), "GetEnvironmentVariableW of a new variable");

    block = GetEnvironmentStringsW();
    check(block != 0 && blockContains(block, L"PULLET=chirp") && blockContains(block, L"SystemRoot=C:\\Windows"), "GetEnvironmentStringsW");
    check(block == 0 || FreeEnvironmentStringsW(block), "FreeEnvironmentStringsW");

    check(GetCommandLineW() != 0 && wideEndsWith(GetCommandLineW(), L" --pullet"), "GetCommandLineW");
}

void mainCRTStartup(void) {
    out = GetStdHandle(STD_OUTPUT_HANDLE);

    testStaticImports();
    testModuleHandles();
    testGetProcAddress();
    testDynamicLoading();
    testEnvironment();

    if (failures == 0)
        print("All DLL checks passed.\r\n");

    ExitProcess(failures);
}
