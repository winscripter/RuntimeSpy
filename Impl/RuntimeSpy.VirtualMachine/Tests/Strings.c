// Compile with (i386, no CRT):
// gcc -m32 Strings.c -o Strings.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
// And for x86-64 (no leading underscore on the entry symbol):
// C:\msys64\ucrt64\bin\gcc.exe Strings.c -o Strings64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
//
// Expected behavior in the VM: prints "All string checks passed." and exits with code
// 0. Each failed check prints "FAIL <name>", and the exit code is the number of failures.
//
// Checks code pages, MultiByteToWideChar, WideCharToMultiByte, LCMapStringEx,
// FormatMessageW (system messages, inserts from an array and from a va_list) and
// LocalAlloc/LocalFree. Non-ASCII text is spelled out as numbers.

#include <stddef.h> // size_t and wchar_t. Freestanding headers, so they need no CRT.

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef int BOOL;
typedef unsigned char BYTE;
typedef wchar_t WCHAR;

#define STD_OUTPUT_HANDLE ((DWORD)-11)

#define CP_ACP 0
#define CP_OEMCP 1
#define CP_UTF8 65001
#define MB_PRECOMPOSED 0x1
#define MB_ERR_INVALID_CHARS 0x8
#define WC_ERR_INVALID_CHARS 0x80
#define LCMAP_LOWERCASE 0x100
#define LCMAP_UPPERCASE 0x200
#define LCMAP_SORTKEY 0x400

#define FORMAT_MESSAGE_ALLOCATE_BUFFER 0x100
#define FORMAT_MESSAGE_IGNORE_INSERTS 0x200
#define FORMAT_MESSAGE_FROM_STRING 0x400
#define FORMAT_MESSAGE_FROM_SYSTEM 0x1000
#define FORMAT_MESSAGE_ARGUMENT_ARRAY 0x2000
#define FORMAT_MESSAGE_MAX_WIDTH_MASK 0xFF

#define LMEM_MOVEABLE 0x2
#define LMEM_ZEROINIT 0x40

#define ERROR_INVALID_HANDLE 6
#define ERROR_INVALID_PARAMETER 87
#define ERROR_INSUFFICIENT_BUFFER 122
#define ERROR_MR_MID_NOT_FOUND 317
#define ERROR_INVALID_FLAGS 1004
#define ERROR_NO_UNICODE_TRANSLATION 1113
#define ERROR_RESOURCE_LANG_NOT_FOUND 1815

typedef struct {
    unsigned int MaxCharSize;
    BYTE DefaultChar[2];
    BYTE LeadByte[12];
} CPINFO;

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE hFile, const void *lpBuffer, DWORD nNumberOfBytesToWrite, DWORD *lpNumberOfBytesWritten, void *lpOverlapped);
__declspec(dllimport) DWORD __stdcall GetLastError(void);
__declspec(dllimport) void __stdcall SetLastError(DWORD dwErrCode);
__declspec(dllimport) unsigned int __stdcall GetACP(void);
__declspec(dllimport) unsigned int __stdcall GetOEMCP(void);
__declspec(dllimport) unsigned int __stdcall GetConsoleCP(void);
__declspec(dllimport) unsigned int __stdcall GetConsoleOutputCP(void);
__declspec(dllimport) BOOL __stdcall IsValidCodePage(unsigned int CodePage);
__declspec(dllimport) BOOL __stdcall GetCPInfo(unsigned int CodePage, CPINFO *lpCPInfo);
__declspec(dllimport) DWORD __stdcall GetUserDefaultLCID(void);
__declspec(dllimport) DWORD __stdcall GetSystemDefaultLCID(void);
__declspec(dllimport) int __stdcall MultiByteToWideChar(unsigned int CodePage, DWORD dwFlags, const char *lpMultiByteStr, int cbMultiByte, WCHAR *lpWideCharStr, int cchWideChar);
__declspec(dllimport) int __stdcall WideCharToMultiByte(unsigned int CodePage, DWORD dwFlags, const WCHAR *lpWideCharStr, int cchWideChar, char *lpMultiByteStr, int cbMultiByte, const char *lpDefaultChar, BOOL *lpUsedDefaultChar);
__declspec(dllimport) int __stdcall LCMapStringEx(const WCHAR *lpLocaleName, DWORD dwMapFlags, const WCHAR *lpSrcStr, int cchSrc, WCHAR *lpDestStr, int cchDest, void *lpVersionInformation, void *lpReserved, size_t sortHandle);
__declspec(dllimport) DWORD __stdcall FormatMessageW(DWORD dwFlags, const void *lpSource, DWORD dwMessageId, DWORD dwLanguageId, WCHAR *lpBuffer, DWORD nSize, void *Arguments);
__declspec(dllimport) void *__stdcall LocalAlloc(unsigned int uFlags, size_t uBytes);
__declspec(dllimport) void *__stdcall LocalFree(void *hMem);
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

