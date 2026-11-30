// Compile with (i386, no CRT):
// gcc -m32 SystemQueries.c -o SystemQueries.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe SystemQueries.c -o SystemQueries64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: prints "All system query checks passed." and exits with
// code 0. Each failed check prints "FAIL <name>", and the exit code is the number of
// failures.
//
// Checks the processor topology, affinity, memory status, the Windows version (in the
// PEB and through VerifyVersionInfoW) and the locale. The VM must have 8 MiB of RAM.

#include <stddef.h> // size_t, wchar_t and offsetof. Freestanding headers, so they need no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef int BOOL;
typedef unsigned char BYTE;
typedef unsigned short WORD;
typedef wchar_t WCHAR;
typedef unsigned long long ULONGLONG;
typedef size_t KAFFINITY;

#define STD_OUTPUT_HANDLE ((DWORD)-11)
#define MEM_COMMIT 0x1000
#define MEM_RESERVE 0x2000
#define MEM_RELEASE 0x8000
#define PAGE_READWRITE 0x04

#define ERROR_INVALID_HANDLE 6
#define ERROR_INVALID_PARAMETER 87
#define ERROR_INSUFFICIENT_BUFFER 122
#define ERROR_INVALID_FLAGS 1004
#define ERROR_OLD_WIN_VERSION 1150

#define RelationProcessorCore 0
#define RelationNumaNode 1
#define RelationCache 2
#define RelationProcessorPackage 3
#define RelationGroup 4
#define RelationAll 0xFFFF
#define CacheData 2

#define VER_MINORVERSION 0x01
#define VER_MAJORVERSION 0x02
#define VER_BUILDNUMBER 0x04
#define VER_PLATFORMID 0x08
#define VER_SERVICEPACKMAJOR 0x20
#define VER_PRODUCT_TYPE 0x80
#define VER_EQUAL 1
#define VER_GREATER_EQUAL 3
#define VER_NT_WORKSTATION 1
#define VER_NT_SERVER 3

#define LOCALE_SDECIMAL 0x0E
#define LOCALE_SNAME 0x5C
#define LOCALE_SENGLISHDISPLAYNAME 0x72
#define LOCALE_IDEFAULTANSICODEPAGE 0x1004
#define LOCALE_RETURN_NUMBER 0x20000000

#ifdef _WIN64
#define TEB_PEB 0x60
#define PEB_OS_MAJOR 0x118
#define PEB_OS_MINOR 0x11C
#define PEB_OS_BUILD 0x120
#define PEB_OS_PLATFORM 0x124
#define PEB_PROCESSORS 0xB8
#else
#define TEB_PEB 0x30
#define PEB_OS_MAJOR 0xA4
#define PEB_OS_MINOR 0xA8
#define PEB_OS_BUILD 0xAC
#define PEB_OS_PLATFORM 0xB0
#define PEB_PROCESSORS 0x64
#endif

typedef struct {
    BYTE Level;
    BYTE Associativity;
    WORD LineSize;
    DWORD Size;
    DWORD Type;
} CACHE_DESCRIPTOR;

typedef struct {
    size_t ProcessorMask;
    DWORD Relationship;
    union {
        BYTE ProcessorCoreFlags;
        DWORD NumaNodeNumber;
        CACHE_DESCRIPTOR Cache;
        ULONGLONG Reserved[2];
    };
} SYSTEM_LOGICAL_PROCESSOR_INFORMATION;

typedef struct {
    KAFFINITY Mask;
    WORD Group;
    WORD Reserved[3];
} GROUP_AFFINITY;

typedef struct {
    BYTE Flags;
    BYTE EfficiencyClass;
    BYTE Reserved[20];
    WORD GroupCount;
    GROUP_AFFINITY GroupMask[1];
} PROCESSOR_RELATIONSHIP;

