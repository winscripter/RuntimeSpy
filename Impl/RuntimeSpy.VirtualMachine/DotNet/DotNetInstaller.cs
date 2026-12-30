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

using System.Diagnostics;
using System.IO.Compression;
using Zio;

namespace RuntimeSpy.VirtualMachine.DotNet {
    /// <summary>
    /// Puts .NET runtimes and SDKs on a VM's disk, where the installers for Windows would. Those
    /// can't run in the VM, since they have a graphical user interface.
    /// </summary>
    /// <remarks>
    /// The disk grows by what's installed and shrinks when it's uninstalled, so the room
    /// programs have for their own files stays the same. Use one installer per disk: it
    /// remembers by how much the disk has grown.
    /// </remarks>
    public sealed class DotNetInstaller {
        /// <summary>
        /// The most an installation can take. The disk is in the host's memory.
        /// </summary>
        private const long MaxInstallBytes = 1536L * 1024 * 1024;

        private const string HostFxr = "hostfxr.dll";
        private const string Muxer = "dotnet.exe";

        /// <summary>
        /// The folders next to the SDKs that only SDKs use.
        /// </summary>
        private static readonly string[] SdkFolders = ["sdk", "sdk-manifests", "packs", "library-packs", "templates", "metadata"];

        /// <summary>
        /// How long files are written before the host gets a turn: in the browser, there's
        /// only one thread.
        /// </summary>
        private static readonly TimeSpan SliceDuration = TimeSpan.FromMilliseconds(30);

        private readonly VMDisk disk;
        private readonly long ownQuota;

        /// <summary>
        /// What the disk has grown by for each file and folder.
        /// </summary>
        private readonly Dictionary<UPath, long> room = new();

        /// <summary>
        /// Creates an installer.
        /// </summary>
        /// <param name="disk">The disk to install to.</param>
        public DotNetInstaller(VMDisk disk) {
            this.disk = disk;
            ownQuota = disk.QuotaBytes;
        }

        private IFileSystem FileSystem => disk.FileSystem;

        /// <summary>
        /// The folder .NET is installed in, as on 64-bit Windows.
        /// </summary>
        /// <param name="bitness">32 or 64.</param>
        /// <returns>The folder.</returns>
        public static UPath GetRoot(int bitness) => bitness == 32 ? "/C/Program Files (x86)/dotnet" : "/C/Program Files/dotnet";

        /// <summary>
        /// Lists what's installed, no matter how it got there.
        /// </summary>
        /// <returns>The frameworks and SDKs.</returns>
        public IReadOnlyList<DotNetInstallation> GetInstallations() {
            List<DotNetInstallation> found = new();

            foreach (int bitness in new[] { 64, 32 }) {
                UPath root = GetRoot(bitness);

                foreach (UPath framework in GetFolders(root / "shared")) {
                    foreach (UPath version in GetFolders(framework))
                        found.Add(new DotNetInstallation(framework.GetName(), version.GetName(), bitness, version, GetSize(version)));
                }

                foreach (UPath version in GetFolders(root / "sdk").Where(f => char.IsAsciiDigit(f.GetName()[0])))
                    found.Add(new DotNetInstallation(DotNetInstallation.Sdk, version.GetName(), bitness, version, GetSize(version)));
            }

            return found;
        }

