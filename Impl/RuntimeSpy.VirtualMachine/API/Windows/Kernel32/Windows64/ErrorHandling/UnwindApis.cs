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

using RuntimeSpy.VirtualMachine.Exceptions;
using RuntimeSpy.VirtualMachine.Memory;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    public partial class WindowsMethods {
        /// <summary>
        /// Size of CONTEXT on AMD64.
        /// </summary>
        private const int Amd64ContextSize = 0x4D0;

        /// <summary>
        /// Finds the RUNTIME_FUNCTION (unwind data) that covers an instruction address.
        /// </summary>
        /// <param name="ControlPc">The instruction address.</param>
        /// <param name="ImageBase">Receives the base address of the image containing <paramref name="ControlPc"/>, or of the function table covering it.</param>
        /// <param name="HistoryTable">An UNWIND_HISTORY_TABLE cache; ignored.</param>
        /// <returns>
        /// The RUNTIME_FUNCTION's address, or NULL for a leaf function or an address no image
        /// or function table covers. A callback table's callback is called for the answer.
        /// </returns>
        /// <exception cref="VMAccessViolationException"><paramref name="ImageBase"/> isn't writable; on Windows the program would crash too.</exception>
        public ulong RtlLookupFunctionEntry(ulong ControlPc, ulong ImageBase, ulong HistoryTable) {
            if (pointerSize != 8)
                return 0;

            ulong functionEntry = exceptions.LookupFunctionEntry(ControlPc, out ulong imageBase);

            if (imageBase != 0 && !memory.TryWritePointer(ImageBase, imageBase, 8))
                throw new VMAccessViolationException(ImageBase, MemoryAccessKind.Write);

            return functionEntry;
        }

        /// <summary>
        /// Registers unwind data for code outside any image, such as generated code.
        /// </summary>
        /// <param name="FunctionTable">An array of RUNTIME_FUNCTION.</param>
        /// <param name="EntryCount">How many entries it has.</param>
        /// <param name="BaseAddress">The base the entries' RVAs are relative to.</param>
        /// <returns>Whether it was registered; FALSE for an empty table or too many tables.</returns>
        /// <exception cref="VMAccessViolationException">The table isn't readable; on Windows the program would crash too.</exception>
        public bool RtlAddFunctionTable(ulong FunctionTable, uint EntryCount, ulong BaseAddress) {
            return exceptions.AddFunctionTable(FunctionTable, EntryCount, BaseAddress);
        }

        /// <summary>
        /// Registers a callback that provides the unwind data of a range of code outside any
        /// image. Exception dispatching, unwinding and RtlLookupFunctionEntry call it for
        /// addresses in the range.
        /// </summary>
        /// <param name="TableIdentifier">The table's identifier; its two low bits must be set.</param>
        /// <param name="BaseAddress">The range's start, and the base the RVAs are relative to.</param>
        /// <param name="Length">The range's size.</param>
        /// <param name="Callback">PRUNTIME_FUNCTION Callback(DWORD64 ControlPc, PVOID Context).</param>
        /// <param name="Context">Passed to the callback.</param>
        /// <param name="OutOfProcessCallbackDll">A DLL debuggers load to find the data; ignored.</param>
        /// <returns>Whether it was registered; FALSE for a bad identifier, an empty range or too many tables.</returns>
        public bool RtlInstallFunctionTableCallback(ulong TableIdentifier, ulong BaseAddress, uint Length, ulong Callback, ulong Context, ulong OutOfProcessCallbackDll) {
            return exceptions.InstallFunctionTableCallback(TableIdentifier, BaseAddress, Length, Callback, Context);
        }

        /// <summary>
        /// Removes a function table or callback registered by RtlAddFunctionTable or
        /// RtlInstallFunctionTableCallback.
        /// </summary>
        /// <param name="FunctionTable">The table, or the callback's table identifier.</param>
        /// <returns>Whether there was such a table.</returns>
        public bool RtlDeleteFunctionTable(ulong FunctionTable) {
            return exceptions.DeleteFunctionTable(FunctionTable);
        }

        /// <summary>
        /// Unwinds one frame: turns a function's CONTEXT into its caller's, using the
        /// function's unwind data.
        /// </summary>
        /// <param name="HandlerType">UNW_FLAG_EHANDLER (1) or UNW_FLAG_UHANDLER (2) to get that kind of language handler, or UNW_FLAG_NHANDLER (0).</param>
        /// <param name="ImageBase">Base address of the image containing the function.</param>
        /// <param name="ControlPc">The instruction address in the function.</param>
        /// <param name="FunctionEntry">The function's RUNTIME_FUNCTION, from RtlLookupFunctionEntry.</param>
        /// <param name="ContextRecord">The function's CONTEXT; updated in place to the caller's.</param>
        /// <param name="HandlerData">Receives the address of the language handler's data.</param>
        /// <param name="EstablisherFrame">Receives the function's frame pointer.</param>
        /// <param name="ContextPointers">Optional KNONVOLATILE_CONTEXT_POINTERS: receives where each restored register was read from.</param>
        /// <returns>The language handler of the requested kind, or NULL.</returns>
        /// <exception cref="VMAccessViolationException">
        /// The CONTEXT, the outputs, the unwind data or the stack aren't accessible; on
        /// Windows the program would crash too.
        /// </exception>
        public ulong RtlVirtualUnwind(uint HandlerType, ulong ImageBase, ulong ControlPc, ulong FunctionEntry, ulong ContextRecord,
            ulong HandlerData, ulong EstablisherFrame, ulong ContextPointers) {
            if (pointerSize != 8)
                return 0;

            Span<byte> buffer = stackalloc byte[Amd64ContextSize];

            if (!memory.TryRead(ContextRecord, buffer))
                throw new VMAccessViolationException(ContextRecord, MemoryAccessKind.Read);

            UnwindContext context = ExceptionLayouts.ReadUnwindContext(buffer);
            ulong stackPointer = context.Rsp;
            ulong handler = 0;
            ulong handlerData = 0;
            ulong establisherFrame = stackPointer;

            bool unwound = FunctionEntry == 0
                ? Unwinder.TryUnwindLeaf(memory, context)
                : Unwinder.TryVirtualUnwind(memory, HandlerType, ImageBase, ControlPc, FunctionEntry, context,
                    out handler, out handlerData, out establisherFrame);

            if (!unwound)
                throw new VMAccessViolationException(stackPointer, MemoryAccessKind.Read);

            ExceptionLayouts.WriteUnwindContext(buffer, context);

            if (!memory.TryWrite(ContextRecord, buffer))
                throw new VMAccessViolationException(ContextRecord, MemoryAccessKind.Write);

            if (HandlerData != 0 && !memory.TryWritePointer(HandlerData, handlerData, 8))
                throw new VMAccessViolationException(HandlerData, MemoryAccessKind.Write);

            if (EstablisherFrame != 0 && !memory.TryWritePointer(EstablisherFrame, establisherFrame, 8))
                throw new VMAccessViolationException(EstablisherFrame, MemoryAccessKind.Write);

            if (ContextPointers != 0)
                WriteContextPointers(ContextPointers, context);

            return handler;
        }

        /// <summary>
        /// Unwinds the stack to a target frame, calling the unwind handlers in between
        /// (including the target frame's), then resumes in the target frame. It doesn't return.
        /// </summary>
        /// <param name="TargetFrame">The establisher frame to unwind to, or NULL to unwind everything.</param>
        /// <param name="TargetIp">Where to resume in the target frame.</param>
        /// <param name="ExceptionRecord">The exception being handled, or NULL for a STATUS_UNWIND record.</param>
        /// <param name="ReturnValue">The value of RAX when execution resumes.</param>
        /// <param name="OriginalContext">A CONTEXT that receives the caller's registers, or NULL.</param>
        /// <param name="HistoryTable">An UNWIND_HISTORY_TABLE cache; ignored.</param>
        public void RtlUnwindEx(ulong TargetFrame, ulong TargetIp, ulong ExceptionRecord, ulong ReturnValue, ulong OriginalContext, ulong HistoryTable) {
            if (pointerSize == 8)
                exceptions.Unwind(TargetFrame, TargetIp, ExceptionRecord, ReturnValue, OriginalContext);
        }

        /// <summary>
        /// Records where restored registers were read from in a KNONVOLATILE_CONTEXT_POINTERS:
        /// FloatingContext[16] (XMM0 to XMM15) followed by IntegerContext[16] (RAX to R15).
        /// Entries for registers that weren't restored are left as they are, as on Windows.
        /// </summary>
        /// <param name="address">The structure's guest address.</param>
        /// <param name="context">The unwound registers and their restore locations.</param>
        /// <exception cref="VMAccessViolationException">The structure isn't writable.</exception>
        private void WriteContextPointers(ulong address, UnwindContext context) {
            for (int i = 0; i < 16; i++) {
                ulong xmmEntry = address + (ulong)(8 * i);
                ulong gprEntry = address + 0x80 + (ulong)(8 * i);

                if (context.XmmLocations[i] != 0 && !memory.TryWritePointer(xmmEntry, context.XmmLocations[i], 8))
                    throw new VMAccessViolationException(xmmEntry, MemoryAccessKind.Write);

                if (context.GprLocations[i] != 0 && !memory.TryWritePointer(gprEntry, context.GprLocations[i], 8))
                    throw new VMAccessViolationException(gprEntry, MemoryAccessKind.Write);
            }
        }
    }
}
