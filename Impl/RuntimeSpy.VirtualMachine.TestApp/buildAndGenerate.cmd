@ECHO OFF
pushd ..\RuntimeSpy.VirtualMachine\ABI
call gen-vs26.cmd
popd

pushd ..\RuntimeSpy.VirtualMachine\Tests
call buildAll-MSYS2-MinGW.cmd
popd

pushd ..\RuntimeSpy.VirtualMachine\X86
python gen.py
popd

dotnet build

if %ERRORLEVEL% NEQ 0 (
    pause
)
