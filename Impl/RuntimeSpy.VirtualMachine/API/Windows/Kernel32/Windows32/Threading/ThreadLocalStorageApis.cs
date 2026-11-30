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

namespace RuntimeSpy.VirtualMachine.API.Windows {
    public partial class WindowsMethods {
        private const uint ERROR_NO_MORE_ITEMS = 259;

        /// <summary>
        /// TLS_OUT_OF_INDEXES and FLS_OUT_OF_INDEXES.
        /// </summary>
        private const uint OUT_OF_INDEXES = 0xFFFFFFFF;

        /// <summary>
        /// Allocates a thread-local storage index. Its value starts as NULL.
        /// </summary>
        /// <returns>The index, or TLS_OUT_OF_INDEXES with ERROR_NO_MORE_ITEMS (or ERROR_NOT_ENOUGH_MEMORY).</returns>
        public uint TlsAlloc() {
            uint error = tls.TryAllocateTls(out uint index);

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                return OUT_OF_INDEXES;
            }

            return index;
        }

        /// <summary>
        /// Frees a thread-local storage index.
        /// </summary>
        /// <param name="dwTlsIndex">The index.</param>
        /// <returns>Whether it was allocated; otherwise ERROR_INVALID_PARAMETER.</returns>
        public bool TlsFree(uint dwTlsIndex) {
            if (!tls.FreeTls(dwTlsIndex)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Gets the calling thread's value of a thread-local storage index.
        /// </summary>
        /// <param name="dwTlsIndex">The index.</param>
        /// <returns>
        /// The value. As on Windows, success clears the last error, since NULL is a valid
        /// value; an index out of range returns NULL with ERROR_INVALID_PARAMETER.
        /// </returns>
        public ulong TlsGetValue(uint dwTlsIndex) {
            if (!tls.TryGetTlsValue(dwTlsIndex, out ulong value)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            SetLastError(ERROR_SUCCESS);
            return value;
        }

        /// <summary>
        /// Sets the calling thread's value of a thread-local storage index.
        /// </summary>
        /// <param name="dwTlsIndex">The index.</param>
        /// <param name="lpTlsValue">The value.</param>
        /// <returns>Whether the index is in range; otherwise ERROR_INVALID_PARAMETER.</returns>
        public bool TlsSetValue(uint dwTlsIndex, ulong lpTlsValue) {
            if (!tls.TrySetTlsValue(dwTlsIndex, lpTlsValue)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Allocates a fiber-local storage index. Its value starts as NULL.
        /// </summary>
        /// <param name="lpCallback">Called with the slot's value when the index is freed, if both aren't NULL.</param>
        /// <returns>The index, or FLS_OUT_OF_INDEXES with ERROR_NO_MORE_ITEMS.</returns>
        public uint FlsAlloc(ulong lpCallback) {
            uint error = tls.TryAllocateFls(lpCallback, out uint index);

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                return OUT_OF_INDEXES;
            }

            return index;
        }

        /// <summary>
        /// Frees a fiber-local storage index. Its callback, if it has one and the value
        /// isn't NULL, runs before FlsFree returns to the program.
        /// </summary>
        /// <param name="dwFlsIndex">The index.</param>
        /// <returns>Whether it was allocated; otherwise ERROR_INVALID_PARAMETER.</returns>
        public bool FlsFree(uint dwFlsIndex) {
            if (!tls.FreeFls(dwFlsIndex)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Gets the running fiber's value of a fiber-local storage index.
        /// </summary>
        /// <param name="dwFlsIndex">The index.</param>
        /// <returns>The value, or NULL with ERROR_INVALID_PARAMETER if the index isn't allocated.</returns>
        public ulong FlsGetValue(uint dwFlsIndex) {
            if (!tls.TryGetFlsValue(dwFlsIndex, out ulong value)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            return value;
        }

        /// <summary>
        /// Sets the running fiber's value of a fiber-local storage index.
        /// </summary>
        /// <param name="dwFlsIndex">The index.</param>
        /// <param name="lpFlsData">The value.</param>
        /// <returns>Whether the index is allocated; otherwise ERROR_INVALID_PARAMETER.</returns>
        public bool FlsSetValue(uint dwFlsIndex, ulong lpFlsData) {
            if (!tls.TrySetFlsValue(dwFlsIndex, lpFlsData)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            return true;
        }
    }
}
