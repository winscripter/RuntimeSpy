@ECHO OFF

SET "MINGW_PATH=%LOCALAPPDATA%\Programs\MinGW\bin"

call C:\msys64\ucrt64\bin\gcc.exe vminit.c -o vminit64.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,mainCRTStartup -Wl,--subsystem,console

SET "PATH=%MINGW_PATH%;%PATH%"
call "%MINGW_PATH%\gcc.exe" -m32 vminit.c -o vminit32.exe -nostdlib -ffreestanding -fno-builtin -lkernel32 -Wl,-e,_mainCRTStartup -Wl,--subsystem,console
