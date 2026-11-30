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

namespace RuntimeSpy.VirtualMachine.API.Windows {
    public partial class WindowsMethods {
        /// <summary>
        /// Unwinds the stack to a target frame, calling the unwind handlers in between.
        /// </summary>
        /// <param name="TargetFrame">
        /// 32-bit: the fs:[0] registration record to unwind to. 64-bit: the establisher
        /// frame to unwind to. NULL to unwind everything.
        /// </param>
        /// <param name="TargetIp">64-bit: where to resume in the target frame. Ignored on 32-bit, as on Windows.</param>
        /// <param name="ExceptionRecord">The exception being handled, or NULL.</param>
        /// <param name="ReturnValue">The value of EAX or RAX when execution resumes.</param>
        /// <remarks>
        /// On 32-bit, RtlUnwind returns to its caller once the records before the target
        /// have been unwound and unlinked. On 64-bit, it doesn't return: execution resumes
        /// at <paramref name="TargetIp"/>.
        /// </remarks>
        public void RtlUnwind(ulong TargetFrame, ulong TargetIp, ulong ExceptionRecord, ulong ReturnValue) {
            exceptions.Unwind(TargetFrame, TargetIp, ExceptionRecord, ReturnValue, 0);
        }
    }
}
