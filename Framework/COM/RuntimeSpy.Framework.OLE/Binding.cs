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

using Microsoft.VisualStudio.OLE.Interop;
using System;

namespace RuntimeSpy.OLE {
    public abstract class Binding : IBinding {
        protected abstract bool TryAbort();
        protected abstract void SuspendCore();
        protected abstract void ResumeCore();

        public int Abort() => throw new NotImplementedException();
        public void Suspend() => throw new NotImplementedException();
        public void Resume() => throw new NotImplementedException();
        public void SetPriority(int nPriority) => throw new NotImplementedException();
        public void GetPriority(out int pnPriority) => throw new NotImplementedException();
        public void GetBindResult(out Guid pclsidProtocol, out uint pdwResult, nint pszResult, uint dwReserved) => throw new NotImplementedException();
    }
}