typedef struct {
    DWORD NodeNumber;
    BYTE Reserved[18];
    WORD GroupCount;
    GROUP_AFFINITY GroupMask;
} NUMA_NODE_RELATIONSHIP;

typedef struct {
    BYTE Level;
    BYTE Associativity;
    WORD LineSize;
    DWORD CacheSize;
    DWORD Type;
    BYTE Reserved[18];
    WORD GroupCount;
    GROUP_AFFINITY GroupMask;
} CACHE_RELATIONSHIP;

typedef struct {
    BYTE MaximumProcessorCount;
    BYTE ActiveProcessorCount;
    BYTE Reserved[38];
    KAFFINITY ActiveProcessorMask;
} PROCESSOR_GROUP_INFO;

typedef struct {
    WORD MaximumGroupCount;
    WORD ActiveGroupCount;
    BYTE Reserved[20];
    PROCESSOR_GROUP_INFO GroupInfo[1];
} GROUP_RELATIONSHIP;

typedef struct {
    DWORD Relationship;
    DWORD Size;
    union {
        PROCESSOR_RELATIONSHIP Processor;
        NUMA_NODE_RELATIONSHIP NumaNode;
        CACHE_RELATIONSHIP Cache;
        GROUP_RELATIONSHIP Group;
    };
} SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX;

typedef struct {
    DWORD dwLength;
    DWORD dwMemoryLoad;
    ULONGLONG ullTotalPhys;
    ULONGLONG ullAvailPhys;
    ULONGLONG ullTotalPageFile;
    ULONGLONG ullAvailPageFile;
    ULONGLONG ullTotalVirtual;
    ULONGLONG ullAvailVirtual;
    ULONGLONG ullAvailExtendedVirtual;
} MEMORYSTATUSEX;

typedef struct {
    DWORD dwOSVersionInfoSize;
    DWORD dwMajorVersion;
    DWORD dwMinorVersion;
    DWORD dwBuildNumber;
    DWORD dwPlatformId;
    WCHAR szCSDVersion[128];
    WORD wServicePackMajor;
    WORD wServicePackMinor;
    WORD wSuiteMask;
    BYTE wProductType;
    BYTE wReserved;
} OSVERSIONINFOEXW;

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) DWORD __stdcall GetLastError(void);
__declspec(dllimport) void __stdcall SetLastError(DWORD dwErrCode);
__declspec(dllimport) HANDLE __stdcall GetCurrentProcess(void);
__declspec(dllimport) HANDLE __stdcall GetCurrentThread(void);
__declspec(dllimport) void *__stdcall VirtualAlloc(void *lpAddress, size_t dwSize, DWORD flAllocationType, DWORD flProtect);
__declspec(dllimport) BOOL __stdcall VirtualFree(void *lpAddress, size_t dwSize, DWORD dwFreeType);
__declspec(dllimport) BOOL __stdcall GetLogicalProcessorInformation(SYSTEM_LOGICAL_PROCESSOR_INFORMATION *Buffer, DWORD *ReturnedLength);
__declspec(dllimport) BOOL __stdcall GetLogicalProcessorInformationEx(DWORD RelationshipType, SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX *Buffer, DWORD *ReturnedLength);
__declspec(dllimport) BOOL __stdcall GetProcessAffinityMask(HANDLE hProcess, size_t *lpProcessAffinityMask, size_t *lpSystemAffinityMask);
__declspec(dllimport) size_t __stdcall SetThreadAffinityMask(HANDLE hThread, size_t dwThreadAffinityMask);
__declspec(dllimport) BOOL __stdcall GetProcessGroupAffinity(HANDLE hProcess, WORD *GroupCount, WORD *GroupArray);
__declspec(dllimport) BOOL __stdcall GetThreadGroupAffinity(HANDLE hThread, GROUP_AFFINITY *GroupAffinity);
__declspec(dllimport) BOOL __stdcall SetThreadGroupAffinity(HANDLE hThread, const GROUP_AFFINITY *GroupAffinity, GROUP_AFFINITY *PreviousGroupAffinity);
__declspec(dllimport) BOOL __stdcall GlobalMemoryStatusEx(MEMORYSTATUSEX *lpBuffer);
__declspec(dllimport) size_t __stdcall GetLargePageMinimum(void);
__declspec(dllimport) ULONGLONG __stdcall VerSetConditionMask(ULONGLONG ConditionMask, DWORD TypeMask, BYTE Condition);
__declspec(dllimport) BOOL __stdcall VerifyVersionInfoW(OSVERSIONINFOEXW *lpVersionInformation, DWORD dwTypeMask, ULONGLONG dwlConditionMask);
__declspec(dllimport) int __stdcall GetUserDefaultLocaleName(WCHAR *lpLocaleName, int cchLocaleName);
__declspec(dllimport) int __stdcall GetLocaleInfoEx(const WCHAR *lpLocaleName, DWORD LCType, WCHAR *lpLCData, int cchData);
__declspec(dllimport) __attribute__((noreturn)) void __stdcall ExitProcess(unsigned int uExitCode);

