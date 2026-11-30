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
//  Implementation of version.dll
//

using System.Buffers.Binary;
using Zio;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // File version information: a PE file's RT_VERSION resource (a VS_VERSIONINFO tree),
    // read from the file on the VM's disk, copied to the program's buffer, and searched there
    // by VerQueryValueW.
    //
    // A VS_VERSIONINFO node is: WORD wLength (the whole node), WORD wValueLength, WORD wType
    // (1: the value is text, wValueLength in characters; 0: binary, in bytes), the key as a
    // terminated UTF-16 string, padding to 4 bytes, the value, padding, then the child nodes.
    // The root's value is the VS_FIXEDFILEINFO; StringFileInfo and VarFileInfo are children.
    public partial class WindowsMethods {
        private const uint RT_VERSION = 16;

        /// <summary>
        /// The deepest VerQueryValueW path, and the most children of a node it looks at.
        /// </summary>
        private const int MaxVersionDepth = 16;
        private const int MaxVersionChildren = 4096;

        /// <summary>
        /// Gets the size of a file's version information.
        /// </summary>
        /// <param name="dwFlags">FILE_VER_GET_* flags; they change nothing.</param>
        /// <param name="lptstrFilename">The file's path.</param>
        /// <param name="lpdwHandle">Receives 0, or NULL.</param>
        /// <returns>The size in bytes, or 0 with the last error set: ERROR_FILE_NOT_FOUND, ERROR_RESOURCE_DATA_NOT_FOUND for a file that isn't a PE image, ERROR_RESOURCE_TYPE_NOT_FOUND without version information.</returns>
        public uint GetFileVersionInfoSizeExW(uint dwFlags, ulong lptstrFilename, ulong lpdwHandle) {
            if (lpdwHandle != 0)
                memory.TryWriteUInt32(lpdwHandle, 0);

            return TryReadVersionResource(lptstrFilename, out byte[]? data) ? (uint)data.Length : 0;
        }

        /// <inheritdoc cref="GetFileVersionInfoSizeExW"/>
        public uint GetFileVersionInfoSizeW(ulong lptstrFilename, ulong lpdwHandle) {
            return GetFileVersionInfoSizeExW(0, lptstrFilename, lpdwHandle);
        }

        /// <summary>
        /// Copies a file's version information into a buffer, for VerQueryValueW.
        /// </summary>
        /// <param name="dwFlags">FILE_VER_GET_* flags; they change nothing.</param>
        /// <param name="lptstrFilename">The file's path.</param>
        /// <param name="dwHandle">Ignored.</param>
        /// <param name="dwLen">The buffer's size; what doesn't fit is left out.</param>
        /// <param name="lpData">Receives the information.</param>
        /// <returns>Whether it worked; otherwise the last error is set as by GetFileVersionInfoSizeExW, or to ERROR_NOACCESS.</returns>
        public bool GetFileVersionInfoExW(uint dwFlags, ulong lptstrFilename, uint dwHandle, uint dwLen, ulong lpData) {
            if (lpData == 0 || dwLen == 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            if (!TryReadVersionResource(lptstrFilename, out byte[]? data))
                return false;

            if (!memory.TryWrite(lpData, data.AsSpan(0, (int)Math.Min(dwLen, (uint)data.Length)))) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            return true;
        }

        /// <inheritdoc cref="GetFileVersionInfoExW"/>
        public bool GetFileVersionInfoW(ulong lptstrFilename, uint dwHandle, uint dwLen, ulong lpData) {
            return GetFileVersionInfoExW(0, lptstrFilename, dwHandle, dwLen, lpData);
        }

        /// <summary>
        /// Finds a value in version information GetFileVersionInfoW copied.
        /// </summary>
        /// <param name="pBlock">The version information.</param>
        /// <param name="lpSubBlock">The value's path: "\" for the VS_FIXEDFILEINFO, "\VarFileInfo\Translation", "\StringFileInfo\040904B0\FileVersion" and so on. Keys match case-insensitively.</param>
        /// <param name="lplpBuffer">Receives a pointer to the value, in <paramref name="pBlock"/>.</param>
        /// <param name="puLen">Receives its length: in characters for text, in bytes otherwise.</param>
        /// <returns>Whether the value exists.</returns>
        /// <exception cref="VMAccessViolationException">An argument isn't accessible; on Windows the program would crash too.</exception>
        public bool VerQueryValueW(ulong pBlock, ulong lpSubBlock, ulong lplpBuffer, ulong puLen) {
            if (pBlock == 0 || lpSubBlock == 0 || lplpBuffer == 0 || puLen == 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            GuestStringStatus status = memory.TryReadWideString(lpSubBlock, 512, out string? path);

            if (status != GuestStringStatus.Ok) {
                SetLastError(ERROR_RESOURCE_TYPE_NOT_FOUND);
                return false;
            }

            if (!TryReadVersionNode(pBlock, pBlock, ulong.MaxValue, out VersionNode node)) {
                SetLastError(ERROR_RESOURCE_DATA_NOT_FOUND);
                return false;
            }

            string[] keys = path!.Split('\\', StringSplitOptions.RemoveEmptyEntries);

            if (keys.Length > MaxVersionDepth) {
                SetLastError(ERROR_RESOURCE_TYPE_NOT_FOUND);
                return false;
            }

            foreach (string key in keys) {
                if (!TryFindVersionChild(pBlock, node, key, out node)) {
                    SetLastError(ERROR_RESOURCE_TYPE_NOT_FOUND);
                    return false;
                }
            }

            WriteGuestPointer(lplpBuffer, node.Value);
            WriteGuestUInt32(puLen, node.ValueLength);
            return node.ValueLength != 0;
        }

        /// <summary>
        /// Reads a file's RT_VERSION resource (VS_VERSION_INFO, or the first there is) from the VM's disk.
        /// </summary>
        /// <returns>Whether it has one; otherwise the last error is set.</returns>
        private bool TryReadVersionResource(ulong fileNameAddress, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out byte[]? data) {
            data = null;
            GuestStringStatus status = memory.TryReadWideString(fileNameAddress, MaxPathChars, out string? fileName);

            if (status != GuestStringStatus.Ok) {
                SetLastError(GetStringReadError(status));
                return false;
            }

            CallDetail = fileName;
            uint error = TryFindDiskEntry(fileName!, out DiskPath target);

            if (error != ERROR_SUCCESS || target.IsDirectory) {
                SetLastError(error != ERROR_SUCCESS ? error : ERROR_FILE_NOT_FOUND);
                return false;
            }

            PeNet.PeFile pe;

            try {
                pe = new PeNet.PeFile(disk.FileSystem.ReadAllBytes(target.Path));

                if (pe.ImageNtHeaders is null)
                    throw new BadImageFormatException();
            } catch (Exception e) when (e is not OutOfMemoryException) {
                SetLastError(ERROR_RESOURCE_DATA_NOT_FOUND);
                return false;
            }

            PeImageLoader.RvaReader read = PeImageLoader.CreateFileReader(pe);
            (uint directoryRva, uint directorySize) = PeImageLoader.GetResourceDirectory(pe);

            if (!PeImageLoader.TryFindResource(read, directoryRva, directorySize, RT_VERSION, 1, out uint dataRva, out uint size) &&
                !PeImageLoader.TryFindResource(read, directoryRva, directorySize, RT_VERSION, null, out dataRva, out size)) {
                SetLastError(ERROR_RESOURCE_TYPE_NOT_FOUND);
                return false;
            }

            byte[] bytes = new byte[size];

            if (size == 0 || !read(dataRva, bytes)) {
                SetLastError(ERROR_RESOURCE_DATA_NOT_FOUND);
                return false;
            }

            data = bytes;
            return true;
        }

        /// <summary>
        /// Reads the header of the VS_VERSIONINFO node at <paramref name="address"/>.
        /// </summary>
        /// <param name="block">The start of the whole version information, which alignment is relative to.</param>
        /// <param name="address">The node.</param>
        /// <param name="limit">Where its parent ends; the node must end by then.</param>
        /// <param name="node">The node.</param>
        /// <returns>Whether it's a node that fits.</returns>
        private bool TryReadVersionNode(ulong block, ulong address, ulong limit, out VersionNode node) {
            node = default;
            Span<byte> header = stackalloc byte[6];

            if (!memory.TryRead(address, header))
                return false;

            ushort length = BinaryPrimitives.ReadUInt16LittleEndian(header);
            ushort valueLength = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(2));
            bool text = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(4)) == 1;
            ulong end = address + length;

            if (length < 6 || end > limit)
                return false;

            // The key: a terminated UTF-16 string, at most 64 characters here.
            System.Text.StringBuilder key = new();
            ulong position = address + 6;

            while (true) {
                if (position + 2 > end || key.Length > 64)
                    return false;

                ushort c = ReadWideChar(position);
                position += 2;

                if (c == 0)
                    break;

                key.Append((char)c);
            }

            ulong value = AlignVersion(block, position);
            ulong valueBytes = text ? (ulong)valueLength * 2 : valueLength;
            ulong children = AlignVersion(block, value + valueBytes);

            node = new VersionNode(key.ToString(), value, valueLength, children, end);
            return true;
        }

        /// <summary>
        /// Finds a node's child by key, case-insensitively.
        /// </summary>
        private bool TryFindVersionChild(ulong block, VersionNode parent, string key, out VersionNode child) {
            ulong address = parent.Children;

            for (int i = 0; i < MaxVersionChildren && address + 6 <= parent.End; i++) {
                if (!TryReadVersionNode(block, address, parent.End, out child))
                    break;

                if (string.Equals(child.Key, key, StringComparison.OrdinalIgnoreCase))
                    return true;

                address = AlignVersion(block, child.End);
            }

            child = default;
            return false;
        }

        /// <summary>
        /// Rounds an address up to a 4-byte boundary, counted from the start of the version information.
        /// </summary>
        private static ulong AlignVersion(ulong block, ulong address) => block + (((address - block) + 3) & ~3UL);

        /// <summary>
        /// A VS_VERSIONINFO node: its key, where its value is and its length, where its
        /// children start, and where it ends.
        /// </summary>
        private readonly struct VersionNode {
            public readonly string Key;
            public readonly ulong Value;
            public readonly uint ValueLength;
            public readonly ulong Children;
            public readonly ulong End;

            public VersionNode(string key, ulong value, uint valueLength, ulong children, ulong end) {
                Key = key;
                Value = value;
                ValueLength = valueLength;
                Children = children;
                End = end;
            }
        }
    }
}