        /// <summary>
        /// Installs runtimes from their NuGet packages, which have the same files as the
        /// downloads for Windows: <c>Microsoft.NETCore.App.Runtime.win-x64</c>,
        /// <c>Microsoft.AspNetCore.App.Runtime.win-x64</c> and so on, and
        /// <c>runtime.win-x64.Microsoft.NETCore.DotNetHost</c> for dotnet.exe, which is only
        /// used if there is none yet.
        /// </summary>
        /// <param name="packages">The packages (.nupkg).</param>
        /// <param name="version">The version of the runtimes.</param>
        /// <param name="bitness">32 or 64, which the packages have to be for.</param>
        /// <param name="progress">Called with how much is done, from 0 to 1.</param>
        /// <param name="cancellationToken">Cancels the installation, and removes what it did so far.</param>
        /// <returns>A task that completes when they're installed.</returns>
        /// <exception cref="InvalidDataException">A package isn't one of these.</exception>
        /// <exception cref="IOException">There isn't enough memory, or a program uses one of the files.</exception>
        public async Task InstallPackagesAsync(IEnumerable<Stream> packages, string version, int bitness, Action<double>? progress = null, CancellationToken cancellationToken = default) {
            string rid = bitness == 32 ? "win-x86" : "win-x64";
            string prefix = $"runtimes/{rid}/";
            string runtimeSuffix = $".Runtime.{rid}.nuspec";
            UPath root = GetRoot(bitness);
            Dictionary<UPath, ZipArchiveEntry> files = new();
            List<ZipArchive> archives = new();

            CheckName(version);

            try {
                foreach (Stream package in packages) {
                    ZipArchive archive = await AsyncZipStream.OpenAsync(package, cancellationToken);
                    archives.Add(archive);

                    string? nuspec = archive.Entries.FirstOrDefault(e => e.FullName.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase))?.FullName;
                    string? framework = nuspec is not null && nuspec.EndsWith(runtimeSuffix, StringComparison.OrdinalIgnoreCase)
                        ? nuspec.Substring(0, nuspec.Length - runtimeSuffix.Length)
                        : null;
                    int before = files.Count;

                    foreach (ZipArchiveEntry entry in archive.Entries) {
                        if (!entry.FullName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || entry.Name.Length == 0)
                            continue;

                        CheckName(entry.Name);

                        if (framework is null) {
                            if (entry.Name == Muxer)
                                files[root / Muxer] = entry;
                        } else {
                            CheckName(framework);
                            files[entry.Name == HostFxr ? root / "host/fxr" / version / HostFxr : root / "shared" / framework / version / entry.Name] = entry;
                        }
                    }

                    if (files.Count == before)
                        throw new InvalidDataException($"{nuspec ?? "The package"} has no .NET runtime for {rid}.");
                }

                if (FileSystem.FileExists(root / Muxer))
                    files.Remove(root / Muxer);

                await WriteAsync(files, root, progress, cancellationToken);
            } finally {
                foreach (ZipArchive archive in archives)
                    await archive.DisposeAsync();
            }
        }

        /// <summary>
        /// Installs a runtime or SDK from the .zip file ("binaries") Microsoft offers for Windows.
        /// </summary>
        /// <param name="zip">The file. It has to be seekable, and is only read asynchronously.</param>
        /// <param name="name">Its name, which says what it's for if its contents don't.</param>
        /// <param name="progress">Called with how much is done, from 0 to 1.</param>
        /// <param name="cancellationToken">Cancels the installation, and removes what it did so far.</param>
        /// <returns>Whether it's for 32-bit or 64-bit programs: 32 or 64.</returns>
        /// <exception cref="InvalidDataException">It isn't such a file.</exception>
        /// <exception cref="IOException">There isn't enough memory, or a program uses one of the files.</exception>
        public async Task<int> InstallArchiveAsync(Stream zip, string name, Action<double>? progress = null, CancellationToken cancellationToken = default) {
            await using ZipArchive archive = await AsyncZipStream.OpenAsync(zip, cancellationToken);
            ZipArchiveEntry[] entries = archive.Entries.Where(e => e.Name.Length != 0).ToArray();

            if (!entries.Any(e => e.FullName.StartsWith("shared/", StringComparison.Ordinal) || e.FullName.StartsWith("sdk/", StringComparison.Ordinal)))
                throw new InvalidDataException($"{name} isn't a .NET runtime or SDK. Use the .zip file with the binaries for Windows, not the installer or the source code.");

            int bitness = await GetBitnessAsync(entries, name, cancellationToken);
            UPath root = GetRoot(bitness);
            Dictionary<UPath, ZipArchiveEntry> files = new();

            foreach (ZipArchiveEntry entry in entries) {
                string[] segments = entry.FullName.Split('/');

                foreach (string segment in segments)
                    CheckName(segment);

                files[root / entry.FullName] = entry;
            }

            // An older dotnet.exe mustn't replace a newer one, which works with older versions too.
            Version? installed = GetFolders(root / "host/fxr").Select(f => ParseVersion(f.GetName())).Max();
            Version? added = entries.Where(e => e.Name == HostFxr).Select(e => ParseVersion(e.FullName.Split('/')[^2])).Max();

            if (installed is not null && (added is null || added < installed)) {
                foreach (UPath file in files.Keys.Where(f => f.GetDirectory() == root && FileSystem.FileExists(f)).ToArray())
                    files.Remove(file);
            }

            await WriteAsync(files, root, progress, cancellationToken);
            return bitness;
        }

