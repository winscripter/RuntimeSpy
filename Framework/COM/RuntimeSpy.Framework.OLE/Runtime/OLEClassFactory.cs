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
using RuntimeSpy.COM;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace RuntimeSpy.OLE.Runtime {
    /// <summary>
    /// Implements the <see cref="IClassFactory"/> interface. This class can be used to dynamically
    /// instantiate COM objects from their GUID.
    /// </summary>
    public abstract class OLEClassFactory : IClassFactory {
        readonly OLERuntime runtime;

        protected OLEClassFactory(OLERuntime runtime) => this.runtime = runtime;

        protected abstract bool TryCreateInstanceFromGuid(in Guid guid, [NotNullWhen(true)] out object? obj);

        void IClassFactory.CreateInstance(ref Guid riid, out object ppvObject) {
            if (!TryCreateInstanceFromGuid(in riid, out object? obj) || obj is null) {
                throw new ManagedCOMException("Could not create COM instance.");
            }
            ppvObject = obj;
        }

        void IClassFactory.LockServer(int fLock) {
            runtime.Lock(fLock != 0);
        }
    }

    /// <summary>
    /// Implements <see cref="OLEClassFactory"/> which maps guids into delegates.
    /// </summary>
    public sealed class OLEMappedClassFactory : OLEClassFactory {
        readonly Dictionary<Guid, Func<object>> instantiators;

        public OLEMappedClassFactory(Dictionary<Guid, Func<object>> instantiators, OLERuntime runtime) : base(runtime) {
            this.instantiators = instantiators;
        }

        protected override bool TryCreateInstanceFromGuid(in Guid guid, [NotNullWhen(true)] out object? obj) {
            obj = null;
            if (instantiators.TryGetValue(guid, out Func<object>? instantiator)) {
                obj = instantiator();
            }
            return obj is not null;
        }
    }
}
