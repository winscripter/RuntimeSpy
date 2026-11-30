// Compile with (i386, no CRT):
// gcc -m32 Mapping.c -o Mapping.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe Mapping.c -o Mapping64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: prints "All mapping checks passed." and exits with code
// 0. Each failed check prints "FAIL <name>", and the exit code is the number of failures.
//
// Checks file mappings backed by the page file and by files (shared views, offsets,
// copy-on-write, names, writing back), memory resource notifications,
// UnhandledExceptionFilter and QueryInformationJobObject. It creates files in C:\Tests
// and deletes them again.

#include <stddef.h> // size_t and wchar_t. Freestanding headers, so they need no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef long LONG;
typedef int BOOL;
typedef wchar_t WCHAR;
typedef unsigned long long ULONGLONG;

#define STD_OUTPUT_HANDLE ((DWORD)-11)
#define INVALID_HANDLE_VALUE ((HANDLE)(size_t)-1)

#define GENERIC_READ 0x80000000
#define GENERIC_WRITE 0x40000000
#define CREATE_ALWAYS 2
#define OPEN_EXISTING 3
#define FILE_BEGIN 0

#define PAGE_READONLY 0x02
#define PAGE_READWRITE 0x04
#define SEC_RESERVE 0x04000000
#define MEM_COMMIT 0x1000
#define MEM_RESERVE 0x2000
#define MEM_RELEASE 0x8000
#define MEM_MAPPED 0x40000

#define FILE_MAP_COPY 0x0001
#define FILE_MAP_WRITE 0x0002
#define FILE_MAP_READ 0x0004

#define WAIT_OBJECT_0 0
#define WAIT_TIMEOUT 0x102
#define EXCEPTION_EXECUTE_HANDLER 1
#define EXCEPTION_CONTINUE_SEARCH 0
#define EXCEPTION_CONTINUE_EXECUTION (-1)

#define ERROR_ACCESS_DENIED 5
#define ERROR_INVALID_HANDLE 6
#define ERROR_NOT_SUPPORTED 50
#define ERROR_INVALID_PARAMETER 87
#define ERROR_ALREADY_EXISTS 183
#define ERROR_INVALID_ADDRESS 487
#define ERROR_FILE_INVALID 1006
#define ERROR_MAPPED_ALIGNMENT 1132

typedef struct {
    void *BaseAddress;
    void *AllocationBase;
    DWORD AllocationProtect;
#ifdef _WIN64
    DWORD PartitionId;
#endif
    size_t RegionSize;
    DWORD State;
    DWORD Protect;
    DWORD Type;
} MEMORY_BASIC_INFORMATION;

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
    void *ExceptionRecord;
    void *ContextRecord;
} EXCEPTION_POINTERS;

typedef LONG(__stdcall *TOP_LEVEL_FILTER)(EXCEPTION_POINTERS *);

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) BOOL __stdcall ReadFile(HANDLE hFile, void *lpBuffer, DWORD nNumberOfBytesToRead, DWORD *lpNumberOfBytesRead, void *lpOverlapped);
__declspec(dllimport) HANDLE __stdcall CreateFileW(const WCHAR *lpFileName, DWORD dwDesiredAccess, DWORD dwShareMode, void *lpSecurityAttributes, DWORD dwCreationDisposition,
    DWORD dwFlagsAndAttributes, HANDLE hTemplateFile);