        /// <summary>
        /// Removes a framework or SDK, and what nothing else needs then.
        /// </summary>
        /// <param name="installation">One of <see cref="GetInstallations"/>.</param>
        /// <exception cref="IOException">A program uses one of the files.</exception>
        public void Uninstall(DotNetInstallation installation) {
            UPath root = GetRoot(installation.Bitness);

            try {
                Delete(installation.Folder);

                if (installation.Name == DotNetInstallation.Runtime)
                    Delete(root / "host/fxr" / installation.Version);

                DotNetInstallation[] left = GetInstallations().Where(i => i.Bitness == installation.Bitness).ToArray();

                if (left.Length == 0) {
                    Delete(root);
                } else if (installation.Name == DotNetInstallation.Sdk) {
                    if (!left.Any(i => i.Name == DotNetInstallation.Sdk)) {
                        foreach (string folder in SdkFolders)
                            Delete(root / folder);
                    }
                } else if (!left.Any(i => i.Name == installation.Name)) {
                    Delete(installation.Folder.GetDirectory());
                }
            } finally {
                UpdateDiskSize();
            }
        }

        private void Delete(UPath folder) {
            if (FileSystem.DirectoryExists(folder))
                FileSystem.DeleteDirectory(folder, isRecursive: true);

            foreach (UPath path in room.Keys.Where(p => p == folder || p.IsInDirectory(folder, recursive: true)).ToArray())
                room.Remove(path);
        }

        /// <summary>
        /// Writes files, or none of them if one can't be.
        /// </summary>
        private async Task WriteAsync(Dictionary<UPath, ZipArchiveEntry> files, UPath root, Action<double>? progress, CancellationToken cancellationToken) {
            // Not Sum, which throws for the sizes a broken file may claim.
            long total = 0;

            foreach (ZipArchiveEntry entry in files.Values) {
                if (entry.Length > MaxInstallBytes || (total += entry.Length) > MaxInstallBytes)
                    throw new InvalidDataException($"It's too large: at most {MaxInstallBytes / (1024 * 1024)} MB can be installed at once.");
            }

            // What's there already, such as of a runtime an SDK brings along, isn't undone on failure.
            List<UPath> newFiles = files.Keys.Where(f => !FileSystem.FileExists(f)).ToList();
            List<UPath> newFolders = files.Keys.SelectMany(f => GetMissingFolders(f.GetDirectory())).Distinct().OrderBy(f => f.FullName.Length).ToList();

            foreach (UPath file in newFiles)
                room[file] = VMDisk.GetChargedBytes(files[file].Length);

            foreach (UPath folder in newFolders)
                room[folder] = VMDisk.GetChargedBytes(0);

            bool done = false;

            try {
                UpdateDiskSize();

                foreach (UPath folder in newFolders)
                    FileSystem.CreateDirectory(folder);

                long written = 0;
                long sliceStart = Stopwatch.GetTimestamp();

                foreach ((UPath file, ZipArchiveEntry entry) in files) {
                    cancellationToken.ThrowIfCancellationRequested();

                    // Read first, so a file is written as a whole or not at all.
                    FileSystem.WriteAllBytes(file, await ReadAsync(entry, cancellationToken));
                    written += entry.Length;

                    if (Stopwatch.GetElapsedTime(sliceStart) >= SliceDuration) {
                        progress?.Invoke((double)written / total);
                        await Task.Delay(1, cancellationToken);
                        sliceStart = Stopwatch.GetTimestamp();
                    }
                }

                done = true;
                progress?.Invoke(1);
            } catch (OutOfMemoryException e) {
                throw new IOException("There isn't enough memory for it.", e);
            } finally {
                if (!done)
                    Undo(newFiles, newFolders);

                UpdateDiskSize();
            }
        }

