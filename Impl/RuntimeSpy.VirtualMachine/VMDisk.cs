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

using Zio;
using Zio.FileSystems;

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// The VM's hard disk: an in-memory file system with a hard size quota.
    /// </summary>
    /// <remarks>
    /// The disk always creates its own <see cref="MemoryFileSystem"/>, so a host file
    /// system can never end up exposed to programs in the VM.
    /// <para>
    /// Usage is counted like a real disk does: in clusters of <see cref="ClusterSize"/>
    /// bytes, with at least one cluster per file. This also limits how much host memory
    /// a program can use by creating huge numbers of empty files.
    /// </para>
    /// <para>
    /// For now the disk holds a single drive, C:, stored under <c>/C</c>.
    /// </para>
    /// </remarks>
    public sealed class VMDisk {
        public const int ClusterSize = 4096;
        public const long DefaultQuotaBytes = 64L * 1024 * 1024;
        public const char DriveLetter = 'C';

        private static readonly UPath DriveRoot = "/C";

        private readonly MemoryFileSystem fs = new();

        public VMDisk(long quotaBytes = DefaultQuotaBytes) {
            if (quotaBytes < ClusterSize)
                throw new ArgumentOutOfRangeException(nameof(quotaBytes), $"The quota must be at least one cluster ({ClusterSize} bytes).");

            QuotaBytes = quotaBytes;
            fs.CreateDirectory(DriveRoot);
        }

        /// <summary>
        /// The disk's contents, for the host to inspect or prepare. Changes made here
        /// directly are not checked against the quota; call <see cref="RecalculateUsage"/>
        /// afterwards.
        /// </summary>
        public IFileSystem FileSystem => fs;

        /// <summary>
        /// Maximum number of bytes programs can use, counted in clusters. Only the host can
        /// change it, with <see cref="SetQuota"/>.
        /// </summary>
        public long QuotaBytes { get; private set; }

        /// <summary>
        /// Bytes currently in use, counted in clusters.
        /// </summary>
        public long UsedBytes { get; private set; }

        /// <summary>
        /// Changes the size of the disk, such as to make room for something the user installs.
        /// </summary>
        /// <param name="quotaBytes">
        /// The new <see cref="QuotaBytes"/>. If more is in use already, nothing is lost, but
        /// nothing can be added either.
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">It's less than a cluster.</exception>
        public void SetQuota(long quotaBytes) {
            if (quotaBytes < ClusterSize)
                throw new ArgumentOutOfRangeException(nameof(quotaBytes), $"The quota must be at least one cluster ({ClusterSize} bytes).");

            QuotaBytes = quotaBytes;
        }

        /// <summary>
        /// Bytes a file of <paramref name="length"/> bytes occupies on disk: whole
        /// clusters, and at least one.
        /// </summary>
        public static long GetChargedBytes(long length) {
            return Math.Max(1, (length + ClusterSize - 1) / ClusterSize) * ClusterSize;
        }

        /// <summary>
        /// Recomputes <see cref="UsedBytes"/> from the files and directories on disk. Each
        /// directory takes one cluster, except the drive's root.
        /// </summary>
        public void RecalculateUsage() {
            long used = 0;

            foreach (UPath file in fs.EnumerateFiles(UPath.Root, "*", SearchOption.AllDirectories))
                used += GetChargedBytes(fs.GetFileLength(file));

            foreach (UPath directory in fs.EnumerateDirectories(DriveRoot, "*", SearchOption.AllDirectories))
                used += GetChargedBytes(0);

            UsedBytes = used;
        }

        /// <summary>
        /// Reserves space for a new, empty file. Fails if the disk is full.
        /// </summary>
        internal bool TryAddFile() => TryCharge(GetChargedBytes(0));

        /// <summary>
        /// Releases the space of a deleted file.
        /// </summary>
        internal void RemoveFile(long length) => UsedBytes -= GetChargedBytes(length);

        /// <summary>
        /// Accounts for a file changing size. Growing fails if the disk would exceed its quota.
        /// </summary>
        internal bool TryResize(long oldLength, long newLength) {
            return TryCharge(GetChargedBytes(newLength) - GetChargedBytes(oldLength));
        }

        private bool TryCharge(long delta) {
            if (delta > 0 && UsedBytes + delta > QuotaBytes)
                return false;

            UsedBytes += delta;
            return true;
        }

        /// <summary>
        /// Finds where a normalized Windows path (such as <c>C:\Dir\File.txt</c>) lives on
        /// disk. Names match case-insensitively, as on Windows, and the result uses the
        /// casing stored on disk. Fails if the drive or any parent directory doesn't exist.
        /// </summary>
        internal bool TryResolve(string fullPath, out DiskPath target) {
            target = default;

            if (fullPath.Length < 3 || char.ToUpperInvariant(fullPath[0]) != DriveLetter)
                return false;

            string[] segments = fullPath.Substring(3).Split('\\', StringSplitOptions.RemoveEmptyEntries);

            if (segments.Length == 0) {
                target = new DiskPath(DriveRoot, exists: true, isDirectory: true);
                return true;
            }

            UPath current = DriveRoot;

            for (int i = 0; i < segments.Length - 1; i++) {
                if (!TryFindEntry(current, segments[i], directoriesOnly: true, out current))
                    return false;
            }

            string last = segments[segments.Length - 1];

            if (TryFindEntry(current, last, directoriesOnly: false, out UPath existing))
                target = new DiskPath(existing, exists: true, isDirectory: fs.DirectoryExists(existing));
            else
                target = new DiskPath(UPath.Combine(current, last), exists: false, isDirectory: false);

            return true;
        }

        private bool TryFindEntry(UPath directory, string name, bool directoriesOnly, out UPath found) {
            UPath exact = UPath.Combine(directory, name);

            if (fs.DirectoryExists(exact) || (!directoriesOnly && fs.FileExists(exact))) {
                found = exact;
                return true;
            }

            SearchTarget kind = directoriesOnly ? SearchTarget.Directory : SearchTarget.Both;

            foreach (UPath entry in fs.EnumeratePaths(directory, "*", SearchOption.TopDirectoryOnly, kind)) {
                if (string.Equals(entry.GetName(), name, StringComparison.OrdinalIgnoreCase)) {
                    found = entry;
                    return true;
                }
            }

            found = default;
            return false;
        }
    }

    /// <summary>
    /// The result of resolving a Windows path on a <see cref="VMDisk"/>.
    /// </summary>
    internal readonly struct DiskPath {
        public DiskPath(UPath path, bool exists, bool isDirectory) {
            Path = path;
            Exists = exists;
            IsDirectory = isDirectory;
        }

        public UPath Path { get; }
        public bool Exists { get; }
        public bool IsDirectory { get; }
    }
}
