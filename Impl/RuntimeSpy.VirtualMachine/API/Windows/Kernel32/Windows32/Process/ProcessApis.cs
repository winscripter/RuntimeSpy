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

using RuntimeSpy.VirtualMachine.Memory;
using System.Buffers.Binary;
using System.Numerics;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    public partial class WindowsMethods {
        /// <summary>
        /// STILL_ACTIVE: the exit code of a process or thread that's running.
        /// </summary>
        private const uint STILL_ACTIVE = ProcessObject.StillActive;

        // SetErrorMode flags.
        private const uint SEM_FAILCRITICALERRORS = 0x0001;
        private const uint SEM_NOGPFAULTERRORBOX = 0x0002;
        private const uint SEM_NOALIGNMENTFAULTEXCEPT = 0x0004;
        private const uint SEM_NOOPENFILEERRORBOX = 0x8000;

        private const uint S_OK = 0;
        private const uint E_INVALIDARG = 0x80070057;

        /// <summary>
        /// The process's secret for EncodePointer. Windows picks a random one per process;
        /// the VM's is fixed, so every run of a program behaves the same.
        /// </summary>
        private const ulong PointerCookie = 0x6A09E667F3BCC909;

        private uint errorMode;

        /// <summary>
        /// Ends a process at once, without notifying its DLLs: its threads stop wherever
        /// they are, its handles close, and waits on it are satisfied.
        /// </summary>
        /// <param name="hProcess">The process: its pseudo-handle or a real handle, to this process or another.</param>
        /// <param name="uExitCode">Its exit code.</param>
        /// <returns>
        /// TRUE (ending this process means the call never returns); FALSE with
        /// ERROR_INVALID_HANDLE for a bad handle, ERROR_ACCESS_DENIED for a process that has
        /// already exited.
        /// </returns>
        public bool TerminateProcess(ulong hProcess, uint uExitCode) {
            if (!TryGetProcess(hProcess, out ProcessObject? process)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            if (process == currentProcess) {
                processService.Exit(uExitCode);
                return true;
            }

            if (process.Exited || process.Terminate is null) {
                SetLastError(ERROR_ACCESS_DENIED);
                return false;
            }

            process.Terminate(uExitCode);
            return true;
        }

        /// <summary>
        /// Gets a process's exit code.
        /// </summary>
        /// <param name="hProcess">The process: its pseudo-handle or a real handle, to this process or another.</param>
        /// <param name="lpExitCode">Receives its exit code, or STILL_ACTIVE (259) while it runs.</param>
        /// <returns>Whether it's a process handle; otherwise ERROR_INVALID_HANDLE.</returns>
        /// <exception cref="VMAccessViolationException"><paramref name="lpExitCode"/> isn't writable; on Windows the program would crash too.</exception>
        public bool GetExitCodeProcess(ulong hProcess, ulong lpExitCode) {
            if (!TryGetProcess(hProcess, out ProcessObject? process)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            WriteGuestUInt32(lpExitCode, process.ExitCode);
            return true;
        }

        /// <summary>
        /// Gets a process's ID.
        /// </summary>
        /// <param name="Process">The process: its pseudo-handle or a real handle.</param>
        /// <returns>Its ID, which stays valid after it exits for as long as handles to it are open; 0 with ERROR_INVALID_HANDLE otherwise.</returns>
        public uint GetProcessId(ulong Process) {
            if (!TryGetProcess(Process, out ProcessObject? process)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return 0;
            }

            return process.Id;
        }

        /// <summary>
        /// Opens a handle to a process of the VM by its ID.
        /// </summary>
        /// <param name="dwDesiredAccess">The access wanted; SYNCHRONIZE (or PROCESS_ALL_ACCESS) lets the handle be waited on. Other rights aren't checked.</param>
        /// <param name="bInheritHandle">Ignored: handles are only passed to new processes as standard handles.</param>
        /// <param name="dwProcessId">The process's ID.</param>
        /// <returns>The handle, or NULL with ERROR_INVALID_PARAMETER if no running process has the ID, or ERROR_TOO_MANY_OPEN_FILES.</returns>
        public ulong OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId) {
            ProcessObject? process = dwProcessId == currentProcess.Id ? currentProcess : Namespace.Launcher?.FindProcess(dwProcessId);

            if (process is null) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            return AddObjectHandle(process, WaitableObject.MapAccess(dwDesiredAccess));
        }

        /// <summary>
        /// Whether a process runs in a job. There are no job objects.
        /// </summary>
        /// <param name="ProcessHandle">The process: its pseudo-handle or a real handle.</param>
        /// <param name="JobHandle">NULL for any job; there are no job handles.</param>
        /// <param name="Result">Receives FALSE.</param>
        /// <returns>Whether the handles are valid; otherwise ERROR_INVALID_HANDLE.</returns>
        /// <exception cref="VMAccessViolationException"><paramref name="Result"/> isn't writable; on Windows the program would crash too.</exception>
        public bool IsProcessInJob(ulong ProcessHandle, ulong JobHandle, ulong Result) {
            if (!IsCurrentProcess(ProcessHandle) || JobHandle != 0) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            WriteGuestUInt32(Result, 0);
            return true;
        }

        /// <summary>
        /// Gets information about a job object. There are no job objects, and the process
        /// isn't in a job, so it always fails.
        /// </summary>
        /// <param name="hJob">A job handle, or NULL for the process's own job.</param>
        /// <param name="JobObjectInformationClass">What to get.</param>
        /// <param name="lpJobObjectInformation">Receives it.</param>
        /// <param name="cbJobObjectInformationLength">Its size.</param>
        /// <param name="lpReturnLength">Receives the size written, or NULL.</param>
        /// <returns>FALSE: ERROR_ACCESS_DENIED for NULL (the process has no job), ERROR_INVALID_HANDLE otherwise.</returns>
        public bool QueryInformationJobObject(ulong hJob, uint JobObjectInformationClass, ulong lpJobObjectInformation,
            uint cbJobObjectInformationLength, ulong lpReturnLength) {
            SetLastError(hJob == 0 ? ERROR_ACCESS_DENIED : ERROR_INVALID_HANDLE);
            return false;
        }

        /// <summary>
        /// Sets the process's error mode. SEM_NOALIGNMENTFAULTEXCEPT can't be cleared once set.
        /// </summary>
        /// <param name="uMode">SEM_* flags.</param>
        /// <returns>The previous mode.</returns>
        public uint SetErrorMode(uint uMode) {
            uint previous = errorMode;
            errorMode = uMode | (previous & SEM_NOALIGNMENTFAULTEXCEPT);
            return previous;
        }

        /// <summary>
        /// Gets the process's error mode.
        /// </summary>
        /// <returns>The SEM_* flags.</returns>
        public uint GetErrorMode() => errorMode;

        /// <summary>
        /// Flushes the instruction cache. The VM decodes every instruction from memory as
        /// it runs, so there's nothing to flush.
        /// </summary>
        /// <param name="hProcess">The process: its pseudo-handle or a real handle.</param>
        /// <param name="lpBaseAddress">The range's start; ignored.</param>
        /// <param name="dwSize">The range's size; ignored.</param>
        /// <returns>Whether it's a process handle; otherwise ERROR_INVALID_HANDLE.</returns>
        public bool FlushInstructionCache(ulong hProcess, ulong lpBaseAddress, ulong dwSize) {
            if (!IsCurrentProcess(hProcess)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Makes every processor's writes visible to the others. There's one processor,
        /// and its writes go straight to memory.
        /// </summary>
        public void FlushProcessWriteBuffers() {
        }

        /// <summary>
        /// Encodes a pointer with the process's secret, as Windows does: XOR with the
        /// cookie, then rotate right by its low bits.
        /// </summary>
        /// <param name="Ptr">The pointer.</param>
        /// <returns>The encoded pointer.</returns>
        public ulong EncodePointer(ulong Ptr) {
            if (pointerSize == 4)
                return BitOperations.RotateRight((uint)Ptr ^ unchecked((uint)PointerCookie), (int)(PointerCookie & 0x1F));

            return BitOperations.RotateRight(Ptr ^ PointerCookie, (int)(PointerCookie & 0x3F));
        }

        /// <summary>
        /// Decodes a pointer EncodePointer encoded.
        /// </summary>
        /// <param name="Ptr">The encoded pointer.</param>
        /// <returns>The pointer.</returns>
        public ulong DecodePointer(ulong Ptr) {
            if (pointerSize == 4)
                return BitOperations.RotateLeft((uint)Ptr, (int)(PointerCookie & 0x1F)) ^ unchecked((uint)PointerCookie);

            return BitOperations.RotateLeft(Ptr, (int)(PointerCookie & 0x3F)) ^ PointerCookie;
        }

        /// <summary>
        /// Registers a module for Windows Error Reporting to call when the process crashes.
        /// The VM doesn't report errors, so nothing is ever called.
        /// </summary>
        /// <param name="pwszOutOfProcessCallbackDll">The module's path.</param>
        /// <param name="pContext">Passed to the module.</param>
        /// <returns>S_OK, or E_INVALIDARG without a path.</returns>
        public uint WerRegisterRuntimeExceptionModule(ulong pwszOutOfProcessCallbackDll, ulong pContext) {
            return pwszOutOfProcessCallbackDll == 0 ? E_INVALIDARG : S_OK;
        }

        /// <inheritdoc cref="WerRegisterRuntimeExceptionModule"/>
        public uint WerUnregisterRuntimeExceptionModule(ulong pwszOutOfProcessCallbackDll, ulong pContext) {
            return pwszOutOfProcessCallbackDll == 0 ? E_INVALIDARG : S_OK;
        }

        /// <summary>
        /// Gets how the process was started: on its standard handles (STARTF_USESTDHANDLES),
        /// with no window settings, desktop or title.
        /// </summary>
        /// <param name="lpStartupInfo">Receives a STARTUPINFOW.</param>
        /// <exception cref="VMAccessViolationException"><paramref name="lpStartupInfo"/> isn't writable; on Windows the program would crash too.</exception>
        public void GetStartupInfoW(ulong lpStartupInfo) {
            WriteStartupInfo(lpStartupInfo);
        }

        /// <inheritdoc cref="GetStartupInfoW"/>
        public void GetStartupInfoA(ulong lpStartupInfo) {
            WriteStartupInfo(lpStartupInfo);
        }

        /// <summary>
        /// Writes a STARTUPINFO (the A and W ones are laid out alike): cb, three string
        /// pointers, eight DWORDs (dwFlags last), wShowWindow, cbReserved2, lpReserved2,
        /// then the three standard handles.
        /// </summary>
        private void WriteStartupInfo(ulong address) {
            const uint STARTF_USESTDHANDLES = 0x100;

            int size = pointerSize == 8 ? 104 : 68;
            int flagsOffset = pointerSize == 8 ? 60 : 44;
            int handlesOffset = pointerSize == 8 ? 80 : 56;

            Span<byte> info = stackalloc byte[104];
            info.Clear();
            info = info.Slice(0, size);

            BinaryPrimitives.WriteUInt32LittleEndian(info, (uint)size);
            BinaryPrimitives.WriteUInt32LittleEndian(info.Slice(flagsOffset), STARTF_USESTDHANDLES);

            ulong[] standard = { stdInputHandle, stdOutputHandle, stdErrorHandle };

            for (int i = 0; i < standard.Length; i++) {
                if (pointerSize == 8)
                    BinaryPrimitives.WriteUInt64LittleEndian(info.Slice(handlesOffset + (i * 8)), standard[i]);
                else
                    BinaryPrimitives.WriteUInt32LittleEndian(info.Slice(handlesOffset + (i * 4)), (uint)standard[i]);
            }

            if (!memory.TryWrite(address, info))
                throw new VMAccessViolationException(address, MemoryAccessKind.Write);
        }

        /// <summary>
        /// Tells whether a process runs under WOW64 (a 32-bit program on 64-bit Windows).
        /// None does: a 32-bit program sees a 32-bit system (GetNativeSystemInfo reports an
        /// x86 processor), and a 64-bit program a 64-bit one.
        /// </summary>
        /// <param name="hProcess">The process: its pseudo-handle or a real handle.</param>
        /// <param name="Wow64Process">Receives FALSE.</param>
        /// <returns>Whether it's a process handle; otherwise ERROR_INVALID_HANDLE, or ERROR_NOACCESS if <paramref name="Wow64Process"/> isn't writable.</returns>
        public bool IsWow64Process(ulong hProcess, ulong Wow64Process) {
            if (!TryGetProcess(hProcess, out _)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            if (!memory.TryWriteUInt32(Wow64Process, 0)) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            return true;
        }
    }
}
