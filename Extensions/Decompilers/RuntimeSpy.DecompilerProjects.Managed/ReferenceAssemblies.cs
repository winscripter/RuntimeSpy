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

using System.IO.Compression;
using Zio;

namespace RuntimeSpy.DecompilerProjects.Managed {
    /// <summary>
    /// The reference assemblies of .NET on the VM disk. Nearly every assembly refers to some of them, so without
    /// them, there would be something missing in every decompilation. Only System.Runtime comes with its documentation.
    /// </summary>
    public static class ReferenceAssemblies {
        const string ZIP = "_content/RuntimeSpy.DecompilerProjects.Managed/ReferenceAssemblies.net10.0.zip";

        /// <summary>
        /// The folder they are in.
        /// </summary>
        public static UPath Folder { get; } = "/C/Program Files/RuntimeSpy/ReferenceAssemblies/net10.0";

        /// <summary>
        /// The assembly new projects start with.
        /// </summary>
        public static UPath SystemRuntime { get; } = Folder / "System.Runtime.dll";

        /// <summary>
        /// Downloads the reference assemblies and puts them on the disk. The IDE works without them, so a failure
        /// is only logged.
        /// </summary>
        /// <param name="http">Downloads from the site of the IDE.</param>
        /// <param name="fileSystem">The file system of the VM.</param>
        public static async Task InstallAsync(HttpClient http, IFileSystem fileSystem) {
            try {
                Install(await http.GetByteArrayAsync(ZIP), fileSystem);
            } catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or InvalidDataException) {
                Console.WriteLine($"The reference assemblies could not be installed: {ex}");
            }
        }

        internal static void Install(byte[] zip, IFileSystem fileSystem) {
            using ZipArchive archive = new(new MemoryStream(zip), ZipArchiveMode.Read);
            fileSystem.CreateDirectory(Folder);
            foreach (ZipArchiveEntry entry in archive.Entries) {
                using Stream content = entry.Open();
                using Stream file = fileSystem.CreateFile(Folder / entry.Name);
                content.CopyTo(file);
            }
        }
    }
}
