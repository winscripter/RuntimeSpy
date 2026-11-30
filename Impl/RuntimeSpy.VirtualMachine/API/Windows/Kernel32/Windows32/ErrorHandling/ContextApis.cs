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

namespace RuntimeSpy.VirtualMachine.API.Windows {
    public partial class WindowsMethods {
        /// <summary>
        /// Captures the caller's registers: the CONTEXT describes the moment right after
        /// RtlCaptureContext returns.
        /// </summary>
        /// <param name="ContextRecord">Receives the CONTEXT. On 64-bit it must be 16-byte aligned on Windows; the VM doesn't require it.</param>
        /// <exception cref="VMAccessViolationException"><paramref name="ContextRecord"/> isn't writable; on Windows the program would crash too.</exception>
        public void RtlCaptureContext(ulong ContextRecord) {
            if (!exceptions.CaptureCallerContext(ContextRecord))
                throw new VMAccessViolationException(ContextRecord, MemoryAccessKind.Write);
        }

        /// <summary>
        /// Finds the base address of the image that contains an address.
        /// </summary>
        /// <param name="PcValue">Any address, typically code.</param>
        /// <param name="BaseOfImage">Receives the image's base address, or NULL.</param>
        /// <returns>The image's base address, or NULL if no loaded image contains <paramref name="PcValue"/>.</returns>
        /// <exception cref="VMAccessViolationException"><paramref name="BaseOfImage"/> isn't writable; on Windows the program would crash too.</exception>
        public ulong RtlPcToFileHeader(ulong PcValue, ulong BaseOfImage) {
            if (!processService.TryFindImage(PcValue, out ulong imageBase, out _))
                imageBase = 0;

            if (!memory.TryWritePointer(BaseOfImage, imageBase, pointerSize))
                throw new VMAccessViolationException(BaseOfImage, MemoryAccessKind.Write);

            return imageBase;
        }
    }
}
