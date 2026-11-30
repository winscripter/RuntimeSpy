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
using System.Diagnostics.CodeAnalysis;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    public partial class WindowsMethods {
        /// <summary>
        /// Creates an event, or opens the existing event of that name.
        /// </summary>
        /// <param name="lpEventAttributes">Security attributes; ignored, since there are no child processes to inherit handles.</param>
        /// <param name="bManualReset">Whether it stays signaled until reset, instead of resetting when one wait is satisfied.</param>
        /// <param name="bInitialState">Whether it starts signaled.</param>
        /// <param name="lpName">The event's name, or NULL for an unnamed one.</param>
        /// <returns>
        /// A handle with full access, or NULL with the last error set. If an event of that
        /// name exists, the handle refers to it, the other arguments are ignored and the
        /// last error is ERROR_ALREADY_EXISTS; otherwise it's ERROR_SUCCESS. A name taken by
        /// an object of another type fails with ERROR_INVALID_HANDLE.
        /// </returns>
        public ulong CreateEventW(ulong lpEventAttributes, bool bManualReset, bool bInitialState, ulong lpName) {
            return CreateNamedObject(lpName, HandleAccess.All, () => new EventObject(bManualReset, bInitialState));
        }

        /// <summary>
        /// Opens an existing named event.
        /// </summary>
        /// <param name="dwDesiredAccess">SYNCHRONIZE to wait on it, EVENT_MODIFY_STATE to set or reset it, or EVENT_ALL_ACCESS.</param>
        /// <param name="bInheritHandle">Ignored, since there are no child processes.</param>
        /// <param name="lpName">The event's name.</param>
        /// <returns>
        /// A handle, or NULL: ERROR_FILE_NOT_FOUND if there's no such object,
        /// ERROR_INVALID_HANDLE if it isn't an event.
        /// </returns>
        public ulong OpenEventW(uint dwDesiredAccess, bool bInheritHandle, ulong lpName) {
            return OpenNamedObject<EventObject>(dwDesiredAccess, lpName);
        }

        /// <summary>
        /// Signals an event. Auto-reset events stay signaled until a wait is satisfied.
        /// </summary>
        /// <param name="hEvent">The event; the handle needs EVENT_MODIFY_STATE.</param>
        /// <returns>Whether it succeeded.</returns>
        public bool SetEvent(ulong hEvent) {
            if (!TryGetEventToModify(hEvent, out EventObject? obj))
                return false;

            obj.Signaled = true;
            waits.Notify();
            return true;
        }

        /// <summary>
        /// Resets an event to not signaled.
        /// </summary>
        /// <param name="hEvent">The event; the handle needs EVENT_MODIFY_STATE.</param>
        /// <returns>Whether it succeeded.</returns>
        public bool ResetEvent(ulong hEvent) {
            if (!TryGetEventToModify(hEvent, out EventObject? obj))
                return false;

            obj.Signaled = false;
            return true;
        }

        private bool TryGetEventToModify(ulong handle, [NotNullWhen(true)] out EventObject? obj) {
            if (!handles.TryGet(handle, out obj, out HandleAccess access)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            if ((access & HandleAccess.ModifyState) == 0) {
                SetLastError(ERROR_ACCESS_DENIED);
                obj = null;
                return false;
            }

            return true;
        }

        /// <summary>
        /// Creates a kernel object, named or not, or opens the existing one of that name.
        /// </summary>
        /// <typeparam name="T">The object's type.</typeparam>
        /// <param name="lpName">The name, or NULL. An empty name is no name.</param>
        /// <param name="access">What the new handle allows.</param>
        /// <param name="create">Creates the object if there's none of that name; null if it can't, with the last error set.</param>
        /// <param name="ansi">Whether the name is in the ANSI code page rather than UTF-16.</param>
        /// <returns>The handle, or NULL with the last error set; see <see cref="CreateEventW"/>.</returns>
        private ulong CreateNamedObject<T>(ulong lpName, HandleAccess access, Func<T?> create, bool ansi = false) where T : KernelObject {
            if (!TryReadObjectName(lpName, out string? fullName, ansi))
                return 0;

            if (fullName is not null && Namespace.Objects.TryGet(fullName, out KernelObject? existing)) {
                if (existing is not T) {
                    SetLastError(ERROR_INVALID_HANDLE);
                    return 0;
                }

                ulong opened = AddObjectHandle(existing, access);

                if (opened != 0)
                    SetLastError(ERROR_ALREADY_EXISTS);

                return opened;
            }

            T? obj = create();

            if (obj is null)
                return 0;

            if (!handles.TryAdd(obj, access, out ulong handle)) {
                obj.Release();
                SetLastError(ERROR_TOO_MANY_OPEN_FILES);
                return 0;
            }

            if (fullName is not null)
                Namespace.Objects.Add(fullName, obj);

            SetLastError(ERROR_SUCCESS);
            return handle;
        }

        /// <summary>
        /// Opens an existing named kernel object of type <typeparamref name="T"/>, with the access
        /// <paramref name="mapAccess"/> (waitable objects' rights by default) makes of <paramref name="desiredAccess"/>.
        /// </summary>
        private ulong OpenNamedObject<T>(uint desiredAccess, ulong lpName, Func<uint, HandleAccess>? mapAccess = null) where T : KernelObject {
            if (lpName == 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            if (!TryReadObjectName(lpName, out string? fullName))
                return 0;

            if (fullName is null || !Namespace.Objects.TryGet(fullName, out KernelObject? existing)) {
                SetLastError(ERROR_FILE_NOT_FOUND);
                return 0;
            }

            if (existing is not T) {
                SetLastError(ERROR_INVALID_HANDLE);
                return 0;
            }

            return AddObjectHandle(existing, (mapAccess ?? WaitableObject.MapAccess)(desiredAccess));
        }

        /// <summary>
        /// Adds another handle to an existing object.
        /// </summary>
        /// <returns>The handle, or NULL with ERROR_TOO_MANY_OPEN_FILES.</returns>
        private ulong AddObjectHandle(KernelObject obj, HandleAccess access) {
            obj.AddReference();

            if (!handles.TryAdd(obj, access, out ulong handle)) {
                obj.Release();
                SetLastError(ERROR_TOO_MANY_OPEN_FILES);
                return 0;
            }

            return handle;
        }

        /// <summary>
        /// Reads and normalizes an object name. Sets the last error on failure.
        /// </summary>
        /// <param name="lpName">The name, or NULL.</param>
        /// <param name="fullName">The full name, or null for NULL or an empty name.</param>
        /// <param name="ansi">Whether the name is in the ANSI code page rather than UTF-16.</param>
        /// <returns>Whether it's valid.</returns>
        private bool TryReadObjectName(ulong lpName, out string? fullName, bool ansi = false) {
            fullName = null;

            if (lpName == 0)
                return true;

            string? name;
            GuestStringStatus status = ansi
                ? memory.TryReadAnsiString(lpName, NamedObjects.MaxNameLength + 1, out name)
                : memory.TryReadWideString(lpName, NamedObjects.MaxNameLength + 1, out name);

            if (status != GuestStringStatus.Ok) {
                SetLastError(GetStringReadError(status));
                return false;
            }

            if (name!.Length == 0)
                return true;

            uint error = NamedObjects.TryNormalize(name, out string normalized);

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                return false;
            }

            fullName = normalized;
            return true;
        }
    }
}
