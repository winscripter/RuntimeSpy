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

using Microsoft.VisualStudio.TextManager.Interop;
using RuntimeSpy.COM;
using RuntimeSpy.OLE.Runtime;
using System;
using System.IO;
using System.Security.Cryptography;

namespace RuntimeSpy.OLE {
    public class PersistFileCheckSum : IPersistFileCheckSum {
        readonly Stream? streamInput;
        readonly byte[]? byteArrayInput;

        public PersistFileCheckSum(Stream input) => streamInput = input;

        public PersistFileCheckSum(byte[] input) => byteArrayInput = input;

        public int CalculateCheckSum(ref Guid guidCheckSumAlgorithm, uint cbBufferSize, byte[] pbHash, out uint pcbActualSize) {
            OLECheckSum checkSum = OLECheckSums.CheckSumFromGuid(guidCheckSumAlgorithm);
            if (checkSum.HashSize > pbHash.Length) {
                // The hash buffer is too small
                pcbActualSize = 0;
                return HRESULT.E_FAIL;
            }

            using HashAlgorithm algorithm = checkSum.CreateHashAlgorithm();
            byte[] hash = streamInput is not null
                ? algorithm.ComputeHash(streamInput)
                : algorithm.ComputeHash(byteArrayInput!);
            hash.AsSpan().CopyTo(pbHash.AsSpan());

            pcbActualSize = (uint)checkSum.HashSize;
            return HRESULT.S_OK;
        }
    }
}