static int wideEqual(const WCHAR *a, const WCHAR *b) {
    size_t i = 0;

    while (a[i] != 0 && a[i] == b[i])
        i++;

    return a[i] == b[i];
}

static int sameWide(const WCHAR *a, const WCHAR *b, int count) {
    for (int i = 0; i < count; i++) {
        if (a[i] != b[i])
            return 0;
    }

    return 1;
}

static int sameBytes(const char *a, const BYTE *b, int count) {
    for (int i = 0; i < count; i++) {
        if ((BYTE)a[i] != b[i])
            return 0;
    }

    return 1;
}

// FormatMessageW with a va_list, as a program's own printf-style helper would call it.
static DWORD formatWithVaList(const WCHAR *format, WCHAR *buffer, DWORD size, ...) {
    __builtin_va_list arguments;
    DWORD result;

    __builtin_va_start(arguments, size);
    result = FormatMessageW(FORMAT_MESSAGE_FROM_STRING, format, 0, 0, buffer, size, &arguments);
    __builtin_va_end(arguments);
    return result;
}

static void testCodePages(void) {
    CPINFO info;

    check(GetACP() == 1252 && GetOEMCP() == 437, "the ANSI and OEM code pages");
    check(GetConsoleCP() == 437 && GetConsoleOutputCP() == 437, "the console's code pages");
    check(IsValidCodePage(1252) && IsValidCodePage(437) && IsValidCodePage(65001) && IsValidCodePage(28591), "IsValidCodePage of the VM's code pages");
    check(!IsValidCodePage(932) && !IsValidCodePage(CP_ACP), "IsValidCodePage of others");

    check(GetCPInfo(CP_UTF8, &info) && info.MaxCharSize == 4 && info.DefaultChar[0] == '?' && info.LeadByte[0] == 0, "GetCPInfo of UTF-8");
    check(GetCPInfo(CP_ACP, &info) && info.MaxCharSize == 1, "GetCPInfo of CP_ACP");

    SetLastError(0);
    check(!GetCPInfo(932, &info) && GetLastError() == ERROR_INVALID_PARAMETER, "GetCPInfo of a missing code page");

    check(GetUserDefaultLCID() == 0x409 && GetSystemDefaultLCID() == 0x409, "the default LCIDs are en-US");
}

