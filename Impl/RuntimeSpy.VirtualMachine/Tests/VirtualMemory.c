// Compile with (i386, no CRT):
// gcc -m32 VirtualMemory.c -o VirtualMemory.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe VirtualMemory.c -o VirtualMemory64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: prints "All virtual memory checks passed." and exits
// with code 0. Each failed check prints "FAIL <name>", and the exit code is the number
// of failures. The VM must have 8 MiB of RAM, so that committing 1 GiB fails.

#include <stddef.h> // size_t. A freestanding header, so it needs no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef int BOOL;
typedef unsigned short WORD;

#define STD_OUTPUT_HANDLE ((DWORD)-11)

#define MEM_COMMIT 0x1000
#define MEM_RESERVE 0x2000
#define MEM_DECOMMIT 0x4000
#define MEM_RELEASE 0x8000
#define MEM_FREE 0x10000
#define MEM_PRIVATE 0x20000

#define PAGE_NOACCESS 0x01
#define PAGE_READONLY 0x02
#define PAGE_READWRITE 0x04
#define PAGE_EXECUTE_READ 0x20

#define ERROR_BAD_LENGTH 24
#define ERROR_INVALID_PARAMETER 87
#define ERROR_INVALID_ADDRESS 487
#define ERROR_NOACCESS 998
#define ERROR_COMMITMENT_LIMIT 1455

typedef struct {
    void *BaseAddress;
    void *AllocationBase;
    DWORD AllocationProtect;
    size_t RegionSize;
    DWORD State;
    DWORD Protect;
    DWORD Type;
} MEMORY_BASIC_INFORMATION;

typedef struct {
    WORD wProcessorArchitecture;
    WORD wReserved;
    DWORD dwPageSize;
    void *lpMinimumApplicationAddress;
    void *lpMaximumApplicationAddress;
    size_t dwActiveProcessorMask;
    DWORD dwNumberOfProcessors;
    DWORD dwProcessorType;
    DWORD dwAllocationGranularity;
    WORD wProcessorLevel;
    WORD wProcessorRevision;
} SYSTEM_INFO;

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) DWORD __stdcall GetLastError(void);
__declspec(dllimport) void *__stdcall VirtualAlloc(void *lpAddress, size_t dwSize, DWORD flAllocationType, DWORD flProtect);
__declspec(dllimport) BOOL __stdcall VirtualFree(void *lpAddress, size_t dwSize, DWORD dwFreeType);
__declspec(dllimport) BOOL __stdcall VirtualProtect(void *lpAddress, size_t dwSize, DWORD flNewProtect, DWORD *lpflOldProtect);
__declspec(dllimport) size_t __stdcall VirtualQuery(const void *lpAddress, MEMORY_BASIC_INFORMATION *lpBuffer, size_t dwLength);
__declspec(dllimport) void __stdcall GetSystemInfo(SYSTEM_INFO *lpSystemInfo);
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

static void testSystemInfo(void) {
    SYSTEM_INFO info;
    GetSystemInfo(&info);

#ifdef _WIN64
    const size_t maximumAddress = 0x7FFFFFFEFFFF;
    const WORD architecture = 9; // PROCESSOR_ARCHITECTURE_AMD64
#else
    const size_t maximumAddress = 0x7FFEFFFF;
    const WORD architecture = 0; // PROCESSOR_ARCHITECTURE_INTEL
#endif

    check(info.dwPageSize == 4096 && info.dwAllocationGranularity == 0x10000, "GetSystemInfo page size and granularity");
    check(info.lpMinimumApplicationAddress == (void *)0x10000 && info.lpMaximumApplicationAddress == (void *)maximumAddress, "GetSystemInfo address range");
    check(info.dwNumberOfProcessors == 1 && info.wProcessorArchitecture == architecture, "GetSystemInfo processors");
}

