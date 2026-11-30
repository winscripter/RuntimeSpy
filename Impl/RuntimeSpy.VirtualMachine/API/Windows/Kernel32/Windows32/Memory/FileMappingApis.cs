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

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // File mappings (sections) and their views. See SectionObject for how the memory is
    // kept. A mapping's memory is charged to the commit limit when it's created, whether
    // the page file or a file backs it, since the VM's RAM holds it either way.
    //
    // An image mapping (SEC_IMAGE) holds a PE file laid out as the loader maps it, and each
    // view is relocated and protected section by section, as Windows maps images; imports
    // aren't bound and nothing runs. The .NET runtime maps assemblies this way.
    //
    // Not supported yet: SEC_RESERVE (committing a mapping's pages later), and large pages.
    public partial class WindowsMethods {
        private const uint ERROR_FILE_INVALID = 1006;
        private const uint ERROR_MAPPED_ALIGNMENT = 1132;

        // SEC_* flags, in the high bits of CreateFileMapping's flProtect.
        private const uint SEC_IMAGE = 0x01000000;
        private const uint SEC_RESERVE = 0x04000000;
        private const uint SEC_COMMIT = 0x08000000;
        private const uint SEC_NOCACHE = 0x10000000;
        private const uint SEC_WRITECOMBINE = 0x40000000;
        private const uint SEC_LARGE_PAGES = 0x80000000;

        // MapViewOfFile access.
        private const uint FILE_MAP_COPY = 0x0001;
        private const uint FILE_MAP_WRITE = 0x0002;
        private const uint FILE_MAP_READ = 0x0004;
        private const uint FILE_MAP_EXECUTE = 0x0020;

        // MEMORY_RESOURCE_NOTIFICATION_TYPE.
        private const uint LowMemoryResourceNotification = 0;
        private const uint HighMemoryResourceNotification = 1;

        /// <summary>
        /// The views the program has mapped, by base address, with whether unmapping one
        /// writes the mapping back to its file.
        /// </summary>
        private readonly Dictionary<ulong, (SectionObject Section, bool WriteBack)> views = new();

        /// <summary>
        /// Creates a file mapping, or opens the existing one of that name.
        /// </summary>
        /// <param name="hFile">The file to map, opened for reading (and writing, for a writable mapping), or INVALID_HANDLE_VALUE for the page file.</param>
        /// <param name="lpFileMappingAttributes">Security attributes; ignored, since there are no child processes to inherit handles.</param>
        /// <param name="flProtect">
        /// PAGE_READONLY, PAGE_READWRITE, PAGE_WRITECOPY or their PAGE_EXECUTE_* forms, with
        /// SEC_COMMIT, SEC_NOCACHE or SEC_WRITECOMBINE (which change nothing here).
        /// </param>
        /// <param name="dwMaximumSizeHigh">The mapping's size, high 32 bits.</param>
        /// <param name="dwMaximumSizeLow">The mapping's size, low 32 bits. 0 and 0 for a file's size. A writable mapping larger than its file extends the file.</param>
        /// <param name="lpName">The mapping's name, or NULL for an unnamed one.</param>
        /// <returns>
        /// A handle with full access, or NULL: ERROR_INVALID_HANDLE, ERROR_ACCESS_DENIED,
        /// ERROR_INVALID_PARAMETER, ERROR_FILE_INVALID for an empty file, ERROR_NOT_SUPPORTED,
        /// ERROR_COMMITMENT_LIMIT or ERROR_NOT_ENOUGH_MEMORY, ERROR_DISK_FULL. Names work as
        /// for <see cref="CreateEventW"/>.
        /// </returns>
        public ulong CreateFileMappingW(ulong hFile, ulong lpFileMappingAttributes, uint flProtect, uint dwMaximumSizeHigh, uint dwMaximumSizeLow, ulong lpName) {
            return CreateFileMappingCore(hFile, flProtect, ((ulong)dwMaximumSizeHigh << 32) | dwMaximumSizeLow, lpName, ansi: false);
        }

        /// <inheritdoc cref="CreateFileMappingW"/>
        public ulong CreateFileMappingA(ulong hFile, ulong lpFileMappingAttributes, uint flProtect, uint dwMaximumSizeHigh, uint dwMaximumSizeLow, ulong lpName) {
            return CreateFileMappingCore(hFile, flProtect, ((ulong)dwMaximumSizeHigh << 32) | dwMaximumSizeLow, lpName, ansi: true);
        }

        /// <summary>
        /// Opens an existing named file mapping.
        /// </summary>
        /// <param name="dwDesiredAccess">FILE_MAP_READ, FILE_MAP_WRITE or FILE_MAP_ALL_ACCESS.</param>
        /// <param name="bInheritHandle">Ignored, since there are no child processes.</param>
        /// <param name="lpName">The mapping's name.</param>
        /// <returns>A handle, or NULL; see <see cref="OpenEventW"/>.</returns>
        public ulong OpenFileMappingW(uint dwDesiredAccess, bool bInheritHandle, ulong lpName) {
            return OpenNamedObject<SectionObject>(dwDesiredAccess, lpName, GetFileMapAccess);
        }

        /// <summary>
        /// Maps a view of a file mapping into the address space.
        /// </summary>
        /// <param name="hFileMappingObject">The mapping.</param>
        /// <param name="dwDesiredAccess">FILE_MAP_READ, FILE_MAP_WRITE (or FILE_MAP_ALL_ACCESS), or FILE_MAP_COPY for a copy-on-write view; optionally with FILE_MAP_EXECUTE.</param>
        /// <param name="dwFileOffsetHigh">The view's offset in the mapping, high 32 bits.</param>
        /// <param name="dwFileOffsetLow">The view's offset, low 32 bits: a multiple of 64 KiB.</param>
        /// <param name="dwNumberOfBytesToMap">The view's size, or 0 for the rest of the mapping.</param>
        /// <returns>The view's address, or NULL; see <see cref="MapViewOfFileEx"/>.</returns>
        public ulong MapViewOfFile(ulong hFileMappingObject, uint dwDesiredAccess, uint dwFileOffsetHigh, uint dwFileOffsetLow, ulong dwNumberOfBytesToMap) {
            return MapViewOfFileEx(hFileMappingObject, dwDesiredAccess, dwFileOffsetHigh, dwFileOffsetLow, dwNumberOfBytesToMap, 0);
        }

        /// <summary>
        /// Maps a view of a file mapping into the address space, at an address of the
        /// program's choice. Every view of a mapping shares its memory, except
        /// copy-on-write views, which get their own copy right away.
        /// </summary>
        /// <param name="hFileMappingObject">The mapping.</param>
        /// <param name="dwDesiredAccess">FILE_MAP_READ, FILE_MAP_WRITE (or FILE_MAP_ALL_ACCESS), or FILE_MAP_COPY for a copy-on-write view; optionally with FILE_MAP_EXECUTE.</param>
        /// <param name="dwFileOffsetHigh">The view's offset in the mapping, high 32 bits.</param>
        /// <param name="dwFileOffsetLow">The view's offset, low 32 bits: a multiple of 64 KiB.</param>
        /// <param name="dwNumberOfBytesToMap">The view's size, or 0 for the rest of the mapping.</param>
        /// <param name="lpBaseAddress">Where to map it, a multiple of 64 KiB, or NULL for anywhere.</param>
        /// <returns>
        /// The view's address, or NULL: ERROR_INVALID_HANDLE; ERROR_ACCESS_DENIED for access
        /// the mapping or handle doesn't allow, or a range past the mapping's end;
        /// ERROR_MAPPED_ALIGNMENT for an unaligned offset or address; ERROR_INVALID_ADDRESS
        /// if the address is taken; ERROR_NOT_ENOUGH_MEMORY, ERROR_COMMITMENT_LIMIT.
        /// </returns>
        public ulong MapViewOfFileEx(ulong hFileMappingObject, uint dwDesiredAccess, uint dwFileOffsetHigh, uint dwFileOffsetLow, ulong dwNumberOfBytesToMap, ulong lpBaseAddress) {
            if (!handles.TryGet(hFileMappingObject, out SectionObject? section, out HandleAccess access)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return 0;
            }

            // An image's views ignore the access asked for: each section gets its own protection.
            if (section.Image is not null) {
                if ((access & HandleAccess.Read) == 0) {
                    SetLastError(ERROR_ACCESS_DENIED);
                    return 0;
                }

                return MapImageView(section, ((ulong)dwFileOffsetHigh << 32) | dwFileOffsetLow, dwNumberOfBytesToMap, lpBaseAddress);
            }

            bool copy = (dwDesiredAccess & ~FILE_MAP_EXECUTE) == FILE_MAP_COPY;
            bool write = !copy && (dwDesiredAccess & FILE_MAP_WRITE) != 0;
            bool execute = (dwDesiredAccess & FILE_MAP_EXECUTE) != 0;
            uint protection = section.Protection;

            bool sectionAllows =
                (!write || protection is PAGE_READWRITE or PAGE_EXECUTE_READWRITE) &&
                (!copy || protection is PAGE_READWRITE or PAGE_WRITECOPY or PAGE_EXECUTE_READWRITE or PAGE_EXECUTE_WRITECOPY) &&
                (!execute || protection is PAGE_EXECUTE_READ or PAGE_EXECUTE_READWRITE or PAGE_EXECUTE_WRITECOPY);

            if (!sectionAllows || (access & HandleAccess.Read) == 0 || (write && (access & HandleAccess.Write) == 0)) {
                SetLastError(ERROR_ACCESS_DENIED);
                return 0;
            }

            ulong offset = ((ulong)dwFileOffsetHigh << 32) | dwFileOffsetLow;

            if ((offset & (VirtualMemory.AllocationGranularity - 1)) != 0 || (lpBaseAddress & (VirtualMemory.AllocationGranularity - 1)) != 0) {
                SetLastError(ERROR_MAPPED_ALIGNMENT);
                return 0;
            }

            if (offset >= section.Size || dwNumberOfBytesToMap > section.Size - offset) {
                SetLastError(ERROR_ACCESS_DENIED);
                return 0;
            }

            ulong length = dwNumberOfBytesToMap == 0 ? section.Size - offset : dwNumberOfBytesToMap;
            int firstPage = (int)(offset >> VirtualMemory.PageShift);
            int pageCount = (int)(((offset + length + VirtualMemory.PageMask) >> VirtualMemory.PageShift) - (ulong)firstPage);

            PageProtection pageProtection = (write || copy ? PageProtection.ReadWrite : PageProtection.Read) | (execute ? PageProtection.Execute : PageProtection.None);
            VirtualMemory space = memory.AddressSpace;

            MemoryResult result = copy
                ? space.MapCopy(section.Memory, firstPage, pageCount, pageProtection, lpBaseAddress, out ulong view)
                : space.MapShared(section.Memory, firstPage, pageCount, pageProtection, lpBaseAddress, out view);

            if (result != MemoryResult.Success) {
                SetLastError(GetMemoryError(result));
                return 0;
            }

            // The view keeps the mapping, and its file, alive.
            section.AddReference();
            views[view] = (section, write && section.File is not null);
            return view;
        }

        /// <summary>
        /// Unmaps a view. A writable view of a file's mapping writes it back to the file first.
        /// </summary>
        /// <param name="lpBaseAddress">Any address in the view.</param>
        /// <returns>Whether it's in a view; otherwise ERROR_INVALID_ADDRESS.</returns>
        public bool UnmapViewOfFile(ulong lpBaseAddress) {
            VirtualMemory space = memory.AddressSpace;

            if (!space.TryFindView(lpBaseAddress, out ulong view, out _, out _) || !views.Remove(view, out (SectionObject Section, bool WriteBack) entry)) {
                SetLastError(ERROR_INVALID_ADDRESS);
                return false;
            }

            if (entry.WriteBack)
                entry.Section.WriteBack();

            space.Unmap(view);
            entry.Section.Release();
            return true;
        }

        /// <summary>
        /// Unmaps every view the process still has, as when it ends: writable views of files
        /// are written back, and the mappings lose the views' references.
        /// </summary>
        internal void UnmapAllViews() {
            foreach (ulong view in views.Keys.ToArray())
                UnmapViewOfFile(view);
        }

        /// <summary>
        /// Writes a view's changes to its mapping's file. The whole mapping is written back.
        /// </summary>
        /// <param name="lpBaseAddress">Any address in the view.</param>
        /// <param name="dwNumberOfBytesToFlush">How much to flush; the whole mapping is.</param>
        /// <returns>Whether it's in a view; otherwise ERROR_INVALID_ADDRESS.</returns>
        public bool FlushViewOfFile(ulong lpBaseAddress, ulong dwNumberOfBytesToFlush) {
            if (!memory.AddressSpace.TryFindView(lpBaseAddress, out ulong view, out _, out _) || !views.TryGetValue(view, out (SectionObject Section, bool WriteBack) entry)) {
                SetLastError(ERROR_INVALID_ADDRESS);
                return false;
            }

            // A copy-on-write view's changes are its own.
            if (memory.AddressSpace.TryFindView(view, out _, out _, out SharedMemory? shared) && shared is not null &&
                entry.Section.Protection is PAGE_READWRITE or PAGE_EXECUTE_READWRITE)
                entry.Section.WriteBack();

            return true;
        }

        /// <summary>
        /// Creates a notification that's signaled while the VM's free memory is low, or high.
        /// Low is less than 1/128 of the RAM free; high is three times that.
        /// </summary>
        /// <param name="NotificationType">LowMemoryResourceNotification or HighMemoryResourceNotification.</param>
        /// <returns>A handle to wait on, or NULL with ERROR_INVALID_PARAMETER.</returns>
        public ulong CreateMemoryResourceNotification(uint NotificationType) {
            if (NotificationType != LowMemoryResourceNotification && NotificationType != HighMemoryResourceNotification) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            VirtualMemory space = memory.AddressSpace;
            long low = Math.Max(1, space.CommitLimitPages / 128);
            bool lowType = NotificationType == LowMemoryResourceNotification;

            MemoryNotificationObject notification = new(() => {
                long free = space.CommitLimitPages - space.SystemCommittedPages;
                return lowType ? free < low : free >= 3 * low;
            });

            if (!handles.TryAdd(notification, HandleAccess.All, out ulong handle)) {
                SetLastError(ERROR_TOO_MANY_OPEN_FILES);
                return 0;
            }

            return handle;
        }

        /// <summary>
        /// Gets whether a memory resource notification is signaled.
        /// </summary>
        /// <param name="ResourceNotificationHandle">The notification.</param>
        /// <param name="ResourceState">Receives whether it's signaled.</param>
        /// <returns>Whether it's a notification handle; otherwise ERROR_INVALID_HANDLE.</returns>
        /// <exception cref="VMAccessViolationException"><paramref name="ResourceState"/> isn't writable; on Windows the program would crash too.</exception>
        public bool QueryMemoryResourceNotification(ulong ResourceNotificationHandle, ulong ResourceState) {
            if (!handles.TryGet(ResourceNotificationHandle, out MemoryNotificationObject? notification)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            WriteGuestUInt32(ResourceState, notification.IsSignaled ? 1u : 0u);
            return true;
        }

        private ulong CreateFileMappingCore(ulong hFile, uint flProtect, ulong size, ulong lpName, bool ansi) {
            uint protection = flProtect & 0xFF;
            uint flags = flProtect & ~0xFFu;

            if (protection is not (PAGE_READONLY or PAGE_READWRITE or PAGE_WRITECOPY or PAGE_EXECUTE_READ or PAGE_EXECUTE_READWRITE or PAGE_EXECUTE_WRITECOPY) ||
                (flags & ~(SEC_IMAGE | SEC_RESERVE | SEC_COMMIT | SEC_NOCACHE | SEC_WRITECOMBINE | SEC_LARGE_PAGES)) != 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            if ((flags & (SEC_RESERVE | SEC_LARGE_PAGES)) != 0) {
                SetLastError(ERROR_NOT_SUPPORTED);
                return 0;
            }

            bool image = (flags & SEC_IMAGE) != 0;
            bool writable = protection is PAGE_READWRITE or PAGE_EXECUTE_READWRITE;
            FileObject? file = null;

            if (IsCurrentProcessPseudoHandle(hFile)) {
                // INVALID_HANDLE_VALUE: backed by the page file, so it needs a size, and
                // isn't an image.
                if (size == 0 || image) {
                    SetLastError(ERROR_INVALID_PARAMETER);
                    return 0;
                }
            } else {
                if (!handles.TryGet(hFile, out file, out HandleAccess fileAccess)) {
                    SetLastError(ERROR_INVALID_HANDLE);
                    return 0;
                }

                if ((fileAccess & HandleAccess.Read) == 0 || (writable && !image && (fileAccess & HandleAccess.Write) == 0)) {
                    SetLastError(ERROR_ACCESS_DENIED);
                    return 0;
                }

                // An image mapping lays the file out as the loader maps it; its size is the image's.
                if (image) {
                    FileObject imageFile = file;
                    return CreateNamedObject(lpName, HandleAccess.All, () => CreateImageSection(imageFile), ansi);
                }

                ulong fileLength = (ulong)file.Stream.Length;

                if (size == 0)
                    size = fileLength;

                if (size == 0) {
                    SetLastError(ERROR_FILE_INVALID);
                    return 0;
                }

                // Only a writable mapping may extend its file.
                if (size > fileLength && !writable) {
                    SetLastError(ERROR_ACCESS_DENIED);
                    return 0;
                }
            }

            FileObject? backing = file;

            return CreateNamedObject(lpName, HandleAccess.All, () => CreateSection(size, protection, backing), ansi);
        }

        /// <summary>
        /// Creates a mapping's memory, filled from its file (extending the file first if
        /// the mapping is larger), or zero-filled for the page file.
        /// </summary>
        /// <returns>The mapping, or null with the last error set.</returns>
        private SectionObject? CreateSection(ulong size, uint protection, FileObject? file) {
            VirtualMemory space = memory.AddressSpace;

            if (space.CreateShared(size, out SharedMemory? shared) != MemoryResult.Success) {
                SetLastError(file is null ? ERROR_COMMITMENT_LIMIT : ERROR_NOT_ENOUGH_MEMORY);
                return null;
            }

            if (file is not null) {
                Stream stream = file.Stream;
                long fileLength = stream.Length;

                if ((ulong)fileLength < size) {
                    if (!disk.TryResize(fileLength, (long)size)) {
                        space.ReleaseShared(shared!);
                        SetLastError(ERROR_DISK_FULL);
                        return null;
                    }

                    stream.SetLength((long)size);
                }

                long position = stream.Position;
                byte[] chunk = new byte[VirtualMemory.PageSize];

                try {
                    stream.Position = 0;

                    for (long offset = 0; offset < fileLength && (ulong)offset < size; offset += chunk.Length) {
                        int count = stream.Read(chunk, 0, (int)Math.Min(chunk.Length, Math.Min(fileLength, (long)size) - offset));

                        if (count <= 0)
                            break;

                        space.WriteShared(shared!, offset, chunk.AsSpan(0, count));
                    }
                } finally {
                    stream.Position = position;
                }

                file.AddReference();
            }

            return new SectionObject(space, shared!, size, protection, file);
        }

        /// <summary>
        /// Creates an image mapping (SEC_IMAGE): the file parsed as a PE image and laid out
        /// as the loader maps it, SizeOfImage bytes long.
        /// </summary>
        /// <returns>The mapping, or null with the last error set: ERROR_BAD_EXE_FORMAT for a file that isn't a valid image, ERROR_NOT_ENOUGH_MEMORY.</returns>
        private SectionObject? CreateImageSection(FileObject file) {
            VirtualMemory space = memory.AddressSpace;
            Stream stream = file.Stream;
            long length = stream.Length;

            if (length == 0 || length > int.MaxValue) {
                SetLastError(ERROR_BAD_EXE_FORMAT);
                return null;
            }

            // The file is on the VM's disk, whose quota bounds its size.
            byte[] bytes = new byte[length];
            long position = stream.Position;

            try {
                stream.Position = 0;
                stream.ReadExactly(bytes);
            } finally {
                stream.Position = position;
            }

            PeNet.PeFile pe;
            ulong sizeOfImage;

            try {
                pe = new PeNet.PeFile(bytes);
                sizeOfImage = pe.ImageNtHeaders?.OptionalHeader.SizeOfImage ?? 0;
                PeImageLoader.GetBitness(pe);
            } catch (Exception e) when (e is not OutOfMemoryException) {
                // Whatever a malformed file makes the parser throw, it's just a bad image.
                SetLastError(ERROR_BAD_EXE_FORMAT);
                return null;
            }

            if (sizeOfImage == 0 || sizeOfImage > space.MaxAddress) {
                SetLastError(ERROR_BAD_EXE_FORMAT);
                return null;
            }

            if (space.CreateShared(sizeOfImage, out SharedMemory? shared) != MemoryResult.Success) {
                SetLastError(ERROR_NOT_ENOUGH_MEMORY);
                return null;
            }

            try {
                PeImageLoader.LayOutImage(pe, (offset, data) => space.WriteShared(shared!, (long)offset, data));
            } catch (BadImageFormatException) {
                space.ReleaseShared(shared!);
                SetLastError(ERROR_BAD_EXE_FORMAT);
                return null;
            }

            file.AddReference();

            // Views of an image are copies of it, which may be executed and written (copy-on-write).
            return new SectionObject(space, shared!, sizeOfImage, PAGE_EXECUTE_WRITECOPY, file) { Image = pe };
        }

        /// <summary>
        /// Maps a view of an image mapping, as Windows maps an image: all of it, at its
        /// preferred base if that's free (or the address asked for), otherwise anywhere with
        /// base relocations applied; then each section gets the protection its
        /// characteristics ask for. Each view is the program's own copy.
        /// </summary>
        /// <returns>The view's address, or NULL with the last error set.</returns>
        private ulong MapImageView(SectionObject section, ulong offset, ulong length, ulong address) {
            PeNet.PeFile pe = section.Image!;

            if (offset != 0 || (length != 0 && length != section.Size)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            VirtualMemory space = memory.AddressSpace;
            int pageCount = (int)((section.Size + VirtualMemory.PageMask) >> VirtualMemory.PageShift);
            ulong preferred = pe.ImageNtHeaders!.OptionalHeader.ImageBase;
            PageProtection all = PageProtection.ReadWrite | PageProtection.Execute;

            MemoryResult result = space.MapCopy(section.Memory, 0, pageCount, all, address != 0 ? address : preferred, out ulong view);

            // The preferred base is taken: anywhere, relocated.
            if (result != MemoryResult.Success && address == 0)
                result = space.MapCopy(section.Memory, 0, pageCount, all, 0, out view);

            if (result != MemoryResult.Success) {
                SetLastError(GetMemoryError(result));
                return 0;
            }

            try {
                PeImageLoader.PrepareImageView(pe, space, view);
            } catch (BadImageFormatException) {
                space.Unmap(view);
                SetLastError(ERROR_BAD_EXE_FORMAT);
                return 0;
            }

            section.AddReference();
            views[view] = (section, false);
            return view;
        }

        /// <summary>
        /// Maps FILE_MAP_* rights asked of OpenFileMapping or DuplicateHandle to a handle's access.
        /// </summary>
        private static HandleAccess GetFileMapAccess(uint desiredAccess) {
            const uint GenericAll = 0x10000000;
            const uint GenericWrite = 0x40000000;
            const uint GenericRead = 0x80000000;

            HandleAccess access = HandleAccess.None;

            if ((desiredAccess & (FILE_MAP_READ | FILE_MAP_WRITE | FILE_MAP_COPY | GenericRead | GenericAll)) != 0)
                access |= HandleAccess.Read;

            if ((desiredAccess & (FILE_MAP_WRITE | GenericWrite | GenericAll)) != 0)
                access |= HandleAccess.Write;

            return access;
        }
    }
}
