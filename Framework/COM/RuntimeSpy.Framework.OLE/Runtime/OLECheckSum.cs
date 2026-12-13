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
using System.IO;
using System.Security.Cryptography;

namespace RuntimeSpy.OLE.Runtime {
    /// <summary>
    /// Checksum algorithm types supported by OLE.
    /// </summary>
    public enum OLECheckSumAlgorithm {
        /// <summary>
        /// MD5
        /// </summary>
        MD5,

        /// <summary>
        /// SHA-1
        /// </summary>
        SHA1,

        /// <summary>
        /// SHA-256 (Portable PDB)
        /// </summary>
        SHA256_PortablePDB
    }

    /// <summary>
    /// Specifies an OLE checksum.
    /// </summary>
    public readonly struct OLECheckSum {
        /// <summary>
        /// The checksum algorithm.
        /// </summary>
        public readonly OLECheckSumAlgorithm Algorithm;

        /// <summary>
        /// The checksum hash size in bytes.
        /// </summary>
        public readonly int HashSize;

        /// <summary>
        /// The checksum guid.
        /// </summary>
        public readonly Guid Guid;

        internal OLECheckSum(OLECheckSumAlgorithm algorithm, int hashSize, Guid guid) {
            Algorithm = algorithm;
            HashSize = hashSize;
            Guid = guid;
        }

        /// <summary>
        /// Creates a hashing algorithm for this checksum.
        /// </summary>
        /// <returns>A hashing algorithm.</returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the checksum algorithm is unknown.
        /// Shouldn't happen.
        /// </exception>
        public HashAlgorithm CreateHashAlgorithm() {
            if (Algorithm == OLECheckSumAlgorithm.MD5)
                return MD5.Create();
            if (Algorithm == OLECheckSumAlgorithm.SHA1)
                return SHA1.Create();
            if (Algorithm == OLECheckSumAlgorithm.SHA256_PortablePDB)
                return SHA256.Create();
            throw new InvalidOperationException("Incorrect checksum algorithm");
        }

        public byte[] HashData(byte[] data) {
            using HashAlgorithm algorithm = CreateHashAlgorithm();
            return algorithm.ComputeHash(data);
        }

        public byte[] HashData(Stream data) {
            using HashAlgorithm algorithm = CreateHashAlgorithm();
            return algorithm.ComputeHash(data);
        }
    }

    /// <summary>
    /// Gets checksum algorithms from GUIDs.
    /// </summary>
    public static class OLECheckSums {
        /// <summary>
        /// GUID identifying the MD5 checksum algorithm.
        /// </summary>
        public static readonly Guid GuidMD5 = new("406ea660-64cf-4c82-b6f0-42d48172a799");

        /// <summary>
        /// GUID identifying the SHA1 checksum algorithm.
        /// </summary>
        public static readonly Guid GuidSHA1 = new("ff1816ec-aa5e-4d10-87f7-6f4963833460");

        /// <summary>
        /// GUID identifying the SHA256 checksum algorithm.
        /// </summary>
        public static readonly Guid GuidSHA256 = new("8829d00f-11b8-4213-878b-770e8597ac16");

        /// <summary>
        /// MD5 checksum algorithm.
        /// </summary>
        public static readonly OLECheckSum MD5 = new(OLECheckSumAlgorithm.MD5, 16, GuidMD5);

        /// <summary>
        /// SHA1 checksum algorithm.
        /// </summary>
        public static readonly OLECheckSum SHA1 = new(OLECheckSumAlgorithm.SHA1, 20, GuidSHA1);

        /// <summary>
        /// SHA256 checksum algorithm.
        /// </summary>
        public static readonly OLECheckSum SHA256 = new(OLECheckSumAlgorithm.SHA256_PortablePDB, 32, GuidSHA256);

        /// <summary>
        /// Gets the checksum from its GUID.
        /// </summary>
        /// <param name="guid">GUID of the checksum.</param>
        /// <returns>Checksum algorithm.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the GUID for CheckSum algorithm is incorrect.</exception>
        public static OLECheckSum CheckSumFromGuid(Guid guid) {
            if (guid == GuidMD5)
                return MD5;
            if (guid == GuidSHA1)
                return SHA1;
            if (guid == GuidSHA256)
                return SHA256;
            throw new InvalidOperationException("The GUID does not represent a valid hashing algorithm");
        }
    }
}