static HANDLE out;
static unsigned int failures;

// Big enough for every record; static, so no stack probe is needed.
static unsigned char buffer[1024];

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

static int wideEqual(const WCHAR *a, const WCHAR *b) {
    size_t i = 0;

    while (a[i] != 0 && a[i] == b[i])
        i++;

    return a[i] == b[i];
}

static void zero(void *p, size_t n) {
    volatile unsigned char *bytes = (volatile unsigned char *)p;

    for (size_t i = 0; i < n; i++)
        bytes[i] = 0;
}

static void *readTeb(size_t offset) {
    void *value;
#ifdef _WIN64
    __asm__ volatile("movq %%gs:(%1), %0" : "=r"(value) : "r"(offset));
#else
    __asm__ volatile("movl %%fs:(%1), %0" : "=r"(value) : "r"(offset));
#endif
    return value;
}

static void testLogicalProcessorInformation(void) {
    SYSTEM_LOGICAL_PROCESSOR_INFORMATION *entries = (SYSTEM_LOGICAL_PROCESSOR_INFORMATION *)buffer;
    DWORD size = 0;
    DWORD count;
    int cores = 0, caches = 0, packages = 0, nodes = 0, masksOk = 1, l1DataOk = 0;

    SetLastError(0);
    check(!GetLogicalProcessorInformation(0, &size) && GetLastError() == ERROR_INSUFFICIENT_BUFFER && size == 7 * sizeof(SYSTEM_LOGICAL_PROCESSOR_INFORMATION),
          "GetLogicalProcessorInformation asks for 7 entries");

    size = sizeof(buffer);
    check(GetLogicalProcessorInformation(entries, &size) && size == 7 * sizeof(SYSTEM_LOGICAL_PROCESSOR_INFORMATION), "GetLogicalProcessorInformation");
    count = size / sizeof(SYSTEM_LOGICAL_PROCESSOR_INFORMATION);

    for (DWORD i = 0; i < count && i < 7; i++) {
        masksOk &= entries[i].ProcessorMask == 1;

        switch (entries[i].Relationship) {
        case RelationProcessorCore: cores++; break;
        case RelationNumaNode: nodes++; break;
        case RelationProcessorPackage: packages++; break;
        case RelationCache:
            caches++;

            if (entries[i].Cache.Level == 1 && entries[i].Cache.Type == CacheData)
                l1DataOk = entries[i].Cache.Size == 32 * 1024 && entries[i].Cache.LineSize == 64;

            break;
        }
    }

    check(cores == 1 && packages == 1 && nodes == 1 && caches == 4, "one core, one package, one NUMA node, four caches");
    check(masksOk, "every processor mask is 1");
    check(l1DataOk, "a 32 KiB L1 data cache with 64-byte lines");
}

