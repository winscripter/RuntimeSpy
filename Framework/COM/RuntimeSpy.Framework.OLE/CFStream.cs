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

using Microsoft;
using Microsoft.VisualStudio.OLE.Interop;
using OpenMcdf;
using System;

namespace RuntimeSpy.OLE {
    public class CFStream : IStream {
        readonly CfbStream cfb;

        public CFStream(CfbStream cfbStream) {
            cfb = cfbStream;
        }

        public void Read(byte[] pv, uint cb, out uint pcbRead) {
            Requires.NotNull(pv);

            int count = checked((int)Math.Min(cb, (uint)pv.Length));
            pcbRead = (uint)cfb.Read(pv, 0, count);
        }

        public void Write(byte[] pv, uint cb, out uint pcbWritten) {
            ArgumentNullException.ThrowIfNull(pv);

            int count = checked((int)Math.Min(cb, (uint)pv.Length));

            cfb.Write(pv, 0, count);
            pcbWritten = (uint)count;
        }

        public void Seek(LARGE_INTEGER dlibMove, uint dwOrigin, ULARGE_INTEGER[] plibNewPosition) => throw new System.NotImplementedException();

        public void SetSize(ULARGE_INTEGER libNewSize) {
            if (!cfb.CanSeek) {
                throw new InvalidOperationException("The stream is not seekable");
            }
            cfb.SetLength((long)libNewSize.QuadPart);
        }

        public void CopyTo(IStream pstm, ULARGE_INTEGER cb, ULARGE_INTEGER[] pcbRead, ULARGE_INTEGER[] pcbWritten) => throw new System.NotImplementedException();
        public void Commit(uint grfCommitFlags) => throw new System.NotImplementedException();

        public void Revert() {
        }

        public void LockRegion(ULARGE_INTEGER libOffset, ULARGE_INTEGER cb, uint dwLockType) => throw new System.NotImplementedException();
        public void UnlockRegion(ULARGE_INTEGER libOffset, ULARGE_INTEGER cb, uint dwLockType) => throw new System.NotImplementedException();
        public void Stat(STATSTG[] pstatstg, uint grfStatFlag) => throw new System.NotImplementedException();
        public void Clone(out IStream ppstm) => throw new System.NotImplementedException();
    }
}
