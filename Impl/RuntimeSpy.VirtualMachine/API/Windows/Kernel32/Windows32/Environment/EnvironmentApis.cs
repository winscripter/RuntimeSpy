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

using System.Text;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    public partial class WindowsMethods {
        private const uint ERROR_ENVVAR_NOT_FOUND = 203;

        /// <summary>
        /// GetCommandLineW's string in guest memory, written on first use.
        /// </summary>
        private ulong commandLineAddress;

        /// <summary>
        /// Gets an environment variable of the VM.
        /// </summary>
        /// <param name="lpName">The variable's name; matched case-insensitively.</param>
        /// <param name="lpBuffer">Receives the value.</param>
        /// <param name="nSize">The buffer's size in characters.</param>
        /// <returns>
        /// The value's length without the terminator; if the buffer is too small, the size
        /// needed including the terminator, and nothing is written; 0 with
        /// ERROR_ENVVAR_NOT_FOUND if the variable isn't set.
        /// </returns>
        public uint GetEnvironmentVariableW(ulong lpName, ulong lpBuffer, uint nSize) {
            GuestStringStatus status = memory.TryReadWideString(lpName, MaxPathChars, out string? name);

            if (status != GuestStringStatus.Ok) {
                SetLastError(status == GuestStringStatus.TooLong ? ERROR_ENVVAR_NOT_FOUND : ERROR_NOACCESS);
                return 0;
            }

            if (!environment.TryGetVariable(name!, out string? value) || value is null) {
                SetLastError(ERROR_ENVVAR_NOT_FOUND);
                return 0;
            }

            uint required = (uint)value.Length + 1;

            if (nSize < required)
                return required;

            byte[] bytes = new byte[required * 2];
            Encoding.Unicode.GetBytes(value, bytes);

            if (!memory.TryWrite(lpBuffer, bytes)) {
                SetLastError(ERROR_NOACCESS);
                return 0;
            }

            return (uint)value.Length;
        }

        /// <summary>
        /// Sets or removes an environment variable of the VM.
        /// </summary>
        /// <param name="lpName">The variable's name.</param>
        /// <param name="lpValue">The new value, or NULL to remove the variable.</param>
        /// <returns>Whether it succeeded; ERROR_INVALID_PARAMETER for a bad name, ERROR_NOT_ENOUGH_MEMORY if the environment would grow too large.</returns>
        public bool SetEnvironmentVariableW(ulong lpName, ulong lpValue) {
            if (memory.TryReadWideString(lpName, MaxPathChars, out string? name) != GuestStringStatus.Ok) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            string? value = null;

            if (lpValue != 0) {
                GuestStringStatus status = memory.TryReadWideString(lpValue, VMEnvironment.MaxValueChars, out value);

                if (status != GuestStringStatus.Ok) {
                    SetLastError(status == GuestStringStatus.TooLong ? ERROR_NOT_ENOUGH_MEMORY : ERROR_NOACCESS);
                    return false;
                }
            }

            if (name!.Length == 0 || name.IndexOf('=', 1) >= 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            if (!environment.TrySetVariable(name, value)) {
                SetLastError(ERROR_NOT_ENOUGH_MEMORY);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Gets a copy of the whole environment: "NAME=VALUE" strings, each terminated by
        /// a NUL, with one more NUL at the end. It's allocated on the process heap.
        /// </summary>
        /// <returns>The block, or NULL if there isn't enough memory.</returns>
        public ulong GetEnvironmentStringsW() {
            StringBuilder block = new();

            foreach (KeyValuePair<string, string> variable in environment.GetVariables())
                block.Append(variable.Key).Append('=').Append(variable.Value).Append('\0');

            block.Append('\0');

            return TryAllocateString(block.ToString(), out ulong address) ? address : 0;
        }

        /// <summary>
        /// Frees a block GetEnvironmentStringsW returned.
        /// </summary>
        /// <param name="penv">The block.</param>
        /// <returns>Whether it was such a block.</returns>
        public bool FreeEnvironmentStringsW(ulong penv) {
            return HeapFree(processHeap, 0, penv);
        }

        /// <summary>
        /// Gets the command line the process was started with. The string stays valid for
        /// the process's lifetime.
        /// </summary>
        /// <returns>The command line, or NULL if there isn't enough memory for it.</returns>
        public ulong GetCommandLineW() {
            if (commandLineAddress == 0 && TryAllocateString(commandLine + "\0", out ulong address))
                commandLineAddress = address;

            return commandLineAddress;
        }

        /// <summary>
        /// Gets the command line the process was started with, in the ANSI code page (1252;
        /// a character it lacks becomes '?'). The string stays valid for the process's lifetime.
        /// </summary>
        /// <returns>The command line, or NULL if there isn't enough memory for it.</returns>
        public ulong GetCommandLineA() {
            if (ansiCommandLineAddress != 0 || !CodePage.TryGet(CodePage.Ansi, out CodePage? ansi))
                return ansiCommandLineAddress;

            byte[] bytes = new byte[commandLine.Length + 1];

            for (int i = 0; i < commandLine.Length; i++)
                bytes[i] = ansi.TryEncode(commandLine[i], out byte b) ? b : (byte)'?';

            if (heaps.TryAllocate(processHeap, (ulong)bytes.Length, false, out ulong address)) {
                if (memory.TryWrite(address, bytes))
                    ansiCommandLineAddress = address;
                else
                    heaps.TryFree(processHeap, address);
            }

            return ansiCommandLineAddress;
        }

        /// <summary>
        /// The ANSI copy of the command line GetCommandLineA returns; 0 until first asked for.
        /// </summary>
        private ulong ansiCommandLineAddress;

        /// <summary>
        /// Copies a UTF-16 string, terminators included, to a new process heap block.
        /// </summary>
        private bool TryAllocateString(string text, out ulong address) {
            byte[] bytes = Encoding.Unicode.GetBytes(text);

            if (!heaps.TryAllocate(processHeap, (ulong)bytes.Length, false, out address))
                return false;

            if (!memory.TryWrite(address, bytes)) {
                heaps.TryFree(processHeap, address);
                address = 0;
                return false;
            }

            return true;
        }
    }
}
