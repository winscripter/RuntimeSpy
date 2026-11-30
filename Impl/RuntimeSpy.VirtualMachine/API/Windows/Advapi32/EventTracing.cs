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
//  Implementation of advapi32.dll's Event Tracing for Windows (ETW) provider functions
//

using System.Buffers.Binary;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // Event Tracing for Windows, as a provider sees it. Providers register, but the VM has
    // no tracing sessions, so no provider is ever enabled (its enable callback is never
    // called), and the events written are dropped, as when nobody listens on Windows.
    public partial class WindowsMethods {
        private const uint ERROR_NO_SYSTEM_RESOURCES = 1450;

        /// <summary>
        /// The most providers registered at once.
        /// </summary>
        private const int MaxEventProviders = 2048;

        /// <summary>
        /// The registered providers' handles.
        /// </summary>
        private readonly HashSet<ulong> eventProviders = new();

        private ulong nextEventProviderHandle = 1;

        /// <summary>
        /// Registers an event provider.
        /// </summary>
        /// <param name="ProviderId">The provider's GUID.</param>
        /// <param name="EnableCallback">Called when a session enables the provider: never, as there are no sessions.</param>
        /// <param name="CallbackContext">Passed to the callback.</param>
        /// <param name="RegHandle">Receives the provider's REGHANDLE, a 64-bit value.</param>
        /// <returns>ERROR_SUCCESS; ERROR_INVALID_PARAMETER for a NULL GUID or handle; ERROR_NO_SYSTEM_RESOURCES when 2048 are registered.</returns>
        /// <exception cref="VMAccessViolationException"><paramref name="RegHandle"/> isn't writable; on Windows the program would crash too.</exception>
        public uint EventRegister(ulong ProviderId, ulong EnableCallback, ulong CallbackContext, ulong RegHandle) {
            if (ProviderId == 0 || RegHandle == 0)
                return ERROR_INVALID_PARAMETER;

            if (eventProviders.Count >= MaxEventProviders)
                return ERROR_NO_SYSTEM_RESOURCES;

            ulong handle = nextEventProviderHandle++;
            Span<byte> bytes = stackalloc byte[8];
            BinaryPrimitives.WriteUInt64LittleEndian(bytes, handle);
            WriteGuestBytes(RegHandle, bytes);
            eventProviders.Add(handle);
            return ERROR_SUCCESS;
        }

        /// <summary>
        /// Unregisters an event provider.
        /// </summary>
        /// <param name="RegHandle">The provider's REGHANDLE.</param>
        /// <returns>ERROR_SUCCESS, or ERROR_INVALID_HANDLE for one that isn't registered.</returns>
        public uint EventUnregister(ulong RegHandle) {
            return eventProviders.Remove(RegHandle) ? ERROR_SUCCESS : ERROR_INVALID_HANDLE;
        }

        /// <summary>
        /// Writes an event. No session listens, so it's dropped.
        /// </summary>
        /// <param name="RegHandle">The provider's REGHANDLE.</param>
        /// <param name="EventDescriptor">The event's EVENT_DESCRIPTOR.</param>
        /// <param name="UserDataCount">How many EVENT_DATA_DESCRIPTORs <paramref name="UserData"/> has.</param>
        /// <param name="UserData">The event's data.</param>
        /// <returns>ERROR_SUCCESS; ERROR_INVALID_HANDLE for a provider that isn't registered; ERROR_INVALID_PARAMETER without a descriptor.</returns>
        public uint EventWrite(ulong RegHandle, ulong EventDescriptor, uint UserDataCount, ulong UserData) {
            return CheckEventWrite(RegHandle, EventDescriptor);
        }

        /// <summary>
        /// Writes an event with activity IDs. No session listens, so it's dropped.
        /// </summary>
        /// <param name="RegHandle">The provider's REGHANDLE.</param>
        /// <param name="EventDescriptor">The event's EVENT_DESCRIPTOR.</param>
        /// <param name="ActivityId">The activity's GUID, or NULL.</param>
        /// <param name="RelatedActivityId">The parent activity's GUID, or NULL.</param>
        /// <param name="UserDataCount">How many EVENT_DATA_DESCRIPTORs <paramref name="UserData"/> has.</param>
        /// <param name="UserData">The event's data.</param>
        /// <returns>ERROR_SUCCESS; ERROR_INVALID_HANDLE for a provider that isn't registered; ERROR_INVALID_PARAMETER without a descriptor.</returns>
        public uint EventWriteTransfer(ulong RegHandle, ulong EventDescriptor, ulong ActivityId, ulong RelatedActivityId, uint UserDataCount, ulong UserData) {
            return CheckEventWrite(RegHandle, EventDescriptor);
        }

        private uint CheckEventWrite(ulong handle, ulong descriptor) {
            if (descriptor == 0)
                return ERROR_INVALID_PARAMETER;

            return eventProviders.Contains(handle) ? ERROR_SUCCESS : ERROR_INVALID_HANDLE;
        }
    }
}
