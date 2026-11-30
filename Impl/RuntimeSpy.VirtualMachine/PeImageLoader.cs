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

using PeNet;
using PeNet.Header.Pe;
using RuntimeSpy.VirtualMachine.Memory;
using System.Buffers.Binary;
using System.Text;

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// One entry of an image's import table.
    /// </summary>
    internal sealed class ImportReference {
        public ImportReference(string dll, string? name, ushort ordinal, ulong slot) {
            Dll = dll;
            Name = name;
            Ordinal = ordinal;
            Slot = slot;
        }

        /// <summary>
        /// The DLL imported from, as the image names it (for example <c>KERNEL32.dll</c>).
        /// </summary>
        public string Dll { get; }

        /// <summary>
        /// The function's name, or null for an import by ordinal.
        /// </summary>
        public string? Name { get; }

        public ushort Ordinal { get; }

        /// <summary>
        /// Address of the IAT slot that receives the function's address.
        /// </summary>
        public ulong Slot { get; }
    }

    /// <summary>
    /// Where an image's export directory and its tables are (RVAs), already checked to
    /// lie inside the image.
    /// </summary>
    internal sealed class ExportDirectory {
        public uint DirectoryRva { get; set; }
        public uint DirectorySize { get; set; }
        public uint OrdinalBase { get; set; }
        public uint NumberOfFunctions { get; set; }
        public uint NumberOfNames { get; set; }
        public uint FunctionsRva { get; set; }
        public uint NamesRva { get; set; }
        public uint NameOrdinalsRva { get; set; }
    }

    /// <summary>
    /// An image's TLS directory (IMAGE_TLS_DIRECTORY), for static thread-local storage.
    /// All addresses are absolute, and already relocated.
    /// </summary>
    internal sealed class TlsDirectory {
        /// <summary>
        /// Where the initial contents of each thread's TLS block start.
        /// </summary>
        public ulong StartOfRawData { get; set; }

        /// <summary>
        /// Where the initial contents end (exclusive).
        /// </summary>
        public ulong EndOfRawData { get; set; }

        /// <summary>
        /// Where the loader writes the module's TLS index (the program's <c>_tls_index</c>), or 0.
        /// </summary>
        public ulong AddressOfIndex { get; set; }

        /// <summary>
        /// A NULL-terminated array of TLS callbacks, or 0.
        /// </summary>
        public ulong AddressOfCallBacks { get; set; }

        /// <summary>
        /// Zero bytes that follow the initial contents in each block.
        /// </summary>
        public uint SizeOfZeroFill { get; set; }

        /// <summary>
        /// Size of each thread's TLS block: the initial contents and the zero fill.
        /// </summary>
        public ulong BlockSize => EndOfRawData - StartOfRawData + SizeOfZeroFill;
    }

    /// <summary>
    /// A PE image mapped into the address space, before its imports are bound.
    /// </summary>
    internal sealed class MappedImage {
        public MappedImage(int bitness, ulong imageBase, ulong imageSize, ulong entryPoint, bool isDll, ulong stackReserve, ulong stackCommit,
            IReadOnlyList<ImportReference> imports, ExportDirectory? exports, TlsDirectory? tls) {
            Bitness = bitness;
            ImageBase = imageBase;
            ImageSize = imageSize;
            EntryPoint = entryPoint;
            IsDll = isDll;
            StackReserve = stackReserve;
            StackCommit = stackCommit;
            Imports = imports;
            Exports = exports;
            Tls = tls;
        }

        /// <summary>
        /// The image's TLS directory, or null if it has none.
        /// </summary>
        public TlsDirectory? Tls { get; }

        /// <summary>
        /// 32 for PE32 images, 64 for PE32+ images.
        /// </summary>
        public int Bitness { get; }

        /// <summary>
        /// Where the image is mapped, which is its preferred base unless that was taken.
        /// </summary>
        public ulong ImageBase { get; }

        /// <summary>
        /// Size of the mapped image in bytes (SizeOfImage).
        /// </summary>
        public ulong ImageSize { get; }

        /// <summary>
        /// The entry point (the program's start, or a DLL's DllMain), or 0 if it has none.
        /// </summary>
        public ulong EntryPoint { get; }

        public bool IsDll { get; }

        /// <summary>
        /// SizeOfStackReserve from the header, for an executable's main thread.
        /// </summary>
        public ulong StackReserve { get; }

        /// <summary>
        /// SizeOfStackCommit from the header: how much of the main thread's stack is committed at first.
        /// </summary>
        public ulong StackCommit { get; }

        public IReadOnlyList<ImportReference> Imports { get; }

        public ExportDirectory? Exports { get; }
    }

    /// <summary>
    /// Maps PE images into the program's address space: at their preferred base address
    /// if it's free, otherwise anywhere, applying base relocations. Then each section gets
    /// the protection its characteristics ask for.
    /// </summary>
    internal static class PeImageLoader {
        /// <summary>
        /// Longest DLL or function name accepted from an import or export table. Names
        /// come from the guest, so the scan for the terminating zero (and the string
        /// allocated from it) must be bounded.
        /// </summary>
        public const int MaxNameLength = 512;

        /// <summary>
        /// Most functions or names an export directory may have.
        /// </summary>
        private const uint MaxExports = 65536;

        // Section characteristics, file characteristics and data directories (winnt.h).
        private const uint IMAGE_SCN_MEM_EXECUTE = 0x20000000;
        private const uint IMAGE_SCN_MEM_READ = 0x40000000;
        private const uint IMAGE_SCN_MEM_WRITE = 0x80000000;
        private const ushort IMAGE_FILE_RELOCS_STRIPPED = 0x0001;
        private const ushort IMAGE_FILE_DLL = 0x2000;
        private const int IMAGE_DIRECTORY_ENTRY_EXPORT = 0;
        private const int IMAGE_DIRECTORY_ENTRY_BASERELOC = 5;
        private const int IMAGE_DIRECTORY_ENTRY_TLS = 9;

        // Base relocation types.
        private const int IMAGE_REL_BASED_ABSOLUTE = 0;
        private const int IMAGE_REL_BASED_HIGH = 1;
        private const int IMAGE_REL_BASED_LOW = 2;
        private const int IMAGE_REL_BASED_HIGHLOW = 3;
        private const int IMAGE_REL_BASED_DIR64 = 10;

        /// <summary>
        /// Gets the bitness of a PE image, which decides the address space and CPU mode.
        /// </summary>
        /// <param name="pe">The image.</param>
        /// <returns>32 for PE32 images, 64 for PE32+ images.</returns>
        /// <exception cref="BadImageFormatException">The image is neither PE32 nor PE32+.</exception>
        public static int GetBitness(PeFile pe) {
            if (pe.Is32Bit)
                return 32;

            if (pe.Is64Bit)
                return 64;

            throw new BadImageFormatException("The image is neither PE32 nor PE32+.");
        }

        /// <summary>
        /// Maps an image: headers and sections, base relocations if it can't go at its
        /// preferred base, then section protections. Imports are read but not bound.
        /// </summary>
        /// <param name="pe">The image.</param>
        /// <param name="memory">The address space to map it into.</param>
        /// <returns>The mapped image. On failure nothing stays mapped.</returns>
        /// <exception cref="BadImageFormatException">The image is malformed, or must be relocated but can't be.</exception>
        /// <exception cref="OutOfMemoryException">The VM doesn't have enough memory or address space for the image.</exception>
        public static MappedImage Map(PeFile pe, VirtualMemory memory) {
            ImageNtHeaders nt = pe.ImageNtHeaders ?? throw new BadImageFormatException("The image has no NT headers.");
            ImageOptionalHeader optional = nt.OptionalHeader;

            int bitness = GetBitness(pe);
            ulong preferredBase = optional.ImageBase;
            ulong sizeOfImage = optional.SizeOfImage;
            ushort characteristics = (ushort)nt.FileHeader.Characteristics;

            if (sizeOfImage == 0 || sizeOfImage > memory.MaxAddress)
                throw new BadImageFormatException("The image's size is invalid.");

            ulong imageBase = preferredBase;

            if (memory.Reserve(preferredBase, sizeOfImage, PageProtection.All, RegionType.Image, out ulong reserved) != MemoryResult.Success || reserved != preferredBase) {
                if (reserved != 0)
                    memory.Unmap(reserved);

                if ((characteristics & IMAGE_FILE_RELOCS_STRIPPED) != 0 || GetDirectory(optional, IMAGE_DIRECTORY_ENTRY_BASERELOC).Size == 0)
                    throw new BadImageFormatException($"The image's preferred base address 0x{preferredBase:X} is taken, and it has no relocations.");

                if (memory.Reserve(0, sizeOfImage, PageProtection.All, RegionType.Image, out imageBase) != MemoryResult.Success)
                    throw new OutOfMemoryException("Not enough address space for the image.");
            }

            try {
                // Map everything writable first; the final protections come last.
                if (memory.Commit(imageBase, sizeOfImage, PageProtection.ReadWrite, out _) != MemoryResult.Success)
                    throw new OutOfMemoryException("Not enough VM memory for the image.");

                MapHeadersAndSections(pe, memory, imageBase, sizeOfImage, optional.SizeOfHeaders);

                if (imageBase != preferredBase) {
                    (uint Rva, uint Size) relocations = GetDirectory(optional, IMAGE_DIRECTORY_ENTRY_BASERELOC);
                    ApplyRelocations(memory, imageBase, sizeOfImage, relocations.Rva, relocations.Size, imageBase - preferredBase);
                    WriteImageBase(memory, imageBase, bitness);
                }

                List<ImportReference> imports = ReadImports(pe, memory, imageBase, sizeOfImage, bitness);
                ExportDirectory? exports = ReadExportDirectory(memory, imageBase, sizeOfImage, GetDirectory(optional, IMAGE_DIRECTORY_ENTRY_EXPORT));
                TlsDirectory? tls = ReadTlsDirectory(memory, imageBase, sizeOfImage, bitness, GetDirectory(optional, IMAGE_DIRECTORY_ENTRY_TLS));

                ApplyProtections(pe, memory, imageBase, sizeOfImage, optional.SectionAlignment);

                ulong entryPoint = optional.AddressOfEntryPoint == 0 ? 0 : imageBase + optional.AddressOfEntryPoint;

                return new MappedImage(bitness, imageBase, sizeOfImage, entryPoint, (characteristics & IMAGE_FILE_DLL) != 0,
                    optional.SizeOfStackReserve, optional.SizeOfStackCommit, imports, exports, tls);
            } catch {
                memory.Unmap(imageBase);
                throw;
            }
        }

        /// <summary>
        /// Reads a zero-terminated ASCII string (a DLL, function or forwarder name) from
        /// mapped memory, ignoring protection. Bounded by <see cref="MaxNameLength"/>.
        /// </summary>
        /// <param name="memory">The address space.</param>
        /// <param name="address">Where the string starts.</param>
        /// <param name="limit">Address the string must end before (the image's end).</param>
        /// <returns>The string.</returns>
        /// <exception cref="BadImageFormatException">The string isn't mapped or isn't terminated in time.</exception>
        public static string ReadAsciiZ(VirtualMemory memory, ulong address, ulong limit) {
            if (address >= limit)
                throw new BadImageFormatException("A name lies outside the image.");

            int window = (int)Math.Min(limit - address, MaxNameLength + 1);
            Span<byte> bytes = stackalloc byte[MaxNameLength + 1];
            bytes = bytes.Slice(0, window);

            if (!memory.TryReadPrivileged(address, bytes))
                throw new BadImageFormatException("A name lies outside the image.");

            int length = bytes.IndexOf((byte)0);

            if (length < 0)
                throw new BadImageFormatException($"A name is not terminated within {MaxNameLength} bytes.");

            return Encoding.ASCII.GetString(bytes.Slice(0, length));
        }

        private static (uint Rva, uint Size) GetDirectory(ImageOptionalHeader optional, int index) {
            ImageDataDirectory[] directories = optional.DataDirectory;
            return index < directories.Length ? (directories[index].VirtualAddress, directories[index].Size) : (0, 0);
        }

        /// <summary>
        /// Writes part of an image being laid out, at an offset from its start.
        /// </summary>
        internal delegate void ImageWriter(ulong offset, ReadOnlySpan<byte> data);

        /// <summary>
        /// Reads bytes of an image at an RVA: from where it's mapped, or from its file.
        /// </summary>
        /// <returns>Whether they could all be read.</returns>
        internal delegate bool RvaReader(uint rva, Span<byte> destination);

        private const int IMAGE_DIRECTORY_ENTRY_RESOURCE = 2;

        /// <summary>
        /// The most entries a resource directory may have, so a malformed one can't make a lookup run long.
        /// </summary>
        private const int MaxResourceEntries = 65536;

        /// <summary>
        /// Reads an image's bytes by RVA from its file, through its section table.
        /// </summary>
        /// <param name="pe">The image.</param>
        /// <returns>The reader.</returns>
        public static RvaReader CreateFileReader(PeFile pe) {
            ImageSectionHeader[] sections = pe.ImageSectionHeaders ?? Array.Empty<ImageSectionHeader>();
            uint headers = pe.ImageNtHeaders?.OptionalHeader.SizeOfHeaders ?? 0;

            return (rva, destination) => {
                ulong offset = ulong.MaxValue;

                if (rva < headers) {
                    offset = rva;
                } else {
                    foreach (ImageSectionHeader section in sections) {
                        uint size = Math.Max(section.VirtualSize, section.SizeOfRawData);

                        if (rva >= section.VirtualAddress && rva - section.VirtualAddress < size) {
                            offset = (ulong)section.PointerToRawData + (rva - section.VirtualAddress);
                            break;
                        }
                    }
                }

                if (offset == ulong.MaxValue || offset + (ulong)destination.Length > (ulong)pe.RawFile.Length)
                    return false;

                pe.RawFile.AsSpan((int)offset, destination.Length).CopyTo(destination);
                return true;
            };
        }

        /// <summary>
        /// Gets an image's resource directory from its parsed headers.
        /// </summary>
        public static (uint Rva, uint Size) GetResourceDirectory(PeFile pe) {
            ImageOptionalHeader? optional = pe.ImageNtHeaders?.OptionalHeader;
            return optional is null ? (0, 0) : GetDirectory(optional, IMAGE_DIRECTORY_ENTRY_RESOURCE);
        }

        /// <summary>
        /// Gets a mapped image's resource directory from the headers in memory.
        /// </summary>
        /// <returns>Whether the headers could be read; the directory is (0, 0) if the image has none.</returns>
        public static bool TryGetResourceDirectory(RvaReader read, out uint rva, out uint size) {
            rva = 0;
            size = 0;
            Span<byte> bytes = stackalloc byte[8];

            if (!read(0x3C, bytes.Slice(0, 4)))
                return false;

            uint optionalHeader = BinaryPrimitives.ReadUInt32LittleEndian(bytes) + 24;

            if (!read(optionalHeader, bytes.Slice(0, 2)))
                return false;

            // The data directories follow the optional header's fixed part: 96 bytes for PE32, 112 for PE32+.
            bool is64 = BinaryPrimitives.ReadUInt16LittleEndian(bytes) == 0x20B;
            uint directory = optionalHeader + (is64 ? 112u : 96u) + (IMAGE_DIRECTORY_ENTRY_RESOURCE * 8);

            if (!read(directory, bytes))
                return false;

            rva = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
            size = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(4));
            return true;
        }

        /// <summary>
        /// Finds a resource by type and name ID, in the first language it has, as
        /// FindResource does for the default language.
        /// </summary>
        /// <param name="read">Reads the image.</param>
        /// <param name="directoryRva">The resource directory's RVA.</param>
        /// <param name="directorySize">Its size.</param>
        /// <param name="type">The type's ID, such as RT_STRING (6) or RT_VERSION (16).</param>
        /// <param name="name">The name's ID, or null for the first resource of the type.</param>
        /// <param name="dataRva">The resource's data RVA.</param>
        /// <param name="dataSize">Its size in bytes.</param>
        /// <returns>Whether there is one.</returns>
        public static bool TryFindResource(RvaReader read, uint directoryRva, uint directorySize, uint type, uint? name, out uint dataRva, out uint dataSize) {
            dataRva = 0;
            dataSize = 0;

            if (directoryRva == 0 || directorySize < 16)
                return false;

            // Type, then name, then language: each level's entry leads to the next directory,
            // the last to the data entry.
            if (!TryFindResourceEntry(read, directoryRva, directorySize, 0, type, out uint names) || (names & 0x80000000) == 0 ||
                !TryFindResourceEntry(read, directoryRva, directorySize, names & 0x7FFFFFFF, name, out uint languages) || (languages & 0x80000000) == 0 ||
                !TryFindResourceEntry(read, directoryRva, directorySize, languages & 0x7FFFFFFF, null, out uint data) || (data & 0x80000000) != 0)
                return false;

            Span<byte> entry = stackalloc byte[8];

            if (data + 8 > directorySize || !read(directoryRva + data, entry))
                return false;

            dataRva = BinaryPrimitives.ReadUInt32LittleEndian(entry);
            dataSize = BinaryPrimitives.ReadUInt32LittleEndian(entry.Slice(4));
            return true;
        }

        /// <summary>
        /// Finds an entry of a resource directory by ID, or its first entry for null.
        /// </summary>
        /// <param name="offset">The directory's offset in the resource section.</param>
        /// <param name="value">The entry's OffsetToData field.</param>
        private static bool TryFindResourceEntry(RvaReader read, uint directoryRva, uint directorySize, uint offset, uint? id, out uint value) {
            value = 0;
            Span<byte> header = stackalloc byte[16];

            if ((ulong)offset + 16 > directorySize || !read(directoryRva + offset, header))
                return false;

            int count = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(12)) + BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(14));
            Span<byte> entry = stackalloc byte[8];

            for (int i = 0; i < Math.Min(count, MaxResourceEntries); i++) {
                uint position = offset + 16 + ((uint)i * 8);

                if ((ulong)position + 8 > directorySize || !read(directoryRva + position, entry))
                    return false;

                uint entryName = BinaryPrimitives.ReadUInt32LittleEndian(entry);

                // Named entries (high bit) never match an ID.
                if (id is null || ((entryName & 0x80000000) == 0 && entryName == id)) {
                    value = BinaryPrimitives.ReadUInt32LittleEndian(entry.Slice(4));
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Lays an image out as it's mapped: the headers at offset 0, and each section's raw
        /// data at its RVA. Whatever isn't written (the rest of each section) must be zero.
        /// </summary>
        /// <param name="pe">The image.</param>
        /// <param name="write">Writes the bytes at an offset of the laid-out image.</param>
        /// <exception cref="BadImageFormatException">The image is malformed.</exception>
        public static void LayOutImage(PeFile pe, ImageWriter write) {
            ImageOptionalHeader optional = (pe.ImageNtHeaders ?? throw new BadImageFormatException("The image has no NT headers.")).OptionalHeader;
            LayOut(pe, optional.SizeOfImage, optional.SizeOfHeaders, write);
        }

        /// <summary>
        /// Gets a view of an image section ready, as Windows does when it maps one: base
        /// relocations if the view isn't at the image's preferred base, then each section's
        /// protection. Imports aren't bound and nothing runs.
        /// </summary>
        /// <param name="pe">The image.</param>
        /// <param name="memory">The address space the view is in.</param>
        /// <param name="viewBase">Where the view starts.</param>
        /// <exception cref="BadImageFormatException">The image isn't at its preferred base and has no relocations, or they're malformed.</exception>
        public static void PrepareImageView(PeFile pe, VirtualMemory memory, ulong viewBase) {
            ImageNtHeaders nt = pe.ImageNtHeaders ?? throw new BadImageFormatException("The image has no NT headers.");
            ImageOptionalHeader optional = nt.OptionalHeader;
            ulong sizeOfImage = optional.SizeOfImage;

            if (viewBase != optional.ImageBase) {
                (uint Rva, uint Size) relocations = GetDirectory(optional, IMAGE_DIRECTORY_ENTRY_BASERELOC);

                if (((ushort)nt.FileHeader.Characteristics & IMAGE_FILE_RELOCS_STRIPPED) != 0 || relocations.Size == 0)
                    throw new BadImageFormatException("The image isn't at its preferred base, and has no relocations.");

                ApplyRelocations(memory, viewBase, sizeOfImage, relocations.Rva, relocations.Size, viewBase - optional.ImageBase);
                WriteImageBase(memory, viewBase, GetBitness(pe));
            }

            ApplyProtections(pe, memory, viewBase, sizeOfImage, optional.SectionAlignment);
        }

        private static void MapHeadersAndSections(PeFile pe, VirtualMemory memory, ulong imageBase, ulong sizeOfImage, uint sizeOfHeaders) {
            LayOut(pe, sizeOfImage, sizeOfHeaders, (offset, data) => memory.WritePrivileged(imageBase + offset, data));
        }

        private static void LayOut(PeFile pe, ulong sizeOfImage, uint sizeOfHeaders, ImageWriter write) {
            long fileLength = pe.RawFile.Length;

            int headerBytes = (int)Math.Min(Math.Min(sizeOfHeaders, sizeOfImage), (ulong)fileLength);
            write(0, pe.RawFile.AsSpan(0, headerBytes));

            foreach (ImageSectionHeader section in pe.ImageSectionHeaders ?? Array.Empty<ImageSectionHeader>()) {
                uint virtualSize = section.VirtualSize != 0 ? section.VirtualSize : section.SizeOfRawData;
                uint rawSize = Math.Min(section.SizeOfRawData, virtualSize);

                if ((ulong)section.VirtualAddress + virtualSize > sizeOfImage)
                    throw new BadImageFormatException($"Section {section.Name} lies outside the image.");

                if ((ulong)section.PointerToRawData + rawSize > (ulong)fileLength)
                    throw new BadImageFormatException($"Section {section.Name} lies outside the file.");

                // The rest of the section (virtualSize - rawSize) stays zero, as new memory starts out.
                write(section.VirtualAddress, pe.RawFile.AsSpan((int)section.PointerToRawData, (int)rawSize));
            }
        }

        /// <summary>
        /// Applies base relocations: adds <paramref name="delta"/> to every absolute
        /// address the image contains, so it works at its new base.
        /// </summary>
        private static void ApplyRelocations(VirtualMemory memory, ulong imageBase, ulong sizeOfImage, uint directoryRva, uint directorySize, ulong delta) {
            if ((ulong)directoryRva + directorySize > sizeOfImage)
                throw new BadImageFormatException("The relocation directory lies outside the image.");

            ulong offset = 0;
            Span<byte> header = stackalloc byte[8];
            Span<byte> value = stackalloc byte[8];

            while (offset + 8 <= directorySize) {
                if (!memory.TryReadPrivileged(imageBase + directoryRva + offset, header))
                    throw new BadImageFormatException("The relocation directory isn't mapped.");

                uint pageRva = BinaryPrimitives.ReadUInt32LittleEndian(header);
                uint blockSize = BinaryPrimitives.ReadUInt32LittleEndian(header.Slice(4));

                if (blockSize < 8 || offset + blockSize > directorySize)
                    throw new BadImageFormatException("A relocation block is malformed.");

                byte[] entries = new byte[blockSize - 8];

                if (!memory.TryReadPrivileged(imageBase + directoryRva + offset + 8, entries))
                    throw new BadImageFormatException("The relocation directory isn't mapped.");

                for (int i = 0; i + 1 < entries.Length; i += 2) {
                    ushort entry = BinaryPrimitives.ReadUInt16LittleEndian(entries.AsSpan(i));
                    int type = entry >> 12;
                    ulong target = (ulong)pageRva + (ulong)(entry & 0xFFF);
                    int width = type == IMAGE_REL_BASED_DIR64 ? 8 : type == IMAGE_REL_BASED_ABSOLUTE ? 0 : type is IMAGE_REL_BASED_HIGH or IMAGE_REL_BASED_LOW ? 2 : 4;

                    if (type == IMAGE_REL_BASED_ABSOLUTE)
                        continue;

                    if (type is not (IMAGE_REL_BASED_HIGH or IMAGE_REL_BASED_LOW or IMAGE_REL_BASED_HIGHLOW or IMAGE_REL_BASED_DIR64))
                        throw new BadImageFormatException($"Relocation type {type} isn't supported.");

                    if (target + (ulong)width > sizeOfImage || !memory.TryReadPrivileged(imageBase + target, value.Slice(0, width)))
                        throw new BadImageFormatException("A relocation lies outside the image.");

                    switch (type) {
                        case IMAGE_REL_BASED_HIGHLOW:
                            BinaryPrimitives.WriteUInt32LittleEndian(value, BinaryPrimitives.ReadUInt32LittleEndian(value) + (uint)delta);
                            break;
                        case IMAGE_REL_BASED_DIR64:
                            BinaryPrimitives.WriteUInt64LittleEndian(value, BinaryPrimitives.ReadUInt64LittleEndian(value) + delta);
                            break;
                        case IMAGE_REL_BASED_HIGH:
                            BinaryPrimitives.WriteUInt16LittleEndian(value, (ushort)(BinaryPrimitives.ReadUInt16LittleEndian(value) + (ushort)(delta >> 16)));
                            break;
                        default:
                            BinaryPrimitives.WriteUInt16LittleEndian(value, (ushort)(BinaryPrimitives.ReadUInt16LittleEndian(value) + (ushort)delta));
                            break;
                    }

                    memory.WritePrivileged(imageBase + target, value.Slice(0, width));
                }

                offset += blockSize;
            }
        }

        /// <summary>
        /// Updates OptionalHeader.ImageBase in the mapped headers to the actual base, as
        /// Windows does for relocated images.
        /// </summary>
        private static void WriteImageBase(VirtualMemory memory, ulong imageBase, int bitness) {
            Span<byte> bytes = stackalloc byte[8];

            if (!memory.TryReadPrivileged(imageBase + 0x3C, bytes.Slice(0, 4)))
                return;

            ulong optionalHeader = imageBase + BinaryPrimitives.ReadUInt32LittleEndian(bytes) + 24;

            if (bitness == 32) {
                BinaryPrimitives.WriteUInt32LittleEndian(bytes, (uint)imageBase);
                memory.WritePrivileged(optionalHeader + 28, bytes.Slice(0, 4));
            } else {
                BinaryPrimitives.WriteUInt64LittleEndian(bytes, imageBase);
                memory.WritePrivileged(optionalHeader + 24, bytes);
            }
        }

        /// <summary>
        /// Gives the headers and each section the protection its characteristics ask for.
        /// </summary>
        private static void ApplyProtections(PeFile pe, VirtualMemory memory, ulong imageBase, ulong sizeOfImage, uint sectionAlignment) {
            // Protection works per page, so sections that aren't page-aligned can't each
            // get their own; the whole image then stays fully accessible.
            if (sectionAlignment < VirtualMemory.PageSize) {
                memory.Protect(imageBase, sizeOfImage, PageProtection.All, out _);
                return;
            }

            memory.Protect(imageBase, sizeOfImage, PageProtection.Read, out _);

            foreach (ImageSectionHeader section in pe.ImageSectionHeaders ?? Array.Empty<ImageSectionHeader>()) {
                uint virtualSize = section.VirtualSize != 0 ? section.VirtualSize : section.SizeOfRawData;

                if (virtualSize == 0)
                    continue;

                uint characteristics = (uint)section.Characteristics;
                PageProtection protection = PageProtection.None;

                if ((characteristics & IMAGE_SCN_MEM_READ) != 0)
                    protection |= PageProtection.Read;

                if ((characteristics & IMAGE_SCN_MEM_WRITE) != 0)
                    protection |= PageProtection.Write | PageProtection.Read;

                if ((characteristics & IMAGE_SCN_MEM_EXECUTE) != 0)
                    protection |= PageProtection.Execute;

                memory.Protect(imageBase + section.VirtualAddress, virtualSize, protection, out _);
            }
        }

        /// <summary>
        /// Reads the import descriptors from the mapped image: each IAT slot with the
        /// function it imports, by name or by ordinal.
        /// </summary>
        private static List<ImportReference> ReadImports(PeFile pe, VirtualMemory memory, ulong imageBase, ulong sizeOfImage, int bitness) {
            List<ImportReference> result = new();
            int width = bitness / 8;
            ulong ordinalFlag = bitness == 32 ? 0x8000_0000UL : 0x8000_0000_0000_0000UL;
            ulong imageEnd = imageBase + sizeOfImage;

            foreach (ImageImportDescriptor descriptor in pe.ImageImportDescriptors ?? Array.Empty<ImageImportDescriptor>()) {
                if (descriptor.FirstThunk == 0)
                    continue;

                string dll = ReadAsciiZ(memory, imageBase + descriptor.Name, imageEnd);

                // The lookup table (OriginalFirstThunk) keeps the names; the IAT
                // (FirstThunk) is what the code calls through and what gets bound.
                // Some linkers omit the lookup table, in which case the IAT holds the names.
                uint lookup = descriptor.OriginalFirstThunk != 0 ? descriptor.OriginalFirstThunk : descriptor.FirstThunk;

                for (ulong k = 0; ; k++) {
                    ulong entry = ReadPointer(memory, imageBase + lookup + (k * (ulong)width), bitness, imageEnd);

                    if (entry == 0)
                        break;

                    ulong slot = imageBase + descriptor.FirstThunk + (k * (ulong)width);

                    if ((entry & ordinalFlag) != 0) {
                        result.Add(new ImportReference(dll, null, (ushort)entry, slot));
                    } else {
                        // IMAGE_IMPORT_BY_NAME: a 2-byte hint followed by the name.
                        string name = ReadAsciiZ(memory, imageBase + (uint)entry + 2, imageEnd);
                        result.Add(new ImportReference(dll, name, 0, slot));
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Reads IMAGE_EXPORT_DIRECTORY and checks that its tables lie inside the image.
        /// </summary>
        private static ExportDirectory? ReadExportDirectory(VirtualMemory memory, ulong imageBase, ulong sizeOfImage, (uint Rva, uint Size) directory) {
            if (directory.Rva == 0 || directory.Size < 40)
                return null;

            Span<byte> bytes = stackalloc byte[40];

            if ((ulong)directory.Rva + 40 > sizeOfImage || !memory.TryReadPrivileged(imageBase + directory.Rva, bytes))
                throw new BadImageFormatException("The export directory lies outside the image.");

            ExportDirectory exports = new() {
                DirectoryRva = directory.Rva,
                DirectorySize = directory.Size,
                OrdinalBase = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(0x10)),
                NumberOfFunctions = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(0x14)),
                NumberOfNames = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(0x18)),
                FunctionsRva = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(0x1C)),
                NamesRva = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(0x20)),
                NameOrdinalsRva = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(0x24)),
            };

            if (exports.NumberOfFunctions > MaxExports || exports.NumberOfNames > MaxExports ||
                (ulong)exports.FunctionsRva + (4UL * exports.NumberOfFunctions) > sizeOfImage ||
                (ulong)exports.NamesRva + (4UL * exports.NumberOfNames) > sizeOfImage ||
                (ulong)exports.NameOrdinalsRva + (2UL * exports.NumberOfNames) > sizeOfImage)
                throw new BadImageFormatException("The export directory is malformed.");

            return exports;
        }

        /// <summary>
        /// Reads the TLS directory, after relocation, and checks that everything it points
        /// to lies inside the image.
        /// </summary>
        /// <exception cref="BadImageFormatException">The directory is malformed.</exception>
        private static TlsDirectory? ReadTlsDirectory(VirtualMemory memory, ulong imageBase, ulong sizeOfImage, int bitness, (uint Rva, uint Size) directory) {
            if (directory.Rva == 0)
                return null;

            // IMAGE_TLS_DIRECTORY32 is six DWORDs; in IMAGE_TLS_DIRECTORY64 the first four are ULONGLONGs.
            int pointerSize = bitness / 8;
            int size = (4 * pointerSize) + 8;
            Span<byte> bytes = stackalloc byte[40];
            bytes = bytes.Slice(0, size);

            if ((ulong)directory.Rva + (ulong)size > sizeOfImage || !memory.TryReadPrivileged(imageBase + directory.Rva, bytes))
                throw new BadImageFormatException("The TLS directory lies outside the image.");

            static ulong Field(ReadOnlySpan<byte> fields, int index, int pointerSize) => pointerSize == 4
                ? BinaryPrimitives.ReadUInt32LittleEndian(fields.Slice(index * 4))
                : BinaryPrimitives.ReadUInt64LittleEndian(fields.Slice(index * 8));

            TlsDirectory tls = new() {
                StartOfRawData = Field(bytes, 0, pointerSize),
                EndOfRawData = Field(bytes, 1, pointerSize),
                AddressOfIndex = Field(bytes, 2, pointerSize),
                AddressOfCallBacks = Field(bytes, 3, pointerSize),
                SizeOfZeroFill = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(4 * pointerSize)),
            };

            ulong imageEnd = imageBase + sizeOfImage;

            bool InImage(ulong address, ulong length) => address >= imageBase && address <= imageEnd && length <= imageEnd - address;

            // An empty template may have both addresses 0.
            bool templateValid = tls.StartOfRawData == tls.EndOfRawData
                ? tls.StartOfRawData == 0 || InImage(tls.StartOfRawData, 0)
                : tls.StartOfRawData < tls.EndOfRawData && InImage(tls.StartOfRawData, tls.EndOfRawData - tls.StartOfRawData);

            if (!templateValid ||
                (tls.AddressOfIndex != 0 && !InImage(tls.AddressOfIndex, 4)) ||
                (tls.AddressOfCallBacks != 0 && !InImage(tls.AddressOfCallBacks, (ulong)pointerSize)))
                throw new BadImageFormatException("The TLS directory is malformed.");

            return tls;
        }

        private static ulong ReadPointer(VirtualMemory memory, ulong address, int bitness, ulong imageEnd) {
            int width = bitness / 8;
            Span<byte> bytes = stackalloc byte[8];

            if (address + (ulong)width > imageEnd || !memory.TryReadPrivileged(address, bytes.Slice(0, width)))
                throw new BadImageFormatException("An import table lies outside the image.");

            return bitness == 32 ? BinaryPrimitives.ReadUInt32LittleEndian(bytes) : BinaryPrimitives.ReadUInt64LittleEndian(bytes);
        }
    }
}
