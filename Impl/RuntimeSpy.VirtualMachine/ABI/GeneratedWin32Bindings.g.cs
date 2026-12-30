// Copyright (C) 2023-2026, RuntimeSpy
//
//  This file is part of RuntimeSpy.
//
//  RuntimeSpy is free software: you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation, either version 3 of the License, or
//  (at your option) any later version.
//
//  RuntimeSpy is distributed in the hope that it will be useful,
//  but WITHOUT ANY WARRANTY, without even the implied warranty of
//  MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
//  GNU General Public License for more details.
//
//  You should have received a copy of the GNU General Public License
//  along with RuntimeSpy. If not, see <https://www.gnu.org/licenses/>.
//

using RuntimeSpy.Contracts.VirtualMachine;
using RuntimeSpy.VirtualMachine.API.Windows;
using RuntimeSpy.VirtualMachine.Memory;

namespace RuntimeSpy.VirtualMachine.ABI {
    internal static class GeneratedWin32Bindings {
        public static void Invoke_DebugBreak(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            host.DebugBreak();
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_ExitProcess(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            host.ExitProcess(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetStdHandle(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong result = host.GetStdHandle(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_WriteFile(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            bool result = host.WriteFile(arg0, arg1, arg2, arg3, arg4);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 24);
        }

        public static void Invoke_ReadFile(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            bool result = host.ReadFile(arg0, arg1, arg2, arg3, arg4);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 24);
        }

        public static void Invoke_CreateFileW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            uint arg4 = unchecked((uint)raw4);
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            uint arg5 = unchecked((uint)raw5);
            ulong raw6 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 28));
            ulong arg6 = raw6;
            ulong result = host.CreateFileW(arg0, arg1, arg2, arg3, arg4, arg5, arg6);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 32);
        }