static void testLogicalProcessorInformationEx(void) {
    SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX *record;
    DWORD size = 0;
    DWORD offset;
    int cores = 0, caches = 0, packages = 0, nodes = 0, groups = 0, sizesOk = 1, masksOk = 1;

    SetLastError(0);
    check(!GetLogicalProcessorInformationEx(RelationAll, 0, &size) && GetLastError() == ERROR_INSUFFICIENT_BUFFER && size > 0 && size <= sizeof(buffer),
          "GetLogicalProcessorInformationEx asks for its size");

    size = sizeof(buffer);
    check(GetLogicalProcessorInformationEx(RelationAll, (SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX *)buffer, &size), "GetLogicalProcessorInformationEx");

    for (offset = 0; offset < size;) {
        record = (SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX *)(buffer + offset);

        if (record->Size < 8 || record->Size % sizeof(void *) != 0) {
            sizesOk = 0;
            break;
        }

        switch (record->Relationship) {
        case RelationProcessorCore:
        case RelationProcessorPackage:
            if (record->Relationship == RelationProcessorCore)
                cores++;
            else
                packages++;

            sizesOk &= record->Size == offsetof(SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX, Processor.GroupMask) + sizeof(GROUP_AFFINITY);
            masksOk &= record->Processor.GroupCount == 1 && record->Processor.GroupMask[0].Mask == 1 && record->Processor.GroupMask[0].Group == 0;
            break;

        case RelationNumaNode:
            nodes++;
            sizesOk &= record->Size == offsetof(SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX, NumaNode.GroupMask) + sizeof(GROUP_AFFINITY);
            masksOk &= record->NumaNode.NodeNumber == 0 && record->NumaNode.GroupMask.Mask == 1;
            break;

        case RelationCache:
            caches++;
            sizesOk &= record->Size == offsetof(SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX, Cache.GroupMask) + sizeof(GROUP_AFFINITY);
            masksOk &= record->Cache.GroupMask.Mask == 1 && record->Cache.LineSize == 64;
            break;

        case RelationGroup:
            groups++;
            sizesOk &= record->Size == offsetof(SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX, Group.GroupInfo) + sizeof(PROCESSOR_GROUP_INFO);
            masksOk &= record->Group.ActiveGroupCount == 1 && record->Group.GroupInfo[0].ActiveProcessorCount == 1 &&
                       record->Group.GroupInfo[0].ActiveProcessorMask == 1;
            break;
        }

        offset += record->Size;
    }

    check(sizesOk && offset == size, "record sizes match the structures");
    check(cores == 1 && packages == 1 && nodes == 1 && caches == 4 && groups == 1, "the records describe one processor");
    check(masksOk, "the records' masks and counts");

    size = sizeof(buffer);
    check(GetLogicalProcessorInformationEx(RelationCache, (SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX *)buffer, &size) &&
              size == 4 * (offsetof(SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX, Cache.GroupMask) + sizeof(GROUP_AFFINITY)),
          "GetLogicalProcessorInformationEx of caches only");

    size = sizeof(buffer);
    SetLastError(0);
    check(!GetLogicalProcessorInformationEx(99, (SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX *)buffer, &size) && GetLastError() == ERROR_INVALID_PARAMETER,
          "GetLogicalProcessorInformationEx of an unknown relationship");
}