__declspec(dllimport) DWORD __stdcall SetFilePointer(HANDLE hFile, LONG lDistanceToMove, LONG *lpDistanceToMoveHigh, DWORD dwMoveMethod);
__declspec(dllimport) DWORD __stdcall GetFileSize(HANDLE hFile, DWORD *lpFileSizeHigh);
__declspec(dllimport) BOOL __stdcall DeleteFileW(const WCHAR *lpFileName);
__declspec(dllimport) BOOL __stdcall CloseHandle(HANDLE hObject);
__declspec(dllimport) DWORD __stdcall GetLastError(void);
__declspec(dllimport) void __stdcall SetLastError(DWORD dwErrCode);
__declspec(dllimport) void *__stdcall VirtualAlloc(void *lpAddress, size_t dwSize, DWORD flAllocationType, DWORD flProtect);
__declspec(dllimport) BOOL __stdcall VirtualFree(void *lpAddress, size_t dwSize, DWORD dwFreeType);
__declspec(dllimport) size_t __stdcall VirtualQuery(const void *lpAddress, MEMORY_BASIC_INFORMATION *lpBuffer, size_t dwLength);
__declspec(dllimport) BOOL __stdcall GlobalMemoryStatusEx(MEMORYSTATUSEX *lpBuffer);
__declspec(dllimport) HANDLE __stdcall CreateFileMappingW(HANDLE hFile, void *lpFileMappingAttributes, DWORD flProtect, DWORD dwMaximumSizeHigh, DWORD dwMaximumSizeLow, const WCHAR *lpName);
__declspec(dllimport) HANDLE __stdcall CreateFileMappingA(HANDLE hFile, void *lpFileMappingAttributes, DWORD flProtect, DWORD dwMaximumSizeHigh, DWORD dwMaximumSizeLow, const char *lpName);
__declspec(dllimport) HANDLE __stdcall OpenFileMappingW(DWORD dwDesiredAccess, BOOL bInheritHandle, const WCHAR *lpName);
__declspec(dllimport) void *__stdcall MapViewOfFile(HANDLE hFileMappingObject, DWORD dwDesiredAccess, DWORD dwFileOffsetHigh, DWORD dwFileOffsetLow, size_t dwNumberOfBytesToMap);
__declspec(dllimport) void *__stdcall MapViewOfFileEx(HANDLE hFileMappingObject, DWORD dwDesiredAccess, DWORD dwFileOffsetHigh, DWORD dwFileOffsetLow, size_t dwNumberOfBytesToMap,
    void *lpBaseAddress);
__declspec(dllimport) BOOL __stdcall UnmapViewOfFile(const void *lpBaseAddress);
__declspec(dllimport) BOOL __stdcall FlushViewOfFile(const void *lpBaseAddress, size_t dwNumberOfBytesToFlush);
__declspec(dllimport) HANDLE __stdcall CreateEventW(void *lpEventAttributes, BOOL bManualReset, BOOL bInitialState, const WCHAR *lpName);
__declspec(dllimport) DWORD __stdcall WaitForSingleObject(HANDLE hHandle, DWORD dwMilliseconds);
__declspec(dllimport) HANDLE __stdcall CreateMemoryResourceNotification(DWORD NotificationType);
__declspec(dllimport) BOOL __stdcall QueryMemoryResourceNotification(HANDLE ResourceNotificationHandle, BOOL *ResourceState);
__declspec(dllimport) BOOL __stdcall QueryInformationJobObject(HANDLE hJob, DWORD JobObjectInformationClass, void *lpJobObjectInformation, DWORD cbJobObjectInformationLength,
    DWORD *lpReturnLength);
__declspec(dllimport) TOP_LEVEL_FILTER __stdcall SetUnhandledExceptionFilter(TOP_LEVEL_FILTER lpTopLevelExceptionFilter);
__declspec(dllimport) LONG __stdcall UnhandledExceptionFilter(EXCEPTION_POINTERS *ExceptionInfo);
__declspec(dllimport) __attribute__((noreturn)) void __stdcall ExitProcess(unsigned int uExitCode);

static HANDLE out;
static unsigned int failures;

static EXCEPTION_POINTERS *filterArgument;
static LONG filterResult;
static int filterCalls;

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

static int same(const char *a, const char *b, int count) {
    for (int i = 0; i < count; i++) {
        if (a[i] != b[i])
            return 0;
    }

    return 1;
}

static ULONGLONG availablePhysical(void) {
    MEMORYSTATUSEX status;

    status.dwLength = sizeof(status);
    GlobalMemoryStatusEx(&status);
    return status.ullAvailPhys;
}

static LONG __stdcall topLevelFilter(EXCEPTION_POINTERS *pointers) {
    filterArgument = pointers;
    filterCalls++;
    return filterResult;
}