        private void Undo(List<UPath> newFiles, List<UPath> newFolders) {
            foreach (UPath file in newFiles) {
                room.Remove(file);

                try {
                    if (FileSystem.FileExists(file))
                        FileSystem.DeleteFile(file);
                } catch (IOException) {
                    // A program has opened it already.
                }
            }

            // The inner ones first.
            foreach (UPath folder in Enumerable.Reverse(newFolders)) {
                room.Remove(folder);

                try {
                    if (FileSystem.DirectoryExists(folder))
                        FileSystem.DeleteDirectory(folder, isRecursive: false);
                } catch (IOException) {
                    // It isn't empty.
                }
            }
        }

        private void UpdateDiskSize() {
            disk.SetQuota(ownQuota + room.Values.Sum());
            disk.RecalculateUsage();
        }

        private IEnumerable<UPath> GetMissingFolders(UPath folder) {
            while (!FileSystem.DirectoryExists(folder)) {
                yield return folder;
                folder = folder.GetDirectory();
            }
        }

        private UPath[] GetFolders(UPath folder) {
            return FileSystem.DirectoryExists(folder) ? FileSystem.EnumerateDirectories(folder).ToArray() : [];
        }

        private long GetSize(UPath folder) {
            return FileSystem.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Sum(FileSystem.GetFileLength);
        }

        private static async Task<byte[]> ReadAsync(ZipArchiveEntry entry, CancellationToken cancellationToken) {
            // Not more than it claims to have, which was checked.
            byte[] bytes = new byte[entry.Length];
            await using Stream content = await entry.OpenAsync(cancellationToken);
            await content.ReadExactlyAsync(bytes, cancellationToken);
            return bytes;
        }

        private static async Task<int> GetBitnessAsync(ZipArchiveEntry[] entries, string name, CancellationToken cancellationToken) {
            ZipArchiveEntry? host = entries.FirstOrDefault(e => e.FullName == Muxer) ?? entries.FirstOrDefault(e => e.Name == HostFxr);
            ushort machine = 0;

            if (host is not null && host.Length is > 0x40 and < 16 * 1024 * 1024) {
                byte[] bytes = await ReadAsync(host, cancellationToken);
                int header = BitConverter.ToInt32(bytes, 0x3C);

                if (header > 0 && header <= bytes.Length - 6)
                    machine = BitConverter.ToUInt16(bytes, header + 4);
            } else {
                machine = name.Contains("win-x64", StringComparison.OrdinalIgnoreCase) ? (ushort)0x8664
                    : name.Contains("win-x86", StringComparison.OrdinalIgnoreCase) ? (ushort)0x14C
                    : (ushort)0;
            }

            return machine switch {
                0x8664 => 64,
                0x14C => 32,
                _ => throw new InvalidDataException($"{name} isn't for x64 or x86 Windows, which the virtual machine needs.")
            };
        }

        /// <summary>
        /// Makes sure that a name from a file can't lead to another folder.
        /// </summary>
        private static void CheckName(string name) {
            if (name.Length == 0 || name is "." or ".." || name.AsSpan().ContainsAny("/\\:*?\"<>|") || name.Any(char.IsControl))
                throw new InvalidDataException($"\"{name}\" isn't a valid file name.");
        }

        private static Version? ParseVersion(string text) => Version.TryParse(text.Split('-')[0], out Version? version) ? version : null;
    }
}
