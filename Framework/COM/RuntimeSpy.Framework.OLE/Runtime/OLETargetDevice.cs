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
using System.Runtime.InteropServices;
using Windows.Win32.Graphics.Gdi;

namespace RuntimeSpy.OLE.Runtime {
    public unsafe struct OLETargetDevice {
        /// <summary>
        /// Size of the DVTARGETDEVICE struct.
        /// </summary>
        public const int StructSize = 12;

        DVTARGETDEVICE* targetDevice;

        public OLETargetDevice(DVTARGETDEVICE* targetDevice) {
            this.targetDevice = targetDevice;
        }

        public DVTARGETDEVICE* DVTARGETDEVICE {
            get {
                return targetDevice;
            }
        }

        public static DVTARGETDEVICE* Alloc(int structSize) {
            if (structSize < StructSize)
                return null;
            DVTARGETDEVICE* dvtd = (DVTARGETDEVICE*)NativeMemory.AllocZeroed((nuint)structSize);
            dvtd->tdSize = StructSize;
            return dvtd;
        }

        public static DVTARGETDEVICE* CreateDVTARGETDEVICE(
            ReadOnlySpan<byte> driverName,
            ReadOnlySpan<byte> deviceName,
            ReadOnlySpan<byte> portName,
            DEVMODEA* dm) {
            DVTARGETDEVICE* targetDevice = Alloc(CalculateStructureSize(driverName, deviceName, portName, dm));
            byte* baseOffset = (byte*)targetDevice + StructSize;

            if (driverName.Length > 0) {
                Span<byte> destination = new(baseOffset, driverName.Length);
                driverName.CopyTo(destination);
                baseOffset += driverName.Length;
            }

            if (deviceName.Length > 0) {
                Span<byte> destination = new(baseOffset, deviceName.Length);
                deviceName.CopyTo(destination);
                baseOffset += deviceName.Length;
            }

            if (portName.Length > 0) {
                Span<byte> destination = new(baseOffset, portName.Length);
                portName.CopyTo(destination);
                baseOffset += portName.Length;
            }

            if (dm != null) {
                Span<byte> spDest = new(baseOffset, dm->dmSize + dm->dmDriverExtra);
                Span<byte> spSource = new(dm, dm->dmSize + dm->dmDriverExtra);
                spSource.CopyTo(spDest);
            }

            return targetDevice;
        }

        public static OLETargetDevice Create(
            ReadOnlySpan<byte> driverName,
            ReadOnlySpan<byte> deviceName,
            ReadOnlySpan<byte> portName,
            DEVMODEA* dm)
            => new(CreateDVTARGETDEVICE(driverName, deviceName, portName, dm));

        /// <summary>
        /// Calculates how many bytes are needed to allocate the structure with such parameters.
        /// </summary>
        /// <param name="driverName">The driver name string. (ANSI)</param>
        /// <param name="deviceName">The device name string. (ANSI)</param>
        /// <param name="portName">The port name string. (ANSI)</param>
        /// <param name="dm">The device mode. (ANSI)</param>
        /// <returns>The target structure size.</returns>
        public static unsafe int CalculateStructureSize(
            ReadOnlySpan<char> driverName,
            ReadOnlySpan<char> deviceName,
            ReadOnlySpan<char> portName,
            DEVMODEA* dm) {
            return CalculateStructureSize(
                MemoryMarshal.AsBytes(driverName),
                MemoryMarshal.AsBytes(deviceName),
                MemoryMarshal.AsBytes(portName),
                dm);
        }

        /// <summary>
        /// Calculates how many bytes are needed to allocate the structure with such parameters.
        /// </summary>
        /// <param name="driverName">The driver name string. (ANSI)</param>
        /// <param name="deviceName">The device name string. (ANSI)</param>
        /// <param name="portName">The port name string. (ANSI)</param>
        /// <param name="dm">The device mode. (ANSI)</param>
        /// <returns>The target structure size.</returns>
        public static unsafe int CalculateStructureSize(
            ReadOnlySpan<byte> driverName,
            ReadOnlySpan<byte> deviceName,
            ReadOnlySpan<byte> portName,
            DEVMODEA* dm) {
            return driverName.Length
                + deviceName.Length
                + portName.Length
                + (dm != null ? dm->dmSize + dm->dmDriverExtra : 0);
        }

        /// <summary>
        /// Calculates how many bytes are needed to allocate the structure with such parameters.
        /// </summary>
        /// <param name="driverName">The driver name string. (ANSI)</param>
        /// <param name="deviceName">The device name string. (ANSI)</param>
        /// <param name="portName">The port name string. (ANSI)</param>
        /// <param name="dm">The device mode. (ANSI)</param>
        /// <returns>The target structure size.</returns>
        public static unsafe int CalculateStructureSize(
            ReadOnlySpan<char> driverName,
            ReadOnlySpan<char> deviceName,
            ReadOnlySpan<char> portName) {
            return CalculateStructureSize(
                MemoryMarshal.AsBytes(driverName),
                MemoryMarshal.AsBytes(deviceName),
                MemoryMarshal.AsBytes(portName),
                null);
        }

        /// <summary>
        /// Calculates how many bytes are needed to allocate the structure with such parameters.
        /// </summary>
        /// <param name="driverName">The driver name string. (ANSI)</param>
        /// <param name="deviceName">The device name string. (ANSI)</param>
        /// <param name="portName">The port name string. (ANSI)</param>
        /// <param name="dm">The device mode. (ANSI)</param>
        /// <returns>The target structure size.</returns>
        public static int CalculateStructureSize(
            ReadOnlySpan<byte> driverName,
            ReadOnlySpan<byte> deviceName,
            ReadOnlySpan<byte> portName) {
            return driverName.Length
                + deviceName.Length
                + portName.Length;
        }
    }
}
