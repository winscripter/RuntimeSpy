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

using System;
using System.Globalization;
using System.IO;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core.Utils {
    /// <summary>
    /// Reads the identity of an assembly file from its metadata, without loading it.
    /// </summary>
    static class AssemblyIdentityReader {
        /// <summary>
        /// The full name of an assembly ("Name, Version=1.0.0.0, Culture=neutral, PublicKeyToken=..."), or null
        /// if the file is not a .NET assembly.
        /// </summary>
        /// <param name="fileSystem">The file system.</param>
        /// <param name="path">The assembly file.</param>
        /// <returns>The full name, or null.</returns>
        public static string? TryRead(IFileSystem fileSystem, UPath path) {
            if (!fileSystem.FileExists(path)) {
                return null;
            }
            try {
                using PEReader pe = new(new MemoryStream(fileSystem.ReadAllBytes(path)));
                if (!pe.HasMetadata) {
                    return null;
                }
                MetadataReader reader = pe.GetMetadataReader();
                if (!reader.IsAssembly) {
                    return null;
                }
                AssemblyDefinition definition = reader.GetAssemblyDefinition();
                string name = reader.GetString(definition.Name);
                string culture = definition.Culture.IsNil ? string.Empty : reader.GetString(definition.Culture);
                byte[] publicKey = definition.PublicKey.IsNil ? Array.Empty<byte>() : reader.GetBlobBytes(definition.PublicKey);
                return $"{name}, Version={definition.Version}, Culture={(culture.Length == 0 ? "neutral" : culture)}, PublicKeyToken={PublicKeyToken(publicKey)}";
            } catch (BadImageFormatException) {
                return null;
            }
        }

        /// <summary>
        /// The public key token: the last 8 bytes of the SHA-1 of the public key, reversed.
        /// </summary>
        static string PublicKeyToken(byte[] publicKey) {
            if (publicKey.Length == 0) {
                return "null";
            }
            byte[] hash = SHA1.HashData(publicKey);
            StringBuilder token = new(16);
            for (int i = hash.Length - 1; i >= hash.Length - 8; i--) {
                token.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
            }
            return token.ToString();
        }
    }
}
