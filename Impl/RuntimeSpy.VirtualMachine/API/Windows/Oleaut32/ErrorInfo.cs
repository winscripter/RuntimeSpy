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
//  Implementation of oleaut32.dll's error info (SetErrorInfo, GetErrorInfo)
//

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // COM error info: each thread has one IErrorInfo, or none, describing its last error.
    //
    // The objects are the program's own COM objects, so their reference counts are kept as
    // COM does, by calling their AddRef and Release (vtable slots 1 and 2) as guest calls:
    // SetErrorInfo takes a reference to the new object and drops the one to the old, and
    // GetErrorInfo hands the thread's reference to the caller and clears it. A thread's
    // reference is dropped without calling Release when it exits.
    public partial class WindowsMethods {
        /// <summary>
        /// Each thread's error object, by thread ID.
        /// </summary>
        private readonly Dictionary<uint, ulong> errorInfos = new();

        /// <summary>
        /// Sets the calling thread's error object.
        /// </summary>
        /// <param name="dwReserved">Must be 0.</param>
        /// <param name="perrinfo">The IErrorInfo, or NULL to clear it.</param>
        /// <returns>S_OK, or E_INVALIDARG if <paramref name="dwReserved"/> isn't 0.</returns>
        /// <exception cref="VMAccessViolationException">An object's vtable isn't readable; on Windows the program would crash too.</exception>
        public uint SetErrorInfo(uint dwReserved, ulong perrinfo) {
            if (dwReserved != 0)
                return E_INVALIDARG;

            uint thread = processService.CurrentThreadId;
            errorInfos.TryGetValue(thread, out ulong old);

            if (old == perrinfo)
                return S_OK;

            List<GuestCall> calls = new();

            if (perrinfo != 0) {
                calls.Add(ComMethodCall(perrinfo, 1)); // AddRef
                errorInfos[thread] = perrinfo;
            } else {
                errorInfos.Remove(thread);
            }

            if (old != 0)
                calls.Add(ComMethodCall(old, 2)); // Release

            if (calls.Count > 0)
                QueueGuestCalls?.Invoke(calls, () => SetReturnValue(S_OK));

            return S_OK;
        }

        /// <summary>
        /// Gets the calling thread's error object, and clears it: the caller gets its reference.
        /// </summary>
        /// <param name="dwReserved">Must be 0.</param>
        /// <param name="pperrinfo">Receives the IErrorInfo, or NULL if there's none.</param>
        /// <returns>S_OK; S_FALSE if there's none; E_INVALIDARG for a NULL pointer or a nonzero <paramref name="dwReserved"/>.</returns>
        /// <exception cref="VMAccessViolationException"><paramref name="pperrinfo"/> isn't writable; on Windows the program would crash too.</exception>
        public uint GetErrorInfo(uint dwReserved, ulong pperrinfo) {
            if (dwReserved != 0 || pperrinfo == 0)
                return E_INVALIDARG;

            if (!errorInfos.Remove(processService.CurrentThreadId, out ulong errorInfo)) {
                WriteGuestPointer(pperrinfo, 0);
                return S_FALSE;
            }

            WriteGuestPointer(pperrinfo, errorInfo);
            return S_OK;
        }

        /// <summary>
        /// A guest call of a COM object's method with no arguments but the object itself.
        /// </summary>
        /// <param name="instance">The object: its first field is its vtable.</param>
        /// <param name="slot">The method's index in the vtable: 1 for AddRef, 2 for Release.</param>
        /// <exception cref="VMAccessViolationException">The vtable isn't readable.</exception>
        private GuestCall ComMethodCall(ulong instance, int slot) {
            ulong vtable = ReadGuestPointer(instance);
            ulong method = ReadGuestPointer(vtable + ((ulong)slot * (ulong)pointerSize));
            return new GuestCall(method, new[] { instance }, mustSucceed: false);
        }
    }
}
