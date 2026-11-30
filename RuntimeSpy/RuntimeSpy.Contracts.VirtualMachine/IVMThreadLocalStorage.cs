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

namespace RuntimeSpy.Contracts.VirtualMachine {
    /// <summary>
    /// Dynamic thread-local storage (TLS) and fiber-local storage (FLS) slots of the
    /// process running in the VM.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Slot values are pointer-sized guest values. A slot's value is 0 until the program
    /// sets it, including after a freed index is allocated again.
    /// </para>
    /// <para>
    /// Static TLS (the TLS directory of an image, used by <c>__declspec(thread)</c> and
    /// <c>thread_local</c>) is the loader's job and isn't part of this contract.
    /// </para>
    /// </remarks>
    public interface IVMThreadLocalStorage {
        /// <summary>
        /// Allocates a TLS index.
        /// </summary>
        /// <param name="index">The index, or 0xFFFFFFFF (TLS_OUT_OF_INDEXES).</param>
        /// <returns>0 (ERROR_SUCCESS), ERROR_NO_MORE_ITEMS if every index is in use, or ERROR_NOT_ENOUGH_MEMORY.</returns>
        uint TryAllocateTls(out uint index);

        /// <summary>
        /// Frees a TLS index, clearing its value.
        /// </summary>
        /// <param name="index">The index.</param>
        /// <returns>False if the index isn't allocated.</returns>
        bool FreeTls(uint index);

        /// <summary>
        /// Gets the calling thread's value of a TLS index.
        /// </summary>
        /// <param name="index">The index.</param>
        /// <param name="value">The value, or 0.</param>
        /// <returns>False if the index is out of range.</returns>
        bool TryGetTlsValue(uint index, out ulong value);

        /// <summary>
        /// Sets the calling thread's value of a TLS index.
        /// </summary>
        /// <param name="index">The index.</param>
        /// <param name="value">The value.</param>
        /// <returns>False if the index is out of range.</returns>
        bool TrySetTlsValue(uint index, ulong value);

        /// <summary>
        /// Allocates an FLS index.
        /// </summary>
        /// <param name="callback">
        /// A guest function, <c>void WINAPI Callback(PVOID lpFlsData)</c>, called with the
        /// slot's value when the index is freed and the value isn't NULL; or 0 for none.
        /// </param>
        /// <param name="index">The index, or 0xFFFFFFFF (FLS_OUT_OF_INDEXES).</param>
        /// <returns>0 (ERROR_SUCCESS), or ERROR_NO_MORE_ITEMS if every index is in use.</returns>
        uint TryAllocateFls(ulong callback, out uint index);

        /// <summary>
        /// Frees an FLS index. If it has a callback and a non-NULL value, the callback runs
        /// once the API call that freed it returns.
        /// </summary>
        /// <param name="index">The index.</param>
        /// <returns>False if the index isn't allocated.</returns>
        bool FreeFls(uint index);

        /// <summary>
        /// Gets the running fiber's value of an FLS index.
        /// </summary>
        /// <param name="index">The index.</param>
        /// <param name="value">The value, or 0.</param>
        /// <returns>False if the index isn't allocated.</returns>
        bool TryGetFlsValue(uint index, out ulong value);

        /// <summary>
        /// Sets the running fiber's value of an FLS index.
        /// </summary>
        /// <param name="index">The index.</param>
        /// <param name="value">The value.</param>
        /// <returns>False if the index isn't allocated.</returns>
        bool TrySetFlsValue(uint index, ulong value);
    }
}