static void testMultiByteToWideChar(void) {
    // "h", e acute, "llo ", the euro sign, " ", then U+1F424 (a chick), in UTF-8.
    static const char utf8[] = { 0x68, (char)0xC3, (char)0xA9, 0x6C, 0x6C, 0x6F, 0x20, (char)0xE2, (char)0x82, (char)0xAC, 0x20,
                                 (char)0xF0, (char)0x9F, (char)0x90, (char)0xA4, 0 };
    static const WCHAR expected[] = { 0x68, 0xE9, 0x6C, 0x6C, 0x6F, 0x20, 0x20AC, 0x20, 0xD83D, 0xDC24, 0 };
    static const char invalid[] = { (char)0xC3, 0x28 };
    static const char ansi[] = { (char)0x80, (char)0xE9, (char)0x9F, (char)0x81 };
    static const WCHAR ansiExpected[] = { 0x20AC, 0xE9, 0x178, 0x81 };
    static const char oem[] = { (char)0x80, (char)0xE1, (char)0xDB };
    static const WCHAR oemExpected[] = { 0xC7, 0xDF, 0x2588 };
    WCHAR wide[32];

    check(MultiByteToWideChar(CP_UTF8, 0, utf8, -1, 0, 0) == 11, "MultiByteToWideChar asks for the size, terminator included");
    check(MultiByteToWideChar(CP_UTF8, 0, utf8, -1, wide, 32) == 11 && sameWide(wide, expected, 11), "MultiByteToWideChar from UTF-8");
    check(MultiByteToWideChar(CP_UTF8, 0, utf8, 15, wide, 32) == 10 && sameWide(wide, expected, 10), "MultiByteToWideChar with a length has no terminator");

    check(MultiByteToWideChar(CP_UTF8, 0, invalid, 2, wide, 32) == 2 && wide[0] == 0xFFFD && wide[1] == '(', "invalid UTF-8 becomes U+FFFD");

    SetLastError(0);
    check(MultiByteToWideChar(CP_UTF8, MB_ERR_INVALID_CHARS, invalid, 2, wide, 32) == 0 && GetLastError() == ERROR_NO_UNICODE_TRANSLATION,
          "MB_ERR_INVALID_CHARS rejects invalid UTF-8");

    check(MultiByteToWideChar(1252, 0, ansi, 4, wide, 32) == 4 && sameWide(wide, ansiExpected, 4), "MultiByteToWideChar from 1252");
    check(MultiByteToWideChar(CP_ACP, MB_PRECOMPOSED, ansi, 4, wide, 32) == 4 && sameWide(wide, ansiExpected, 4), "CP_ACP is 1252");
    check(MultiByteToWideChar(CP_OEMCP, 0, oem, 3, wide, 32) == 3 && sameWide(wide, oemExpected, 3), "MultiByteToWideChar from 437");

    SetLastError(0);
    check(MultiByteToWideChar(CP_UTF8, 0, utf8, -1, wide, 5) == 0 && GetLastError() == ERROR_INSUFFICIENT_BUFFER, "MultiByteToWideChar with a small buffer");

    SetLastError(0);
    check(MultiByteToWideChar(CP_UTF8, 0, utf8, 0, wide, 32) == 0 && GetLastError() == ERROR_INVALID_PARAMETER, "MultiByteToWideChar of 0 bytes");

    SetLastError(0);
    check(MultiByteToWideChar(CP_UTF8, MB_PRECOMPOSED, utf8, -1, wide, 32) == 0 && GetLastError() == ERROR_INVALID_FLAGS, "MB_PRECOMPOSED isn't for UTF-8");

    SetLastError(0);
    check(MultiByteToWideChar(932, 0, utf8, -1, wide, 32) == 0 && GetLastError() == ERROR_INVALID_PARAMETER, "MultiByteToWideChar from a missing code page");
}

static void testWideCharToMultiByte(void) {
    static const WCHAR wide[] = { 0x68, 0xE9, 0x20AC, 0xD83D, 0xDC24, 0 };
    static const BYTE utf8[] = { 0x68, 0xC3, 0xA9, 0xE2, 0x82, 0xAC, 0xF0, 0x9F, 0x90, 0xA4, 0 };
    static const WCHAR unpaired[] = { 0xD800, 0x41 };
    static const BYTE replaced[] = { 0xEF, 0xBF, 0xBD, 0x41 };
    static const WCHAR ansiText[] = { 0x20AC, 0xE9, 0x3A9, 0x41 };
    static const BYTE ansiExpected[] = { 0x80, 0xE9, '?', 0x41 };
    static const WCHAR fits[] = { 0x20AC, 0x41 };
    static const WCHAR chick[] = { 0xD83D, 0xDC24 };
    static const WCHAR oemText[] = { 0x2588, 0xC7 };
    static const BYTE oemExpected[] = { 0xDB, 0x80 };
    char bytes[32];
    BOOL usedDefault = 0;

    check(WideCharToMultiByte(CP_UTF8, 0, wide, -1, 0, 0, 0, 0) == 11, "WideCharToMultiByte asks for the size");
    check(WideCharToMultiByte(CP_UTF8, 0, wide, -1, bytes, 32, 0, 0) == 11 && sameBytes(bytes, utf8, 11), "WideCharToMultiByte to UTF-8");
    check(WideCharToMultiByte(CP_UTF8, 0, unpaired, 2, bytes, 32, 0, 0) == 4 && sameBytes(bytes, replaced, 4), "an unpaired surrogate becomes U+FFFD");

    SetLastError(0);
    check(WideCharToMultiByte(CP_UTF8, WC_ERR_INVALID_CHARS, unpaired, 2, bytes, 32, 0, 0) == 0 && GetLastError() == ERROR_NO_UNICODE_TRANSLATION,
          "WC_ERR_INVALID_CHARS rejects an unpaired surrogate");

    SetLastError(0);
    check(WideCharToMultiByte(CP_UTF8, 0, wide, -1, bytes, 32, 0, &usedDefault) == 0 && GetLastError() == ERROR_INVALID_PARAMETER,
          "UTF-8 has no default character");

    usedDefault = 0;
    check(WideCharToMultiByte(1252, 0, ansiText, 4, bytes, 32, 0, &usedDefault) == 4 && sameBytes(bytes, ansiExpected, 4) && usedDefault,
          "WideCharToMultiByte to 1252 uses '?' for what 1252 lacks");

    check(WideCharToMultiByte(1252, 0, ansiText, 4, bytes, 32, "*", &usedDefault) == 4 && bytes[2] == '*', "a custom default character");

    usedDefault = 1;
    check(WideCharToMultiByte(CP_ACP, 0, fits, 2, bytes, 32, 0, &usedDefault) == 2 && (BYTE)bytes[0] == 0x80 && !usedDefault, "no default character needed");

    check(WideCharToMultiByte(1252, 0, chick, 2, bytes, 32, 0, 0) == 1 && bytes[0] == '?', "a surrogate pair is one missing character");
    check(WideCharToMultiByte(CP_OEMCP, 0, oemText, 2, bytes, 32, 0, 0) == 2 && sameBytes(bytes, oemExpected, 2), "WideCharToMultiByte to 437");

    SetLastError(0);
    check(WideCharToMultiByte(CP_UTF8, 0, wide, -1, bytes, 4, 0, 0) == 0 && GetLastError() == ERROR_INSUFFICIENT_BUFFER, "WideCharToMultiByte with a small buffer");
}

