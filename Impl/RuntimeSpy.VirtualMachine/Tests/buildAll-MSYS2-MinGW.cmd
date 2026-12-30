@ECHO OFF

SET "NativeBuildDestination=..\..\RuntimeSpy.VirtualMachine.TestApp\bin\Debug\net10.0\"

IF NOT DEFINED _Silent (
    ECHO Compiled binaries will live in:
    ECHO %NativeBuildDestination%
    ECHO.
    ECHO Compiling 64-Bit Binaries
)

REM DLLs first: DllHost links against TestDll, ThreadControl against ThreadDll. The 64-bit DLLs have the same names
REM as the 32-bit ones, so they go into the x64 folder.
IF NOT EXIST "%NativeBuildDestination%x64\" MKDIR "%NativeBuildDestination%x64"
C:\msys64\ucrt64\bin\gcc.exe -shared RelocDll.c -o "%NativeBuildDestination%x64\RelocDll.dll" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,DllMain -Wl,--image-base,0x10000000
C:\msys64\ucrt64\bin\gcc.exe -shared TestDll.c -o "%NativeBuildDestination%x64\TestDll.dll" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,DllMain -Wl,--image-base,0x10000000
C:\msys64\ucrt64\bin\gcc.exe -shared TlsDll.c -o "%NativeBuildDestination%x64\TlsDll.dll" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,DllMain
C:\msys64\ucrt64\bin\gcc.exe -shared ThreadDll.c -o "%NativeBuildDestination%x64\ThreadDll.dll" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,DllMain

C:\msys64\ucrt64\bin\gcc.exe AccessViolation.c -o "%NativeBuildDestination%AccessViolation64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe AsyncCallbacks.c -o "%NativeBuildDestination%AsyncCallbacks64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe Child.c -o "%NativeBuildDestination%Child64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe Clock.c -o "%NativeBuildDestination%Clock64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe ConsoleInput.c -o "%NativeBuildDestination%ConsoleInput64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe Contexts.c -o "%NativeBuildDestination%Contexts64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe CrtMath.c -o "%NativeBuildDestination%CrtMath64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe DebugBreak.c -o "%NativeBuildDestination%DebugBreak64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe DllHost.c "%NativeBuildDestination%x64\TestDll.dll" -o "%NativeBuildDestination%DllHost64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe Exceptions.c -o "%NativeBuildDestination%Exceptions64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe FailFast.c -o "%NativeBuildDestination%FailFast64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe FileIO.c -o "%NativeBuildDestination%FileIO64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
REM FunctionTables.c is 64-bit only: function tables don't exist on 32-bit Windows.
C:\msys64\ucrt64\bin\gcc.exe FunctionTables.c -o "%NativeBuildDestination%FunctionTables64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe Heap.c -o "%NativeBuildDestination%Heap64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe HelloWorld.c -o "%NativeBuildDestination%HelloWorld64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe HostPipes.c -o "%NativeBuildDestination%HostPipes64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe Locks.c -o "%NativeBuildDestination%Locks64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe Mapping.c -o "%NativeBuildDestination%Mapping64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe Misc.c -o "%NativeBuildDestination%Misc64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe PathsAndHandles.c -o "%NativeBuildDestination%PathsAndHandles64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe Pipes.c -o "%NativeBuildDestination%Pipes64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe Processes.c -o "%NativeBuildDestination%Processes64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe StackGrowth.c -o "%NativeBuildDestination%StackGrowth64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe StackOverflow.c -o "%NativeBuildDestination%StackOverflow64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe Strings.c -o "%NativeBuildDestination%Strings64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe Synchronization.c -o "%NativeBuildDestination%Synchronization64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe SystemQueries.c -o "%NativeBuildDestination%SystemQueries64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe ThreadControl.c "%NativeBuildDestination%x64\ThreadDll.dll" -o "%NativeBuildDestination%ThreadControl64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe ThreadLocal.c -o "%NativeBuildDestination%ThreadLocal64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe Threads.c -o "%NativeBuildDestination%Threads64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
REM Unwind.c is 64-bit only: table-based unwinding doesn't exist on 32-bit Windows.
C:\msys64\ucrt64\bin\gcc.exe Unwind.c -o "%NativeBuildDestination%Unwind64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe VirtualMemory.c -o "%NativeBuildDestination%VirtualMemory64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console
C:\msys64\ucrt64\bin\gcc.exe Waits.c -o "%NativeBuildDestination%Waits64.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console