static void testPageFileMapping(void) {
    ULONGLONG before = availablePhysical();
    HANDLE mapping = CreateFileMappingW(INVALID_HANDLE_VALUE, 0, PAGE_READWRITE, 0, 128 * 1024, 0);
    char *writable;
    char *readable;
    char *offsetView;
    char *copy;
    MEMORY_BASIC_INFORMATION info;
    int zeroed = 1;

    check(mapping != 0, "CreateFileMappingW backed by the page file");

    if (mapping == 0)
        return;

    check(before - availablePhysical() == 128 * 1024, "a mapping's memory is committed when it's created");

    writable = (char *)MapViewOfFile(mapping, FILE_MAP_WRITE, 0, 0, 0);
    readable = (char *)MapViewOfFile(mapping, FILE_MAP_READ, 0, 0, 0);
    check(writable != 0 && readable != 0 && writable != readable, "MapViewOfFile twice");

    if (writable == 0 || readable == 0)
        return;

    check(before - availablePhysical() == 128 * 1024, "views cost no more memory");

    for (int i = 0; i < 128 * 1024; i += 4096)
        zeroed &= readable[i] == 0;

    check(zeroed, "a page-file mapping starts zeroed");

    writable[100] = 'P';
    writable[65536] = 'Q';
    check(readable[100] == 'P', "views share their memory");

    check(VirtualQuery(writable, &info, sizeof(info)) == sizeof(info) && info.Type == MEM_MAPPED && info.Protect == PAGE_READWRITE, "VirtualQuery of a writable view");
    check(VirtualQuery(readable, &info, sizeof(info)) == sizeof(info) && info.Type == MEM_MAPPED && info.Protect == PAGE_READONLY, "VirtualQuery of a read-only view");

    SetLastError(0);
    check(!VirtualFree(writable, 0, MEM_RELEASE) && GetLastError() == ERROR_INVALID_PARAMETER, "VirtualFree can't free a view");

    offsetView = (char *)MapViewOfFile(mapping, FILE_MAP_READ, 0, 65536, 4096);
    check(offsetView != 0 && offsetView[0] == 'Q', "a view at an offset");

    SetLastError(0);
    check(MapViewOfFile(mapping, FILE_MAP_READ, 0, 4096, 0) == 0 && GetLastError() == ERROR_MAPPED_ALIGNMENT, "offsets must be multiples of 64 KiB");

    SetLastError(0);
    check(MapViewOfFile(mapping, FILE_MAP_READ, 0, 65536, 128 * 1024) == 0 && GetLastError() == ERROR_ACCESS_DENIED, "a view past the mapping's end");

    // Copy-on-write: the copy starts with the mapping's contents, and keeps its changes.
    copy = (char *)MapViewOfFile(mapping, FILE_MAP_COPY, 0, 0, 0);
    check(copy != 0 && copy[100] == 'P', "a copy-on-write view");

    if (copy != 0) {
        copy[100] = 'C';
        check(writable[100] == 'P' && readable[100] == 'P', "writing to a copy-on-write view changes only it");
        UnmapViewOfFile(copy);
    }

    check(UnmapViewOfFile(writable + 10), "UnmapViewOfFile by an address inside the view");

    SetLastError(0);
    check(!UnmapViewOfFile(writable) && GetLastError() == ERROR_INVALID_ADDRESS, "UnmapViewOfFile twice");

    // The views keep the mapping alive after its handle is closed.
    check(CloseHandle(mapping) && readable[100] == 'P', "views outlive the mapping's handle");

    UnmapViewOfFile(offsetView);
    UnmapViewOfFile(readable);
    check(availablePhysical() == before, "unmapping the last view frees the mapping's memory");
}

static void testViewAddresses(void) {
    HANDLE mapping = CreateFileMappingW(INVALID_HANDLE_VALUE, 0, PAGE_READWRITE, 0, 64 * 1024, 0);
    char *wanted = (char *)VirtualAlloc(0, 64 * 1024, MEM_RESERVE, PAGE_READWRITE);
    char *view;

    // Find a free address by reserving and releasing it.
    VirtualFree(wanted, 0, MEM_RELEASE);

    view = (char *)MapViewOfFileEx(mapping, FILE_MAP_WRITE, 0, 0, 0, wanted);
    check(view != 0 && view == wanted, "MapViewOfFileEx at a chosen address");

    SetLastError(0);
    check(MapViewOfFileEx(mapping, FILE_MAP_WRITE, 0, 0, 0, wanted) == 0 && GetLastError() == ERROR_INVALID_ADDRESS, "MapViewOfFileEx at a taken address");

    SetLastError(0);
    check(MapViewOfFileEx(mapping, FILE_MAP_WRITE, 0, 0, 0, wanted + 4096) == 0 && GetLastError() == ERROR_MAPPED_ALIGNMENT, "MapViewOfFileEx at an unaligned address");

    UnmapViewOfFile(view);
    CloseHandle(mapping);

    SetLastError(0);
    check(CreateFileMappingW(INVALID_HANDLE_VALUE, 0, PAGE_READWRITE, 0, 0, 0) == 0 && GetLastError() == ERROR_INVALID_PARAMETER, "a page-file mapping needs a size");

    SetLastError(0);
    check(CreateFileMappingW(INVALID_HANDLE_VALUE, 0, PAGE_READWRITE | SEC_RESERVE, 0, 4096, 0) == 0 && GetLastError() == ERROR_NOT_SUPPORTED, "SEC_RESERVE isn't supported yet");

    mapping = CreateFileMappingW(INVALID_HANDLE_VALUE, 0, PAGE_READONLY, 0, 4096, 0);
    SetLastError(0);
    check(MapViewOfFile(mapping, FILE_MAP_WRITE, 0, 0, 0) == 0 && GetLastError() == ERROR_ACCESS_DENIED, "a read-only mapping has no writable views");
    CloseHandle(mapping);
}

