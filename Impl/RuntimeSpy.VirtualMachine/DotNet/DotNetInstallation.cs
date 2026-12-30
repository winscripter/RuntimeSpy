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

namespace RuntimeSpy.VirtualMachine.DotNet {
    /// <summary>
    /// A shared framework or SDK of .NET on the VM's disk.
    /// </summary>
    /// <param name="Name">The framework's name, such as <c>Microsoft.NETCore.App</c>, or <see cref="Sdk"/>.</param>
    /// <param name="Version">Its version, such as <c>6.0.36</c>.</param>
    /// <param name="Bitness">Whether it's for 32-bit or 64-bit programs: 32 or 64.</param>
    /// <param name="Folder">Where it is.</param>
    /// <param name="Bytes">How large its files are.</param>
    public sealed record DotNetInstallation(string Name, string Version, int Bitness, UPath Folder, long Bytes) {
        /// <summary>
        /// The <see cref="Name"/> of SDKs.
        /// </summary>
        public const string Sdk = "SDK";

        /// <summary>
        /// The name of the .NET Runtime itself, which every other framework needs.
        /// </summary>
        public const string Runtime = "Microsoft.NETCore.App";
    }
}