static void testLCMapString(void) {
    static const WCHAR accented[] = { 0xE9, 0 };
    WCHAR buffer[16];
    WCHAR inPlace[] = L"MiXeD";

    check(LCMapStringEx(L"en-US", LCMAP_UPPERCASE, L"pullet", -1, buffer, 16, 0, 0, 0) == 7 && wideEqual(buffer, L"PULLET"), "LCMapStringEx to upper case");
    check(LCMapStringEx(0, LCMAP_LOWERCASE, L"Chirp", -1, buffer, 16, 0, 0, 0) == 6 && wideEqual(buffer, L"chirp"), "LCMapStringEx to lower case");
    check(LCMapStringEx(L"", LCMAP_UPPERCASE, accented, -1, buffer, 16, 0, 0, 0) == 2 && buffer[0] == 0xC9, "LCMapStringEx of an accented letter");
    check(LCMapStringEx(L"en-US", LCMAP_UPPERCASE, L"pullet", -1, 0, 0, 0, 0, 0) == 7, "LCMapStringEx asks for the size");
    check(LCMapStringEx(L"en-US", LCMAP_LOWERCASE, inPlace, -1, inPlace, 6, 0, 0, 0) == 6 && wideEqual(inPlace, L"mixed"), "LCMapStringEx in place");

    SetLastError(0);
    check(LCMapStringEx(L"en-US", LCMAP_SORTKEY | LCMAP_UPPERCASE, L"pullet", -1, buffer, 16, 0, 0, 0) == 0 && GetLastError() == ERROR_INVALID_FLAGS, "LCMAP_SORTKEY doesn't go with a mapping");
    check(LCMapStringEx(L"en-US", LCMAP_SORTKEY, L"pullet", -1, 0, 0, 0, 0, 0) > 0, "LCMAP_SORTKEY asks for the size");

    SetLastError(0);
    check(LCMapStringEx(L"xx-XX", LCMAP_UPPERCASE, L"pullet", -1, buffer, 16, 0, 0, 0) == 0 && GetLastError() == ERROR_INVALID_PARAMETER, "LCMapStringEx of an unknown locale");

    SetLastError(0);
    check(LCMapStringEx(L"en-US", LCMAP_UPPERCASE, L"pullet", -1, buffer, 3, 0, 0, 0) == 0 && GetLastError() == ERROR_INSUFFICIENT_BUFFER, "LCMapStringEx with a small buffer");
}

