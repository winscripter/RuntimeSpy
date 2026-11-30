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

#nullable enable

using Microsoft.VisualStudio.OLE.Interop;

namespace RuntimeSpy.OLE.Enumeration {
	public class EnumMoniker : IEnumMoniker {
		readonly EnumBase<IMoniker> enumerator;

		internal EnumMoniker(EnumBase<IMoniker> enumerator) {
			this.enumerator = enumerator;
		}

		public int Next(uint celt, IMoniker[] rgelt, out uint pceltFetched) {
			return enumerator.Next(celt, rgelt, out pceltFetched);
		}

        public int Skip(uint celt) {
			return enumerator.Skip(celt);
		}

        public int Reset() {
			return enumerator.Reset();
		}

        public void Clone(out IEnumMoniker ppEnum) {
			enumerator.Clone(out EnumBase<IMoniker>? newInternalEnumerator);
			if (newInternalEnumerator is null) {
				ppEnum = null!;
				return;
			}
			EnumMoniker newCOMEnumerator = new(newInternalEnumerator);
			ppEnum = newCOMEnumerator;
		}
	}
	public class EnumString : IEnumString {
		readonly EnumBase<string> enumerator;

		internal EnumString(EnumBase<string> enumerator) {
			this.enumerator = enumerator;
		}

		public int Next(uint celt, string[] rgelt, out uint pceltFetched) {
			return enumerator.Next(celt, rgelt, out pceltFetched);
		}

        public int Skip(uint celt) {
			return enumerator.Skip(celt);
		}

        public int Reset() {
			return enumerator.Reset();
		}

        public void Clone(out IEnumString ppEnum) {
			enumerator.Clone(out EnumBase<string>? newInternalEnumerator);
			if (newInternalEnumerator is null) {
				ppEnum = null!;
				return;
			}
			EnumString newCOMEnumerator = new(newInternalEnumerator);
			ppEnum = newCOMEnumerator;
		}
	}
}