static void testNamedMapping(void) {
    HANDLE first = CreateFileMappingW(INVALID_HANDLE_VALUE, 0, PAGE_READWRITE, 0, 4096, L"PulletShared");
    HANDLE second;
    HANDLE ansi;
    HANDLE readOnly;
    char *a;
    char *b;

    check(first != 0 && GetLastError() == 0, "CreateFileMappingW with a name");

    second = CreateFileMappingW(INVALID_HANDLE_VALUE, 0, PAGE_READWRITE, 0, 4096, L"PulletShared");
    check(second != 0 && GetLastError() == ERROR_ALREADY_EXISTS, "CreateFileMappingW with an existing name");

    ansi = CreateFileMappingA(INVALID_HANDLE_VALUE, 0, PAGE_READWRITE, 0, 4096, "PulletShared");
    check(ansi != 0 && GetLastError() == ERROR_ALREADY_EXISTS, "CreateFileMappingA finds the same name");

    a = (char *)MapViewOfFile(first, FILE_MAP_WRITE, 0, 0, 0);
    b = (char *)MapViewOfFile(second, FILE_MAP_READ, 0, 0, 0);

    if (a != 0 && b != 0) {
        a[7] = 'N';
        check(b[7] == 'N', "two handles to a named mapping share it");
    }

    readOnly = OpenFileMappingW(FILE_MAP_READ, 0, L"PulletShared");
    check(readOnly != 0 && MapViewOfFile(readOnly, FILE_MAP_READ, 0, 0, 0) != 0, "OpenFileMappingW");

    SetLastError(0);
    check(MapViewOfFile(readOnly, FILE_MAP_WRITE, 0, 0, 0) == 0 && GetLastError() == ERROR_ACCESS_DENIED, "a FILE_MAP_READ handle can't map writable views");

    SetLastError(0);
    check(CreateEventW(0, 1, 0, L"PulletShared") == 0 && GetLastError() == ERROR_INVALID_HANDLE, "a mapping's name isn't an event's");

    UnmapViewOfFile(a);
    UnmapViewOfFile(b);
    CloseHandle(first);
    CloseHandle(second);
    CloseHandle(ansi);
    CloseHandle(readOnly);
}