static void testAffinity(void) {
    size_t processMask = 0;
    size_t systemMask = 0;
    WORD groupCount = 0;
    WORD groups[4] = { 7, 7, 7, 7 };
    GROUP_AFFINITY affinity;
    GROUP_AFFINITY previous;

    check(GetProcessAffinityMask(GetCurrentProcess(), &processMask, &systemMask) && processMask == 1 && systemMask == 1, "GetProcessAffinityMask");

    SetLastError(0);
    check(!GetProcessAffinityMask((HANDLE)0x5678, &processMask, &systemMask) && GetLastError() == ERROR_INVALID_HANDLE, "GetProcessAffinityMask of a bad handle");

    check(SetThreadAffinityMask(GetCurrentThread(), 1) == 1, "SetThreadAffinityMask");

    SetLastError(0);
    check(SetThreadAffinityMask(GetCurrentThread(), 2) == 0 && GetLastError() == ERROR_INVALID_PARAMETER, "SetThreadAffinityMask to a processor that doesn't exist");

    SetLastError(0);
    check(!GetProcessGroupAffinity(GetCurrentProcess(), &groupCount, groups) && GetLastError() == ERROR_INSUFFICIENT_BUFFER && groupCount == 1,
          "GetProcessGroupAffinity asks for one group");

    groupCount = 4;
    check(GetProcessGroupAffinity(GetCurrentProcess(), &groupCount, groups) && groupCount == 1 && groups[0] == 0, "GetProcessGroupAffinity");

    zero(&affinity, sizeof(affinity));
    affinity.Group = 0xFFFF;
    check(GetThreadGroupAffinity(GetCurrentThread(), &affinity) && affinity.Mask == 1 && affinity.Group == 0, "GetThreadGroupAffinity");

    zero(&previous, sizeof(previous));
    check(SetThreadGroupAffinity(GetCurrentThread(), &affinity, &previous) && previous.Mask == 1 && previous.Group == 0, "SetThreadGroupAffinity");

    affinity.Mask = 2;
    SetLastError(0);
    check(!SetThreadGroupAffinity(GetCurrentThread(), &affinity, 0) && GetLastError() == ERROR_INVALID_PARAMETER, "SetThreadGroupAffinity to another processor");

    affinity.Mask = 1;
    affinity.Group = 1;
    SetLastError(0);
    check(!SetThreadGroupAffinity(GetCurrentThread(), &affinity, 0) && GetLastError() == ERROR_INVALID_PARAMETER, "SetThreadGroupAffinity to another group");
}

static void testMemoryStatus(void) {
    MEMORYSTATUSEX status;
    MEMORYSTATUSEX after;
    void *block;

    zero(&status, sizeof(status));
    status.dwLength = sizeof(status);
    check(GlobalMemoryStatusEx(&status), "GlobalMemoryStatusEx");
    check(status.ullTotalPhys == 8 * 1024 * 1024 && status.ullTotalPageFile == status.ullTotalPhys, "the VM's RAM is all the memory there is");
    check(status.ullAvailPhys > 0 && status.ullAvailPhys < status.ullTotalPhys && status.ullAvailPageFile == status.ullAvailPhys, "some memory is in use");
    check(status.dwMemoryLoad > 0 && status.dwMemoryLoad < 100, "dwMemoryLoad");
    check(status.ullAvailVirtual > 0 && status.ullAvailVirtual < status.ullTotalVirtual, "some address space is in use");

    // Committing memory uses it up; releasing it gives it back.
    block = VirtualAlloc(0, 64 * 1024, MEM_RESERVE | MEM_COMMIT, PAGE_READWRITE);
    zero(&after, sizeof(after));
    after.dwLength = sizeof(after);
    GlobalMemoryStatusEx(&after);
    check(block != 0 && status.ullAvailPhys - after.ullAvailPhys == 64 * 1024, "committing 64 KiB uses 64 KiB");
    check(status.ullAvailVirtual - after.ullAvailVirtual == 64 * 1024, "reserving 64 KiB uses 64 KiB of address space");

    VirtualFree(block, 0, MEM_RELEASE);
    GlobalMemoryStatusEx(&after);
    check(after.ullAvailPhys == status.ullAvailPhys, "releasing it gives it back");

    status.dwLength = 0;
    SetLastError(0);
    check(!GlobalMemoryStatusEx(&status) && GetLastError() == ERROR_INVALID_PARAMETER, "GlobalMemoryStatusEx with a bad dwLength");

    check(GetLargePageMinimum() == 0, "no large pages");
}

