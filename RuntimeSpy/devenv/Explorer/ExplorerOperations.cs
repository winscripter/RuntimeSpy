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

using RuntimeSpy.VirtualMachine;
using Zio;

namespace devenv.Explorer {
    /// <summary>
    /// A problem to show to the user as is, such as an invalid name or a full disk.
    /// </summary>
    internal sealed class ExplorerException : Exception {
        public ExplorerException(string message)
            : base(message) {
        }
    }

    /// <summary>
    /// What a folder or a selection contains, for the Properties box.
    /// </summary>
    internal readonly record struct ExplorerStats(long Bytes, long BytesOnDisk, int Files, int Folders);

    /// <summary>
    /// The file operations of the explorer, done on the VM disk.
    /// </summary>
    /// <remarks>
    /// Host-side changes to <see cref="VMDisk.FileSystem"/> are not checked against the disk
    /// quota, so every operation that adds data checks the free space first, and every
    /// operation recomputes the disk usage afterwards. Programs in the VM then see the same
    /// quota as if they had made the change themselves.
    /// </remarks>
    internal sealed class ExplorerOperations {
        private readonly VMDisk disk;

        public ExplorerOperations(VMDisk disk) {
            this.disk = disk;
        }

        /// <summary>
        /// Raised after any explorer changed the disk, so that every open explorer lists it again.
        /// </summary>
        public static event Action? DiskChanged;

        /// <summary>
        /// Raised after an explorer renamed or moved a file or folder, with the old and the new path.
        /// </summary>
        public static event Action<UPath, UPath>? Moved;

        /// <summary>
        /// Refreshes the open explorers after another part of the IDE changed the disk.
        /// </summary>
        public static void NotifyDiskChanged() => DiskChanged?.Invoke();

        public IFileSystem FileSystem => disk.FileSystem;

        public long QuotaBytes => disk.QuotaBytes;

        public long UsedBytes => disk.UsedBytes;

        public long FreeBytes => Math.Max(0, disk.QuotaBytes - disk.UsedBytes);

        public UPath CreateFolder(UPath parent) {
            UPath path = parent / GetUniqueName(parent, "New folder", isDirectory: true);
            EnsureSpace(VMDisk.GetChargedBytes(0));
            FileSystem.CreateDirectory(path);
            OnChanged();
            return path;
        }

        public UPath CreateTextFile(UPath parent) {
            UPath path = parent / GetUniqueName(parent, "New Text Document.txt", isDirectory: false);
            EnsureSpace(VMDisk.GetChargedBytes(0));
            FileSystem.WriteAllBytes(path, Array.Empty<byte>());
            OnChanged();
            return path;
        }

        /// <summary>
        /// Writes a file uploaded from the host. An existing name gets a number, like "name (2).txt".
        /// </summary>
        public UPath WriteNewFile(UPath parent, string name, byte[] data) {
            string clean = ExplorerPaths.SanitizeName(name);
            UPath path = parent / GetUniqueName(parent, clean, isDirectory: false);
            EnsureSpace(VMDisk.GetChargedBytes(data.LongLength));
            FileSystem.WriteAllBytes(path, data);
            OnChanged();
            return path;
        }

        /// <summary>
        /// Renames a file or folder in place. Changing only the casing is allowed.
        /// </summary>
        public UPath Rename(UPath path, string newName) {
            newName = newName.Trim();
            string? problem = ExplorerPaths.ValidateName(newName);
            if (problem != null) {
                throw new ExplorerException(problem);
            }
            if (newName == path.GetName()) {
                return path;
            }
            UPath parent = path.GetDirectory();
            if (ExplorerPaths.TryFindChild(FileSystem, parent, newName, directoriesOnly: false, out UPath existing) && existing != path) {
                throw new ExplorerException($"There is already a file or folder named '{existing.GetName()}' in this location.");
            }
            UPath target = parent / newName;
            if (FileSystem.DirectoryExists(path)) {
                FileSystem.MoveDirectory(path, target);
            } else {
                FileSystem.MoveFile(path, target);
            }
            Moved?.Invoke(path, target);
            OnChanged();
            return target;
        }

        public void Delete(IEnumerable<UPath> paths) {
            try {
                foreach (UPath path in paths) {
                    if (path == ExplorerPaths.DriveRoot) {
                        throw new ExplorerException("The drive itself cannot be deleted.");
                    }
                    if (FileSystem.DirectoryExists(path)) {
                        FileSystem.DeleteDirectory(path, isRecursive: true);
                    } else if (FileSystem.FileExists(path)) {
                        FileSystem.DeleteFile(path);
                    }
                }
            } finally {
                // Some items may be gone even if a later one failed.
                OnChanged();
            }
        }

