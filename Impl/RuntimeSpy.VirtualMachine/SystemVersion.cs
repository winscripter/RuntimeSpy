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

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// The version of Windows the VM presents to programs: Windows 11 23H2, a workstation.
    /// It's fixed, not the host's. The PEB holds it as Windows' does, and the version APIs
    /// answer from here.
    /// </summary>
    internal static class SystemVersion {
        public const uint MajorVersion = 10;
        public const uint MinorVersion = 0;
        public const uint BuildNumber = 22631;

        /// <summary>
        /// VER_PLATFORM_WIN32_NT.
        /// </summary>
        public const uint PlatformId = 2;

        public const ushort ServicePackMajor = 0;
        public const ushort ServicePackMinor = 0;

        /// <summary>
        /// VER_SUITE_SINGLEUSERTS, as on Windows 10 and 11 Pro.
        /// </summary>
        public const ushort SuiteMask = 0x0100;

        /// <summary>
        /// VER_NT_WORKSTATION.
        /// </summary>
        public const byte ProductType = 1;
    }
}