static int verify(DWORD major, DWORD minor, DWORD typeMask, BYTE condition) {
    OSVERSIONINFOEXW info;
    ULONGLONG mask = 0;

    zero(&info, sizeof(info));
    info.dwOSVersionInfoSize = sizeof(info);
    info.dwMajorVersion = major;
    info.dwMinorVersion = minor;

    if (typeMask & VER_MAJORVERSION)
        mask = VerSetConditionMask(mask, VER_MAJORVERSION, condition);

    if (typeMask & VER_MINORVERSION)
        mask = VerSetConditionMask(mask, VER_MINORVERSION, condition);

    if (typeMask & VER_SERVICEPACKMAJOR)
        mask = VerSetConditionMask(mask, VER_SERVICEPACKMAJOR, condition);

    return VerifyVersionInfoW(&info, typeMask, mask);
}

static void testVersion(void) {
    unsigned char *peb = (unsigned char *)readTeb(TEB_PEB);
    OSVERSIONINFOEXW info;
    ULONGLONG mask;
    const DWORD version = VER_MAJORVERSION | VER_MINORVERSION | VER_SERVICEPACKMAJOR;

    check(*(DWORD *)(peb + PEB_OS_MAJOR) == 10 && *(DWORD *)(peb + PEB_OS_MINOR) == 0 && *(WORD *)(peb + PEB_OS_BUILD) == 22631 &&
              *(DWORD *)(peb + PEB_OS_PLATFORM) == 2,
          "the PEB says Windows 10.0.22631");
    check(*(DWORD *)(peb + PEB_PROCESSORS) == 1, "PEB.NumberOfProcessors");

    check(VerSetConditionMask(0, VER_MAJORVERSION, VER_GREATER_EQUAL) == (3ULL << 3), "VerSetConditionMask");
    check(VerSetConditionMask(0, VER_MAJORVERSION | VER_MINORVERSION, VER_GREATER_EQUAL) == (3ULL << 3), "VerSetConditionMask uses one type");
    check(VerSetConditionMask(5, 0, VER_EQUAL) == 5, "VerSetConditionMask without a type");

    check(verify(6, 0, version, VER_GREATER_EQUAL), "Vista or later");
    check(verify(10, 0, version, VER_GREATER_EQUAL), "Windows 10 or later");

    // 10.0 is later than 6.3: the major version decides, even though 0 < 3.
    check(verify(6, 3, version, VER_GREATER_EQUAL), "Windows 8.1 or later");

    SetLastError(0);
    check(!verify(11, 0, version, VER_GREATER_EQUAL) && GetLastError() == ERROR_OLD_WIN_VERSION, "not Windows 11.0 or later");

    SetLastError(0);
    check(!verify(10, 1, version, VER_GREATER_EQUAL) && GetLastError() == ERROR_OLD_WIN_VERSION, "not 10.1 or later");

    check(verify(10, 0, VER_MAJORVERSION | VER_MINORVERSION, VER_EQUAL), "exactly 10.0");

    zero(&info, sizeof(info));
    info.dwOSVersionInfoSize = sizeof(info);
    info.dwBuildNumber = 22000;
    check(VerifyVersionInfoW(&info, VER_BUILDNUMBER, VerSetConditionMask(0, VER_BUILDNUMBER, VER_GREATER_EQUAL)), "build 22000 or later");

    info.dwBuildNumber = 30000;
    check(!VerifyVersionInfoW(&info, VER_BUILDNUMBER, VerSetConditionMask(0, VER_BUILDNUMBER, VER_GREATER_EQUAL)), "not build 30000 or later");

    info.dwBuildNumber = 22631;
    check(VerifyVersionInfoW(&info, VER_BUILDNUMBER, VerSetConditionMask(0, VER_BUILDNUMBER, VER_EQUAL)), "exactly build 22631");

    info.wProductType = VER_NT_WORKSTATION;
    mask = VerSetConditionMask(0, VER_PRODUCT_TYPE, VER_EQUAL);
    check(VerifyVersionInfoW(&info, VER_PRODUCT_TYPE, mask), "a workstation");

    info.wProductType = VER_NT_SERVER;
    check(!VerifyVersionInfoW(&info, VER_PRODUCT_TYPE, mask), "not a server");

    info.dwPlatformId = 2;
    check(VerifyVersionInfoW(&info, VER_PLATFORMID, VerSetConditionMask(0, VER_PLATFORMID, VER_EQUAL)), "Windows NT");

    SetLastError(0);
    check(!VerifyVersionInfoW(&info, 0, mask) && GetLastError() == ERROR_INVALID_PARAMETER, "VerifyVersionInfoW without a type");
}