        public static void Invoke_CreateFileA(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            uint arg4 = unchecked((uint)raw4);
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            uint arg5 = unchecked((uint)raw5);
            ulong raw6 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 28));
            ulong arg6 = raw6;
            ulong result = host.CreateFileA(arg0, arg1, arg2, arg3, arg4, arg5, arg6);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 32);
        }

        public static void Invoke_CloseHandle(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.CloseHandle(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetFileSize(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            uint result = host.GetFileSize(arg0, arg1);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_SetFilePointer(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            int arg1 = unchecked((int)(uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg3 = unchecked((uint)raw3);
            uint result = host.SetFilePointer(arg0, arg1, arg2, arg3);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_FlushFileBuffers(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.FlushFileBuffers(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_DeleteFileW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.DeleteFileW(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_DeleteFileA(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.DeleteFileA(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetFullPathNameW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            uint result = host.GetFullPathNameW(arg0, arg1, arg2, arg3);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_DuplicateHandle(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            uint arg4 = unchecked((uint)raw4);
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            bool arg5 = unchecked((uint)raw5) != 0;
            ulong raw6 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 28));
            uint arg6 = unchecked((uint)raw6);
            bool result = host.DuplicateHandle(arg0, arg1, arg2, arg3, arg4, arg5, arg6);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 32);
        }

        public static void Invoke_GetCurrentProcess(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong result = host.GetCurrentProcess();
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_VirtualAlloc(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg3 = unchecked((uint)raw3);
            ulong result = host.VirtualAlloc(arg0, arg1, arg2, arg3);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_VirtualFree(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            bool result = host.VirtualFree(arg0, arg1, arg2);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_VirtualProtect(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            bool result = host.VirtualProtect(arg0, arg1, arg2, arg3);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_VirtualQuery(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong result = host.VirtualQuery(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_GetSystemInfo(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.GetSystemInfo(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_AddVectoredExceptionHandler(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong result = host.AddVectoredExceptionHandler(arg0, arg1);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_RemoveVectoredExceptionHandler(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            uint result = host.RemoveVectoredExceptionHandler(arg0);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_RaiseException(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            host.RaiseException(arg0, arg1, arg2, arg3);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_SetUnhandledExceptionFilter(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong result = host.SetUnhandledExceptionFilter(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_RtlCaptureContext(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.RtlCaptureContext(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_RtlPcToFileHeader(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong result = host.RtlPcToFileHeader(arg0, arg1);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_RtlLookupFunctionEntry(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg2 = raw2;
            ulong result = host.RtlLookupFunctionEntry(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_RtlVirtualUnwind(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 16));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 28));
            ulong arg4 = raw4;
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 32));
            ulong arg5 = raw5;
            ulong raw6 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 36));
            ulong arg6 = raw6;
            ulong raw7 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 40));
            ulong arg7 = raw7;
            ulong result = host.RtlVirtualUnwind(arg0, arg1, arg2, arg3, arg4, arg5, arg6, arg7);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 44);
        }

        public static void Invoke_RtlUnwind(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            host.RtlUnwind(arg0, arg1, arg2, arg3);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_RtlUnwindEx(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            ulong arg5 = raw5;
            host.RtlUnwindEx(arg0, arg1, arg2, arg3, arg4, arg5);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 28);
        }

        public static void Invoke_GetProcessHeap(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong result = host.GetProcessHeap();
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_HeapCreate(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong result = host.HeapCreate(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_HeapDestroy(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.HeapDestroy(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_HeapAlloc(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong result = host.HeapAlloc(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_HeapFree(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            bool result = host.HeapFree(arg0, arg1, arg2);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_HeapReAlloc(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong result = host.HeapReAlloc(arg0, arg1, arg2, arg3);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_HeapSize(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong result = host.HeapSize(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_GetLastError(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            uint result = host.GetLastError();
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_SetLastError(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            host.SetLastError(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_LoadLibraryW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong result = host.LoadLibraryW(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_LoadLibraryA(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong result = host.LoadLibraryA(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_LoadLibraryExW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong result = host.LoadLibraryExW(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_LoadLibraryExA(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong result = host.LoadLibraryExA(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_FreeLibrary(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.FreeLibrary(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetProcAddress(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong result = host.GetProcAddress(arg0, arg1);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_GetModuleHandleW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong result = host.GetModuleHandleW(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetModuleHandleExW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            bool result = host.GetModuleHandleExW(arg0, arg1, arg2);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_GetModuleFileNameW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            uint result = host.GetModuleFileNameW(arg0, arg1, arg2);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_DisableThreadLibraryCalls(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.DisableThreadLibraryCalls(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetEnvironmentVariableW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            uint result = host.GetEnvironmentVariableW(arg0, arg1, arg2);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_SetEnvironmentVariableW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.SetEnvironmentVariableW(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_GetEnvironmentStringsW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong result = host.GetEnvironmentStringsW();
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_FreeEnvironmentStringsW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.FreeEnvironmentStringsW(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetCommandLineW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong result = host.GetCommandLineW();
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_TlsAlloc(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            uint result = host.TlsAlloc();
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_TlsFree(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            bool result = host.TlsFree(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_TlsGetValue(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong result = host.TlsGetValue(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_TlsSetValue(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.TlsSetValue(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_FlsAlloc(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            uint result = host.FlsAlloc(arg0);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_FlsFree(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            bool result = host.FlsFree(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_FlsGetValue(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong result = host.FlsGetValue(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_FlsSetValue(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.FlsSetValue(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_GetCurrentThreadId(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            uint result = host.GetCurrentThreadId();
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_GetCurrentThread(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong result = host.GetCurrentThread();
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_GetCurrentProcessId(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            uint result = host.GetCurrentProcessId();
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_InitializeCriticalSection(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.InitializeCriticalSection(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_InitializeCriticalSectionAndSpinCount(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            bool result = host.InitializeCriticalSectionAndSpinCount(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_InitializeCriticalSectionEx(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            bool result = host.InitializeCriticalSectionEx(arg0, arg1, arg2);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_DeleteCriticalSection(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.DeleteCriticalSection(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_EnterCriticalSection(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.EnterCriticalSection(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_TryEnterCriticalSection(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.TryEnterCriticalSection(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_LeaveCriticalSection(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.LeaveCriticalSection(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_SetCriticalSectionSpinCount(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            uint result = host.SetCriticalSectionSpinCount(arg0, arg1);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_InitializeSRWLock(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.InitializeSRWLock(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_AcquireSRWLockExclusive(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.AcquireSRWLockExclusive(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_TryAcquireSRWLockExclusive(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.TryAcquireSRWLockExclusive(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_AcquireSRWLockShared(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.AcquireSRWLockShared(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_TryAcquireSRWLockShared(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.TryAcquireSRWLockShared(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_ReleaseSRWLockExclusive(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.ReleaseSRWLockExclusive(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_ReleaseSRWLockShared(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.ReleaseSRWLockShared(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_InitializeConditionVariable(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.InitializeConditionVariable(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_WakeConditionVariable(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.WakeConditionVariable(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_WakeAllConditionVariable(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.WakeAllConditionVariable(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_SleepConditionVariableSRW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg3 = unchecked((uint)raw3);
            bool result = host.SleepConditionVariableSRW(arg0, arg1, arg2, arg3);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_SleepConditionVariableCS(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            bool result = host.SleepConditionVariableCS(arg0, arg1, arg2);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_CreateEventW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            bool arg1 = unchecked((uint)raw1) != 0;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            bool arg2 = unchecked((uint)raw2) != 0;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong result = host.CreateEventW(arg0, arg1, arg2, arg3);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_OpenEventW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            bool arg1 = unchecked((uint)raw1) != 0;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong result = host.OpenEventW(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_SetEvent(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.SetEvent(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_ResetEvent(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.ResetEvent(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_CreateSemaphoreW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            int arg1 = unchecked((int)(uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            int arg2 = unchecked((int)(uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong result = host.CreateSemaphoreW(arg0, arg1, arg2, arg3);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_CreateSemaphoreExW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            int arg1 = unchecked((int)(uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            int arg2 = unchecked((int)(uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            uint arg4 = unchecked((uint)raw4);
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            uint arg5 = unchecked((uint)raw5);
            ulong result = host.CreateSemaphoreExW(arg0, arg1, arg2, arg3, arg4, arg5);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 28);
        }

        public static void Invoke_OpenSemaphoreW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            bool arg1 = unchecked((uint)raw1) != 0;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong result = host.OpenSemaphoreW(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_ReleaseSemaphore(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            int arg1 = unchecked((int)(uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            bool result = host.ReleaseSemaphore(arg0, arg1, arg2);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_WaitForSingleObject(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            uint result = host.WaitForSingleObject(arg0, arg1);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_WaitForSingleObjectEx(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            bool arg2 = unchecked((uint)raw2) != 0;
            uint result = host.WaitForSingleObjectEx(arg0, arg1, arg2);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_WaitForMultipleObjects(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            bool arg2 = unchecked((uint)raw2) != 0;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg3 = unchecked((uint)raw3);
            uint result = host.WaitForMultipleObjects(arg0, arg1, arg2, arg3);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_WaitForMultipleObjectsEx(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            bool arg2 = unchecked((uint)raw2) != 0;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg3 = unchecked((uint)raw3);
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            bool arg4 = unchecked((uint)raw4) != 0;
            uint result = host.WaitForMultipleObjectsEx(arg0, arg1, arg2, arg3, arg4);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 24);
        }

        public static void Invoke_SignalObjectAndWait(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            bool arg3 = unchecked((uint)raw3) != 0;
            uint result = host.SignalObjectAndWait(arg0, arg1, arg2, arg3);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_Sleep(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            host.Sleep(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_SleepEx(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            bool arg1 = unchecked((uint)raw1) != 0;
            uint result = host.SleepEx(arg0, arg1);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_SwitchToThread(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            bool result = host.SwitchToThread();
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_GetSystemTimeAsFileTime(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.GetSystemTimeAsFileTime(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetSystemTimePreciseAsFileTime(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.GetSystemTimePreciseAsFileTime(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetSystemTime(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.GetSystemTime(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetLocalTime(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.GetLocalTime(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetTickCount(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            uint result = host.GetTickCount();
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_GetTickCount64(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong result = host.GetTickCount64();
            registers.Eax = unchecked((uint)result);
            registers.Edx = unchecked((uint)((ulong)result >> 32));
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_QueryPerformanceCounter(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.QueryPerformanceCounter(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_QueryPerformanceFrequency(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.QueryPerformanceFrequency(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_QueryThreadCycleTime(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.QueryThreadCycleTime(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_IsProcessorFeaturePresent(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            bool result = host.IsProcessorFeaturePresent(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetCurrentProcessorNumber(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            uint result = host.GetCurrentProcessorNumber();
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_GetCurrentProcessorNumberEx(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.GetCurrentProcessorNumberEx(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetActiveProcessorGroupCount(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ushort result = host.GetActiveProcessorGroupCount();
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_GetNumaProcessorNodeEx(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.GetNumaProcessorNodeEx(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_GetThreadIdealProcessorEx(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.GetThreadIdealProcessorEx(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_SetThreadIdealProcessorEx(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            bool result = host.SetThreadIdealProcessorEx(arg0, arg1, arg2);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_IsDebuggerPresent(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            bool result = host.IsDebuggerPresent();
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_GetLogicalProcessorInformation(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.GetLogicalProcessorInformation(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_GetLogicalProcessorInformationEx(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            bool result = host.GetLogicalProcessorInformationEx(arg0, arg1, arg2);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_GetProcessAffinityMask(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            bool result = host.GetProcessAffinityMask(arg0, arg1, arg2);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_SetThreadAffinityMask(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong result = host.SetThreadAffinityMask(arg0, arg1);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_GetProcessGroupAffinity(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            bool result = host.GetProcessGroupAffinity(arg0, arg1, arg2);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_GetThreadGroupAffinity(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.GetThreadGroupAffinity(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_SetThreadGroupAffinity(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            bool result = host.SetThreadGroupAffinity(arg0, arg1, arg2);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_GlobalMemoryStatusEx(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.GlobalMemoryStatusEx(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetLargePageMinimum(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong result = host.GetLargePageMinimum();
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_VerSetConditionMask(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            byte arg2 = unchecked((byte)raw2);
            ulong result = host.VerSetConditionMask(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)result);
            registers.Edx = unchecked((uint)((ulong)result >> 32));
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_VerifyVersionInfoW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            bool result = host.VerifyVersionInfoW(arg0, arg1, arg2);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_GetUserDefaultLocaleName(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            int arg1 = unchecked((int)(uint)raw1);
            int result = host.GetUserDefaultLocaleName(arg0, arg1);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_GetLocaleInfoEx(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            int arg3 = unchecked((int)(uint)raw3);
            int result = host.GetLocaleInfoEx(arg0, arg1, arg2, arg3);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_GetACP(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            uint result = host.GetACP();
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_GetOEMCP(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            uint result = host.GetOEMCP();
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_GetConsoleCP(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            uint result = host.GetConsoleCP();
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_GetConsoleOutputCP(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            uint result = host.GetConsoleOutputCP();
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_IsValidCodePage(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            bool result = host.IsValidCodePage(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetCPInfo(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.GetCPInfo(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_GetUserDefaultLCID(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            uint result = host.GetUserDefaultLCID();
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_GetSystemDefaultLCID(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            uint result = host.GetSystemDefaultLCID();
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_MultiByteToWideChar(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            int arg3 = unchecked((int)(uint)raw3);
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            int arg5 = unchecked((int)(uint)raw5);
            int result = host.MultiByteToWideChar(arg0, arg1, arg2, arg3, arg4, arg5);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 28);
        }

        public static void Invoke_WideCharToMultiByte(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            int arg3 = unchecked((int)(uint)raw3);
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            int arg5 = unchecked((int)(uint)raw5);
            ulong raw6 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 28));
            ulong arg6 = raw6;
            ulong raw7 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 32));
            ulong arg7 = raw7;
            int result = host.WideCharToMultiByte(arg0, arg1, arg2, arg3, arg4, arg5, arg6, arg7);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 36);
        }

        public static void Invoke_LCMapStringEx(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            int arg3 = unchecked((int)(uint)raw3);
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            int arg5 = unchecked((int)(uint)raw5);
            ulong raw6 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 28));
            ulong arg6 = raw6;
            ulong raw7 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 32));
            ulong arg7 = raw7;
            ulong raw8 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 36));
            ulong arg8 = raw8;
            int result = host.LCMapStringEx(arg0, arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 40);
        }

        public static void Invoke_FormatMessageW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg3 = unchecked((uint)raw3);
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            uint arg5 = unchecked((uint)raw5);
            ulong raw6 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 28));
            ulong arg6 = raw6;
            uint result = host.FormatMessageW(arg0, arg1, arg2, arg3, arg4, arg5, arg6);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 32);
        }

        public static void Invoke_LocalAlloc(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong result = host.LocalAlloc(arg0, arg1);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_LocalFree(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong result = host.LocalFree(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_TerminateProcess(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            bool result = host.TerminateProcess(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_GetExitCodeProcess(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.GetExitCodeProcess(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_IsProcessInJob(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            bool result = host.IsProcessInJob(arg0, arg1, arg2);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_SetErrorMode(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            uint result = host.SetErrorMode(arg0);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetErrorMode(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            uint result = host.GetErrorMode();
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_FlushInstructionCache(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            bool result = host.FlushInstructionCache(arg0, arg1, arg2);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_FlushProcessWriteBuffers(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            host.FlushProcessWriteBuffers();
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_EncodePointer(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong result = host.EncodePointer(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_DecodePointer(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong result = host.DecodePointer(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_WerRegisterRuntimeExceptionModule(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            uint result = host.WerRegisterRuntimeExceptionModule(arg0, arg1);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_WerUnregisterRuntimeExceptionModule(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            uint result = host.WerUnregisterRuntimeExceptionModule(arg0, arg1);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_SetConsoleCtrlHandler(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            bool arg1 = unchecked((uint)raw1) != 0;
            bool result = host.SetConsoleCtrlHandler(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_RaiseFailFastException(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            host.RaiseFailFastException(arg0, arg1, arg2);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_SetThreadErrorMode(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.SetThreadErrorMode(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_GetThreadErrorMode(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            uint result = host.GetThreadErrorMode();
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_OutputDebugStringW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.OutputDebugStringW(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_OutputDebugStringA(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.OutputDebugStringA(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_InitializeSListHead(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.InitializeSListHead(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_InterlockedPushEntrySList(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong result = host.InterlockedPushEntrySList(arg0, arg1);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_InterlockedPopEntrySList(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong result = host.InterlockedPopEntrySList(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_InterlockedFlushSList(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong result = host.InterlockedFlushSList(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_QueryDepthSList(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ushort result = host.QueryDepthSList(arg0);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_VirtualLock(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.VirtualLock(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_VirtualUnlock(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.VirtualUnlock(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_VirtualAllocExNuma(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg3 = unchecked((uint)raw3);
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            uint arg4 = unchecked((uint)raw4);
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            uint arg5 = unchecked((uint)raw5);
            ulong result = host.VirtualAllocExNuma(arg0, arg1, arg2, arg3, arg4, arg5);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 28);
        }

        public static void Invoke_GetNumaHighestNodeNumber(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.GetNumaHighestNodeNumber(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_K32GetProcessMemoryInfo(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            bool result = host.K32GetProcessMemoryInfo(arg0, arg1, arg2);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_GetThreadPriority(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            int result = host.GetThreadPriority(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_SetThreadPriority(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            int arg1 = unchecked((int)(uint)raw1);
            bool result = host.SetThreadPriority(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_SetThreadStackGuarantee(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.SetThreadStackGuarantee(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetEnabledXStateFeatures(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong result = host.GetEnabledXStateFeatures();
            registers.Eax = unchecked((uint)result);
            registers.Edx = unchecked((uint)((ulong)result >> 32));
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_UnhandledExceptionFilter(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            int result = host.UnhandledExceptionFilter(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_QueryInformationJobObject(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg3 = unchecked((uint)raw3);
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            bool result = host.QueryInformationJobObject(arg0, arg1, arg2, arg3, arg4);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 24);
        }

        public static void Invoke_CreateFileMappingW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg3 = unchecked((uint)raw3);
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            uint arg4 = unchecked((uint)raw4);
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            ulong arg5 = raw5;
            ulong result = host.CreateFileMappingW(arg0, arg1, arg2, arg3, arg4, arg5);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 28);
        }

        public static void Invoke_CreateFileMappingA(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg3 = unchecked((uint)raw3);
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            uint arg4 = unchecked((uint)raw4);
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            ulong arg5 = raw5;
            ulong result = host.CreateFileMappingA(arg0, arg1, arg2, arg3, arg4, arg5);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 28);
        }

        public static void Invoke_OpenFileMappingW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            bool arg1 = unchecked((uint)raw1) != 0;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong result = host.OpenFileMappingW(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_MapViewOfFile(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg3 = unchecked((uint)raw3);
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            ulong result = host.MapViewOfFile(arg0, arg1, arg2, arg3, arg4);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 24);
        }

        public static void Invoke_MapViewOfFileEx(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg3 = unchecked((uint)raw3);
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            ulong arg5 = raw5;
            ulong result = host.MapViewOfFileEx(arg0, arg1, arg2, arg3, arg4, arg5);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 28);
        }

        public static void Invoke_UnmapViewOfFile(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.UnmapViewOfFile(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_FlushViewOfFile(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.FlushViewOfFile(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_CreateMemoryResourceNotification(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong result = host.CreateMemoryResourceNotification(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_QueryMemoryResourceNotification(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.QueryMemoryResourceNotification(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_GetThreadContext(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.GetThreadContext(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_SetThreadContext(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.SetThreadContext(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_InitializeContext(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            bool result = host.InitializeContext(arg0, arg1, arg2, arg3);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_CopyContext(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            bool result = host.CopyContext(arg0, arg1, arg2);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_LocateXStateFeature(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong result = host.LocateXStateFeature(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_GetXStateFeaturesMask(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.GetXStateFeaturesMask(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_SetXStateFeaturesMask(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.SetXStateFeaturesMask(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_RtlRestoreContext(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            host.RtlRestoreContext(arg0, arg1);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_RtlAddFunctionTable(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            bool result = host.RtlAddFunctionTable(arg0, arg1, arg2);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_RtlInstallFunctionTableCallback(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 12));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 28));
            ulong arg4 = raw4;
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 32));
            ulong arg5 = raw5;
            bool result = host.RtlInstallFunctionTableCallback(arg0, arg1, arg2, arg3, arg4, arg5);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 36);
        }

        public static void Invoke_RtlDeleteFunctionTable(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.RtlDeleteFunctionTable(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_CreateThread(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            uint arg4 = unchecked((uint)raw4);
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            ulong arg5 = raw5;
            ulong result = host.CreateThread(arg0, arg1, arg2, arg3, arg4, arg5);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 28);
        }

        public static void Invoke_ExitThread(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            host.ExitThread(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetExitCodeThread(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.GetExitCodeThread(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_GetThreadId(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            uint result = host.GetThreadId(arg0);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_OpenThread(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            bool arg1 = unchecked((uint)raw1) != 0;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong result = host.OpenThread(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_SuspendThread(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            uint result = host.SuspendThread(arg0);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_ResumeThread(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            uint result = host.ResumeThread(arg0);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_CreateMutexW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            bool arg1 = unchecked((uint)raw1) != 0;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong result = host.CreateMutexW(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_CreateMutexA(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            bool arg1 = unchecked((uint)raw1) != 0;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong result = host.CreateMutexA(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_CreateMutexExW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg3 = unchecked((uint)raw3);
            ulong result = host.CreateMutexExW(arg0, arg1, arg2, arg3);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_OpenMutexW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            bool arg1 = unchecked((uint)raw1) != 0;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong result = host.OpenMutexW(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_ReleaseMutex(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.ReleaseMutex(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_QueueUserAPC(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            uint result = host.QueueUserAPC(arg0, arg1, arg2);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_CreateThreadpoolTimer(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong result = host.CreateThreadpoolTimer(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_SetThreadpoolTimer(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg3 = unchecked((uint)raw3);
            host.SetThreadpoolTimer(arg0, arg1, arg2, arg3);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_IsThreadpoolTimerSet(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.IsThreadpoolTimerSet(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_WaitForThreadpoolTimerCallbacks(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            bool arg1 = unchecked((uint)raw1) != 0;
            host.WaitForThreadpoolTimerCallbacks(arg0, arg1);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_CloseThreadpoolTimer(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.CloseThreadpoolTimer(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_CreateNamedPipeW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg3 = unchecked((uint)raw3);
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            uint arg4 = unchecked((uint)raw4);
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            uint arg5 = unchecked((uint)raw5);
            ulong raw6 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 28));
            uint arg6 = unchecked((uint)raw6);
            ulong raw7 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 32));
            ulong arg7 = raw7;
            ulong result = host.CreateNamedPipeW(arg0, arg1, arg2, arg3, arg4, arg5, arg6, arg7);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 36);
        }

        public static void Invoke_CreateNamedPipeA(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg3 = unchecked((uint)raw3);
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            uint arg4 = unchecked((uint)raw4);
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            uint arg5 = unchecked((uint)raw5);
            ulong raw6 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 28));
            uint arg6 = unchecked((uint)raw6);
            ulong raw7 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 32));
            ulong arg7 = raw7;
            ulong result = host.CreateNamedPipeA(arg0, arg1, arg2, arg3, arg4, arg5, arg6, arg7);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 36);
        }

        public static void Invoke_ConnectNamedPipe(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.ConnectNamedPipe(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_DisconnectNamedPipe(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.DisconnectNamedPipe(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_WaitNamedPipeW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            bool result = host.WaitNamedPipeW(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_SetNamedPipeHandleState(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            bool result = host.SetNamedPipeHandleState(arg0, arg1, arg2, arg3);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_PeekNamedPipe(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            ulong arg5 = raw5;
            bool result = host.PeekNamedPipe(arg0, arg1, arg2, arg3, arg4, arg5);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 28);
        }

        public static void Invoke_CreatePipe(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg3 = unchecked((uint)raw3);
            bool result = host.CreatePipe(arg0, arg1, arg2, arg3);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_GetOverlappedResult(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            bool arg3 = unchecked((uint)raw3) != 0;
            bool result = host.GetOverlappedResult(arg0, arg1, arg2, arg3);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_CancelIoEx(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.CancelIoEx(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_CancelIo(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.CancelIo(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_ReadFileEx(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            bool result = host.ReadFileEx(arg0, arg1, arg2, arg3, arg4);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 24);
        }

        public static void Invoke_WriteFileEx(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            bool result = host.WriteFileEx(arg0, arg1, arg2, arg3, arg4);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 24);
        }

        public static void Invoke_CreateProcessW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            bool arg4 = unchecked((uint)raw4) != 0;
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            uint arg5 = unchecked((uint)raw5);
            ulong raw6 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 28));
            ulong arg6 = raw6;
            ulong raw7 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 32));
            ulong arg7 = raw7;
            ulong raw8 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 36));
            ulong arg8 = raw8;
            ulong raw9 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 40));
            ulong arg9 = raw9;
            bool result = host.CreateProcessW(arg0, arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8, arg9);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 44);
        }

        public static void Invoke_CreateProcessA(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            bool arg4 = unchecked((uint)raw4) != 0;
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            uint arg5 = unchecked((uint)raw5);
            ulong raw6 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 28));
            ulong arg6 = raw6;
            ulong raw7 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 32));
            ulong arg7 = raw7;
            ulong raw8 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 36));
            ulong arg8 = raw8;
            ulong raw9 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 40));
            ulong arg9 = raw9;
            bool result = host.CreateProcessA(arg0, arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8, arg9);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 44);
        }

        public static void Invoke_GetProcessId(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            uint result = host.GetProcessId(arg0);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_OpenProcess(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            bool arg1 = unchecked((uint)raw1) != 0;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong result = host.OpenProcess(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_GetCurrentDirectoryW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            uint result = host.GetCurrentDirectoryW(arg0, arg1);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_SetCurrentDirectoryW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.SetCurrentDirectoryW(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_lstrlenA(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            int result = host.lstrlenA(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_lstrlenW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            int result = host.lstrlenW(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_WriteConsoleA(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            bool result = host.WriteConsoleA(arg0, arg1, arg2, arg3, arg4);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 24);
        }

        public static void Invoke_ReadConsoleA(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            bool result = host.ReadConsoleA(arg0, arg1, arg2, arg3, arg4);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 24);
        }

        public static void Invoke_ReadConsoleW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            bool result = host.ReadConsoleW(arg0, arg1, arg2, arg3, arg4);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 24);
        }

        public static void Invoke_WriteConsoleW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            bool result = host.WriteConsoleW(arg0, arg1, arg2, arg3, arg4);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 24);
        }

        public static void Invoke_cosh(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            double result = host.cosh(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_cos(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            double result = host.cos(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_cosf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            float result = host.cosf(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_ceilf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            float result = host.ceilf(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_ceil(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            double result = host.ceil(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_atanf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            float result = host.atanf(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_log2(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            double result = host.log2(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_atan2f(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            float arg1 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw1));
            float result = host.atan2f(arg0, arg1);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_atan2(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            ulong raw1 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 12));
            double arg1 = BitConverter.Int64BitsToDouble(unchecked((long)raw1));
            double result = host.atan2(arg0, arg1);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_atan(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            double result = host.atan(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_log2f(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            float result = host.log2f(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_logf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            float result = host.logf(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_pow(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            ulong raw1 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 12));
            double arg1 = BitConverter.Int64BitsToDouble(unchecked((long)raw1));
            double result = host.pow(arg0, arg1);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_log10f(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            float result = host.log10f(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_asinf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            float result = host.asinf(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_asin(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            double result = host.asin(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_acosf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            float result = host.acosf(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_acos(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            double result = host.acos(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_fma(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            ulong raw1 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 12));
            double arg1 = BitConverter.Int64BitsToDouble(unchecked((long)raw1));
            ulong raw2 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 20));
            double arg2 = BitConverter.Int64BitsToDouble(unchecked((long)raw2));
            double result = host.fma(arg0, arg1, arg2);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_fmaf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            float arg1 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw1));
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            float arg2 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw2));
            float result = host.fmaf(arg0, arg1, arg2);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_powf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            float arg1 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw1));
            float result = host.powf(arg0, arg1);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_fmodf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            float arg1 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw1));
            float result = host.fmodf(arg0, arg1);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_fmod(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            ulong raw1 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 12));
            double arg1 = BitConverter.Int64BitsToDouble(unchecked((long)raw1));
            double result = host.fmod(arg0, arg1);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_roundf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            float result = host.roundf(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_sin(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            double result = host.sin(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_exp(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            double result = host.exp(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_log(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            double result = host.log(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_sinf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            float result = host.sinf(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_sinhf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            float result = host.sinhf(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_sinh(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            double result = host.sinh(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_sqrt(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            double result = host.sqrt(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_log10(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            double result = host.log10(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_round(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            double result = host.round(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_expf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            float result = host.expf(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_tan(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            double result = host.tan(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_modf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg1 = raw1;
            double result = host.modf(arg0, arg1);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_atanh(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            double result = host.atanh(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_acosh(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            double result = host.acosh(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_cbrt(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            double result = host.cbrt(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_asinh(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            double result = host.asinh(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_asinhf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            float result = host.asinhf(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_modff(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            float result = host.modff(arg0, arg1);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_atanhf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            float result = host.atanhf(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_cbrtf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            float result = host.cbrtf(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_acoshf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            float result = host.acoshf(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_tanf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            float result = host.tanf(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_tanh(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            double result = host.tanh(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_tanhf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            float result = host.tanhf(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_coshf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            float result = host.coshf(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__initterm_e(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            int result = host._initterm_e(arg0, arg1);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__initterm(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            host._initterm(arg0, arg1);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__set_app_type(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            host._set_app_type(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__configure_wide_argv(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            int result = host._configure_wide_argv(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__initialize_wide_environment(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            int result = host._initialize_wide_environment();
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__get_initial_wide_environment(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong result = host._get_initial_wide_environment();
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke___p___argc(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong result = host.__p___argc();
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke___p___wargv(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong result = host.__p___wargv();
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__initialize_onexit_table(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            int result = host._initialize_onexit_table(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__register_onexit_function(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            int result = host._register_onexit_function(arg0, arg1);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__crt_atexit(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            int result = host._crt_atexit(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__register_thread_local_exe_atexit_callback(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host._register_thread_local_exe_atexit_callback(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__seh_filter_exe(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            int result = host._seh_filter_exe(arg0, arg1);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__errno(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong result = host._errno();
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_exit(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            host.exit(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__exit(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            host._exit(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__cexit(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            host._cexit();
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__c_exit(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            host._c_exit();
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_abort(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            host.abort();
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_terminate(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            host.terminate();
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__invalid_parameter_noinfo_noreturn(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            host._invalid_parameter_noinfo_noreturn();
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__set_new_mode(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            int result = host._set_new_mode(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__configthreadlocale(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            int result = host._configthreadlocale(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__set_fmode(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            int result = host._set_fmode(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke___p__commode(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong result = host.__p__commode();
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke___setusermatherr(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.__setusermatherr(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_malloc(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong result = host.malloc(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_calloc(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong result = host.calloc(arg0, arg1);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_realloc(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong result = host.realloc(arg0, arg1);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_free(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.free(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__callnewh(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            int result = host._callnewh(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_wcsnlen(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong result = host.wcsnlen(arg0, arg1);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_strcpy_s(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            int result = host.strcpy_s(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__wcsdup(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong result = host._wcsdup(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_strcspn(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong result = host.strcspn(arg0, arg1);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_wcsncmp(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            int result = host.wcsncmp(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_toupper(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            int result = host.toupper(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__wtoi(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            int result = host._wtoi(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_wcstoul(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            int arg2 = unchecked((int)(uint)raw2);
            uint result = host.wcstoul(arg0, arg1, arg2);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_GetFileAttributesW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            uint result = host.GetFileAttributesW(arg0);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetFileAttributesExW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            int arg1 = unchecked((int)(uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            bool result = host.GetFileAttributesExW(arg0, arg1, arg2);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_FindFirstFileW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong result = host.FindFirstFileW(arg0, arg1);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_FindFirstFileExW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            int arg1 = unchecked((int)(uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            int arg3 = unchecked((int)(uint)raw3);
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            uint arg5 = unchecked((uint)raw5);
            ulong result = host.FindFirstFileExW(arg0, arg1, arg2, arg3, arg4, arg5);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 28);
        }

        public static void Invoke_FindNextFileW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.FindNextFileW(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_FindClose(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.FindClose(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_IsWow64Process(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.IsWow64Process(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_GetStringTypeW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            int arg2 = unchecked((int)(uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            bool result = host.GetStringTypeW(arg0, arg1, arg2, arg3);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke___acrt_iob_func(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong result = host.__acrt_iob_func(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__wfopen(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong result = host._wfopen(arg0, arg1);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_fclose(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            int result = host.fclose(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_fflush(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            int result = host.fflush(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_setvbuf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            int arg2 = unchecked((int)(uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            int result = host.setvbuf(arg0, arg1, arg2, arg3);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_fputwc(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ushort result = host.fputwc(arg0, arg1);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_fputws(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            int result = host.fputws(arg0, arg1);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_fputc(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            int result = host.fputc(arg0, arg1);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_fputs(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            int result = host.fputs(arg0, arg1);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke___stdio_common_vfwprintf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            ulong arg4 = raw4;
            int result = host.__stdio_common_vfwprintf(arg0, arg1, arg2, arg3, arg4);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke___stdio_common_vfprintf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            ulong arg4 = raw4;
            int result = host.__stdio_common_vfprintf(arg0, arg1, arg2, arg3, arg4);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke___stdio_common_vswprintf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            ulong arg4 = raw4;
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 28));
            ulong arg5 = raw5;
            int result = host.__stdio_common_vswprintf(arg0, arg1, arg2, arg3, arg4, arg5);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke___stdio_common_vsprintf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            ulong arg4 = raw4;
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 28));
            ulong arg5 = raw5;
            int result = host.__stdio_common_vsprintf(arg0, arg1, arg2, arg3, arg4, arg5);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke___stdio_common_vswprintf_s(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            ulong arg4 = raw4;
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 28));
            ulong arg5 = raw5;
            int result = host.__stdio_common_vswprintf_s(arg0, arg1, arg2, arg3, arg4, arg5);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke___stdio_common_vsprintf_s(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            ulong arg4 = raw4;
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 28));
            ulong arg5 = raw5;
            int result = host.__stdio_common_vsprintf_s(arg0, arg1, arg2, arg3, arg4, arg5);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_RegisterEventSourceW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong result = host.RegisterEventSourceW(arg0, arg1);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_ReportEventW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg3 = unchecked((uint)raw3);
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            uint arg5 = unchecked((uint)raw5);
            ulong raw6 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 28));
            uint arg6 = unchecked((uint)raw6);
            ulong raw7 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 32));
            ulong arg7 = raw7;
            ulong raw8 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 36));
            ulong arg8 = raw8;
            bool result = host.ReportEventW(arg0, arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 40);
        }

        public static void Invoke_DeregisterEventSource(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.DeregisterEventSource(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_InitOnceExecuteOnce(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            bool result = host.InitOnceExecuteOnce(arg0, arg1, arg2, arg3);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_GetConsoleMode(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.GetConsoleMode(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_wcslen(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong result = host.wcslen(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__wcsicmp(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            int result = host._wcsicmp(arg0, arg1);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__wcsnicmp(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            int result = host._wcsnicmp(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke___stdio_common_vsnwprintf_s(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            ulong arg4 = raw4;
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 28));
            ulong arg5 = raw5;
            ulong raw6 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 32));
            ulong arg6 = raw6;
            int result = host.__stdio_common_vsnwprintf_s(arg0, arg1, arg2, arg3, arg4, arg5, arg6);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke___stdio_common_vsnprintf_s(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            ulong arg4 = raw4;
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 28));
            ulong arg5 = raw5;
            ulong raw6 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 32));
            ulong arg6 = raw6;
            int result = host.__stdio_common_vsnprintf_s(arg0, arg1, arg2, arg3, arg4, arg5, arg6);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__wfsopen(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            int arg2 = unchecked((int)(uint)raw2);
            ulong result = host._wfsopen(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__time64(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong result = host._time64(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Edx = unchecked((uint)((ulong)result >> 32));
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__gmtime64_s(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            int result = host._gmtime64_s(arg0, arg1);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_wcsftime(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong result = host.wcsftime(arg0, arg1, arg2, arg3);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__create_locale(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong result = host._create_locale(arg0, arg1);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__free_locale(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host._free_locale(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_frexp(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg1 = raw1;
            double result = host.frexp(arg0, arg1);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_ilogb(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            int result = host.ilogb(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_ilogbf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            int result = host.ilogbf(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_floor(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            double result = host.floor(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_floorf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            float result = host.floorf(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_sqrtf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            float result = host.sqrtf(arg0);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__copysign(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            ulong raw1 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 12));
            double arg1 = BitConverter.Int64BitsToDouble(unchecked((long)raw1));
            double result = host._copysign(arg0, arg1);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__copysignf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            float arg1 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw1));
            float result = host._copysignf(arg0, arg1);
            registers.FpuPush(result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__finite(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            int result = host._finite(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__isnan(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            double arg0 = BitConverter.Int64BitsToDouble(unchecked((long)raw0));
            int result = host._isnan(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__isnanf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            float arg0 = BitConverter.Int32BitsToSingle(unchecked((int)(uint)raw0));
            int result = host._isnanf(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_setlocale(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong result = host.setlocale(arg0, arg1);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_localeconv(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong result = host.localeconv();
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke___pctype_func(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong result = host.__pctype_func();
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke____lc_codepage_func(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            uint result = host.___lc_codepage_func();
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke____mb_cur_max_func(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            int result = host.___mb_cur_max_func();
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke____lc_locale_name_func(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong result = host.___lc_locale_name_func();
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__lock_locales(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            host._lock_locales();
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__unlock_locales(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            host._unlock_locales();
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_islower(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            int result = host.islower(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_isupper(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            int result = host.isupper(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_tolower(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            int result = host.tolower(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke___strncnt(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong result = host.__strncnt(arg0, arg1);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__configure_narrow_argv(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            int result = host._configure_narrow_argv(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__initialize_narrow_environment(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            int result = host._initialize_narrow_environment();
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__execute_onexit_table(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            int result = host._execute_onexit_table(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__seh_filter_dll(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            int result = host._seh_filter_dll(arg0, arg1);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__beginthreadex(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            uint arg4 = unchecked((uint)raw4);
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            ulong arg5 = raw5;
            ulong result = host._beginthreadex(arg0, arg1, arg2, arg3, arg4, arg5);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__wcserror(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            ulong result = host._wcserror(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_fgetc(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            int result = host.fgetc(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_ungetc(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            int result = host.ungetc(arg0, arg1);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_fread(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong result = host.fread(arg0, arg1, arg2, arg3);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_fwrite(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong result = host.fwrite(arg0, arg1, arg2, arg3);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_fseek(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            int arg1 = unchecked((int)(uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            int arg2 = unchecked((int)(uint)raw2);
            int result = host.fseek(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__fseeki64(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 8));
            long arg1 = unchecked((long)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            int arg2 = unchecked((int)(uint)raw2);
            int result = host._fseeki64(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_ftell(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            int result = host.ftell(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__ftelli64(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            long result = host._ftelli64(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Edx = unchecked((uint)((ulong)result >> 32));
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_fgetpos(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            int result = host.fgetpos(arg0, arg1);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_fsetpos(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            int result = host.fsetpos(arg0, arg1);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__get_stream_buffer_pointers(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            int result = host._get_stream_buffer_pointers(arg0, arg1, arg2, arg3);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__lock_file(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host._lock_file(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__unlock_file(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host._unlock_file(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__wremove(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            int result = host._wremove(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__wrename(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            int result = host._wrename(arg0, arg1);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_GetFileSizeEx(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.GetFileSizeEx(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_CreateDirectoryW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.CreateDirectoryW(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_RemoveDirectoryW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.RemoveDirectoryW(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetTempPathW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            uint result = host.GetTempPathW(arg0, arg1);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_RegOpenKeyExW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg3 = unchecked((uint)raw3);
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            uint result = host.RegOpenKeyExW(arg0, arg1, arg2, arg3, arg4);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 24);
        }

        public static void Invoke_RegGetValueW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg3 = unchecked((uint)raw3);
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            ulong arg5 = raw5;
            ulong raw6 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 28));
            ulong arg6 = raw6;
            uint result = host.RegGetValueW(arg0, arg1, arg2, arg3, arg4, arg5, arg6);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 32);
        }

        public static void Invoke_RegQueryValueExW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            ulong arg5 = raw5;
            uint result = host.RegQueryValueExW(arg0, arg1, arg2, arg3, arg4, arg5);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 28);
        }

        public static void Invoke_RegCloseKey(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            uint result = host.RegCloseKey(arg0);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_fopen(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong result = host.fopen(arg0, arg1);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__fileno(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            int result = host._fileno(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__dup(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            int result = host._dup(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__setmode(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            int arg1 = unchecked((int)(uint)raw1);
            int result = host._setmode(arg0, arg1);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__fdopen(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong result = host._fdopen(arg0, arg1);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__flushall(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            int result = host._flushall();
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__putws(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            int result = host._putws(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_fgets(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            int arg1 = unchecked((int)(uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong result = host.fgets(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_strlen(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong result = host.strlen(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_strnlen(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong result = host.strnlen(arg0, arg1);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_strcmp(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            int result = host.strcmp(arg0, arg1);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_strncmp(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            int result = host.strncmp(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_wcscmp(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            int result = host.wcscmp(arg0, arg1);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__stricmp(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            int result = host._stricmp(arg0, arg1);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__strnicmp(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            int result = host._strnicmp(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__strdup(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong result = host._strdup(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_strtok_s(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong result = host.strtok_s(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_wcstok_s(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong result = host.wcstok_s(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_strcat_s(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            int result = host.strcat_s(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_wcscat_s(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            int result = host.wcscat_s(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_wcscpy_s(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            int result = host.wcscpy_s(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_strncat_s(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            int result = host.strncat_s(arg0, arg1, arg2, arg3);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_wcsncat_s(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            int result = host.wcsncat_s(arg0, arg1, arg2, arg3);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_strncpy_s(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            int result = host.strncpy_s(arg0, arg1, arg2, arg3);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_wcsncpy_s(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            int result = host.wcsncpy_s(arg0, arg1, arg2, arg3);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_isalpha(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            int result = host.isalpha(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_isdigit(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            int result = host.isdigit(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_isspace(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            int result = host.isspace(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_iswascii(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            int result = host.iswascii(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_iswspace(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            int result = host.iswspace(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_iswupper(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            int result = host.iswupper(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_towlower(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ushort result = host.towlower(arg0);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_towupper(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ushort result = host.towupper(arg0);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_atol(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            int result = host.atol(arg0);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__atoi64(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            long result = host._atoi64(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Edx = unchecked((uint)((ulong)result >> 32));
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_strtoul(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            int arg2 = unchecked((int)(uint)raw2);
            uint result = host.strtoul(arg0, arg1, arg2);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_strtoull(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            int arg2 = unchecked((int)(uint)raw2);
            ulong result = host.strtoull(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)result);
            registers.Edx = unchecked((uint)((ulong)result >> 32));
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__wcstoui64(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            int arg2 = unchecked((int)(uint)raw2);
            ulong result = host._wcstoui64(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)result);
            registers.Edx = unchecked((uint)((ulong)result >> 32));
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__itow_s(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            int arg3 = unchecked((int)(uint)raw3);
            int result = host._itow_s(arg0, arg1, arg2, arg3);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__ltow_s(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            int arg0 = unchecked((int)(uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            int arg3 = unchecked((int)(uint)raw3);
            int result = host._ltow_s(arg0, arg1, arg2, arg3);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_qsort(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            host.qsort(arg0, arg1, arg2, arg3);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__controlfp_s(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            int result = host._controlfp_s(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke__invalid_parameter_noinfo(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            host._invalid_parameter_noinfo();
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_GetStringTypeExW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            int arg3 = unchecked((int)(uint)raw3);
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            bool result = host.GetStringTypeExW(arg0, arg1, arg2, arg3, arg4);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 24);
        }

        public static void Invoke_CoCreateGuid(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            uint result = host.CoCreateGuid(arg0);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_CoTaskMemAlloc(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong result = host.CoTaskMemAlloc(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_CoTaskMemFree(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.CoTaskMemFree(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_CoInitializeEx(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            uint result = host.CoInitializeEx(arg0, arg1);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_CoUninitialize(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            host.CoUninitialize();
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_CoGetContextToken(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            uint result = host.CoGetContextToken(arg0);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_CoRegisterInitializeSpy(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            uint result = host.CoRegisterInitializeSpy(arg0, arg1);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_CoRevokeInitializeSpy(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            uint result = host.CoRevokeInitializeSpy(arg0);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_EventRegister(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            uint result = host.EventRegister(arg0, arg1, arg2, arg3);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_EventUnregister(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            uint result = host.EventUnregister(arg0);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_EventWrite(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg3 = raw3;
            uint result = host.EventWrite(arg0, arg1, arg2, arg3);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 24);
        }

        public static void Invoke_EventWriteTransfer(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg3 = raw3;
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            uint arg4 = unchecked((uint)raw4);
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 28));
            ulong arg5 = raw5;
            uint result = host.EventWriteTransfer(arg0, arg1, arg2, arg3, arg4, arg5);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 32);
        }

        public static void Invoke_OpenProcessToken(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            bool result = host.OpenProcessToken(arg0, arg1, arg2);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_OpenThreadToken(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            bool arg2 = unchecked((uint)raw2) != 0;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            bool result = host.OpenThreadToken(arg0, arg1, arg2, arg3);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_SetThreadToken(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            bool result = host.SetThreadToken(arg0, arg1);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_RevertToSelf(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            bool result = host.RevertToSelf();
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_GetTokenInformation(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            int arg1 = unchecked((int)(uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg3 = unchecked((uint)raw3);
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            bool result = host.GetTokenInformation(arg0, arg1, arg2, arg3, arg4);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 24);
        }

        public static void Invoke_AdjustTokenPrivileges(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            bool arg1 = unchecked((uint)raw1) != 0;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg3 = unchecked((uint)raw3);
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            ulong arg5 = raw5;
            bool result = host.AdjustTokenPrivileges(arg0, arg1, arg2, arg3, arg4, arg5);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 28);
        }

        public static void Invoke_LookupPrivilegeValueW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            bool result = host.LookupPrivilegeValueW(arg0, arg1, arg2);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_GetSidSubAuthorityCount(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong result = host.GetSidSubAuthorityCount(arg0);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetSidSubAuthority(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong result = host.GetSidSubAuthority(arg0, arg1);
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_SetKernelObjectSecurity(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            bool result = host.SetKernelObjectSecurity(arg0, arg1, arg2);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_RoInitialize(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            uint result = host.RoInitialize(arg0);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_RoUninitialize(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            host.RoUninitialize();
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_SetErrorInfo(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            uint result = host.SetErrorInfo(arg0, arg1);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_GetErrorInfo(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            uint result = host.GetErrorInfo(arg0, arg1);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_GetStartupInfoW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.GetStartupInfoW(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetStartupInfoA(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            host.GetStartupInfoA(arg0);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetFileType(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            uint result = host.GetFileType(arg0);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetCommandLineA(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong result = host.GetCommandLineA();
            registers.Eax = unchecked((uint)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_SetFilePointerEx(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt64(memory, Win32Memory.Add(esp, 8));
            long arg1 = unchecked((long)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            uint arg3 = unchecked((uint)raw3);
            bool result = host.SetFilePointerEx(arg0, arg1, arg2, arg3);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 24);
        }

        public static void Invoke_LoadStringW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            int arg3 = unchecked((int)(uint)raw3);
            int result = host.LoadStringW(arg0, arg1, arg2, arg3);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_GetFileVersionInfoSizeExW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            uint result = host.GetFileVersionInfoSizeExW(arg0, arg1, arg2);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_GetFileVersionInfoSizeW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            uint result = host.GetFileVersionInfoSizeW(arg0, arg1);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_GetFileVersionInfoExW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg3 = unchecked((uint)raw3);
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            bool result = host.GetFileVersionInfoExW(arg0, arg1, arg2, arg3, arg4);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 24);
        }

        public static void Invoke_GetFileVersionInfoW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            uint arg2 = unchecked((uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            bool result = host.GetFileVersionInfoW(arg0, arg1, arg2, arg3);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_VerQueryValueW(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            bool result = host.VerQueryValueW(arg0, arg1, arg2, arg3);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_RtlDllShutdownInProgress(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            uint result = host.RtlDllShutdownInProgress();
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 4);
        }

        public static void Invoke_RuntimeSpyContext_QueryInterface(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            uint result = host.RuntimeSpyContext_QueryInterface(arg0, arg1, arg2);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_RuntimeSpyContext_AddRef(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            uint result = host.RuntimeSpyContext_AddRef(arg0);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_RuntimeSpyContext_Release(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            uint result = host.RuntimeSpyContext_Release(arg0);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_GetSystemDefaultLocaleName(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            int arg1 = unchecked((int)(uint)raw1);
            int result = host.GetSystemDefaultLocaleName(arg0, arg1);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_GetUserPreferredUILanguages(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            ulong arg3 = raw3;
            bool result = host.GetUserPreferredUILanguages(arg0, arg1, arg2, arg3);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_ResolveLocaleName(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            int arg2 = unchecked((int)(uint)raw2);
            int result = host.ResolveLocaleName(arg0, arg1, arg2);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_IsValidLocaleName(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            bool result = host.IsValidLocaleName(arg0);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 8);
        }

        public static void Invoke_LocaleNameToLCID(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            uint result = host.LocaleNameToLCID(arg0, arg1);
            registers.Eax = result;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 12);
        }

        public static void Invoke_LCIDToLocaleName(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            int arg2 = unchecked((int)(uint)raw2);
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            uint arg3 = unchecked((uint)raw3);
            int result = host.LCIDToLocaleName(arg0, arg1, arg2, arg3);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 20);
        }

        public static void Invoke_GetNLSVersionEx(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            uint arg0 = unchecked((uint)raw0);
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            ulong arg1 = raw1;
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            bool result = host.GetNLSVersionEx(arg0, arg1, arg2);
            registers.Eax = result ? 1u : 0u;
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 16);
        }

        public static void Invoke_CompareStringEx(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            int arg3 = unchecked((int)(uint)raw3);
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            int arg5 = unchecked((int)(uint)raw5);
            ulong raw6 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 28));
            ulong arg6 = raw6;
            ulong raw7 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 32));
            ulong arg7 = raw7;
            ulong raw8 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 36));
            ulong arg8 = raw8;
            int result = host.CompareStringEx(arg0, arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 40);
        }

        public static void Invoke_FindNLSStringEx(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            uint arg1 = unchecked((uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            int arg3 = unchecked((int)(uint)raw3);
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            ulong arg4 = raw4;
            ulong raw5 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 24));
            int arg5 = unchecked((int)(uint)raw5);
            ulong raw6 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 28));
            ulong arg6 = raw6;
            ulong raw7 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 32));
            ulong arg7 = raw7;
            ulong raw8 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 36));
            ulong arg8 = raw8;
            ulong raw9 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 40));
            ulong arg9 = raw9;
            int result = host.FindNLSStringEx(arg0, arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8, arg9);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 44);
        }

        public static void Invoke_CompareStringOrdinal(WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            uint esp = registers.Esp;
            ulong raw0 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 4));
            ulong arg0 = raw0;
            ulong raw1 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 8));
            int arg1 = unchecked((int)(uint)raw1);
            ulong raw2 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 12));
            ulong arg2 = raw2;
            ulong raw3 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 16));
            int arg3 = unchecked((int)(uint)raw3);
            ulong raw4 = Win32Memory.ReadUInt32(memory, Win32Memory.Add(esp, 20));
            bool arg4 = unchecked((uint)raw4) != 0;
            int result = host.CompareStringOrdinal(arg0, arg1, arg2, arg3, arg4);
            registers.Eax = unchecked((uint)(int)result);
            registers.Eip = Win32Memory.ReadUInt32(memory, esp);
            registers.Esp = Win32Memory.Add(esp, 24);
        }

        public static bool TryInvoke(string name, WindowsMethods host, IVMABIWin32Registers registers, GuestMemory memory) {
            switch (name) {
                case "DebugBreak":
                    Invoke_DebugBreak(host, registers, memory);
                    return true;
                case "ExitProcess":
                    Invoke_ExitProcess(host, registers, memory);
                    return true;
                case "GetStdHandle":
                    Invoke_GetStdHandle(host, registers, memory);
                    return true;
                case "WriteFile":
                    Invoke_WriteFile(host, registers, memory);
                    return true;
                case "ReadFile":
                    Invoke_ReadFile(host, registers, memory);
                    return true;
                case "CreateFileW":
                    Invoke_CreateFileW(host, registers, memory);
                    return true;
                case "CreateFileA":
                    Invoke_CreateFileA(host, registers, memory);
                    return true;
                case "CloseHandle":
                    Invoke_CloseHandle(host, registers, memory);
                    return true;
                case "GetFileSize":
                    Invoke_GetFileSize(host, registers, memory);
                    return true;
                case "SetFilePointer":
                    Invoke_SetFilePointer(host, registers, memory);
                    return true;
                case "FlushFileBuffers":
                    Invoke_FlushFileBuffers(host, registers, memory);
                    return true;
                case "DeleteFileW":
                    Invoke_DeleteFileW(host, registers, memory);
                    return true;
                case "DeleteFileA":
                    Invoke_DeleteFileA(host, registers, memory);
                    return true;
                case "GetFullPathNameW":
                    Invoke_GetFullPathNameW(host, registers, memory);
                    return true;
                case "DuplicateHandle":
                    Invoke_DuplicateHandle(host, registers, memory);
                    return true;
                case "GetCurrentProcess":
                    Invoke_GetCurrentProcess(host, registers, memory);
                    return true;
                case "VirtualAlloc":
                    Invoke_VirtualAlloc(host, registers, memory);
                    return true;
                case "VirtualFree":
                    Invoke_VirtualFree(host, registers, memory);
                    return true;
                case "VirtualProtect":
                    Invoke_VirtualProtect(host, registers, memory);
                    return true;
                case "VirtualQuery":
                    Invoke_VirtualQuery(host, registers, memory);
                    return true;
                case "GetSystemInfo":
                    Invoke_GetSystemInfo(host, registers, memory);
                    return true;
                case "AddVectoredExceptionHandler":
                    Invoke_AddVectoredExceptionHandler(host, registers, memory);
                    return true;
                case "RemoveVectoredExceptionHandler":
                    Invoke_RemoveVectoredExceptionHandler(host, registers, memory);
                    return true;
                case "RaiseException":
                    Invoke_RaiseException(host, registers, memory);
                    return true;
                case "SetUnhandledExceptionFilter":
                    Invoke_SetUnhandledExceptionFilter(host, registers, memory);
                    return true;
                case "RtlCaptureContext":
                    Invoke_RtlCaptureContext(host, registers, memory);
                    return true;
                case "RtlPcToFileHeader":
                    Invoke_RtlPcToFileHeader(host, registers, memory);
                    return true;
                case "RtlLookupFunctionEntry":
                    Invoke_RtlLookupFunctionEntry(host, registers, memory);
                    return true;
                case "RtlVirtualUnwind":
                    Invoke_RtlVirtualUnwind(host, registers, memory);
                    return true;
                case "RtlUnwind":
                    Invoke_RtlUnwind(host, registers, memory);
                    return true;
                case "RtlUnwindEx":
                    Invoke_RtlUnwindEx(host, registers, memory);
                    return true;
                case "GetProcessHeap":
                    Invoke_GetProcessHeap(host, registers, memory);
                    return true;
                case "HeapCreate":
                    Invoke_HeapCreate(host, registers, memory);
                    return true;
                case "HeapDestroy":
                    Invoke_HeapDestroy(host, registers, memory);
                    return true;
                case "HeapAlloc":
                    Invoke_HeapAlloc(host, registers, memory);
                    return true;
                case "HeapFree":
                    Invoke_HeapFree(host, registers, memory);
                    return true;
                case "HeapReAlloc":
                    Invoke_HeapReAlloc(host, registers, memory);
                    return true;
                case "HeapSize":
                    Invoke_HeapSize(host, registers, memory);
                    return true;
                case "GetLastError":
                    Invoke_GetLastError(host, registers, memory);
                    return true;
                case "SetLastError":
                    Invoke_SetLastError(host, registers, memory);
                    return true;
                case "LoadLibraryW":
                    Invoke_LoadLibraryW(host, registers, memory);
                    return true;
                case "LoadLibraryA":
                    Invoke_LoadLibraryA(host, registers, memory);
                    return true;
                case "LoadLibraryExW":
                    Invoke_LoadLibraryExW(host, registers, memory);
                    return true;
                case "LoadLibraryExA":
                    Invoke_LoadLibraryExA(host, registers, memory);
                    return true;
                case "FreeLibrary":
                    Invoke_FreeLibrary(host, registers, memory);
                    return true;
                case "GetProcAddress":
                    Invoke_GetProcAddress(host, registers, memory);
                    return true;
                case "GetModuleHandleW":
                    Invoke_GetModuleHandleW(host, registers, memory);
                    return true;
                case "GetModuleHandleExW":
                    Invoke_GetModuleHandleExW(host, registers, memory);
                    return true;
                case "GetModuleFileNameW":
                    Invoke_GetModuleFileNameW(host, registers, memory);
                    return true;
                case "DisableThreadLibraryCalls":
                    Invoke_DisableThreadLibraryCalls(host, registers, memory);
                    return true;
                case "GetEnvironmentVariableW":
                    Invoke_GetEnvironmentVariableW(host, registers, memory);
                    return true;
                case "SetEnvironmentVariableW":
                    Invoke_SetEnvironmentVariableW(host, registers, memory);
                    return true;
                case "GetEnvironmentStringsW":
                    Invoke_GetEnvironmentStringsW(host, registers, memory);
                    return true;
                case "FreeEnvironmentStringsW":
                    Invoke_FreeEnvironmentStringsW(host, registers, memory);
                    return true;
                case "GetCommandLineW":
                    Invoke_GetCommandLineW(host, registers, memory);
                    return true;
                case "TlsAlloc":
                    Invoke_TlsAlloc(host, registers, memory);
                    return true;
                case "TlsFree":
                    Invoke_TlsFree(host, registers, memory);
                    return true;
                case "TlsGetValue":
                    Invoke_TlsGetValue(host, registers, memory);
                    return true;
                case "TlsSetValue":
                    Invoke_TlsSetValue(host, registers, memory);
                    return true;
                case "FlsAlloc":
                    Invoke_FlsAlloc(host, registers, memory);
                    return true;
                case "FlsFree":
                    Invoke_FlsFree(host, registers, memory);
                    return true;
                case "FlsGetValue":
                    Invoke_FlsGetValue(host, registers, memory);
                    return true;
                case "FlsSetValue":
                    Invoke_FlsSetValue(host, registers, memory);
                    return true;
                case "GetCurrentThreadId":
                    Invoke_GetCurrentThreadId(host, registers, memory);
                    return true;
                case "GetCurrentThread":
                    Invoke_GetCurrentThread(host, registers, memory);
                    return true;
                case "GetCurrentProcessId":
                    Invoke_GetCurrentProcessId(host, registers, memory);
                    return true;
                case "InitializeCriticalSection":
                    Invoke_InitializeCriticalSection(host, registers, memory);
                    return true;
                case "InitializeCriticalSectionAndSpinCount":
                    Invoke_InitializeCriticalSectionAndSpinCount(host, registers, memory);
                    return true;
                case "InitializeCriticalSectionEx":
                    Invoke_InitializeCriticalSectionEx(host, registers, memory);
                    return true;
                case "DeleteCriticalSection":
                    Invoke_DeleteCriticalSection(host, registers, memory);
                    return true;
                case "EnterCriticalSection":
                    Invoke_EnterCriticalSection(host, registers, memory);
                    return true;
                case "TryEnterCriticalSection":
                    Invoke_TryEnterCriticalSection(host, registers, memory);
                    return true;
                case "LeaveCriticalSection":
                    Invoke_LeaveCriticalSection(host, registers, memory);
                    return true;
                case "SetCriticalSectionSpinCount":
                    Invoke_SetCriticalSectionSpinCount(host, registers, memory);
                    return true;
                case "InitializeSRWLock":
                    Invoke_InitializeSRWLock(host, registers, memory);
                    return true;
                case "AcquireSRWLockExclusive":
                    Invoke_AcquireSRWLockExclusive(host, registers, memory);
                    return true;
                case "TryAcquireSRWLockExclusive":
                    Invoke_TryAcquireSRWLockExclusive(host, registers, memory);
                    return true;
                case "AcquireSRWLockShared":
                    Invoke_AcquireSRWLockShared(host, registers, memory);
                    return true;
                case "TryAcquireSRWLockShared":
                    Invoke_TryAcquireSRWLockShared(host, registers, memory);
                    return true;
                case "ReleaseSRWLockExclusive":
                    Invoke_ReleaseSRWLockExclusive(host, registers, memory);
                    return true;
                case "ReleaseSRWLockShared":
                    Invoke_ReleaseSRWLockShared(host, registers, memory);
                    return true;
                case "InitializeConditionVariable":
                    Invoke_InitializeConditionVariable(host, registers, memory);
                    return true;
                case "WakeConditionVariable":
                    Invoke_WakeConditionVariable(host, registers, memory);
                    return true;
                case "WakeAllConditionVariable":
                    Invoke_WakeAllConditionVariable(host, registers, memory);
                    return true;
                case "SleepConditionVariableSRW":
                    Invoke_SleepConditionVariableSRW(host, registers, memory);
                    return true;
                case "SleepConditionVariableCS":
                    Invoke_SleepConditionVariableCS(host, registers, memory);
                    return true;
                case "CreateEventW":
                    Invoke_CreateEventW(host, registers, memory);
                    return true;
                case "OpenEventW":
                    Invoke_OpenEventW(host, registers, memory);
                    return true;
                case "SetEvent":
                    Invoke_SetEvent(host, registers, memory);
                    return true;
                case "ResetEvent":
                    Invoke_ResetEvent(host, registers, memory);
                    return true;
                case "CreateSemaphoreW":
                    Invoke_CreateSemaphoreW(host, registers, memory);
                    return true;
                case "CreateSemaphoreExW":
                    Invoke_CreateSemaphoreExW(host, registers, memory);
                    return true;
                case "OpenSemaphoreW":
                    Invoke_OpenSemaphoreW(host, registers, memory);
                    return true;
                case "ReleaseSemaphore":
                    Invoke_ReleaseSemaphore(host, registers, memory);
                    return true;
                case "WaitForSingleObject":
                    Invoke_WaitForSingleObject(host, registers, memory);
                    return true;
                case "WaitForSingleObjectEx":
                    Invoke_WaitForSingleObjectEx(host, registers, memory);
                    return true;
                case "WaitForMultipleObjects":
                    Invoke_WaitForMultipleObjects(host, registers, memory);
                    return true;
                case "WaitForMultipleObjectsEx":
                    Invoke_WaitForMultipleObjectsEx(host, registers, memory);
                    return true;
                case "SignalObjectAndWait":
                    Invoke_SignalObjectAndWait(host, registers, memory);
                    return true;
                case "Sleep":
                    Invoke_Sleep(host, registers, memory);
                    return true;
                case "SleepEx":
                    Invoke_SleepEx(host, registers, memory);
                    return true;
                case "SwitchToThread":
                    Invoke_SwitchToThread(host, registers, memory);
                    return true;
                case "GetSystemTimeAsFileTime":
                    Invoke_GetSystemTimeAsFileTime(host, registers, memory);
                    return true;
                case "GetSystemTimePreciseAsFileTime":
                    Invoke_GetSystemTimePreciseAsFileTime(host, registers, memory);
                    return true;
                case "GetSystemTime":
                    Invoke_GetSystemTime(host, registers, memory);
                    return true;
                case "GetLocalTime":
                    Invoke_GetLocalTime(host, registers, memory);
                    return true;
                case "GetTickCount":
                    Invoke_GetTickCount(host, registers, memory);
                    return true;
                case "GetTickCount64":
                    Invoke_GetTickCount64(host, registers, memory);
                    return true;
                case "QueryPerformanceCounter":
                    Invoke_QueryPerformanceCounter(host, registers, memory);
                    return true;
                case "QueryPerformanceFrequency":
                    Invoke_QueryPerformanceFrequency(host, registers, memory);
                    return true;
                case "QueryThreadCycleTime":
                    Invoke_QueryThreadCycleTime(host, registers, memory);
                    return true;
                case "IsProcessorFeaturePresent":
                    Invoke_IsProcessorFeaturePresent(host, registers, memory);
                    return true;
                case "GetCurrentProcessorNumber":
                    Invoke_GetCurrentProcessorNumber(host, registers, memory);
                    return true;
                case "GetCurrentProcessorNumberEx":
                    Invoke_GetCurrentProcessorNumberEx(host, registers, memory);
                    return true;
                case "GetActiveProcessorGroupCount":
                    Invoke_GetActiveProcessorGroupCount(host, registers, memory);
                    return true;
                case "GetNumaProcessorNodeEx":
                    Invoke_GetNumaProcessorNodeEx(host, registers, memory);
                    return true;
                case "GetThreadIdealProcessorEx":
                    Invoke_GetThreadIdealProcessorEx(host, registers, memory);
                    return true;
                case "SetThreadIdealProcessorEx":
                    Invoke_SetThreadIdealProcessorEx(host, registers, memory);
                    return true;
                case "IsDebuggerPresent":
                    Invoke_IsDebuggerPresent(host, registers, memory);
                    return true;
                case "GetLogicalProcessorInformation":
                    Invoke_GetLogicalProcessorInformation(host, registers, memory);
                    return true;
                case "GetLogicalProcessorInformationEx":
                    Invoke_GetLogicalProcessorInformationEx(host, registers, memory);
                    return true;
                case "GetProcessAffinityMask":
                    Invoke_GetProcessAffinityMask(host, registers, memory);
                    return true;
                case "SetThreadAffinityMask":
                    Invoke_SetThreadAffinityMask(host, registers, memory);
                    return true;
                case "GetProcessGroupAffinity":
                    Invoke_GetProcessGroupAffinity(host, registers, memory);
                    return true;
                case "GetThreadGroupAffinity":
                    Invoke_GetThreadGroupAffinity(host, registers, memory);
                    return true;
                case "SetThreadGroupAffinity":
                    Invoke_SetThreadGroupAffinity(host, registers, memory);
                    return true;
                case "GlobalMemoryStatusEx":
                    Invoke_GlobalMemoryStatusEx(host, registers, memory);
                    return true;
                case "GetLargePageMinimum":
                    Invoke_GetLargePageMinimum(host, registers, memory);
                    return true;
                case "VerSetConditionMask":
                    Invoke_VerSetConditionMask(host, registers, memory);
                    return true;
                case "VerifyVersionInfoW":
                    Invoke_VerifyVersionInfoW(host, registers, memory);
                    return true;
                case "GetUserDefaultLocaleName":
                    Invoke_GetUserDefaultLocaleName(host, registers, memory);
                    return true;
                case "GetLocaleInfoEx":
                    Invoke_GetLocaleInfoEx(host, registers, memory);
                    return true;
                case "GetACP":
                    Invoke_GetACP(host, registers, memory);
                    return true;
                case "GetOEMCP":
                    Invoke_GetOEMCP(host, registers, memory);
                    return true;
                case "GetConsoleCP":
                    Invoke_GetConsoleCP(host, registers, memory);
                    return true;
                case "GetConsoleOutputCP":
                    Invoke_GetConsoleOutputCP(host, registers, memory);
                    return true;
                case "IsValidCodePage":
                    Invoke_IsValidCodePage(host, registers, memory);
                    return true;
                case "GetCPInfo":
                    Invoke_GetCPInfo(host, registers, memory);
                    return true;
                case "GetUserDefaultLCID":
                    Invoke_GetUserDefaultLCID(host, registers, memory);
                    return true;
                case "GetSystemDefaultLCID":
                    Invoke_GetSystemDefaultLCID(host, registers, memory);
                    return true;
                case "MultiByteToWideChar":
                    Invoke_MultiByteToWideChar(host, registers, memory);
                    return true;
                case "WideCharToMultiByte":
                    Invoke_WideCharToMultiByte(host, registers, memory);
                    return true;
                case "LCMapStringEx":
                    Invoke_LCMapStringEx(host, registers, memory);
                    return true;
                case "FormatMessageW":
                    Invoke_FormatMessageW(host, registers, memory);
                    return true;
                case "LocalAlloc":
                    Invoke_LocalAlloc(host, registers, memory);
                    return true;
                case "LocalFree":
                    Invoke_LocalFree(host, registers, memory);
                    return true;
                case "TerminateProcess":
                    Invoke_TerminateProcess(host, registers, memory);
                    return true;
                case "GetExitCodeProcess":
                    Invoke_GetExitCodeProcess(host, registers, memory);
                    return true;
                case "IsProcessInJob":
                    Invoke_IsProcessInJob(host, registers, memory);
                    return true;
                case "SetErrorMode":
                    Invoke_SetErrorMode(host, registers, memory);
                    return true;
                case "GetErrorMode":
                    Invoke_GetErrorMode(host, registers, memory);
                    return true;
                case "FlushInstructionCache":
                    Invoke_FlushInstructionCache(host, registers, memory);
                    return true;
                case "FlushProcessWriteBuffers":
                    Invoke_FlushProcessWriteBuffers(host, registers, memory);
                    return true;
                case "EncodePointer":
                    Invoke_EncodePointer(host, registers, memory);
                    return true;
                case "DecodePointer":
                    Invoke_DecodePointer(host, registers, memory);
                    return true;
                case "WerRegisterRuntimeExceptionModule":
                    Invoke_WerRegisterRuntimeExceptionModule(host, registers, memory);
                    return true;
                case "WerUnregisterRuntimeExceptionModule":
                    Invoke_WerUnregisterRuntimeExceptionModule(host, registers, memory);
                    return true;
                case "SetConsoleCtrlHandler":
                    Invoke_SetConsoleCtrlHandler(host, registers, memory);
                    return true;
                case "RaiseFailFastException":
                    Invoke_RaiseFailFastException(host, registers, memory);
                    return true;
                case "SetThreadErrorMode":
                    Invoke_SetThreadErrorMode(host, registers, memory);
                    return true;
                case "GetThreadErrorMode":
                    Invoke_GetThreadErrorMode(host, registers, memory);
                    return true;
                case "OutputDebugStringW":
                    Invoke_OutputDebugStringW(host, registers, memory);
                    return true;
                case "OutputDebugStringA":
                    Invoke_OutputDebugStringA(host, registers, memory);
                    return true;
                case "InitializeSListHead":
                    Invoke_InitializeSListHead(host, registers, memory);
                    return true;
                case "InterlockedPushEntrySList":
                    Invoke_InterlockedPushEntrySList(host, registers, memory);
                    return true;
                case "InterlockedPopEntrySList":
                    Invoke_InterlockedPopEntrySList(host, registers, memory);
                    return true;
                case "InterlockedFlushSList":
                    Invoke_InterlockedFlushSList(host, registers, memory);
                    return true;
                case "QueryDepthSList":
                    Invoke_QueryDepthSList(host, registers, memory);
                    return true;
                case "VirtualLock":
                    Invoke_VirtualLock(host, registers, memory);
                    return true;
                case "VirtualUnlock":
                    Invoke_VirtualUnlock(host, registers, memory);
                    return true;
                case "VirtualAllocExNuma":
                    Invoke_VirtualAllocExNuma(host, registers, memory);
                    return true;
                case "GetNumaHighestNodeNumber":
                    Invoke_GetNumaHighestNodeNumber(host, registers, memory);
                    return true;
                case "K32GetProcessMemoryInfo":
                    Invoke_K32GetProcessMemoryInfo(host, registers, memory);
                    return true;
                case "GetThreadPriority":
                    Invoke_GetThreadPriority(host, registers, memory);
                    return true;
                case "SetThreadPriority":
                    Invoke_SetThreadPriority(host, registers, memory);
                    return true;
                case "SetThreadStackGuarantee":
                    Invoke_SetThreadStackGuarantee(host, registers, memory);
                    return true;
                case "GetEnabledXStateFeatures":
                    Invoke_GetEnabledXStateFeatures(host, registers, memory);
                    return true;
                case "UnhandledExceptionFilter":
                    Invoke_UnhandledExceptionFilter(host, registers, memory);
                    return true;
                case "QueryInformationJobObject":
                    Invoke_QueryInformationJobObject(host, registers, memory);
                    return true;
                case "CreateFileMappingW":
                    Invoke_CreateFileMappingW(host, registers, memory);
                    return true;
                case "CreateFileMappingA":
                    Invoke_CreateFileMappingA(host, registers, memory);
                    return true;
                case "OpenFileMappingW":
                    Invoke_OpenFileMappingW(host, registers, memory);
                    return true;
                case "MapViewOfFile":
                    Invoke_MapViewOfFile(host, registers, memory);
                    return true;
                case "MapViewOfFileEx":
                    Invoke_MapViewOfFileEx(host, registers, memory);
                    return true;
                case "UnmapViewOfFile":
                    Invoke_UnmapViewOfFile(host, registers, memory);
                    return true;
                case "FlushViewOfFile":
                    Invoke_FlushViewOfFile(host, registers, memory);
                    return true;
                case "CreateMemoryResourceNotification":
                    Invoke_CreateMemoryResourceNotification(host, registers, memory);
                    return true;
                case "QueryMemoryResourceNotification":
                    Invoke_QueryMemoryResourceNotification(host, registers, memory);
                    return true;
                case "GetThreadContext":
                    Invoke_GetThreadContext(host, registers, memory);
                    return true;
                case "SetThreadContext":
                    Invoke_SetThreadContext(host, registers, memory);
                    return true;
                case "InitializeContext":
                    Invoke_InitializeContext(host, registers, memory);
                    return true;
                case "CopyContext":
                    Invoke_CopyContext(host, registers, memory);
                    return true;
                case "LocateXStateFeature":
                    Invoke_LocateXStateFeature(host, registers, memory);
                    return true;
                case "GetXStateFeaturesMask":
                    Invoke_GetXStateFeaturesMask(host, registers, memory);
                    return true;
                case "SetXStateFeaturesMask":
                    Invoke_SetXStateFeaturesMask(host, registers, memory);
                    return true;
                case "RtlRestoreContext":
                    Invoke_RtlRestoreContext(host, registers, memory);
                    return true;
                case "RtlAddFunctionTable":
                    Invoke_RtlAddFunctionTable(host, registers, memory);
                    return true;
                case "RtlInstallFunctionTableCallback":
                    Invoke_RtlInstallFunctionTableCallback(host, registers, memory);
                    return true;
                case "RtlDeleteFunctionTable":
                    Invoke_RtlDeleteFunctionTable(host, registers, memory);
                    return true;
                case "CreateThread":
                    Invoke_CreateThread(host, registers, memory);
                    return true;
                case "ExitThread":
                    Invoke_ExitThread(host, registers, memory);
                    return true;
                case "GetExitCodeThread":
                    Invoke_GetExitCodeThread(host, registers, memory);
                    return true;
                case "GetThreadId":
                    Invoke_GetThreadId(host, registers, memory);
                    return true;
                case "OpenThread":
                    Invoke_OpenThread(host, registers, memory);
                    return true;
                case "SuspendThread":
                    Invoke_SuspendThread(host, registers, memory);
                    return true;
                case "ResumeThread":
                    Invoke_ResumeThread(host, registers, memory);
                    return true;
                case "CreateMutexW":
                    Invoke_CreateMutexW(host, registers, memory);
                    return true;
                case "CreateMutexA":
                    Invoke_CreateMutexA(host, registers, memory);
                    return true;
                case "CreateMutexExW":
                    Invoke_CreateMutexExW(host, registers, memory);
                    return true;
                case "OpenMutexW":
                    Invoke_OpenMutexW(host, registers, memory);
                    return true;
                case "ReleaseMutex":
                    Invoke_ReleaseMutex(host, registers, memory);
                    return true;
                case "QueueUserAPC":
                    Invoke_QueueUserAPC(host, registers, memory);
                    return true;
                case "CreateThreadpoolTimer":
                    Invoke_CreateThreadpoolTimer(host, registers, memory);
                    return true;
                case "SetThreadpoolTimer":
                    Invoke_SetThreadpoolTimer(host, registers, memory);
                    return true;
                case "IsThreadpoolTimerSet":
                    Invoke_IsThreadpoolTimerSet(host, registers, memory);
                    return true;
                case "WaitForThreadpoolTimerCallbacks":
                    Invoke_WaitForThreadpoolTimerCallbacks(host, registers, memory);
                    return true;
                case "CloseThreadpoolTimer":
                    Invoke_CloseThreadpoolTimer(host, registers, memory);
                    return true;
                case "CreateNamedPipeW":
                    Invoke_CreateNamedPipeW(host, registers, memory);
                    return true;
                case "CreateNamedPipeA":
                    Invoke_CreateNamedPipeA(host, registers, memory);
                    return true;
                case "ConnectNamedPipe":
                    Invoke_ConnectNamedPipe(host, registers, memory);
                    return true;
                case "DisconnectNamedPipe":
                    Invoke_DisconnectNamedPipe(host, registers, memory);
                    return true;
                case "WaitNamedPipeW":
                    Invoke_WaitNamedPipeW(host, registers, memory);
                    return true;
                case "SetNamedPipeHandleState":
                    Invoke_SetNamedPipeHandleState(host, registers, memory);
                    return true;
                case "PeekNamedPipe":
                    Invoke_PeekNamedPipe(host, registers, memory);
                    return true;
                case "CreatePipe":
                    Invoke_CreatePipe(host, registers, memory);
                    return true;
                case "GetOverlappedResult":
                    Invoke_GetOverlappedResult(host, registers, memory);
                    return true;
                case "CancelIoEx":
                    Invoke_CancelIoEx(host, registers, memory);
                    return true;
                case "CancelIo":
                    Invoke_CancelIo(host, registers, memory);
                    return true;
                case "ReadFileEx":
                    Invoke_ReadFileEx(host, registers, memory);
                    return true;
                case "WriteFileEx":
                    Invoke_WriteFileEx(host, registers, memory);
                    return true;
                case "CreateProcessW":
                    Invoke_CreateProcessW(host, registers, memory);
                    return true;
                case "CreateProcessA":
                    Invoke_CreateProcessA(host, registers, memory);
                    return true;
                case "GetProcessId":
                    Invoke_GetProcessId(host, registers, memory);
                    return true;
                case "OpenProcess":
                    Invoke_OpenProcess(host, registers, memory);
                    return true;
                case "GetCurrentDirectoryW":
                    Invoke_GetCurrentDirectoryW(host, registers, memory);
                    return true;
                case "SetCurrentDirectoryW":
                    Invoke_SetCurrentDirectoryW(host, registers, memory);
                    return true;
                case "lstrlenA":
                    Invoke_lstrlenA(host, registers, memory);
                    return true;
                case "lstrlenW":
                    Invoke_lstrlenW(host, registers, memory);
                    return true;
                case "WriteConsoleA":
                    Invoke_WriteConsoleA(host, registers, memory);
                    return true;
                case "ReadConsoleA":
                    Invoke_ReadConsoleA(host, registers, memory);
                    return true;
                case "ReadConsoleW":
                    Invoke_ReadConsoleW(host, registers, memory);
                    return true;
                case "WriteConsoleW":
                    Invoke_WriteConsoleW(host, registers, memory);
                    return true;
                case "cosh":
                    Invoke_cosh(host, registers, memory);
                    return true;
                case "cos":
                    Invoke_cos(host, registers, memory);
                    return true;
                case "cosf":
                    Invoke_cosf(host, registers, memory);
                    return true;
                case "ceilf":
                    Invoke_ceilf(host, registers, memory);
                    return true;
                case "ceil":
                    Invoke_ceil(host, registers, memory);
                    return true;
                case "atanf":
                    Invoke_atanf(host, registers, memory);
                    return true;
                case "log2":
                    Invoke_log2(host, registers, memory);
                    return true;
                case "atan2f":
                    Invoke_atan2f(host, registers, memory);
                    return true;
                case "atan2":
                    Invoke_atan2(host, registers, memory);
                    return true;
                case "atan":
                    Invoke_atan(host, registers, memory);
                    return true;
                case "log2f":
                    Invoke_log2f(host, registers, memory);
                    return true;
                case "logf":
                    Invoke_logf(host, registers, memory);
                    return true;
                case "pow":
                    Invoke_pow(host, registers, memory);
                    return true;
                case "log10f":
                    Invoke_log10f(host, registers, memory);
                    return true;
                case "asinf":
                    Invoke_asinf(host, registers, memory);
                    return true;
                case "asin":
                    Invoke_asin(host, registers, memory);
                    return true;
                case "acosf":
                    Invoke_acosf(host, registers, memory);
                    return true;
                case "acos":
                    Invoke_acos(host, registers, memory);
                    return true;
                case "fma":
                    Invoke_fma(host, registers, memory);
                    return true;
                case "fmaf":
                    Invoke_fmaf(host, registers, memory);
                    return true;
                case "powf":
                    Invoke_powf(host, registers, memory);
                    return true;
                case "fmodf":
                    Invoke_fmodf(host, registers, memory);
                    return true;
                case "fmod":
                    Invoke_fmod(host, registers, memory);
                    return true;
                case "roundf":
                    Invoke_roundf(host, registers, memory);
                    return true;
                case "sin":
                    Invoke_sin(host, registers, memory);
                    return true;
                case "exp":
                    Invoke_exp(host, registers, memory);
                    return true;
                case "log":
                    Invoke_log(host, registers, memory);
                    return true;
                case "sinf":
                    Invoke_sinf(host, registers, memory);
                    return true;
                case "sinhf":
                    Invoke_sinhf(host, registers, memory);
                    return true;
                case "sinh":
                    Invoke_sinh(host, registers, memory);
                    return true;
                case "sqrt":
                    Invoke_sqrt(host, registers, memory);
                    return true;
                case "log10":
                    Invoke_log10(host, registers, memory);
                    return true;
                case "round":
                    Invoke_round(host, registers, memory);
                    return true;
                case "expf":
                    Invoke_expf(host, registers, memory);
                    return true;
                case "tan":
                    Invoke_tan(host, registers, memory);
                    return true;
                case "modf":
                    Invoke_modf(host, registers, memory);
                    return true;
                case "atanh":
                    Invoke_atanh(host, registers, memory);
                    return true;
                case "acosh":
                    Invoke_acosh(host, registers, memory);
                    return true;
                case "cbrt":
                    Invoke_cbrt(host, registers, memory);
                    return true;
                case "asinh":
                    Invoke_asinh(host, registers, memory);
                    return true;
                case "asinhf":
                    Invoke_asinhf(host, registers, memory);
                    return true;
                case "modff":
                    Invoke_modff(host, registers, memory);
                    return true;
                case "atanhf":
                    Invoke_atanhf(host, registers, memory);
                    return true;
                case "cbrtf":
                    Invoke_cbrtf(host, registers, memory);
                    return true;
                case "acoshf":
                    Invoke_acoshf(host, registers, memory);
                    return true;
                case "tanf":
                    Invoke_tanf(host, registers, memory);
                    return true;
                case "tanh":
                    Invoke_tanh(host, registers, memory);
                    return true;
                case "tanhf":
                    Invoke_tanhf(host, registers, memory);
                    return true;
                case "coshf":
                    Invoke_coshf(host, registers, memory);
                    return true;
                case "_initterm_e":
                    Invoke__initterm_e(host, registers, memory);
                    return true;
                case "_initterm":
                    Invoke__initterm(host, registers, memory);
                    return true;
                case "_set_app_type":
                    Invoke__set_app_type(host, registers, memory);
                    return true;
                case "_configure_wide_argv":
                    Invoke__configure_wide_argv(host, registers, memory);
                    return true;
                case "_initialize_wide_environment":
                    Invoke__initialize_wide_environment(host, registers, memory);
                    return true;
                case "_get_initial_wide_environment":
                    Invoke__get_initial_wide_environment(host, registers, memory);
                    return true;
                case "__p___argc":
                    Invoke___p___argc(host, registers, memory);
                    return true;
                case "__p___wargv":
                    Invoke___p___wargv(host, registers, memory);
                    return true;
                case "_initialize_onexit_table":
                    Invoke__initialize_onexit_table(host, registers, memory);
                    return true;
                case "_register_onexit_function":
                    Invoke__register_onexit_function(host, registers, memory);
                    return true;
                case "_crt_atexit":
                    Invoke__crt_atexit(host, registers, memory);
                    return true;
                case "_register_thread_local_exe_atexit_callback":
                    Invoke__register_thread_local_exe_atexit_callback(host, registers, memory);
                    return true;
                case "_seh_filter_exe":
                    Invoke__seh_filter_exe(host, registers, memory);
                    return true;
                case "_errno":
                    Invoke__errno(host, registers, memory);
                    return true;
                case "exit":
                    Invoke_exit(host, registers, memory);
                    return true;
                case "_exit":
                    Invoke__exit(host, registers, memory);
                    return true;
                case "_cexit":
                    Invoke__cexit(host, registers, memory);
                    return true;
                case "_c_exit":
                    Invoke__c_exit(host, registers, memory);
                    return true;
                case "abort":
                    Invoke_abort(host, registers, memory);
                    return true;
                case "terminate":
                    Invoke_terminate(host, registers, memory);
                    return true;
                case "_invalid_parameter_noinfo_noreturn":
                    Invoke__invalid_parameter_noinfo_noreturn(host, registers, memory);
                    return true;
                case "_set_new_mode":
                    Invoke__set_new_mode(host, registers, memory);
                    return true;
                case "_configthreadlocale":
                    Invoke__configthreadlocale(host, registers, memory);
                    return true;
                case "_set_fmode":
                    Invoke__set_fmode(host, registers, memory);
                    return true;
                case "__p__commode":
                    Invoke___p__commode(host, registers, memory);
                    return true;
                case "__setusermatherr":
                    Invoke___setusermatherr(host, registers, memory);
                    return true;
                case "malloc":
                    Invoke_malloc(host, registers, memory);
                    return true;
                case "calloc":
                    Invoke_calloc(host, registers, memory);
                    return true;
                case "realloc":
                    Invoke_realloc(host, registers, memory);
                    return true;
                case "free":
                    Invoke_free(host, registers, memory);
                    return true;
                case "_callnewh":
                    Invoke__callnewh(host, registers, memory);
                    return true;
                case "wcsnlen":
                    Invoke_wcsnlen(host, registers, memory);
                    return true;
                case "strcpy_s":
                    Invoke_strcpy_s(host, registers, memory);
                    return true;
                case "_wcsdup":
                    Invoke__wcsdup(host, registers, memory);
                    return true;
                case "strcspn":
                    Invoke_strcspn(host, registers, memory);
                    return true;
                case "wcsncmp":
                    Invoke_wcsncmp(host, registers, memory);
                    return true;
                case "toupper":
                    Invoke_toupper(host, registers, memory);
                    return true;
                case "_wtoi":
                    Invoke__wtoi(host, registers, memory);
                    return true;
                case "wcstoul":
                    Invoke_wcstoul(host, registers, memory);
                    return true;
                case "GetFileAttributesW":
                    Invoke_GetFileAttributesW(host, registers, memory);
                    return true;
                case "GetFileAttributesExW":
                    Invoke_GetFileAttributesExW(host, registers, memory);
                    return true;
                case "FindFirstFileW":
                    Invoke_FindFirstFileW(host, registers, memory);
                    return true;
                case "FindFirstFileExW":
                    Invoke_FindFirstFileExW(host, registers, memory);
                    return true;
                case "FindNextFileW":
                    Invoke_FindNextFileW(host, registers, memory);
                    return true;
                case "FindClose":
                    Invoke_FindClose(host, registers, memory);
                    return true;
                case "IsWow64Process":
                    Invoke_IsWow64Process(host, registers, memory);
                    return true;
                case "GetStringTypeW":
                    Invoke_GetStringTypeW(host, registers, memory);
                    return true;
                case "__acrt_iob_func":
                    Invoke___acrt_iob_func(host, registers, memory);
                    return true;
                case "_wfopen":
                    Invoke__wfopen(host, registers, memory);
                    return true;
                case "fclose":
                    Invoke_fclose(host, registers, memory);
                    return true;
                case "fflush":
                    Invoke_fflush(host, registers, memory);
                    return true;
                case "setvbuf":
                    Invoke_setvbuf(host, registers, memory);
                    return true;
                case "fputwc":
                    Invoke_fputwc(host, registers, memory);
                    return true;
                case "fputws":
                    Invoke_fputws(host, registers, memory);
                    return true;
                case "fputc":
                    Invoke_fputc(host, registers, memory);
                    return true;
                case "fputs":
                    Invoke_fputs(host, registers, memory);
                    return true;
                case "__stdio_common_vfwprintf":
                    Invoke___stdio_common_vfwprintf(host, registers, memory);
                    return true;
                case "__stdio_common_vfprintf":
                    Invoke___stdio_common_vfprintf(host, registers, memory);
                    return true;
                case "__stdio_common_vswprintf":
                    Invoke___stdio_common_vswprintf(host, registers, memory);
                    return true;
                case "__stdio_common_vsprintf":
                    Invoke___stdio_common_vsprintf(host, registers, memory);
                    return true;
                case "__stdio_common_vswprintf_s":
                    Invoke___stdio_common_vswprintf_s(host, registers, memory);
                    return true;
                case "__stdio_common_vsprintf_s":
                    Invoke___stdio_common_vsprintf_s(host, registers, memory);
                    return true;
                case "RegisterEventSourceW":
                    Invoke_RegisterEventSourceW(host, registers, memory);
                    return true;
                case "ReportEventW":
                    Invoke_ReportEventW(host, registers, memory);
                    return true;
                case "DeregisterEventSource":
                    Invoke_DeregisterEventSource(host, registers, memory);
                    return true;
                case "InitOnceExecuteOnce":
                    Invoke_InitOnceExecuteOnce(host, registers, memory);
                    return true;
                case "GetConsoleMode":
                    Invoke_GetConsoleMode(host, registers, memory);
                    return true;
                case "wcslen":
                    Invoke_wcslen(host, registers, memory);
                    return true;
                case "_wcsicmp":
                    Invoke__wcsicmp(host, registers, memory);
                    return true;
                case "_wcsnicmp":
                    Invoke__wcsnicmp(host, registers, memory);
                    return true;
                case "__stdio_common_vsnwprintf_s":
                    Invoke___stdio_common_vsnwprintf_s(host, registers, memory);
                    return true;
                case "__stdio_common_vsnprintf_s":
                    Invoke___stdio_common_vsnprintf_s(host, registers, memory);
                    return true;
                case "_wfsopen":
                    Invoke__wfsopen(host, registers, memory);
                    return true;
                case "_time64":
                    Invoke__time64(host, registers, memory);
                    return true;
                case "_gmtime64_s":
                    Invoke__gmtime64_s(host, registers, memory);
                    return true;
                case "wcsftime":
                    Invoke_wcsftime(host, registers, memory);
                    return true;
                case "_create_locale":
                    Invoke__create_locale(host, registers, memory);
                    return true;
                case "_free_locale":
                    Invoke__free_locale(host, registers, memory);
                    return true;
                case "frexp":
                    Invoke_frexp(host, registers, memory);
                    return true;
                case "ilogb":
                    Invoke_ilogb(host, registers, memory);
                    return true;
                case "ilogbf":
                    Invoke_ilogbf(host, registers, memory);
                    return true;
                case "floor":
                    Invoke_floor(host, registers, memory);
                    return true;
                case "floorf":
                    Invoke_floorf(host, registers, memory);
                    return true;
                case "sqrtf":
                    Invoke_sqrtf(host, registers, memory);
                    return true;
                case "_copysign":
                    Invoke__copysign(host, registers, memory);
                    return true;
                case "_copysignf":
                    Invoke__copysignf(host, registers, memory);
                    return true;
                case "_finite":
                    Invoke__finite(host, registers, memory);
                    return true;
                case "_isnan":
                    Invoke__isnan(host, registers, memory);
                    return true;
                case "_isnanf":
                    Invoke__isnanf(host, registers, memory);
                    return true;
                case "setlocale":
                    Invoke_setlocale(host, registers, memory);
                    return true;
                case "localeconv":
                    Invoke_localeconv(host, registers, memory);
                    return true;
                case "__pctype_func":
                    Invoke___pctype_func(host, registers, memory);
                    return true;
                case "___lc_codepage_func":
                    Invoke____lc_codepage_func(host, registers, memory);
                    return true;
                case "___mb_cur_max_func":
                    Invoke____mb_cur_max_func(host, registers, memory);
                    return true;
                case "___lc_locale_name_func":
                    Invoke____lc_locale_name_func(host, registers, memory);
                    return true;
                case "_lock_locales":
                    Invoke__lock_locales(host, registers, memory);
                    return true;
                case "_unlock_locales":
                    Invoke__unlock_locales(host, registers, memory);
                    return true;
                case "islower":
                    Invoke_islower(host, registers, memory);
                    return true;
                case "isupper":
                    Invoke_isupper(host, registers, memory);
                    return true;
                case "tolower":
                    Invoke_tolower(host, registers, memory);
                    return true;
                case "__strncnt":
                    Invoke___strncnt(host, registers, memory);
                    return true;
                case "_configure_narrow_argv":
                    Invoke__configure_narrow_argv(host, registers, memory);
                    return true;
                case "_initialize_narrow_environment":
                    Invoke__initialize_narrow_environment(host, registers, memory);
                    return true;
                case "_execute_onexit_table":
                    Invoke__execute_onexit_table(host, registers, memory);
                    return true;
                case "_seh_filter_dll":
                    Invoke__seh_filter_dll(host, registers, memory);
                    return true;
                case "_beginthreadex":
                    Invoke__beginthreadex(host, registers, memory);
                    return true;
                case "_wcserror":
                    Invoke__wcserror(host, registers, memory);
                    return true;
                case "fgetc":
                    Invoke_fgetc(host, registers, memory);
                    return true;
                case "ungetc":
                    Invoke_ungetc(host, registers, memory);
                    return true;
                case "fread":
                    Invoke_fread(host, registers, memory);
                    return true;
                case "fwrite":
                    Invoke_fwrite(host, registers, memory);
                    return true;
                case "fseek":
                    Invoke_fseek(host, registers, memory);
                    return true;
                case "_fseeki64":
                    Invoke__fseeki64(host, registers, memory);
                    return true;
                case "ftell":
                    Invoke_ftell(host, registers, memory);
                    return true;
                case "_ftelli64":
                    Invoke__ftelli64(host, registers, memory);
                    return true;
                case "fgetpos":
                    Invoke_fgetpos(host, registers, memory);
                    return true;
                case "fsetpos":
                    Invoke_fsetpos(host, registers, memory);
                    return true;
                case "_get_stream_buffer_pointers":
                    Invoke__get_stream_buffer_pointers(host, registers, memory);
                    return true;
                case "_lock_file":
                    Invoke__lock_file(host, registers, memory);
                    return true;
                case "_unlock_file":
                    Invoke__unlock_file(host, registers, memory);
                    return true;
                case "_wremove":
                    Invoke__wremove(host, registers, memory);
                    return true;
                case "_wrename":
                    Invoke__wrename(host, registers, memory);
                    return true;
                case "GetFileSizeEx":
                    Invoke_GetFileSizeEx(host, registers, memory);
                    return true;
                case "CreateDirectoryW":
                    Invoke_CreateDirectoryW(host, registers, memory);
                    return true;
                case "RemoveDirectoryW":
                    Invoke_RemoveDirectoryW(host, registers, memory);
                    return true;
                case "GetTempPathW":
                    Invoke_GetTempPathW(host, registers, memory);
                    return true;
                case "RegOpenKeyExW":
                    Invoke_RegOpenKeyExW(host, registers, memory);
                    return true;
                case "RegGetValueW":
                    Invoke_RegGetValueW(host, registers, memory);
                    return true;
                case "RegQueryValueExW":
                    Invoke_RegQueryValueExW(host, registers, memory);
                    return true;
                case "RegCloseKey":
                    Invoke_RegCloseKey(host, registers, memory);
                    return true;
                case "fopen":
                    Invoke_fopen(host, registers, memory);
                    return true;
                case "_fileno":
                    Invoke__fileno(host, registers, memory);
                    return true;
                case "_dup":
                    Invoke__dup(host, registers, memory);
                    return true;
                case "_setmode":
                    Invoke__setmode(host, registers, memory);
                    return true;
                case "_fdopen":
                    Invoke__fdopen(host, registers, memory);
                    return true;
                case "_flushall":
                    Invoke__flushall(host, registers, memory);
                    return true;
                case "_putws":
                    Invoke__putws(host, registers, memory);
                    return true;
                case "fgets":
                    Invoke_fgets(host, registers, memory);
                    return true;
                case "strlen":
                    Invoke_strlen(host, registers, memory);
                    return true;
                case "strnlen":
                    Invoke_strnlen(host, registers, memory);
                    return true;
                case "strcmp":
                    Invoke_strcmp(host, registers, memory);
                    return true;
                case "strncmp":
                    Invoke_strncmp(host, registers, memory);
                    return true;
                case "wcscmp":
                    Invoke_wcscmp(host, registers, memory);
                    return true;
                case "_stricmp":
                    Invoke__stricmp(host, registers, memory);
                    return true;
                case "_strnicmp":
                    Invoke__strnicmp(host, registers, memory);
                    return true;
                case "_strdup":
                    Invoke__strdup(host, registers, memory);
                    return true;
                case "strtok_s":
                    Invoke_strtok_s(host, registers, memory);
                    return true;
                case "wcstok_s":
                    Invoke_wcstok_s(host, registers, memory);
                    return true;
                case "strcat_s":
                    Invoke_strcat_s(host, registers, memory);
                    return true;
                case "wcscat_s":
                    Invoke_wcscat_s(host, registers, memory);
                    return true;
                case "wcscpy_s":
                    Invoke_wcscpy_s(host, registers, memory);
                    return true;
                case "strncat_s":
                    Invoke_strncat_s(host, registers, memory);
                    return true;
                case "wcsncat_s":
                    Invoke_wcsncat_s(host, registers, memory);
                    return true;
                case "strncpy_s":
                    Invoke_strncpy_s(host, registers, memory);
                    return true;
                case "wcsncpy_s":
                    Invoke_wcsncpy_s(host, registers, memory);
                    return true;
                case "isalpha":
                    Invoke_isalpha(host, registers, memory);
                    return true;
                case "isdigit":
                    Invoke_isdigit(host, registers, memory);
                    return true;
                case "isspace":
                    Invoke_isspace(host, registers, memory);
                    return true;
                case "iswascii":
                    Invoke_iswascii(host, registers, memory);
                    return true;
                case "iswspace":
                    Invoke_iswspace(host, registers, memory);
                    return true;
                case "iswupper":
                    Invoke_iswupper(host, registers, memory);
                    return true;
                case "towlower":
                    Invoke_towlower(host, registers, memory);
                    return true;
                case "towupper":
                    Invoke_towupper(host, registers, memory);
                    return true;
                case "atol":
                    Invoke_atol(host, registers, memory);
                    return true;
                case "_atoi64":
                    Invoke__atoi64(host, registers, memory);
                    return true;
                case "strtoul":
                    Invoke_strtoul(host, registers, memory);
                    return true;
                case "strtoull":
                    Invoke_strtoull(host, registers, memory);
                    return true;
                case "_wcstoui64":
                    Invoke__wcstoui64(host, registers, memory);
                    return true;
                case "_itow_s":
                    Invoke__itow_s(host, registers, memory);
                    return true;
                case "_ltow_s":
                    Invoke__ltow_s(host, registers, memory);
                    return true;
                case "qsort":
                    Invoke_qsort(host, registers, memory);
                    return true;
                case "_controlfp_s":
                    Invoke__controlfp_s(host, registers, memory);
                    return true;
                case "_invalid_parameter_noinfo":
                    Invoke__invalid_parameter_noinfo(host, registers, memory);
                    return true;
                case "GetStringTypeExW":
                    Invoke_GetStringTypeExW(host, registers, memory);
                    return true;
                case "CoCreateGuid":
                    Invoke_CoCreateGuid(host, registers, memory);
                    return true;
                case "CoTaskMemAlloc":
                    Invoke_CoTaskMemAlloc(host, registers, memory);
                    return true;
                case "CoTaskMemFree":
                    Invoke_CoTaskMemFree(host, registers, memory);
                    return true;
                case "CoInitializeEx":
                    Invoke_CoInitializeEx(host, registers, memory);
                    return true;
                case "CoUninitialize":
                    Invoke_CoUninitialize(host, registers, memory);
                    return true;
                case "CoGetContextToken":
                    Invoke_CoGetContextToken(host, registers, memory);
                    return true;
                case "CoRegisterInitializeSpy":
                    Invoke_CoRegisterInitializeSpy(host, registers, memory);
                    return true;
                case "CoRevokeInitializeSpy":
                    Invoke_CoRevokeInitializeSpy(host, registers, memory);
                    return true;
                case "EventRegister":
                    Invoke_EventRegister(host, registers, memory);
                    return true;
                case "EventUnregister":
                    Invoke_EventUnregister(host, registers, memory);
                    return true;
                case "EventWrite":
                    Invoke_EventWrite(host, registers, memory);
                    return true;
                case "EventWriteTransfer":
                    Invoke_EventWriteTransfer(host, registers, memory);
                    return true;
                case "OpenProcessToken":
                    Invoke_OpenProcessToken(host, registers, memory);
                    return true;
                case "OpenThreadToken":
                    Invoke_OpenThreadToken(host, registers, memory);
                    return true;
                case "SetThreadToken":
                    Invoke_SetThreadToken(host, registers, memory);
                    return true;
                case "RevertToSelf":
                    Invoke_RevertToSelf(host, registers, memory);
                    return true;
                case "GetTokenInformation":
                    Invoke_GetTokenInformation(host, registers, memory);
                    return true;
                case "AdjustTokenPrivileges":
                    Invoke_AdjustTokenPrivileges(host, registers, memory);
                    return true;
                case "LookupPrivilegeValueW":
                    Invoke_LookupPrivilegeValueW(host, registers, memory);
                    return true;
                case "GetSidSubAuthorityCount":
                    Invoke_GetSidSubAuthorityCount(host, registers, memory);
                    return true;
                case "GetSidSubAuthority":
                    Invoke_GetSidSubAuthority(host, registers, memory);
                    return true;
                case "SetKernelObjectSecurity":
                    Invoke_SetKernelObjectSecurity(host, registers, memory);
                    return true;
                case "RoInitialize":
                    Invoke_RoInitialize(host, registers, memory);
                    return true;
                case "RoUninitialize":
                    Invoke_RoUninitialize(host, registers, memory);
                    return true;
                case "SetErrorInfo":
                    Invoke_SetErrorInfo(host, registers, memory);
                    return true;
                case "GetErrorInfo":
                    Invoke_GetErrorInfo(host, registers, memory);
                    return true;
                case "GetStartupInfoW":
                    Invoke_GetStartupInfoW(host, registers, memory);
                    return true;
                case "GetStartupInfoA":
                    Invoke_GetStartupInfoA(host, registers, memory);
                    return true;
                case "GetFileType":
                    Invoke_GetFileType(host, registers, memory);
                    return true;
                case "GetCommandLineA":
                    Invoke_GetCommandLineA(host, registers, memory);
                    return true;
                case "SetFilePointerEx":
                    Invoke_SetFilePointerEx(host, registers, memory);
                    return true;
                case "LoadStringW":
                    Invoke_LoadStringW(host, registers, memory);
                    return true;
                case "GetFileVersionInfoSizeExW":
                    Invoke_GetFileVersionInfoSizeExW(host, registers, memory);
                    return true;
                case "GetFileVersionInfoSizeW":
                    Invoke_GetFileVersionInfoSizeW(host, registers, memory);
                    return true;
                case "GetFileVersionInfoExW":
                    Invoke_GetFileVersionInfoExW(host, registers, memory);
                    return true;
                case "GetFileVersionInfoW":
                    Invoke_GetFileVersionInfoW(host, registers, memory);
                    return true;
                case "VerQueryValueW":
                    Invoke_VerQueryValueW(host, registers, memory);
                    return true;
                case "RtlDllShutdownInProgress":
                    Invoke_RtlDllShutdownInProgress(host, registers, memory);
                    return true;
                case "RuntimeSpyContext_QueryInterface":
                    Invoke_RuntimeSpyContext_QueryInterface(host, registers, memory);
                    return true;
                case "RuntimeSpyContext_AddRef":
                    Invoke_RuntimeSpyContext_AddRef(host, registers, memory);
                    return true;
                case "RuntimeSpyContext_Release":
                    Invoke_RuntimeSpyContext_Release(host, registers, memory);
                    return true;
                case "GetSystemDefaultLocaleName":
                    Invoke_GetSystemDefaultLocaleName(host, registers, memory);
                    return true;
                case "GetUserPreferredUILanguages":
                    Invoke_GetUserPreferredUILanguages(host, registers, memory);
                    return true;
                case "ResolveLocaleName":
                    Invoke_ResolveLocaleName(host, registers, memory);
                    return true;
                case "IsValidLocaleName":
                    Invoke_IsValidLocaleName(host, registers, memory);
                    return true;
                case "LocaleNameToLCID":
                    Invoke_LocaleNameToLCID(host, registers, memory);
                    return true;
                case "LCIDToLocaleName":
                    Invoke_LCIDToLocaleName(host, registers, memory);
                    return true;
                case "GetNLSVersionEx":
                    Invoke_GetNLSVersionEx(host, registers, memory);
                    return true;
                case "CompareStringEx":
                    Invoke_CompareStringEx(host, registers, memory);
                    return true;
                case "FindNLSStringEx":
                    Invoke_FindNLSStringEx(host, registers, memory);
                    return true;
                case "CompareStringOrdinal":
                    Invoke_CompareStringOrdinal(host, registers, memory);
                    return true;
                default:
                    return false;
            }
        }

        public static bool Contains(string name) {
            switch (name) {
                case "DebugBreak":
                case "ExitProcess":
                case "GetStdHandle":
                case "WriteFile":
                case "ReadFile":
                case "CreateFileW":
                case "CreateFileA":
                case "CloseHandle":
                case "GetFileSize":
                case "SetFilePointer":
                case "FlushFileBuffers":
                case "DeleteFileW":
                case "DeleteFileA":
                case "GetFullPathNameW":
                case "DuplicateHandle":
                case "GetCurrentProcess":
                case "VirtualAlloc":
                case "VirtualFree":
                case "VirtualProtect":
                case "VirtualQuery":
                case "GetSystemInfo":
                case "AddVectoredExceptionHandler":
                case "RemoveVectoredExceptionHandler":
                case "RaiseException":
                case "SetUnhandledExceptionFilter":
                case "RtlCaptureContext":
                case "RtlPcToFileHeader":
                case "RtlLookupFunctionEntry":
                case "RtlVirtualUnwind":
                case "RtlUnwind":
                case "RtlUnwindEx":
                case "GetProcessHeap":
                case "HeapCreate":
                case "HeapDestroy":
                case "HeapAlloc":
                case "HeapFree":
                case "HeapReAlloc":
                case "HeapSize":
                case "GetLastError":
                case "SetLastError":
                case "LoadLibraryW":
                case "LoadLibraryA":
                case "LoadLibraryExW":
                case "LoadLibraryExA":
                case "FreeLibrary":
                case "GetProcAddress":
                case "GetModuleHandleW":
                case "GetModuleHandleExW":
                case "GetModuleFileNameW":
                case "DisableThreadLibraryCalls":
                case "GetEnvironmentVariableW":
                case "SetEnvironmentVariableW":
                case "GetEnvironmentStringsW":
                case "FreeEnvironmentStringsW":
                case "GetCommandLineW":
                case "TlsAlloc":
                case "TlsFree":
                case "TlsGetValue":
                case "TlsSetValue":
                case "FlsAlloc":
                case "FlsFree":
                case "FlsGetValue":
                case "FlsSetValue":
                case "GetCurrentThreadId":
                case "GetCurrentThread":
                case "GetCurrentProcessId":
                case "InitializeCriticalSection":
                case "InitializeCriticalSectionAndSpinCount":
                case "InitializeCriticalSectionEx":
                case "DeleteCriticalSection":
                case "EnterCriticalSection":
                case "TryEnterCriticalSection":
                case "LeaveCriticalSection":
                case "SetCriticalSectionSpinCount":
                case "InitializeSRWLock":
                case "AcquireSRWLockExclusive":
                case "TryAcquireSRWLockExclusive":
                case "AcquireSRWLockShared":
                case "TryAcquireSRWLockShared":
                case "ReleaseSRWLockExclusive":
                case "ReleaseSRWLockShared":
                case "InitializeConditionVariable":
                case "WakeConditionVariable":
                case "WakeAllConditionVariable":
                case "SleepConditionVariableSRW":
                case "SleepConditionVariableCS":
                case "CreateEventW":
                case "OpenEventW":
                case "SetEvent":
                case "ResetEvent":
                case "CreateSemaphoreW":
                case "CreateSemaphoreExW":
                case "OpenSemaphoreW":
                case "ReleaseSemaphore":
                case "WaitForSingleObject":
                case "WaitForSingleObjectEx":
                case "WaitForMultipleObjects":
                case "WaitForMultipleObjectsEx":
                case "SignalObjectAndWait":
                case "Sleep":
                case "SleepEx":
                case "SwitchToThread":
                case "GetSystemTimeAsFileTime":
                case "GetSystemTimePreciseAsFileTime":
                case "GetSystemTime":
                case "GetLocalTime":
                case "GetTickCount":
                case "GetTickCount64":
                case "QueryPerformanceCounter":
                case "QueryPerformanceFrequency":
                case "QueryThreadCycleTime":
                case "IsProcessorFeaturePresent":
                case "GetCurrentProcessorNumber":
                case "GetCurrentProcessorNumberEx":
                case "GetActiveProcessorGroupCount":
                case "GetNumaProcessorNodeEx":
                case "GetThreadIdealProcessorEx":
                case "SetThreadIdealProcessorEx":
                case "IsDebuggerPresent":
                case "GetLogicalProcessorInformation":
                case "GetLogicalProcessorInformationEx":
                case "GetProcessAffinityMask":
                case "SetThreadAffinityMask":
                case "GetProcessGroupAffinity":
                case "GetThreadGroupAffinity":
                case "SetThreadGroupAffinity":
                case "GlobalMemoryStatusEx":
                case "GetLargePageMinimum":
                case "VerSetConditionMask":
                case "VerifyVersionInfoW":
                case "GetUserDefaultLocaleName":
                case "GetLocaleInfoEx":
                case "GetACP":
                case "GetOEMCP":
                case "GetConsoleCP":
                case "GetConsoleOutputCP":
                case "IsValidCodePage":
                case "GetCPInfo":
                case "GetUserDefaultLCID":
                case "GetSystemDefaultLCID":
                case "MultiByteToWideChar":
                case "WideCharToMultiByte":
                case "LCMapStringEx":
                case "FormatMessageW":
                case "LocalAlloc":
                case "LocalFree":
                case "TerminateProcess":
                case "GetExitCodeProcess":
                case "IsProcessInJob":
                case "SetErrorMode":
                case "GetErrorMode":
                case "FlushInstructionCache":
                case "FlushProcessWriteBuffers":
                case "EncodePointer":
                case "DecodePointer":
                case "WerRegisterRuntimeExceptionModule":
                case "WerUnregisterRuntimeExceptionModule":
                case "SetConsoleCtrlHandler":
                case "RaiseFailFastException":
                case "SetThreadErrorMode":
                case "GetThreadErrorMode":
                case "OutputDebugStringW":
                case "OutputDebugStringA":
                case "InitializeSListHead":
                case "InterlockedPushEntrySList":
                case "InterlockedPopEntrySList":
                case "InterlockedFlushSList":
                case "QueryDepthSList":
                case "VirtualLock":
                case "VirtualUnlock":
                case "VirtualAllocExNuma":
                case "GetNumaHighestNodeNumber":
                case "K32GetProcessMemoryInfo":
                case "GetThreadPriority":
                case "SetThreadPriority":
                case "SetThreadStackGuarantee":
                case "GetEnabledXStateFeatures":
                case "UnhandledExceptionFilter":
                case "QueryInformationJobObject":
                case "CreateFileMappingW":
                case "CreateFileMappingA":
                case "OpenFileMappingW":
                case "MapViewOfFile":
                case "MapViewOfFileEx":
                case "UnmapViewOfFile":
                case "FlushViewOfFile":
                case "CreateMemoryResourceNotification":
                case "QueryMemoryResourceNotification":
                case "GetThreadContext":
                case "SetThreadContext":
                case "InitializeContext":
                case "CopyContext":
                case "LocateXStateFeature":
                case "GetXStateFeaturesMask":
                case "SetXStateFeaturesMask":
                case "RtlRestoreContext":
                case "RtlAddFunctionTable":
                case "RtlInstallFunctionTableCallback":
                case "RtlDeleteFunctionTable":
                case "CreateThread":
                case "ExitThread":
                case "GetExitCodeThread":
                case "GetThreadId":
                case "OpenThread":
                case "SuspendThread":
                case "ResumeThread":
                case "CreateMutexW":
                case "CreateMutexA":
                case "CreateMutexExW":
                case "OpenMutexW":
                case "ReleaseMutex":
                case "QueueUserAPC":
                case "CreateThreadpoolTimer":
                case "SetThreadpoolTimer":
                case "IsThreadpoolTimerSet":
                case "WaitForThreadpoolTimerCallbacks":
                case "CloseThreadpoolTimer":
                case "CreateNamedPipeW":
                case "CreateNamedPipeA":
                case "ConnectNamedPipe":
                case "DisconnectNamedPipe":
                case "WaitNamedPipeW":
                case "SetNamedPipeHandleState":
                case "PeekNamedPipe":
                case "CreatePipe":
                case "GetOverlappedResult":
                case "CancelIoEx":
                case "CancelIo":
                case "ReadFileEx":
                case "WriteFileEx":
                case "CreateProcessW":
                case "CreateProcessA":
                case "GetProcessId":
                case "OpenProcess":
                case "GetCurrentDirectoryW":
                case "SetCurrentDirectoryW":
                case "lstrlenA":
                case "lstrlenW":
                case "WriteConsoleA":
                case "ReadConsoleA":
                case "ReadConsoleW":
                case "WriteConsoleW":
                case "cosh":
                case "cos":
                case "cosf":
                case "ceilf":
                case "ceil":
                case "atanf":
                case "log2":
                case "atan2f":
                case "atan2":
                case "atan":
                case "log2f":
                case "logf":
                case "pow":
                case "log10f":
                case "asinf":
                case "asin":
                case "acosf":
                case "acos":
                case "fma":
                case "fmaf":
                case "powf":
                case "fmodf":
                case "fmod":
                case "roundf":
                case "sin":
                case "exp":
                case "log":
                case "sinf":
                case "sinhf":
                case "sinh":
                case "sqrt":
                case "log10":
                case "round":
                case "expf":
                case "tan":
                case "modf":
                case "atanh":
                case "acosh":
                case "cbrt":
                case "asinh":
                case "asinhf":
                case "modff":
                case "atanhf":
                case "cbrtf":
                case "acoshf":
                case "tanf":
                case "tanh":
                case "tanhf":
                case "coshf":
                case "_initterm_e":
                case "_initterm":
                case "_set_app_type":
                case "_configure_wide_argv":
                case "_initialize_wide_environment":
                case "_get_initial_wide_environment":
                case "__p___argc":
                case "__p___wargv":
                case "_initialize_onexit_table":
                case "_register_onexit_function":
                case "_crt_atexit":
                case "_register_thread_local_exe_atexit_callback":
                case "_seh_filter_exe":
                case "_errno":
                case "exit":
                case "_exit":
                case "_cexit":
                case "_c_exit":
                case "abort":
                case "terminate":
                case "_invalid_parameter_noinfo_noreturn":
                case "_set_new_mode":
                case "_configthreadlocale":
                case "_set_fmode":
                case "__p__commode":
                case "__setusermatherr":
                case "malloc":
                case "calloc":
                case "realloc":
                case "free":
                case "_callnewh":
                case "wcsnlen":
                case "strcpy_s":
                case "_wcsdup":
                case "strcspn":
                case "wcsncmp":
                case "toupper":
                case "_wtoi":
                case "wcstoul":
                case "GetFileAttributesW":
                case "GetFileAttributesExW":
                case "FindFirstFileW":
                case "FindFirstFileExW":
                case "FindNextFileW":
                case "FindClose":
                case "IsWow64Process":
                case "GetStringTypeW":
                case "__acrt_iob_func":
                case "_wfopen":
                case "fclose":
                case "fflush":
                case "setvbuf":
                case "fputwc":
                case "fputws":
                case "fputc":
                case "fputs":
                case "__stdio_common_vfwprintf":
                case "__stdio_common_vfprintf":
                case "__stdio_common_vswprintf":
                case "__stdio_common_vsprintf":
                case "__stdio_common_vswprintf_s":
                case "__stdio_common_vsprintf_s":
                case "RegisterEventSourceW":
                case "ReportEventW":
                case "DeregisterEventSource":
                case "InitOnceExecuteOnce":
                case "GetConsoleMode":
                case "wcslen":
                case "_wcsicmp":
                case "_wcsnicmp":
                case "__stdio_common_vsnwprintf_s":
                case "__stdio_common_vsnprintf_s":
                case "_wfsopen":
                case "_time64":
                case "_gmtime64_s":
                case "wcsftime":
                case "_create_locale":
                case "_free_locale":
                case "frexp":
                case "ilogb":
                case "ilogbf":
                case "floor":
                case "floorf":
                case "sqrtf":
                case "_copysign":
                case "_copysignf":
                case "_finite":
                case "_isnan":
                case "_isnanf":
                case "setlocale":
                case "localeconv":
                case "__pctype_func":
                case "___lc_codepage_func":
                case "___mb_cur_max_func":
                case "___lc_locale_name_func":
                case "_lock_locales":
                case "_unlock_locales":
                case "islower":
                case "isupper":
                case "tolower":
                case "__strncnt":
                case "_configure_narrow_argv":
                case "_initialize_narrow_environment":
                case "_execute_onexit_table":
                case "_seh_filter_dll":
                case "_beginthreadex":
                case "_wcserror":
                case "fgetc":
                case "ungetc":
                case "fread":
                case "fwrite":
                case "fseek":
                case "_fseeki64":
                case "ftell":
                case "_ftelli64":
                case "fgetpos":
                case "fsetpos":
                case "_get_stream_buffer_pointers":
                case "_lock_file":
                case "_unlock_file":
                case "_wremove":
                case "_wrename":
                case "GetFileSizeEx":
                case "CreateDirectoryW":
                case "RemoveDirectoryW":
                case "GetTempPathW":
                case "RegOpenKeyExW":
                case "RegGetValueW":
                case "RegQueryValueExW":
                case "RegCloseKey":
                case "fopen":
                case "_fileno":
                case "_dup":
                case "_setmode":
                case "_fdopen":
                case "_flushall":
                case "_putws":
                case "fgets":
                case "strlen":
                case "strnlen":
                case "strcmp":
                case "strncmp":
                case "wcscmp":
                case "_stricmp":
                case "_strnicmp":
                case "_strdup":
                case "strtok_s":
                case "wcstok_s":
                case "strcat_s":
                case "wcscat_s":
                case "wcscpy_s":
                case "strncat_s":
                case "wcsncat_s":
                case "strncpy_s":
                case "wcsncpy_s":
                case "isalpha":
                case "isdigit":
                case "isspace":
                case "iswascii":
                case "iswspace":
                case "iswupper":
                case "towlower":
                case "towupper":
                case "atol":
                case "_atoi64":
                case "strtoul":
                case "strtoull":
                case "_wcstoui64":
                case "_itow_s":
                case "_ltow_s":
                case "qsort":
                case "_controlfp_s":
                case "_invalid_parameter_noinfo":
                case "GetStringTypeExW":
                case "CoCreateGuid":
                case "CoTaskMemAlloc":
                case "CoTaskMemFree":
                case "CoInitializeEx":
                case "CoUninitialize":
                case "CoGetContextToken":
                case "CoRegisterInitializeSpy":
                case "CoRevokeInitializeSpy":
                case "EventRegister":
                case "EventUnregister":
                case "EventWrite":
                case "EventWriteTransfer":
                case "OpenProcessToken":
                case "OpenThreadToken":
                case "SetThreadToken":
                case "RevertToSelf":
                case "GetTokenInformation":
                case "AdjustTokenPrivileges":
                case "LookupPrivilegeValueW":
                case "GetSidSubAuthorityCount":
                case "GetSidSubAuthority":
                case "SetKernelObjectSecurity":
                case "RoInitialize":
                case "RoUninitialize":
                case "SetErrorInfo":
                case "GetErrorInfo":
                case "GetStartupInfoW":
                case "GetStartupInfoA":
                case "GetFileType":
                case "GetCommandLineA":
                case "SetFilePointerEx":
                case "LoadStringW":
                case "GetFileVersionInfoSizeExW":
                case "GetFileVersionInfoSizeW":
                case "GetFileVersionInfoExW":
                case "GetFileVersionInfoW":
                case "VerQueryValueW":
                case "RtlDllShutdownInProgress":
                case "RuntimeSpyContext_QueryInterface":
                case "RuntimeSpyContext_AddRef":
                case "RuntimeSpyContext_Release":
                case "GetSystemDefaultLocaleName":
                case "GetUserPreferredUILanguages":
                case "ResolveLocaleName":
                case "IsValidLocaleName":
                case "LocaleNameToLCID":
                case "LCIDToLocaleName":
                case "GetNLSVersionEx":
                case "CompareStringEx":
                case "FindNLSStringEx":
                case "CompareStringOrdinal":
                    return true;
                default:
                    return false;
            }
        }

        public static string GetLibrary(string name) {
            switch (name) {
                case "cosh":
                case "cos":
                case "cosf":
                case "ceilf":
                case "ceil":
                case "atanf":
                case "log2":
                case "atan2f":
                case "atan2":
                case "atan":
                case "log2f":
                case "logf":
                case "pow":
                case "log10f":
                case "asinf":
                case "asin":
                case "acosf":
                case "acos":
                case "fma":
                case "fmaf":
                case "powf":
                case "fmodf":
                case "fmod":
                case "roundf":
                case "sin":
                case "exp":
                case "log":
                case "sinf":
                case "sinhf":
                case "sinh":
                case "sqrt":
                case "log10":
                case "round":
                case "expf":
                case "tan":
                case "modf":
                case "atanh":
                case "acosh":
                case "cbrt":
                case "asinh":
                case "asinhf":
                case "modff":
                case "atanhf":
                case "cbrtf":
                case "acoshf":
                case "tanf":
                case "tanh":
                case "tanhf":
                case "coshf":
                case "__setusermatherr":
                case "frexp":
                case "ilogb":
                case "ilogbf":
                case "floor":
                case "floorf":
                case "sqrtf":
                case "_copysign":
                case "_copysignf":
                case "_finite":
                case "_isnan":
                case "_isnanf":
                    return "ucrt-math";
                case "_initterm_e":
                case "_initterm":
                case "_set_app_type":
                case "_configure_wide_argv":
                case "_initialize_wide_environment":
                case "_get_initial_wide_environment":
                case "__p___argc":
                case "__p___wargv":
                case "_initialize_onexit_table":
                case "_register_onexit_function":
                case "_crt_atexit":
                case "_register_thread_local_exe_atexit_callback":
                case "_seh_filter_exe":
                case "_errno":
                case "exit":
                case "_exit":
                case "_cexit":
                case "_c_exit":
                case "abort":
                case "terminate":
                case "_invalid_parameter_noinfo_noreturn":
                case "_configure_narrow_argv":
                case "_initialize_narrow_environment":
                case "_execute_onexit_table":
                case "_seh_filter_dll":
                case "_beginthreadex":
                case "_wcserror":
                case "_controlfp_s":
                case "_invalid_parameter_noinfo":
                    return "ucrt-runtime";
                case "_set_new_mode":
                case "malloc":
                case "calloc":
                case "realloc":
                case "free":
                case "_callnewh":
                    return "ucrt-heap";
                case "_configthreadlocale":
                case "_create_locale":
                case "_free_locale":
                case "setlocale":
                case "localeconv":
                case "__pctype_func":
                case "___lc_codepage_func":
                case "___mb_cur_max_func":
                case "___lc_locale_name_func":
                case "_lock_locales":
                case "_unlock_locales":
                    return "ucrt-locale";
                case "_set_fmode":
                case "__p__commode":
                case "__acrt_iob_func":
                case "_wfopen":
                case "fclose":
                case "fflush":
                case "setvbuf":
                case "fputwc":
                case "fputws":
                case "fputc":
                case "fputs":
                case "__stdio_common_vfwprintf":
                case "__stdio_common_vfprintf":
                case "__stdio_common_vswprintf":
                case "__stdio_common_vsprintf":
                case "__stdio_common_vswprintf_s":
                case "__stdio_common_vsprintf_s":
                case "__stdio_common_vsnwprintf_s":
                case "__stdio_common_vsnprintf_s":
                case "_wfsopen":
                case "fgetc":
                case "ungetc":
                case "fread":
                case "fwrite":
                case "fseek":
                case "_fseeki64":
                case "ftell":
                case "_ftelli64":
                case "fgetpos":
                case "fsetpos":
                case "_get_stream_buffer_pointers":
                case "fopen":
                case "_fileno":
                case "_dup":
                case "_setmode":
                case "_fdopen":
                case "_flushall":
                case "_putws":
                case "fgets":
                    return "ucrt-stdio";
                case "wcsnlen":
                case "strcpy_s":
                case "_wcsdup":
                case "strcspn":
                case "wcsncmp":
                case "toupper":
                case "wcslen":
                case "_wcsicmp":
                case "_wcsnicmp":
                case "islower":
                case "isupper":
                case "tolower":
                case "__strncnt":
                case "strlen":
                case "strnlen":
                case "strcmp":
                case "strncmp":
                case "wcscmp":
                case "_stricmp":
                case "_strnicmp":
                case "_strdup":
                case "strtok_s":
                case "wcstok_s":
                case "strcat_s":
                case "wcscat_s":
                case "wcscpy_s":
                case "strncat_s":
                case "wcsncat_s":
                case "strncpy_s":
                case "wcsncpy_s":
                case "isalpha":
                case "isdigit":
                case "isspace":
                case "iswascii":
                case "iswspace":
                case "iswupper":
                case "towlower":
                case "towupper":
                    return "ucrt-string";
                case "_wtoi":
                case "wcstoul":
                case "atol":
                case "_atoi64":
                case "strtoul":
                case "strtoull":
                case "_wcstoui64":
                case "_itow_s":
                case "_ltow_s":
                    return "ucrt-convert";
                case "RegisterEventSourceW":
                case "ReportEventW":
                case "DeregisterEventSource":
                case "RegOpenKeyExW":
                case "RegGetValueW":
                case "RegQueryValueExW":
                case "RegCloseKey":
                case "EventRegister":
                case "EventUnregister":
                case "EventWrite":
                case "EventWriteTransfer":
                case "OpenProcessToken":
                case "OpenThreadToken":
                case "SetThreadToken":
                case "RevertToSelf":
                case "GetTokenInformation":
                case "AdjustTokenPrivileges":
                case "LookupPrivilegeValueW":
                case "GetSidSubAuthorityCount":
                case "GetSidSubAuthority":
                case "SetKernelObjectSecurity":
                    return "advapi32";
                case "_time64":
                case "_gmtime64_s":
                case "wcsftime":
                    return "ucrt-time";
                case "_lock_file":
                case "_unlock_file":
                case "_wremove":
                case "_wrename":
                    return "ucrt-filesystem";
                case "qsort":
                    return "ucrt-utility";
                case "CoCreateGuid":
                case "CoTaskMemAlloc":
                case "CoTaskMemFree":
                case "CoInitializeEx":
                case "CoUninitialize":
                case "CoGetContextToken":
                case "CoRegisterInitializeSpy":
                case "CoRevokeInitializeSpy":
                case "RuntimeSpyContext_QueryInterface":
                case "RuntimeSpyContext_AddRef":
                case "RuntimeSpyContext_Release":
                    return "ole32";
                case "RoInitialize":
                case "RoUninitialize":
                    return "combase";
                case "SetErrorInfo":
                case "GetErrorInfo":
                    return "oleaut32";
                case "LoadStringW":
                    return "user32";
                case "GetFileVersionInfoSizeExW":
                case "GetFileVersionInfoSizeW":
                case "GetFileVersionInfoExW":
                case "GetFileVersionInfoW":
                case "VerQueryValueW":
                    return "version";
                case "RtlDllShutdownInProgress":
                    return "ntdll";
                default:
                    return Contains(name) ? "kernel32" : null;
            }
        }
    }

    public static class Win32Memory {
        public static uint Add(uint address, uint offset) {
            return checked(address + offset);
        }

        public static uint ReadUInt32(GuestMemory memory, uint address) {
            if (!memory.TryReadUInt32(address, out uint value))
                throw new VMAccessViolationException(address, MemoryAccessKind.Read);
            return value;
        }

        public static ulong ReadUInt64(GuestMemory memory, uint address) {
            if (!memory.TryReadUInt64(address, out ulong value))
                throw new VMAccessViolationException(address, MemoryAccessKind.Read);
            return value;
        }

        public static void WriteBytes(GuestMemory memory, uint address, byte[] data) {
            if (!memory.TryWrite(address, data))
                throw new VMAccessViolationException(address, MemoryAccessKind.Write);
        }
    }
}
