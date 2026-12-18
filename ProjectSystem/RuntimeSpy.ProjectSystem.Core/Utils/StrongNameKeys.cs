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

namespace RuntimeSpy.ProjectSystem.Core.Utils {
    /// <summary>
    /// <para>
    ///   Creates strong-name keys in the formats sn.exe writes: a key pair (.snk, a CAPI PRIVATEKEYBLOB) and a
    ///   public key (the PublicKeyBlob that "sn -p" writes).
    /// </para>
    /// <para>
    ///   Key generation needs the platform's RSA; where there is none (the browser), it throws
    ///   <see cref="PlatformNotSupportedException"/>.
    /// </para>
    /// </summary>
    static class StrongNameKeys {
        const uint CALG_RSA_SIGN = 0x00002400;
        const uint CALG_SHA1 = 0x00008004;

        /// <summary>
        /// Generates a 1024-bit key, the size sn.exe uses by default.
        /// </summary>
        /// <returns>The key pair file and the public key file.</returns>
        public static (byte[] KeyPair, byte[] PublicKey) Generate() {
            using RSA rsa = RSA.Create(1024);
            RSAParameters p = rsa.ExportParameters(includePrivateParameters: true);
            return (PrivateKeyBlob(p), PublicKeyFile(p));
        }

        static byte[] PrivateKeyBlob(RSAParameters p) {
            using MemoryStream stream = new();
            using BinaryWriter writer = new(stream);
            int bitLength = p.Modulus!.Length * 8;
            WriteBlobHeader(writer, 0x07);                 // PRIVATEKEYBLOB
            writer.Write(0x32415352u);                     // "RSA2"
            writer.Write((uint)bitLength);
            writer.Write(Exponent(p.Exponent!));
            WriteLittleEndian(writer, p.Modulus, bitLength / 8);
            WriteLittleEndian(writer, p.P!, bitLength / 16);
            WriteLittleEndian(writer, p.Q!, bitLength / 16);
            WriteLittleEndian(writer, p.DP!, bitLength / 16);
            WriteLittleEndian(writer, p.DQ!, bitLength / 16);
            WriteLittleEndian(writer, p.InverseQ!, bitLength / 16);
            WriteLittleEndian(writer, p.D!, bitLength / 8);
            writer.Flush();
            return stream.ToArray();
        }

        static byte[] PublicKeyFile(RSAParameters p) {
            using MemoryStream publicBlob = new();
            using (BinaryWriter blob = new(publicBlob, System.Text.Encoding.UTF8, leaveOpen: true)) {
                int bitLength = p.Modulus!.Length * 8;
                WriteBlobHeader(blob, 0x06);               // PUBLICKEYBLOB
                blob.Write(0x31415352u);                   // "RSA1"
                blob.Write((uint)bitLength);
                blob.Write(Exponent(p.Exponent!));
                WriteLittleEndian(blob, p.Modulus, bitLength / 8);
            }

            using MemoryStream stream = new();
            using BinaryWriter writer = new(stream);
            writer.Write(CALG_RSA_SIGN);
            writer.Write(CALG_SHA1);
            writer.Write((uint)publicBlob.Length);
            writer.Write(publicBlob.ToArray());
            writer.Flush();
            return stream.ToArray();
        }

        static void WriteBlobHeader(BinaryWriter writer, byte type) {
            writer.Write(type);
            writer.Write((byte)0x02);       // version
            writer.Write((ushort)0);        // reserved
            writer.Write(CALG_RSA_SIGN);
        }

        static uint Exponent(byte[] bigEndian) {
            uint value = 0;
            foreach (byte b in bigEndian) {
                value = (value << 8) | b;
            }
            return value;
        }

        /// <summary>
        /// Writes a big-endian number as little-endian, padded to <paramref name="length"/> bytes.
        /// </summary>
        static void WriteLittleEndian(BinaryWriter writer, byte[] bigEndian, int length) {
            byte[] result = new byte[length];
            for (int i = 0; i < bigEndian.Length && i < length; i++) {
                result[i] = bigEndian[bigEndian.Length - 1 - i];
            }
            writer.Write(result);
        }
    }
}