IF NOT DEFINED _Silent (
    ECHO Compiling 32-Bit Binaries
)

IF NOT DEFINED MINGW_PATH (
    SET "MINGW_PATH=%LOCALAPPDATA%\Programs\MinGW\bin"
)

IF NOT DEFINED _Silent (
    ECHO MinGW binaries are assumed to be here:
    ECHO %MINGW_PATH%
    ECHO.

    IF NOT EXIST "%MINGW_PATH%" (
        ECHO Sorry, the MinGW folder doesn't exist.
        ECHO.
        ECHO   1. If you have MinGW installed: Set MINGW_PATH to
        ECHO      the location of the MinGW folder that contains
        ECHO      binaries like gcc.
        ECHO      This doesn't have to be an environment variable.
        ECHO      You can just run SET MINGW_PATH=pathToMinGW in
        ECHO      your terminal.
        ECHO.
        ECHO   2. If you don't have MinGW installed: Consider
        ECHO      installing MinGW, then repeat the first step.
        ECHO.
        EXIT /B 1
    )
)

REM 32-bit builds: MinGW's own DLLs must win over MSYS2's 64-bit ones.
SET "PATH=%MINGW_PATH%;%PATH%"

REM DLLs first: DllHost links against TestDll, ThreadControl against ThreadDll.
"%MINGW_PATH%\gcc.exe" -shared RelocDll.c -o "%NativeBuildDestination%RelocDll.dll" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_DllMain@12 -Wl,--image-base,0x10000000
"%MINGW_PATH%\gcc.exe" -shared TestDll.c -o "%NativeBuildDestination%TestDll.dll" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_DllMain@12 -Wl,--image-base,0x10000000
"%MINGW_PATH%\gcc.exe" -shared TlsDll.c -o "%NativeBuildDestination%TlsDll.dll" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_DllMain@12
"%MINGW_PATH%\gcc.exe" -shared ThreadDll.c -o "%NativeBuildDestination%ThreadDll.dll" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_DllMain@12

"%MINGW_PATH%\gcc.exe" AccessViolation.c -o "%NativeBuildDestination%AccessViolation.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" AsyncCallbacks.c -o "%NativeBuildDestination%AsyncCallbacks.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" Child.c -o "%NativeBuildDestination%Child.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" Clock.c -o "%NativeBuildDestination%Clock.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" ConsoleInput.c -o "%NativeBuildDestination%ConsoleInput.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" Contexts.c -o "%NativeBuildDestination%Contexts.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" CrtMath.c -o "%NativeBuildDestination%CrtMath.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" DebugBreak.c -o "%NativeBuildDestination%DebugBreak.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" DllHost.c "%NativeBuildDestination%TestDll.dll" -o "%NativeBuildDestination%DllHost.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" Exceptions.c -o "%NativeBuildDestination%Exceptions.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" FailFast.c -o "%NativeBuildDestination%FailFast.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" FileIO.c -o "%NativeBuildDestination%FileIO.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" Heap.c -o "%NativeBuildDestination%Heap.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" HelloWorld.c -o "%NativeBuildDestination%HelloWorld.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" HostPipes.c -o "%NativeBuildDestination%HostPipes.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" Locks.c -o "%NativeBuildDestination%Locks.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" Mapping.c -o "%NativeBuildDestination%Mapping.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" Misc.c -o "%NativeBuildDestination%Misc.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" PathsAndHandles.c -o "%NativeBuildDestination%PathsAndHandles.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" Pipes.c -o "%NativeBuildDestination%Pipes.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" Processes.c -o "%NativeBuildDestination%Processes.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" StackGrowth.c -o "%NativeBuildDestination%StackGrowth.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" StackOverflow.c -o "%NativeBuildDestination%StackOverflow.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" Strings.c -o "%NativeBuildDestination%Strings.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" Synchronization.c -o "%NativeBuildDestination%Synchronization.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" SystemQueries.c -o "%NativeBuildDestination%SystemQueries.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" ThreadControl.c "%NativeBuildDestination%ThreadDll.dll" -o "%NativeBuildDestination%ThreadControl.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" ThreadLocal.c -o "%NativeBuildDestination%ThreadLocal.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" Threads.c -o "%NativeBuildDestination%Threads.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" VirtualMemory.c -o "%NativeBuildDestination%VirtualMemory.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
"%MINGW_PATH%\gcc.exe" Waits.c -o "%NativeBuildDestination%Waits.exe" -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
