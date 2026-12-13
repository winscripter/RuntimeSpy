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
using System.Diagnostics.CodeAnalysis;

namespace RuntimeSpy.OLE.Runtime {
    /// <summary>
    /// Describes a data format requested during OLE data transfer.
    /// </summary>
    public unsafe struct OLEDataFormat {
        FORMATETC formatetc;

        /// <summary>
        /// Initializes a new instance of the <see cref="OLEDataFormat"/> struct with a custom FORMATETC structure.
        /// </summary>
        /// <param name="formatetc">The FORMATETC to use.</param>
        public OLEDataFormat(FORMATETC formatetc) {
            this.formatetc = formatetc;
        }

        /// <summary>
        /// Returns a reference to DVTARGETDEVICE used in this data format.
        /// </summary>
        public DVTARGETDEVICE* DVTARGETDEVICE {
            get {
                return (DVTARGETDEVICE*)formatetc.ptd.ToPointer();
            }
            set {
                formatetc.ptd = new(value);
            }
        }

        public readonly OLETargetDevice CreateTargetDevice() {
            return new((DVTARGETDEVICE*)formatetc.ptd);
        }

        public void SetTargetDevice(OLETargetDevice* pTargetDevice) {
            formatetc.ptd = new(pTargetDevice);
        }

        /// <summary>
        /// Returns the name of the format in this OLE data format.
        /// </summary>
        /// <param name="oleRuntime">The OLE runtime which contains registered formats.</param>
        /// <returns>Name of the format, or null if invalid.</returns>
        /// <exception cref="ArgumentNullException"></exception>
        public readonly string? GetFormatName(OLERuntime oleRuntime) {
            Requires.NotNull(oleRuntime, nameof(oleRuntime));
            return oleRuntime.User32GetClipboardFormatName(formatetc.cfFormat);
        }
        
        /// <summary>
        /// Attempts to return the name of the format in this OLE data format.
        /// </summary>
        /// <param name="runtime">The OLE runtime which contains registered formats.</param>
        /// <param name="formatName">The format name.</param>
        /// <returns>Whether such an OLE format exists.</returns>
        public readonly bool TryGetFormatName(OLERuntime runtime, [NotNullWhen(true)] out string? formatName) {
            formatName = GetFormatName(runtime);
            return formatName is not null;
        }
    }
}
