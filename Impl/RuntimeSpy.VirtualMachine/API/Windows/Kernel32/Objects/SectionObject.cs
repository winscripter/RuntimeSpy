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
    /// <summary>
    /// A file mapping (section): memory that views map, backed by the page file or by a
    /// file on the VM's disk.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The memory lives in the VM's RAM either way. A file's contents are read in when the
    /// mapping is created, and written back by FlushViewOfFile and when a writable view
    /// is unmapped. Until then, ReadFile and WriteFile on the same file don't see the
    /// views' changes, nor the views theirs, unlike on Windows. Views still mapped when
    /// the process exits aren't written back yet.
    /// </para>
    /// <para>
    /// Every view holds a reference, so the mapping, and the file it keeps open, last
    /// until both its handles and its views are gone.
    /// </para>
    /// </remarks>
    internal sealed class SectionObject : KernelObject {
        private readonly VirtualMemory space;

        public SectionObject(VirtualMemory space, SharedMemory memory, ulong size, uint protection, FileObject? file) {
            this.space = space;
            Memory = memory;
            Size = size;
            Protection = protection;
            File = file;
        }

        public SharedMemory Memory { get; }

        /// <summary>
        /// The mapping's size in bytes.
        /// </summary>
        public ulong Size { get; }

        /// <summary>
        /// The PAGE_* protection it was created with, which limits what views may do.
        /// </summary>
        public uint Protection { get; }

        /// <summary>
        /// The file it maps, or null for the page file. The mapping holds a reference to it.
        /// </summary>
        public FileObject? File { get; }

        /// <summary>
        /// For an image mapping (SEC_IMAGE), the parsed image: the memory holds it laid out
        /// as it's mapped, and each view gets relocated and protected as Windows maps images.
        /// Null for a data mapping.
        /// </summary>
        public PeNet.PeFile? Image { get; init; }

        /// <summary>
        /// Writes the mapping's contents back to its file, if it has one.
        /// </summary>
        public void WriteBack() {
            // An image mapping's memory is laid out differently from its file, and never written back.
            if (File is null || Image is not null)
                return;

            Stream stream = File.Stream;
            long length = (long)Math.Min(Size, (ulong)stream.Length);
            long position = stream.Position;
            byte[] chunk = new byte[VirtualMemory.PageSize];

            try {
                stream.Position = 0;

                for (long offset = 0; offset < length; offset += chunk.Length) {
                    int count = (int)Math.Min(chunk.Length, length - offset);
                    space.ReadShared(Memory, offset, chunk.AsSpan(0, count));
                    stream.Write(chunk, 0, count);
                }
            } finally {
                // The file pointer belongs to the file's handles.
                stream.Position = position;
            }
        }

        protected override void OnClose() {
            space.ReleaseShared(Memory);
            File?.Release();
        }
    }

    /// <summary>
    /// A memory resource notification: signaled while the VM's free memory is low, or
    /// while it's high.
    /// </summary>
    internal sealed class MemoryNotificationObject : WaitableObject {
        private readonly Func<bool> isSignaled;

        public MemoryNotificationObject(Func<bool> isSignaled) {
            this.isSignaled = isSignaled;
        }

        public override bool IsSignaled => isSignaled();
    }
}