        /// <summary>
        /// Copies or moves items into a folder, like Paste or a drag and drop.
        /// </summary>
        /// <returns>The new paths of the items.</returns>
        public List<UPath> Transfer(IReadOnlyList<UPath> sources, UPath targetFolder, bool move) {
            List<UPath> existing = sources.Where(s => FileSystem.FileExists(s) || FileSystem.DirectoryExists(s)).ToList();
            if (existing.Count == 0) {
                throw new ExplorerException("The items to paste no longer exist.");
            }
            foreach (UPath source in existing) {
                if (FileSystem.DirectoryExists(source) && ExplorerPaths.IsSameOrInside(targetFolder, source)) {
                    throw new ExplorerException($"The destination folder is inside the folder '{source.GetName()}'. A folder cannot be {(move ? "moved" : "copied")} into itself.");
                }
            }
            if (!move) {
                long needed = existing.Sum(s => GetStats(s).BytesOnDisk);
                EnsureSpace(needed);
            }

            List<UPath> results = new();
            try {
                foreach (UPath source in existing) {
                    if (move && source.GetDirectory() == targetFolder) {
                        // Moving into the folder it is already in changes nothing.
                        results.Add(source);
                        continue;
                    }
                    string name = move
                        ? GetUniqueName(targetFolder, source.GetName(), FileSystem.DirectoryExists(source))
                        : GetUniqueCopyName(targetFolder, source.GetName(), FileSystem.DirectoryExists(source));
                    UPath target = targetFolder / name;
                    if (FileSystem.DirectoryExists(source)) {
                        if (move) {
                            FileSystem.MoveDirectory(source, target);
                        } else {
                            CopyDirectory(source, target);
                        }
                    } else if (move) {
                        FileSystem.MoveFile(source, target);
                    } else {
                        FileSystem.CopyFile(source, target, overwrite: false);
                    }
                    if (move) {
                        Moved?.Invoke(source, target);
                    }
                    results.Add(target);
                }
            } finally {
                OnChanged();
            }
            return results;
        }

        public ExplorerStats GetStats(UPath path) {
            if (!FileSystem.DirectoryExists(path)) {
                long length = FileSystem.GetFileLength(path);
                return new ExplorerStats(length, VMDisk.GetChargedBytes(length), 1, 0);
            }
            long bytes = 0;
            long onDisk = path == ExplorerPaths.DriveRoot ? 0 : VMDisk.GetChargedBytes(0);
            int files = 0;
            int folders = 0;
            foreach (UPath file in FileSystem.EnumeratePaths(path, "*", SearchOption.AllDirectories, SearchTarget.File)) {
                long length = FileSystem.GetFileLength(file);
                bytes += length;
                onDisk += VMDisk.GetChargedBytes(length);
                files++;
            }
            foreach (UPath _ in FileSystem.EnumeratePaths(path, "*", SearchOption.AllDirectories, SearchTarget.Directory)) {
                onDisk += VMDisk.GetChargedBytes(0);
                folders++;
            }
            return new ExplorerStats(bytes, onDisk, files, folders);
        }

        public void RecalculateUsage() {
            disk.RecalculateUsage();
        }

        private void OnChanged() {
            disk.RecalculateUsage();
            DiskChanged?.Invoke();
        }

        private void CopyDirectory(UPath source, UPath target) {
            FileSystem.CreateDirectory(target);
            foreach (UPath child in FileSystem.EnumeratePaths(source, "*", SearchOption.TopDirectoryOnly, SearchTarget.Directory)) {
                CopyDirectory(child, target / child.GetName());
            }
            foreach (UPath child in FileSystem.EnumeratePaths(source, "*", SearchOption.TopDirectoryOnly, SearchTarget.File)) {
                FileSystem.CopyFile(child, target / child.GetName(), overwrite: false);
            }
        }

        private void EnsureSpace(long bytes) {
            disk.RecalculateUsage();
            if (disk.UsedBytes + bytes > disk.QuotaBytes) {
                throw new ExplorerException(
                    $"There is not enough space on Local Disk (C:).\n\n" +
                    $"{ExplorerPaths.FormatSize(bytes)} is needed, but only {ExplorerPaths.FormatSize(FreeBytes)} is free.");
            }
        }

        /// <summary>
        /// "name.txt", or "name (2).txt", "name (3).txt", ... if taken (case-insensitively, as on Windows).
        /// </summary>
        private string GetUniqueName(UPath folder, string name, bool isDirectory) {
            if (!NameExists(folder, name)) {
                return name;
            }
            (string stem, string ext) = SplitName(name, isDirectory);
            for (int i = 2; ; i++) {
                string candidate = $"{stem} ({i}){ext}";
                if (!NameExists(folder, candidate)) {
                    return candidate;
                }
            }
        }

        /// <summary>
        /// "name.txt" if free, otherwise "name - Copy.txt", "name - Copy (2).txt", ...
        /// </summary>
        private string GetUniqueCopyName(UPath folder, string name, bool isDirectory) {
            if (!NameExists(folder, name)) {
                return name;
            }
            (string stem, string ext) = SplitName(name, isDirectory);
            string first = $"{stem} - Copy{ext}";
            if (!NameExists(folder, first)) {
                return first;
            }
            for (int i = 2; ; i++) {
                string candidate = $"{stem} - Copy ({i}){ext}";
                if (!NameExists(folder, candidate)) {
                    return candidate;
                }
            }
        }

        private static (string Stem, string Extension) SplitName(string name, bool isDirectory) {
            int dot = name.LastIndexOf('.');
            return isDirectory || dot <= 0 ? (name, "") : (name.Substring(0, dot), name.Substring(dot));
        }

        private bool NameExists(UPath folder, string name) {
            return ExplorerPaths.TryFindChild(FileSystem, folder, name, directoriesOnly: false, out _);
        }
    }

    /// <summary>
    /// The explorer clipboard, shared by all explorer windows so that items can be
    /// cut in one and pasted in another.
    /// </summary>
    internal static class ExplorerClipboard {
        private static List<UPath> paths = new();

        public static IReadOnlyList<UPath> Paths => paths;

        public static bool IsCut { get; private set; }

        public static bool HasItems => paths.Count > 0;

        public static event Action? Changed;

        public static void Set(IEnumerable<UPath> items, bool cut) {
            paths = items.ToList();
            IsCut = cut;
            Changed?.Invoke();
        }

        public static void Clear() {
            paths = new List<UPath>();
            IsCut = false;
            Changed?.Invoke();
        }

        public static bool IsCutItem(UPath path) {
            return IsCut && paths.Contains(path);
        }
    }
}