static void testFileMapping(void) {
    HANDLE file = CreateFileW(L"C:\\Tests\\map.bin", GENERIC_READ | GENERIC_WRITE, 0, 0, CREATE_ALWAYS, 0, 0);
    HANDLE readOnlyFile;
    HANDLE empty;
    HANDLE mapping;
    char *view;
    char text[16];
    DWORD n;

    WriteFile(file, "chirp chirp", 11, &n, 0);

    mapping = CreateFileMappingW(file, 0, PAGE_READWRITE, 0, 0, 0);
    check(mapping != 0, "CreateFileMappingW of a file");

    view = (char *)MapViewOfFile(mapping, FILE_MAP_WRITE, 0, 0, 0);
    check(view != 0 && same(view, "chirp chirp", 11) && view[11] == 0, "a view holds the file's contents");

    // Unmapping a writable view writes it back.
    if (view != 0) {
        view[0] = 'C';
        UnmapViewOfFile(view);
    }

    SetFilePointer(file, 0, 0, FILE_BEGIN);
    check(ReadFile(file, text, 16, &n, 0) && n == 11 && same(text, "Chirp chirp", 11), "unmapping writes the view back to the file");

    view = (char *)MapViewOfFile(mapping, FILE_MAP_WRITE, 0, 0, 0);

    if (view != 0) {
        view[1] = 'H';
        check(FlushViewOfFile(view, 0), "FlushViewOfFile");
        SetFilePointer(file, 0, 0, FILE_BEGIN);
        check(ReadFile(file, text, 16, &n, 0) && n == 11 && same(text, "CHirp chirp", 11), "FlushViewOfFile writes the view back");
        UnmapViewOfFile(view);
    }

    CloseHandle(mapping);

    // A writable mapping larger than its file extends the file.
    mapping = CreateFileMappingW(file, 0, PAGE_READWRITE, 0, 8192, 0);
    check(mapping != 0 && GetFileSize(file, 0) == 8192, "a larger mapping extends its file");
    CloseHandle(mapping);

    SetLastError(0);
    check(CreateFileMappingW(file, 0, PAGE_READONLY, 0, 16384, 0) == 0 && GetLastError() == ERROR_ACCESS_DENIED, "a read-only mapping can't extend its file");
    CloseHandle(file);

    readOnlyFile = CreateFileW(L"C:\\Tests\\map.bin", GENERIC_READ, 0, 0, OPEN_EXISTING, 0, 0);
    SetLastError(0);
    check(CreateFileMappingW(readOnlyFile, 0, PAGE_READWRITE, 0, 0, 0) == 0 && GetLastError() == ERROR_ACCESS_DENIED, "a writable mapping needs a writable file");

    mapping = CreateFileMappingW(readOnlyFile, 0, PAGE_READONLY, 0, 0, 0);
    check(mapping != 0, "a read-only mapping of a read-only file");
    CloseHandle(readOnlyFile);

    // The mapping keeps the file open, so the view still works after the file's handle is closed.
    view = (char *)MapViewOfFile(mapping, FILE_MAP_READ, 0, 0, 0);
    check(view != 0 && same(view, "CHirp chirp", 11), "a mapping outlives its file's handle");
    UnmapViewOfFile(view);
    CloseHandle(mapping);

    empty = CreateFileW(L"C:\\Tests\\empty.bin", GENERIC_READ | GENERIC_WRITE, 0, 0, CREATE_ALWAYS, 0, 0);
    SetLastError(0);
    check(CreateFileMappingW(empty, 0, PAGE_READWRITE, 0, 0, 0) == 0 && GetLastError() == ERROR_FILE_INVALID, "an empty file can't be mapped");
    CloseHandle(empty);

    check(DeleteFileW(L"C:\\Tests\\map.bin") && DeleteFileW(L"C:\\Tests\\empty.bin"), "deleting the files once nothing maps them");
}

static void testMemoryNotifications(void) {
    HANDLE low = CreateMemoryResourceNotification(0);
    HANDLE high = CreateMemoryResourceNotification(1);
    BOOL state = 2;

    check(low != 0 && high != 0, "CreateMemoryResourceNotification");
    check(WaitForSingleObject(high, 0) == WAIT_OBJECT_0 && WaitForSingleObject(low, 0) == WAIT_TIMEOUT, "memory is plentiful");
    check(QueryMemoryResourceNotification(high, &state) && state == 1, "QueryMemoryResourceNotification");

    SetLastError(0);
    check(CreateMemoryResourceNotification(5) == 0 && GetLastError() == ERROR_INVALID_PARAMETER, "an unknown notification type");

    CloseHandle(low);
    CloseHandle(high);
}

static void testUnhandledExceptionFilter(void) {
    EXCEPTION_POINTERS pointers = { 0, 0 };
    char information[64];

    check(UnhandledExceptionFilter(&pointers) == EXCEPTION_EXECUTE_HANDLER, "UnhandledExceptionFilter without a filter");

    SetUnhandledExceptionFilter(topLevelFilter);

    filterResult = EXCEPTION_CONTINUE_EXECUTION;
    check(UnhandledExceptionFilter(&pointers) == EXCEPTION_CONTINUE_EXECUTION && filterCalls == 1 && filterArgument == &pointers,
          "UnhandledExceptionFilter calls the filter");

    filterResult = EXCEPTION_CONTINUE_SEARCH;
    check(UnhandledExceptionFilter(&pointers) == EXCEPTION_EXECUTE_HANDLER && filterCalls == 2, "EXCEPTION_CONTINUE_SEARCH becomes EXCEPTION_EXECUTE_HANDLER");

    filterResult = EXCEPTION_EXECUTE_HANDLER;
    check(UnhandledExceptionFilter(&pointers) == EXCEPTION_EXECUTE_HANDLER && filterCalls == 3, "a filter that executes the handler");

    SetUnhandledExceptionFilter(0);

    check(!QueryInformationJobObject(0, 9, information, sizeof(information), 0), "QueryInformationJobObject: the process isn't in a job");
}

void mainCRTStartup(void) {
    out = GetStdHandle(STD_OUTPUT_HANDLE);

    testPageFileMapping();
    testViewAddresses();
    testNamedMapping();
    testFileMapping();
    testMemoryNotifications();
    testUnhandledExceptionFilter();

    if (failures == 0)
        print("All mapping checks passed.\r\n");

    ExitProcess(failures);
}