static void testFormatMessage(void) {
    WCHAR buffer[256];
    WCHAR *allocated = 0;
    size_t arguments[2];

    check(FormatMessageW(FORMAT_MESSAGE_FROM_SYSTEM | FORMAT_MESSAGE_IGNORE_INSERTS, 0, 2, 0, buffer, 256, 0) == 44 &&
              wideEqual(buffer, L"The system cannot find the file specified.\r\n"),
          "FormatMessageW of a system message");

    check(FormatMessageW(FORMAT_MESSAGE_FROM_SYSTEM | FORMAT_MESSAGE_IGNORE_INSERTS | FORMAT_MESSAGE_MAX_WIDTH_MASK, 0, 2, 0x409, buffer, 256, 0) == 43 &&
              wideEqual(buffer, L"The system cannot find the file specified. "),
          "FORMAT_MESSAGE_MAX_WIDTH_MASK turns line breaks into spaces");

    check(FormatMessageW(FORMAT_MESSAGE_FROM_SYSTEM | FORMAT_MESSAGE_IGNORE_INSERTS, 0, 193, 0, buffer, 256, 0) == 38 &&
              wideEqual(buffer, L"%1 is not a valid Win32 application.\r\n"),
          "FORMAT_MESSAGE_IGNORE_INSERTS keeps %1");

    check(FormatMessageW(FORMAT_MESSAGE_FROM_SYSTEM | FORMAT_MESSAGE_IGNORE_INSERTS | FORMAT_MESSAGE_ALLOCATE_BUFFER, 0, 5, 0, (WCHAR *)&allocated, 0, 0) == 19 &&
              allocated != 0 && wideEqual(allocated, L"Access is denied.\r\n"),
          "FORMAT_MESSAGE_ALLOCATE_BUFFER");
    check(allocated == 0 || LocalFree(allocated) == 0, "LocalFree of FormatMessage's buffer");

    arguments[0] = (size_t)L"Pullet";
    arguments[1] = 3;
    check(FormatMessageW(FORMAT_MESSAGE_FROM_STRING | FORMAT_MESSAGE_ARGUMENT_ARRAY, L"%1 has %2!d! chicks%n", 0, 0, buffer, 256, arguments) == 21 &&
              wideEqual(buffer, L"Pullet has 3 chicks\r\n"),
          "inserts from an argument array");

    check(formatWithVaList(L"%2!u! eggs from %1, 100%% fresh", buffer, 256, L"the coop", 12) == 33 && wideEqual(buffer, L"12 eggs from the coop, 100% fresh"),
          "inserts from a va_list");

    check(FormatMessageW(FORMAT_MESSAGE_FROM_STRING, L"no line break%0 after this", 0, 0, buffer, 256, 0) == 13 && wideEqual(buffer, L"no line break"), "%0 ends the message");

    SetLastError(0);
    check(FormatMessageW(FORMAT_MESSAGE_FROM_SYSTEM, 0, 0x12345, 0, buffer, 256, 0) == 0 && GetLastError() == ERROR_MR_MID_NOT_FOUND, "an unknown system message");

    SetLastError(0);
    check(FormatMessageW(FORMAT_MESSAGE_FROM_SYSTEM | FORMAT_MESSAGE_IGNORE_INSERTS, 0, 2, 0x411, buffer, 256, 0) == 0 && GetLastError() == ERROR_RESOURCE_LANG_NOT_FOUND,
          "system messages are in English");

    SetLastError(0);
    check(FormatMessageW(FORMAT_MESSAGE_FROM_SYSTEM | FORMAT_MESSAGE_IGNORE_INSERTS, 0, 2, 0, buffer, 10, 0) == 0 && GetLastError() == ERROR_INSUFFICIENT_BUFFER,
          "FormatMessageW with a small buffer");
}

static void testLocalMemory(void) {
    BYTE *block = (BYTE *)LocalAlloc(LMEM_ZEROINIT, 64);
    int zeroed = block != 0;

    for (int i = 0; block != 0 && i < 64; i++)
        zeroed &= block[i] == 0;

    check(zeroed, "LocalAlloc with LMEM_ZEROINIT");
    check(LocalFree(block) == 0, "LocalFree");
    check(LocalFree(0) == 0, "LocalFree of NULL");

    SetLastError(0);
    check(LocalFree((void *)0x5678) == (void *)0x5678 && GetLastError() == ERROR_INVALID_HANDLE, "LocalFree of a bad block");

    SetLastError(0);
    check(LocalAlloc(LMEM_MOVEABLE, 64) == 0 && GetLastError() == ERROR_INVALID_PARAMETER, "LMEM_MOVEABLE isn't supported");
}

void mainCRTStartup(void) {
    out = GetStdHandle(STD_OUTPUT_HANDLE);

    testCodePages();
    testMultiByteToWideChar();
    testWideCharToMultiByte();
    testLCMapString();
    testFormatMessage();
    testLocalMemory();

    if (failures == 0)
        print("All string checks passed.\r\n");

    ExitProcess(failures);
}
