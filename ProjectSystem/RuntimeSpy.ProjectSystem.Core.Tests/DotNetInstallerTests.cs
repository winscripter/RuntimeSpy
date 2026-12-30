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
using RuntimeSpy.VirtualMachine.DotNet;
using System.IO.Compression;
using Xunit;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core.Tests {
    public class DotNetInstallerTests {
        const string ROOT = "/C/Program Files/dotnet/";

        readonly VMDisk disk = new();
        readonly DotNetInstaller installer;

        public DotNetInstallerTests() => installer = new DotNetInstaller(disk);

        static MemoryStream Zip(params (string Name, int Size)[] entries) => Zip(0x8664, entries);

        static MemoryStream Zip(ushort machine, params (string Name, int Size)[] entries) {
            byte[] program = new byte[0x100];
            program[0x3C] = 0x80;
            BitConverter.TryWriteBytes(program.AsSpan(0x84), machine);

            MemoryStream stream = new AsyncOnlyStream();
            using (ZipArchive zip = new(stream, ZipArchiveMode.Create, leaveOpen: true)) {
                foreach ((string name, int size) in entries) {
                    using Stream entry = zip.CreateEntry(name).Open();
                    byte[] content = new byte[Math.Max(size, program.Length)];
                    program.CopyTo(content, 0);
                    entry.Write(content);
                }
            }
            return stream;
        }

        static MemoryStream Runtime(string version, string rid = "win-x64") => Zip(
            ($"Microsoft.NETCore.App.Runtime.{rid}.nuspec", 0),
            ($"runtimes/{rid}/lib/net{version[0]}.0/System.Runtime.dll", 5000),
            ($"runtimes/{rid}/native/coreclr.dll", 300),
            ($"runtimes/{rid}/native/hostfxr.dll", 300),
            ("data/RuntimeList.xml", 300));

        static MemoryStream Host() => Zip(("runtime.win-x64.Microsoft.NETCore.DotNetHost.nuspec", 0), ("runtimes/win-x64/native/dotnet.exe", 300));

        static MemoryStream Sdk(string sdk, string runtime, int hostSize = 400) => Zip(
            ("dotnet.exe", hostSize), ("LICENSE.txt", 0),
            ($"host/fxr/{runtime}/hostfxr.dll", 0),
            ($"shared/Microsoft.NETCore.App/{runtime}/coreclr.dll", 0),
            ($"sdk/{sdk}/dotnet.dll", 9000),
            ("packs/Microsoft.NETCore.App.Ref/8.0.1/data/FrameworkList.xml", 0));

        string[] Files() => disk.FileSystem.DirectoryExists("/C/Program Files")
            ? disk.FileSystem.EnumerateFiles("/C/Program Files", "*", SearchOption.AllDirectories).Select(f => f.FullName.Replace(ROOT, "")).Order(StringComparer.Ordinal).ToArray()
            : [];

        [Fact]
        public async Task Packages_AreInstalledLikeOnWindows_AndTheFreeSpaceStaysTheSame() {
            long free = disk.QuotaBytes - disk.UsedBytes;
            List<double> progress = new();
            await installer.InstallPackagesAsync([Runtime("6.0.36"), Host()], "6.0.36", 64, progress.Add);

            Assert.Equal(new[] {
                "dotnet.exe",
                "host/fxr/6.0.36/hostfxr.dll",
                "shared/Microsoft.NETCore.App/6.0.36/System.Runtime.dll",
                "shared/Microsoft.NETCore.App/6.0.36/coreclr.dll"
            }, Files());
            Assert.Equal(1, progress[^1]);
            DotNetInstallation installed = Assert.Single(installer.GetInstallations());
            Assert.Equal((DotNetInstallation.Runtime, "6.0.36", 64, 5300L), (installed.Name, installed.Version, installed.Bitness, installed.Bytes));

            // "Program Files" itself stays, as on Windows.
            Assert.Equal(free, disk.QuotaBytes - disk.UsedBytes);
            installer.Uninstall(installed);
            Assert.Empty(Files());
            Assert.False(disk.FileSystem.DirectoryExists("/C/Program Files/dotnet"));
            Assert.Equal(free, disk.QuotaBytes - disk.UsedBytes);
            Assert.True(disk.QuotaBytes <= VMDisk.DefaultQuotaBytes + VMDisk.ClusterSize);
        }

        [Fact]
        public async Task InstallingAgain_DoesNotGrowTheDiskAgain() {
            await installer.InstallPackagesAsync([Runtime("6.0.36"), Host()], "6.0.36", 64);
            (long, long) before = (disk.QuotaBytes, disk.UsedBytes);
            await installer.InstallPackagesAsync([Runtime("6.0.36"), Host()], "6.0.36", 64);
            Assert.Equal(before, (disk.QuotaBytes, disk.UsedBytes));
        }

        [Fact]
        public async Task X86_HasItsOwnFolder() {
            await installer.InstallPackagesAsync([Runtime("8.0.1", "win-x86")], "8.0.1", 32);
            Assert.True(disk.FileSystem.FileExists("/C/Program Files (x86)/dotnet/shared/Microsoft.NETCore.App/8.0.1/coreclr.dll"));
            Assert.Equal(32, Assert.Single(installer.GetInstallations()).Bitness);
            await Assert.ThrowsAsync<InvalidDataException>(() => installer.InstallPackagesAsync([Runtime("8.0.1", "win-x86")], "8.0.1", 64));
        }

        [Fact]
        public async Task Sdk_IsInstalledFromItsZip_AndLeavesItsRuntimeWhenUninstalled() {
            Assert.Equal(64, await installer.InstallArchiveAsync(Sdk("8.0.101", "8.0.1"), "sdk.zip"));
            Assert.Equal(new[] { DotNetInstallation.Runtime, DotNetInstallation.Sdk }, installer.GetInstallations().Select(i => i.Name));

            installer.Uninstall(installer.GetInstallations().Single(i => i.Name == DotNetInstallation.Sdk));
            Assert.Equal(new[] { "LICENSE.txt", "dotnet.exe", "host/fxr/8.0.1/hostfxr.dll", "shared/Microsoft.NETCore.App/8.0.1/coreclr.dll" }, Files());
        }

        [Fact]
        public async Task DotnetExe_IsOnlyReplacedByANewerOne() {
            long Length() => disk.FileSystem.GetFileLength(ROOT + "dotnet.exe");
            await installer.InstallArchiveAsync(Sdk("8.0.101", "8.0.1", 1000), "sdk.zip");
            await installer.InstallArchiveAsync(Sdk("6.0.101", "6.0.1", 2000), "sdk.zip");
            await installer.InstallPackagesAsync([Runtime("9.0.1"), Host()], "9.0.1", 64);
            Assert.Equal(1000, Length());
            await installer.InstallArchiveAsync(Sdk("10.0.101", "10.0.1", 3000), "sdk.zip");
            Assert.Equal(3000, Length());
        }

        [Fact]
        public async Task ArchivesOfSomethingElse_AreRefused() {
            await Assert.ThrowsAsync<InvalidDataException>(() => installer.InstallArchiveAsync(Zip(("readme.txt", 0)), "a.zip"));
            await Assert.ThrowsAsync<InvalidDataException>(() => installer.InstallArchiveAsync(Zip(0xAA64, ("dotnet.exe", 0), ("shared/a/1.0/b.dll", 0)), "arm.zip"));
            await Assert.ThrowsAsync<InvalidDataException>(() => installer.InstallArchiveAsync(Zip(("dotnet.exe", 0), ("shared/../../../x.dll", 0)), "a.zip"));
            await Assert.ThrowsAsync<InvalidDataException>(() => installer.InstallArchiveAsync(Zip(("dotnet.exe", 0), ("shared/..\\x.dll", 0)), "a.zip"));
            await Assert.ThrowsAsync<InvalidDataException>(() => installer.InstallArchiveAsync(new MemoryStream(new byte[100]), "a.zip"));
            Assert.Empty(Files());
        }

        [Fact]
        public async Task Failure_RemovesWhatWasInstalled_ButNotWhatWasThereBefore() {
            await installer.InstallPackagesAsync([Runtime("6.0.36"), Host()], "6.0.36", 64);
            string[] files = Files();
            (long, long) size = (disk.QuotaBytes, disk.UsedBytes);

            MemoryStream broken = Sdk("6.0.428", "6.0.36");
            byte[] bytes = broken.ToArray();
            int data = System.Text.Encoding.Latin1.GetString(bytes).IndexOf("sdk/6.0.428/dotnet.dll", StringComparison.Ordinal);
            bytes.AsSpan(data + 22, 8).Fill(0xFF);
            await Assert.ThrowsAnyAsync<InvalidDataException>(() => installer.InstallArchiveAsync(new MemoryStream(bytes), "sdk.zip"));

            Assert.Equal(files, Files());
            Assert.Equal(size, (disk.QuotaBytes, disk.UsedBytes));

            using CancellationTokenSource cancelled = new();
            cancelled.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => installer.InstallArchiveAsync(Sdk("6.0.428", "6.0.36"), "sdk.zip", null, cancelled.Token));
            Assert.Equal(files, Files());
        }

        /// <summary>
        /// Like a file in the browser, which can't be read while the thread waits.
        /// </summary>
        sealed class AsyncOnlyStream : MemoryStream {
            bool isAsync;

            public override int Read(byte[] buffer, int offset, int count) => isAsync ? base.Read(buffer, offset, count) : throw new NotSupportedException();

            public override int Read(Span<byte> buffer) => isAsync ? base.Read(buffer) : throw new NotSupportedException();

            public override int ReadByte() => throw new NotSupportedException();

            public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) {
                return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
            }

            public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) {
                isAsync = true;
                try {
                    return ValueTask.FromResult(base.Read(buffer.Span));
                } finally {
                    isAsync = false;
                }
            }
        }
    }
}
