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
//  Implementation of advapi32.dll's registry functions
//

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // The registry. The VM has an empty one: the predefined root keys (HKEY_LOCAL_MACHINE
    // and the others) exist, and nothing under them, so every subkey and value is missing
    // (ERROR_FILE_NOT_FOUND). Programs treat that as a setting that was never made, as on a
    // freshly installed computer. Nothing can be written to it yet.
    //
    // The registry functions return their error instead of setting the last error.
    public partial class WindowsMethods {
        // The predefined keys: HKEY_CLASSES_ROOT (0x80000000) to
        // HKEY_CURRENT_USER_LOCAL_SETTINGS (0x80000007). A 64-bit program's HKEYs are
        // sign-extended, such as 0xFFFFFFFF80000002 for HKEY_LOCAL_MACHINE.
        private const uint HKEY_CLASSES_ROOT = 0x80000000;
        private const uint HKEY_CURRENT_USER_LOCAL_SETTINGS = 0x80000007;

        // RegGetValue's flags: which value types to accept (RRF_RT_ANY).
        private const uint RRF_RT_ANY = 0x0000FFFF;

        /// <summary>
        /// Opens a registry key.
        /// </summary>
        /// <param name="hKey">An open key: one of the predefined keys.</param>
        /// <param name="lpSubKey">The subkey's path, or NULL or "" for <paramref name="hKey"/> itself.</param>
        /// <param name="ulOptions">0 or REG_OPTION_OPEN_LINK.</param>
        /// <param name="samDesired">The access wanted; not checked.</param>
        /// <param name="phkResult">Receives the key.</param>
        /// <returns>
        /// ERROR_SUCCESS for <paramref name="hKey"/> itself; ERROR_FILE_NOT_FOUND for any
        /// subkey, since the registry is empty; ERROR_INVALID_HANDLE for a key that isn't
        /// open; ERROR_INVALID_PARAMETER without <paramref name="phkResult"/>.
        /// </returns>
        /// <exception cref="VMAccessViolationException">An argument isn't accessible; on Windows the program would crash too.</exception>
        public uint RegOpenKeyExW(ulong hKey, ulong lpSubKey, uint ulOptions, uint samDesired, ulong phkResult) {
            if (phkResult == 0)
                return ERROR_INVALID_PARAMETER;

            WriteGuestPointer(phkResult, 0);

            if (!IsPredefinedKey(hKey))
                return ERROR_INVALID_HANDLE;

            if (lpSubKey != 0 && ReadWideChar(lpSubKey) != 0)
                return ERROR_FILE_NOT_FOUND;

            WriteGuestPointer(phkResult, hKey);
            return ERROR_SUCCESS;
        }

        /// <summary>
        /// Reads a registry value.
        /// </summary>
        /// <param name="hkey">An open key: one of the predefined keys.</param>
        /// <param name="lpSubKey">A subkey to read it from, or NULL.</param>
        /// <param name="lpValue">The value's name, or NULL for the default value.</param>
        /// <param name="dwFlags">The RRF_RT_* types to accept, and other RRF_* flags.</param>
        /// <param name="pdwType">Receives the value's type, or NULL.</param>
        /// <param name="pvData">Receives its data, or NULL.</param>
        /// <param name="pcbData">The data buffer's size in bytes, and receives the data's; or NULL.</param>
        /// <returns>ERROR_FILE_NOT_FOUND, since the registry is empty; ERROR_INVALID_HANDLE for a key that isn't open; ERROR_INVALID_PARAMETER without a type to accept.</returns>
        public uint RegGetValueW(ulong hkey, ulong lpSubKey, ulong lpValue, uint dwFlags, ulong pdwType, ulong pvData, ulong pcbData) {
            if ((dwFlags & RRF_RT_ANY) == 0)
                return ERROR_INVALID_PARAMETER;

            return IsPredefinedKey(hkey) ? ERROR_FILE_NOT_FOUND : ERROR_INVALID_HANDLE;
        }

        /// <summary>
        /// Reads a registry value of a key.
        /// </summary>
        /// <param name="hKey">An open key: one of the predefined keys.</param>
        /// <param name="lpValueName">The value's name, or NULL for the default value.</param>
        /// <param name="lpReserved">Must be NULL.</param>
        /// <param name="lpType">Receives the value's type, or NULL.</param>
        /// <param name="lpData">Receives its data, or NULL.</param>
        /// <param name="lpcbData">The data buffer's size in bytes, and receives the data's; or NULL.</param>
        /// <returns>ERROR_FILE_NOT_FOUND, since the registry is empty; ERROR_INVALID_HANDLE for a key that isn't open; ERROR_INVALID_PARAMETER if <paramref name="lpReserved"/> isn't NULL.</returns>
        public uint RegQueryValueExW(ulong hKey, ulong lpValueName, ulong lpReserved, ulong lpType, ulong lpData, ulong lpcbData) {
            if (lpReserved != 0)
                return ERROR_INVALID_PARAMETER;

            return IsPredefinedKey(hKey) ? ERROR_FILE_NOT_FOUND : ERROR_INVALID_HANDLE;
        }

        /// <summary>
        /// Closes a registry key. The predefined keys are always open; closing one does nothing.
        /// </summary>
        /// <param name="hKey">The key.</param>
        /// <returns>ERROR_SUCCESS, or ERROR_INVALID_HANDLE for a key that isn't open.</returns>
        public uint RegCloseKey(ulong hKey) {
            return IsPredefinedKey(hKey) ? ERROR_SUCCESS : ERROR_INVALID_HANDLE;
        }

        /// <summary>
        /// Whether an HKEY is one of the predefined keys, in its 32-bit or sign-extended 64-bit form.
        /// </summary>
        private bool IsPredefinedKey(ulong key) {
            ulong high = key >> 32;

            if (high != 0 && (pointerSize == 4 || high != 0xFFFFFFFF))
                return false;

            uint low = (uint)key;
            return low >= HKEY_CLASSES_ROOT && low <= HKEY_CURRENT_USER_LOCAL_SETTINGS;
        }
    }
}
