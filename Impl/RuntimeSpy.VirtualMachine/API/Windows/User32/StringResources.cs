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
//  Implementation of user32.dll's LoadStringW, and reading resources of mapped modules
//

using System.Buffers.Binary;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // String resources (RT_STRING), from a loaded module or a file mapped as a data file
    // (LoadLibraryEx with LOAD_LIBRARY_AS_DATAFILE). Strings are stored 16 to a block:
    // string n is in block n / 16 + 1, at index n % 16, each a WORD length then that many
    // UTF-16 characters. The resource of the first language the module has is used.
    public partial class WindowsMethods {
        private const uint RT_STRING = 6;
        // ERROR_RESOURCE_TYPE_NOT_FOUND (1813) is in FormatMessage.cs.
        private const uint ERROR_RESOURCE_DATA_NOT_FOUND = 1812;
        private const uint ERROR_RESOURCE_NAME_NOT_FOUND = 1814;

        /// <summary>
        /// Loads a string resource.
        /// </summary>
        /// <param name="hInstance">The module (or data file) with the resource, or NULL for the executable.</param>
        /// <param name="uID">The string's ID.</param>
        /// <param name="lpBuffer">
        /// Receives the string, terminated; or, if <paramref name="cchBufferMax"/> is 0, a
        /// pointer to it in the module's read-only resource data (not terminated).
        /// </param>
        /// <param name="cchBufferMax">The buffer's size in characters, or 0 for a pointer.</param>
        /// <returns>
        /// The string's length in characters (what was copied, without the terminator); 0 if
        /// it doesn't exist or is empty, with ERROR_RESOURCE_TYPE_NOT_FOUND or
        /// ERROR_RESOURCE_NAME_NOT_FOUND; or 0 with ERROR_INVALID_PARAMETER or ERROR_NOACCESS.
        /// </returns>
        public int LoadStringW(ulong hInstance, uint uID, ulong lpBuffer, int cchBufferMax) {
            if (lpBuffer == 0 || cchBufferMax < 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            if (!TryFindModuleResource(hInstance, RT_STRING, (uID >> 4) + 1, out ulong block, out uint blockSize)) {
                SetLastError(ERROR_RESOURCE_NAME_NOT_FOUND);
                return 0;
            }

            // Walk to the string's index in its block.
            ulong position = 0;
            Span<byte> word = stackalloc byte[2];
            int length = 0;

            for (uint index = 0; ; index++) {
                if (position + 2 > blockSize || !memory.TryRead(block + position, word)) {
                    SetLastError(ERROR_RESOURCE_NAME_NOT_FOUND);
                    return 0;
                }

                length = BinaryPrimitives.ReadUInt16LittleEndian(word);

                if (index == (uID & 15))
                    break;

                position += 2 + ((ulong)length * 2);
            }

            ulong text = block + position + 2;

            if (length == 0 || position + 2 + ((ulong)length * 2) > blockSize) {
                SetLastError(ERROR_RESOURCE_NAME_NOT_FOUND);
                return 0;
            }

            if (cchBufferMax == 0) {
                if (!memory.TryWritePointer(lpBuffer, text, pointerSize)) {
                    SetLastError(ERROR_NOACCESS);
                    return 0;
                }

                return length;
            }

            int copied = Math.Min(length, cchBufferMax - 1);

            for (int i = 0; i < copied; i++)
                WriteWideChar(lpBuffer + ((ulong)i * 2), ReadWideChar(text + ((ulong)i * 2)));

            WriteWideChar(lpBuffer + ((ulong)copied * 2), 0);
            return copied;
        }

        /// <summary>
        /// Finds a resource of a module or data file, in the first language it has.
        /// </summary>
        /// <param name="module">The module's handle, a data file's, or 0 for the executable.</param>
        /// <param name="type">The type's ID.</param>
        /// <param name="name">The name's ID, or null for the type's first resource.</param>
        /// <param name="address">Where the resource's data is mapped.</param>
        /// <param name="size">Its size in bytes.</param>
        /// <returns>Whether there is one.</returns>
        private bool TryFindModuleResource(ulong module, uint type, uint? name, out ulong address, out uint size) {
            address = 0;
            size = 0;

            if (!modules.TryGetResourceImage(module, out ulong imageBase))
                return false;

            Memory.VirtualMemory space = memory.AddressSpace;
            PeImageLoader.RvaReader read = (rva, destination) => space.TryReadPrivileged(imageBase + rva, destination);

            if (!PeImageLoader.TryGetResourceDirectory(read, out uint directoryRva, out uint directorySize) ||
                !PeImageLoader.TryFindResource(read, directoryRva, directorySize, type, name, out uint dataRva, out size))
                return false;

            address = imageBase + dataRva;
            return true;
        }
    }
}