static void testReserveCommitDecommitRelease(void) {
    MEMORY_BASIC_INFORMATION mbi;
    DWORD old;
    DWORD n;
    char *base;
    char *page;

    base = VirtualAlloc(0, 0x30000, MEM_RESERVE, PAGE_NOACCESS);
    check(base != 0 && ((size_t)base & 0xFFFF) == 0, "VirtualAlloc MEM_RESERVE is 64 KiB aligned");
    check(VirtualQuery(base, &mbi, sizeof(mbi)) == sizeof(mbi) && mbi.State == MEM_RESERVE && mbi.AllocationBase == base && mbi.RegionSize == 0x30000 && mbi.Type == MEM_PRIVATE,
          "VirtualQuery on reserved memory");
    check(VirtualQuery(base, &mbi, 4) == 0 && GetLastError() == ERROR_BAD_LENGTH, "VirtualQuery with a short buffer");

    page = VirtualAlloc(base + 0x1234, 0x10, MEM_COMMIT, PAGE_READWRITE);
    check(page == base + 0x1000, "VirtualAlloc MEM_COMMIT rounds down to the page");
    check(page[0] == 0 && page[4095] == 0, "committed memory is zero-filled");

    page[0] = 'R';
    page[4095] = 'S';
    check(page[0] == 'R' && page[4095] == 'S', "write and read committed memory");
    check(VirtualQuery(page + 100, &mbi, sizeof(mbi)) == sizeof(mbi) && mbi.BaseAddress == page && mbi.RegionSize == 0x1000 && mbi.State == MEM_COMMIT && mbi.Protect == PAGE_READWRITE,
          "VirtualQuery on committed memory");

    check(VirtualProtect(page, 0x1000, PAGE_READONLY, &old) && old == PAGE_READWRITE, "VirtualProtect returns the old protection");
    check(VirtualQuery(page, &mbi, sizeof(mbi)) == sizeof(mbi) && mbi.Protect == PAGE_READONLY, "VirtualQuery sees the new protection");
    check(page[0] == 'R', "read-only memory is still readable");
    check(!VirtualProtect(base + 0x10000, 0x1000, PAGE_READWRITE, &old) && GetLastError() == ERROR_INVALID_ADDRESS, "VirtualProtect on uncommitted memory");

    check(VirtualAlloc(base + 0x30000, 0x1000, MEM_COMMIT, PAGE_READWRITE) == 0 && GetLastError() == ERROR_INVALID_ADDRESS, "VirtualAlloc MEM_COMMIT outside a reservation");
    check(!WriteFile(out, base + 0x20000, 4, &n, 0) && GetLastError() == ERROR_NOACCESS, "WriteFile from uncommitted memory");

    check(VirtualFree(page, 0x1000, MEM_DECOMMIT), "VirtualFree MEM_DECOMMIT");
    check(VirtualQuery(page, &mbi, sizeof(mbi)) == sizeof(mbi) && mbi.State == MEM_RESERVE, "decommitted memory is reserved again");

    page = VirtualAlloc(page, 0x1000, MEM_COMMIT, PAGE_READWRITE);
    check(page != 0 && page[0] == 0, "recommitted memory is zero-filled again");

    check(!VirtualFree(base, 0x1000, MEM_RELEASE) && GetLastError() == ERROR_INVALID_PARAMETER, "VirtualFree MEM_RELEASE needs a size of 0");
    check(VirtualFree(base, 0, MEM_RELEASE), "VirtualFree MEM_RELEASE");
    check(VirtualQuery(base, &mbi, sizeof(mbi)) == sizeof(mbi) && mbi.State == MEM_FREE, "released memory is free");
    check(!VirtualFree(base, 0, MEM_RELEASE) && GetLastError() == ERROR_INVALID_ADDRESS, "VirtualFree MEM_RELEASE twice");
}

static void testExecute(void) {
    unsigned char *code;
    int (*function)(void);
    DWORD old;

    code = VirtualAlloc(0, 4096, MEM_RESERVE | MEM_COMMIT, PAGE_READWRITE);
    check(code != 0, "VirtualAlloc MEM_RESERVE | MEM_COMMIT");

    // mov eax, 42; ret
    code[0] = 0xB8;
    code[1] = 42;
    code[2] = 0;
    code[3] = 0;
    code[4] = 0;
    code[5] = 0xC3;

    check(VirtualProtect(code, 4096, PAGE_EXECUTE_READ, &old) && old == PAGE_READWRITE, "VirtualProtect PAGE_EXECUTE_READ");

    function = (int (*)(void))code;
    check(function() == 42, "run code written at run time");
    check(VirtualFree(code, 0, MEM_RELEASE), "VirtualFree the code");
}

static void testLimits(void) {
    void *memory;

    // Reserving is cheap, so reserving far more than the VM's RAM works...
    memory = VirtualAlloc(0, 0x40000000, MEM_RESERVE, PAGE_NOACCESS);
    check(memory != 0, "reserving more than the VM's memory works");
    check(VirtualFree(memory, 0, MEM_RELEASE), "VirtualFree the large reservation");

    // ...but committing it doesn't.
    memory = VirtualAlloc(0, 0x40000000, MEM_RESERVE | MEM_COMMIT, PAGE_READWRITE);
    check(memory == 0 && GetLastError() == ERROR_COMMITMENT_LIMIT, "committing more than the VM's memory fails");
}

void mainCRTStartup(void) {
    out = GetStdHandle(STD_OUTPUT_HANDLE);

    testSystemInfo();
    testReserveCommitDecommitRelease();
    testExecute();
    testLimits();

    if (failures == 0)
        print("All virtual memory checks passed.\r\n");

    ExitProcess(failures);
}
