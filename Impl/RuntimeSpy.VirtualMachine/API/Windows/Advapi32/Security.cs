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
//  Implementation of advapi32.dll's access tokens, privileges and SIDs
//

using System.Buffers.Binary;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // Security, of which the VM has none: everything is allowed, and the answers describe an
    // ordinary user.
    //
    // The process has an access token (OpenProcessToken): medium integrity (S-1-16-8192),
    // not elevated. No thread ever impersonates, so OpenThreadToken always fails with
    // ERROR_NO_TOKEN, and SetThreadToken only accepts NULL (stop impersonating). The token
    // holds no privileges: AdjustTokenPrivileges succeeds with ERROR_NOT_ALL_ASSIGNED, as
    // Windows does for privileges a token doesn't have. Object security descriptors are
    // accepted and ignored.
    public partial class WindowsMethods {
        private const uint ERROR_NOT_ALL_ASSIGNED = 1300;
        private const uint ERROR_NO_SUCH_PRIVILEGE = 1313;
        private const uint ERROR_NO_TOKEN = 1008;

        // TOKEN_INFORMATION_CLASS.
        private const int TokenElevationType = 18;
        private const int TokenElevation = 20;
        private const int TokenIntegrityLevel = 25;

        private const uint TokenElevationTypeDefault = 1;
        private const uint SE_GROUP_INTEGRITY = 0x20;

        /// <summary>
        /// SECURITY_MANDATORY_MEDIUM_RID: a standard user's integrity level.
        /// </summary>
        private const uint SECURITY_MANDATORY_MEDIUM_RID = 0x2000;

        /// <summary>
        /// The privileges the VM knows the names of, with their LUIDs as Windows numbers them.
        /// </summary>
        private static readonly Dictionary<string, uint> PrivilegeLuids = new(StringComparer.OrdinalIgnoreCase) {
            ["SeCreateTokenPrivilege"] = 2,
            ["SeAssignPrimaryTokenPrivilege"] = 3,
            ["SeLockMemoryPrivilege"] = 4,
            ["SeIncreaseQuotaPrivilege"] = 5,
            ["SeTcbPrivilege"] = 7,
            ["SeSecurityPrivilege"] = 8,
            ["SeTakeOwnershipPrivilege"] = 9,
            ["SeLoadDriverPrivilege"] = 10,
            ["SeSystemProfilePrivilege"] = 11,
            ["SeSystemtimePrivilege"] = 12,
            ["SeProfileSingleProcessPrivilege"] = 13,
            ["SeIncreaseBasePriorityPrivilege"] = 14,
            ["SeCreatePagefilePrivilege"] = 15,
            ["SeCreatePermanentPrivilege"] = 16,
            ["SeBackupPrivilege"] = 17,
            ["SeRestorePrivilege"] = 18,
            ["SeShutdownPrivilege"] = 19,
            ["SeDebugPrivilege"] = 20,
            ["SeAuditPrivilege"] = 21,
            ["SeSystemEnvironmentPrivilege"] = 22,
            ["SeChangeNotifyPrivilege"] = 23,
            ["SeUndockPrivilege"] = 25,
            ["SeManageVolumePrivilege"] = 28,
            ["SeImpersonatePrivilege"] = 29,
            ["SeCreateGlobalPrivilege"] = 30,
            ["SeIncreaseWorkingSetPrivilege"] = 33,
            ["SeTimeZonePrivilege"] = 34,
            ["SeCreateSymbolicLinkPrivilege"] = 35,
        };

        /// <summary>
        /// Opens the access token of a process: the VM's one kind of token.
        /// </summary>
        /// <param name="ProcessHandle">The process: its pseudo-handle or a real handle.</param>
        /// <param name="DesiredAccess">The access wanted; not checked.</param>
        /// <param name="TokenHandle">Receives the token's handle, for CloseHandle.</param>
        /// <returns>Whether it worked; otherwise ERROR_INVALID_HANDLE, ERROR_NOACCESS, or ERROR_TOO_MANY_OPEN_FILES.</returns>
        public bool OpenProcessToken(ulong ProcessHandle, uint DesiredAccess, ulong TokenHandle) {
            if (!TryGetProcess(ProcessHandle, out _)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            if (!memory.TryWritePointer(TokenHandle, 0, pointerSize)) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            if (!handles.TryAdd(new TokenObject(), HandleAccess.All, out ulong handle)) {
                SetLastError(ERROR_TOO_MANY_OPEN_FILES);
                return false;
            }

            WriteGuestPointer(TokenHandle, handle);
            return true;
        }

        /// <summary>
        /// Opens a thread's impersonation token. No thread impersonates, so there's none.
        /// </summary>
        /// <param name="ThreadHandle">The thread: its pseudo-handle or a real handle.</param>
        /// <param name="DesiredAccess">The access wanted.</param>
        /// <param name="OpenAsSelf">Whether to check access as the process; changes nothing.</param>
        /// <param name="TokenHandle">Receives the token's handle: NULL.</param>
        /// <returns>FALSE: ERROR_NO_TOKEN, or ERROR_INVALID_HANDLE for a handle that isn't a thread's.</returns>
        /// <exception cref="VMAccessViolationException"><paramref name="TokenHandle"/> isn't writable; on Windows the program would crash too.</exception>
        public bool OpenThreadToken(ulong ThreadHandle, uint DesiredAccess, bool OpenAsSelf, ulong TokenHandle) {
            if (!TryGetThread(ThreadHandle, out _)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            WriteGuestPointer(TokenHandle, 0);
            SetLastError(ERROR_NO_TOKEN);
            return false;
        }

        /// <summary>
        /// Sets or removes a thread's impersonation token. Only removing it (NULL) is
        /// supported, which does nothing, as no thread impersonates.
        /// </summary>
        /// <param name="Thread">A pointer to the thread's handle, or NULL for the calling thread.</param>
        /// <param name="Token">The token, or NULL to stop impersonating.</param>
        /// <returns>Whether it worked; ERROR_NOT_SUPPORTED to start impersonating.</returns>
        public bool SetThreadToken(ulong Thread, ulong Token) {
            if (Token != 0) {
                SetLastError(ERROR_NOT_SUPPORTED);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Stops the calling thread impersonating. It never does, so there's nothing to do.
        /// </summary>
        /// <returns>TRUE.</returns>
        public bool RevertToSelf() {
            return true;
        }

        /// <summary>
        /// Gets information about an access token.
        /// </summary>
        /// <param name="TokenHandle">The token.</param>
        /// <param name="TokenInformationClass">
        /// TokenIntegrityLevel (a TOKEN_MANDATORY_LABEL with the SID S-1-16-8192, medium),
        /// TokenElevation (not elevated) or TokenElevationType (TokenElevationTypeDefault).
        /// </param>
        /// <param name="TokenInformation">Receives it.</param>
        /// <param name="TokenInformationLength">The buffer's size in bytes.</param>
        /// <param name="ReturnLength">Receives the size it needs.</param>
        /// <returns>
        /// Whether it worked; otherwise ERROR_INVALID_HANDLE, ERROR_INSUFFICIENT_BUFFER (with
        /// the size needed), ERROR_NOT_SUPPORTED for another class, or ERROR_NOACCESS.
        /// </returns>
        public bool GetTokenInformation(ulong TokenHandle, int TokenInformationClass, ulong TokenInformation, uint TokenInformationLength, ulong ReturnLength) {
            if (!handles.TryGet(TokenHandle, out TokenObject? _)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            Span<byte> data = stackalloc byte[32];
            int size;

            switch (TokenInformationClass) {
                case TokenIntegrityLevel: {
                    // TOKEN_MANDATORY_LABEL { SID_AND_ATTRIBUTES { PSID Sid; DWORD Attributes; } },
                    // then the SID it points to.
                    int labelSize = pointerSize * 2;
                    ulong sid = TokenInformation + (ulong)labelSize;
                    size = labelSize + 12;
                    data.Clear();

                    if (pointerSize == 8)
                        BinaryPrimitives.WriteUInt64LittleEndian(data, sid);
                    else
                        BinaryPrimitives.WriteUInt32LittleEndian(data, (uint)sid);

                    BinaryPrimitives.WriteUInt32LittleEndian(data.Slice(pointerSize), SE_GROUP_INTEGRITY);

                    // S-1-16-8192: revision 1, one subauthority, authority 16 (big-endian), RID.
                    Span<byte> sidBytes = data.Slice(labelSize, 12);
                    sidBytes[0] = 1;
                    sidBytes[1] = 1;
                    sidBytes[7] = 16;
                    BinaryPrimitives.WriteUInt32LittleEndian(sidBytes.Slice(8), SECURITY_MANDATORY_MEDIUM_RID);
                    break;
                }
                case TokenElevation:
                    size = 4;
                    BinaryPrimitives.WriteUInt32LittleEndian(data, 0);
                    break;
                case TokenElevationType:
                    size = 4;
                    BinaryPrimitives.WriteUInt32LittleEndian(data, TokenElevationTypeDefault);
                    break;
                default:
                    SetLastError(ERROR_NOT_SUPPORTED);
                    return false;
            }

            if (!memory.TryWriteUInt32(ReturnLength, (uint)size)) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            if (TokenInformationLength < (uint)size) {
                SetLastError(ERROR_INSUFFICIENT_BUFFER);
                return false;
            }

            if (!memory.TryWrite(TokenInformation, data.Slice(0, size))) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Enables or disables a token's privileges. The token holds none, so nothing changes.
        /// </summary>
        /// <param name="TokenHandle">The token.</param>
        /// <param name="DisableAllPrivileges">Whether to disable them all.</param>
        /// <param name="NewState">The TOKEN_PRIVILEGES to set.</param>
        /// <param name="BufferLength">The size of <paramref name="PreviousState"/>'s buffer.</param>
        /// <param name="PreviousState">Receives the previous state, an empty TOKEN_PRIVILEGES, or NULL.</param>
        /// <param name="ReturnLength">Receives its size, or NULL.</param>
        /// <returns>TRUE with ERROR_NOT_ALL_ASSIGNED, as for privileges a token doesn't have; or FALSE with ERROR_INVALID_HANDLE.</returns>
        public bool AdjustTokenPrivileges(ulong TokenHandle, bool DisableAllPrivileges, ulong NewState, uint BufferLength, ulong PreviousState, ulong ReturnLength) {
            if (!handles.TryGet(TokenHandle, out TokenObject? _)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            // An empty TOKEN_PRIVILEGES: PrivilegeCount 0.
            if (PreviousState != 0 && BufferLength >= 4)
                memory.TryWriteUInt32(PreviousState, 0);

            if (ReturnLength != 0)
                memory.TryWriteUInt32(ReturnLength, 4);

            SetLastError(DisableAllPrivileges ? ERROR_SUCCESS : ERROR_NOT_ALL_ASSIGNED);
            return true;
        }

        /// <summary>
        /// Gets the LUID of a privilege by name.
        /// </summary>
        /// <param name="lpSystemName">The computer, or NULL for this one; another can't be reached.</param>
        /// <param name="lpName">The privilege's name, such as "SeLockMemoryPrivilege".</param>
        /// <param name="lpLuid">Receives its LUID, as Windows numbers it.</param>
        /// <returns>Whether it's a privilege the VM knows; otherwise ERROR_NO_SUCH_PRIVILEGE, RPC_S_SERVER_UNAVAILABLE, or ERROR_NOACCESS.</returns>
        public bool LookupPrivilegeValueW(ulong lpSystemName, ulong lpName, ulong lpLuid) {
            if (lpSystemName != 0 && ReadWideChar(lpSystemName) != 0) {
                SetLastError(RPC_S_SERVER_UNAVAILABLE);
                return false;
            }

            GuestStringStatus status = memory.TryReadWideString(lpName, 64, out string? name);

            if (status == GuestStringStatus.TooLong || (status == GuestStringStatus.Ok && !PrivilegeLuids.ContainsKey(name!))) {
                SetLastError(ERROR_NO_SUCH_PRIVILEGE);
                return false;
            }

            if (status != GuestStringStatus.Ok) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            // LUID { DWORD LowPart; LONG HighPart; }.
            Span<byte> luid = stackalloc byte[8];
            BinaryPrimitives.WriteUInt32LittleEndian(luid, PrivilegeLuids[name!]);

            if (!memory.TryWrite(lpLuid, luid)) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Gets how many subauthorities a SID has.
        /// </summary>
        /// <param name="pSid">The SID.</param>
        /// <returns>The address of its SubAuthorityCount byte.</returns>
        public ulong GetSidSubAuthorityCount(ulong pSid) {
            return pSid + 1;
        }

        /// <summary>
        /// Gets one of a SID's subauthorities.
        /// </summary>
        /// <param name="pSid">The SID.</param>
        /// <param name="nSubAuthority">Which one, from 0.</param>
        /// <returns>The address of that DWORD: after the 8-byte header.</returns>
        public ulong GetSidSubAuthority(ulong pSid, uint nSubAuthority) {
            return pSid + 8 + ((ulong)nSubAuthority * 4);
        }

        /// <summary>
        /// Sets an object's security descriptor. The VM has no security, so it's accepted and ignored.
        /// </summary>
        /// <param name="Handle">The object.</param>
        /// <param name="SecurityInformation">Which parts to set.</param>
        /// <param name="SecurityDescriptor">The SECURITY_DESCRIPTOR.</param>
        /// <returns>Whether it's a handle; otherwise ERROR_INVALID_HANDLE.</returns>
        public bool SetKernelObjectSecurity(ulong Handle, uint SecurityInformation, ulong SecurityDescriptor) {
            if (!IsCurrentProcessPseudoHandle(Handle) && !IsCurrentThreadPseudoHandle(Handle) && !handles.TryGet(Handle, out KernelObject? _)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            return true;
        }
    }

    /// <summary>
    /// An access token: the process's, the only kind there is.
    /// </summary>
    internal sealed class TokenObject : KernelObject {
    }
}
