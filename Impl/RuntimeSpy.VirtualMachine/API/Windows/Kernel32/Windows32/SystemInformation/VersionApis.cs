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

using RuntimeSpy.VirtualMachine.Memory;
using System.Buffers.Binary;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // The version the VM presents is SystemVersion: Windows 11 23H2 (10.0.22631), a
    // workstation, never the host's.
    public partial class WindowsMethods {
        private const uint ERROR_OLD_WIN_VERSION = 1150;

        // VER_* type bits (winnt.h).
        private const uint VER_MINORVERSION = 0x01;
        private const uint VER_MAJORVERSION = 0x02;
        private const uint VER_BUILDNUMBER = 0x04;
        private const uint VER_PLATFORMID = 0x08;
        private const uint VER_SERVICEPACKMINOR = 0x10;
        private const uint VER_SERVICEPACKMAJOR = 0x20;
        private const uint VER_SUITENAME = 0x40;
        private const uint VER_PRODUCT_TYPE = 0x80;

        // Conditions.
        private const byte VER_EQUAL = 1;
        private const byte VER_GREATER = 2;
        private const byte VER_GREATER_EQUAL = 3;
        private const byte VER_LESS = 4;
        private const byte VER_LESS_EQUAL = 5;
        private const byte VER_AND = 6;
        private const byte VER_OR = 7;

        /// <summary>
        /// sizeof(OSVERSIONINFOEXW): it ends at wReserved, offset 283.
        /// </summary>
        private const int OsVersionInfoExSize = 284;

        /// <summary>
        /// Adds a condition to a condition mask for VerifyVersionInfo: three bits per type.
        /// </summary>
        /// <param name="ConditionMask">The mask so far.</param>
        /// <param name="TypeMask">The type to set the condition of. With several bits, as in ntdll, only the highest one counts.</param>
        /// <param name="Condition">VER_EQUAL to VER_OR.</param>
        /// <returns>The new mask; unchanged for no type or no condition.</returns>
        public ulong VerSetConditionMask(ulong ConditionMask, uint TypeMask, byte Condition) {
            Condition &= 0x7;

            if (TypeMask == 0 || Condition == 0)
                return ConditionMask;

            int shift = (TypeMask & VER_PRODUCT_TYPE) != 0 ? 21
                : (TypeMask & VER_SUITENAME) != 0 ? 18
                : (TypeMask & VER_SERVICEPACKMAJOR) != 0 ? 15
                : (TypeMask & VER_SERVICEPACKMINOR) != 0 ? 12
                : (TypeMask & VER_PLATFORMID) != 0 ? 9
                : (TypeMask & VER_BUILDNUMBER) != 0 ? 6
                : (TypeMask & VER_MAJORVERSION) != 0 ? 3
                : 0;

            return ConditionMask | ((ulong)Condition << shift);
        }

        /// <summary>
        /// Compares the system's version with the one the program asks for.
        /// </summary>
        /// <param name="lpVersionInformation">The OSVERSIONINFOEXW to compare with.</param>
        /// <param name="dwTypeMask">The fields to compare: VER_* bits.</param>
        /// <param name="dwlConditionMask">How to compare each one, built with VerSetConditionMask.</param>
        /// <returns>
        /// Whether the system meets every condition; otherwise ERROR_OLD_WIN_VERSION.
        /// ERROR_INVALID_PARAMETER for no fields or no conditions.
        /// </returns>
        /// <exception cref="VMAccessViolationException">The structure isn't readable; on Windows the program would crash too.</exception>
        public bool VerifyVersionInfoW(ulong lpVersionInformation, uint dwTypeMask, ulong dwlConditionMask) {
            if (dwTypeMask == 0 || dwlConditionMask == 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            Span<byte> info = stackalloc byte[OsVersionInfoExSize];

            if (!memory.TryRead(lpVersionInformation, info))
                throw new VMAccessViolationException(lpVersionInformation, MemoryAccessKind.Read);

            uint major = BinaryPrimitives.ReadUInt32LittleEndian(info.Slice(4));
            uint minor = BinaryPrimitives.ReadUInt32LittleEndian(info.Slice(8));
            uint build = BinaryPrimitives.ReadUInt32LittleEndian(info.Slice(12));
            uint platform = BinaryPrimitives.ReadUInt32LittleEndian(info.Slice(16));
            ushort servicePackMajor = BinaryPrimitives.ReadUInt16LittleEndian(info.Slice(276));
            ushort servicePackMinor = BinaryPrimitives.ReadUInt16LittleEndian(info.Slice(278));
            ushort suite = BinaryPrimitives.ReadUInt16LittleEndian(info.Slice(280));
            byte productType = info[282];

            byte ConditionOf(int index) => (byte)((dwlConditionMask >> (index * 3)) & 0x7);

            bool ok = true;

            if ((dwTypeMask & VER_PRODUCT_TYPE) != 0)
                ok &= Compare(SystemVersion.ProductType, productType, ConditionOf(7));

            if ((dwTypeMask & VER_SUITENAME) != 0)
                ok &= CompareSuite(SystemVersion.SuiteMask, suite, ConditionOf(6));

            if ((dwTypeMask & VER_PLATFORMID) != 0)
                ok &= Compare(SystemVersion.PlatformId, platform, ConditionOf(3));

            if ((dwTypeMask & VER_BUILDNUMBER) != 0)
                ok &= Compare(SystemVersion.BuildNumber, build, ConditionOf(2));

            // Major, minor and service pack versions are compared as one version, as in
            // ntdll: the next part only decides while the parts before are equal.
            (uint Mask, int Index, uint System, uint Wanted)[] parts = {
                (VER_MAJORVERSION, 1, SystemVersion.MajorVersion, major),
                (VER_MINORVERSION, 0, SystemVersion.MinorVersion, minor),
                (VER_SERVICEPACKMAJOR, 5, SystemVersion.ServicePackMajor, servicePackMajor),
                (VER_SERVICEPACKMINOR, 4, SystemVersion.ServicePackMinor, servicePackMinor),
            };

            bool versionOk = true;

            foreach ((uint Mask, int Index, uint System, uint Wanted) part in parts) {
                if ((dwTypeMask & part.Mask) == 0)
                    continue;

                byte condition = ConditionOf(part.Index);
                versionOk = Compare(part.System, part.Wanted, condition);

                if (part.System != part.Wanted || condition < VER_EQUAL || condition > VER_LESS_EQUAL)
                    break;
            }

            if (!(ok && versionOk)) {
                SetLastError(ERROR_OLD_WIN_VERSION);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Compares a value of the system's with the one asked for.
        /// </summary>
        private static bool Compare(uint system, uint wanted, byte condition) {
            return condition switch {
                VER_EQUAL => system == wanted,
                VER_GREATER => system > wanted,
                VER_GREATER_EQUAL => system >= wanted,
                VER_LESS => system < wanted,
                VER_LESS_EQUAL => system <= wanted,
                _ => false,
            };
        }

        /// <summary>
        /// Compares the system's suite mask with the one asked for: VER_AND needs every
        /// suite asked for, VER_OR any of them.
        /// </summary>
        private static bool CompareSuite(ushort system, ushort wanted, byte condition) {
            return condition switch {
                VER_AND => (system & wanted) == wanted,
                VER_OR => (system & wanted) != 0,
                _ => false,
            };
        }
    }
}