static void testLocale(void) {
    WCHAR name[85];
    DWORD number = 0;

    check(GetUserDefaultLocaleName(name, 85) == 6 && wideEqual(name, L"en-US"), "GetUserDefaultLocaleName is en-US");

    SetLastError(0);
    check(GetUserDefaultLocaleName(name, 3) == 0 && GetLastError() == ERROR_INSUFFICIENT_BUFFER, "GetUserDefaultLocaleName with a small buffer");

    check(GetLocaleInfoEx(L"en-US", LOCALE_SNAME, name, 85) == 6 && wideEqual(name, L"en-US"), "GetLocaleInfoEx LOCALE_SNAME");
    check(GetLocaleInfoEx(L"en-us", LOCALE_SNAME, name, 85) == 6, "locale names ignore case");
    check(GetLocaleInfoEx(0, LOCALE_SDECIMAL, name, 85) == 2 && wideEqual(name, L"."), "the user default locale's decimal point");
    check(GetLocaleInfoEx(L"!x-sys-default-locale", LOCALE_SNAME, name, 85) == 6 && wideEqual(name, L"en-US"), "the system default locale");
    check(GetLocaleInfoEx(L"", LOCALE_SENGLISHDISPLAYNAME, name, 85) == 39 && wideEqual(name, L"Invariant Language (Invariant Country)"), "the invariant locale");
    check(GetLocaleInfoEx(L"en-US", LOCALE_SENGLISHDISPLAYNAME, 0, 0) == 24, "GetLocaleInfoEx asks for the size");

    check(GetLocaleInfoEx(L"en-US", LOCALE_IDEFAULTANSICODEPAGE | LOCALE_RETURN_NUMBER, (WCHAR *)&number, 2) == 2 && number == 1252, "LOCALE_RETURN_NUMBER");

    SetLastError(0);
    check(GetLocaleInfoEx(L"en-US", LOCALE_SNAME | LOCALE_RETURN_NUMBER, name, 85) == 0 && GetLastError() == ERROR_INVALID_FLAGS, "LOCALE_RETURN_NUMBER of text");

    SetLastError(0);
    check(GetLocaleInfoEx(L"en-US", 0x7777, name, 85) == 0 && GetLastError() == ERROR_INVALID_FLAGS, "an unknown field");

    SetLastError(0);
    check(GetLocaleInfoEx(L"xx-XX", LOCALE_SNAME, name, 85) == 0 && GetLastError() == ERROR_INVALID_PARAMETER, "an unknown locale");

    SetLastError(0);
    check(GetLocaleInfoEx(L"en-US", LOCALE_SNAME, name, 3) == 0 && GetLastError() == ERROR_INSUFFICIENT_BUFFER, "GetLocaleInfoEx with a small buffer");
}

void mainCRTStartup(void) {
    out = GetStdHandle(STD_OUTPUT_HANDLE);

    testLogicalProcessorInformation();
    testLogicalProcessorInformationEx();
    testAffinity();
    testMemoryStatus();
    testVersion();
    testLocale();

    if (failures == 0)
        print("All system query checks passed.\r\n");

    ExitProcess(failures);
}
