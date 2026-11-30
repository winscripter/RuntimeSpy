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

using System;

namespace RuntimeSpy.Contracts.VirtualMachine {
    /// <summary>
    /// Structured exception handling for the program running in the VM: the handlers it
    /// registers and the exceptions it raises.
    /// </summary>
    public interface IVMExceptionService {
        /// <summary>
        /// Registers a vectored exception handler, which sees every exception before
        /// frame-based handlers do.
        /// </summary>
        /// <param name="first">Whether to call it before the handlers registered so far, rather than after.</param>
        /// <param name="handler">Guest address of the handler function.</param>
        /// <returns>A handle for removing the handler, or 0 if no more handlers can be registered.</returns>
        ulong AddVectoredExceptionHandler(bool first, ulong handler);

        /// <summary>
        /// Unregisters a vectored exception handler.
        /// </summary>
        /// <param name="handle">The handle <see cref="AddVectoredExceptionHandler"/> returned.</param>
        /// <returns>False if no handler has that handle.</returns>
        bool RemoveVectoredExceptionHandler(ulong handle);

        /// <summary>
        /// Raises a software exception. Dispatching starts once the API call that raised
        /// it returns to the program, so that continuing the exception resumes right
        /// after that call.
        /// </summary>
        /// <param name="code">The exception code.</param>
        /// <param name="flags">Exception flags; only EXCEPTION_NONCONTINUABLE (1) is kept.</param>
        /// <param name="arguments">The exception's parameters; at most 15 are kept.</param>
        void RaiseException(uint code, uint flags, ReadOnlySpan<ulong> arguments);

        /// <summary>
        /// Ends the process right away for an exception, without calling any handler or
        /// filter, as RaiseFailFastException does. It ends as if the exception were unhandled.
        /// </summary>
        /// <param name="code">The exception code, which becomes the exit code.</param>
        /// <param name="address">Where the exception happened, or 0.</param>
        /// <param name="arguments">The exception's parameters; at most 15 are kept.</param>
        void FailFast(uint code, ulong address, ReadOnlySpan<ulong> arguments);

        /// <summary>
        /// Default handling of an unhandled exception, for UnhandledExceptionFilter: with a
        /// debugger attached, EXCEPTION_CONTINUE_SEARCH so it gets the exception; without a
        /// filter set by SetUnhandledExceptionFilter, EXCEPTION_EXECUTE_HANDLER. Otherwise
        /// the filter runs once the API call returns, and its result becomes the call's
        /// return value (EXCEPTION_CONTINUE_SEARCH becomes EXCEPTION_EXECUTE_HANDLER).
        /// </summary>
        /// <param name="exceptionPointers">The EXCEPTION_POINTERS to pass to the filter.</param>
        /// <returns>The return value, until the filter replaces it.</returns>
        int FilterUnhandledException(ulong exceptionPointers);

        /// <summary>
        /// Captures the state the calling API's caller will have right after the call
        /// returns, as a CONTEXT, for GetThreadContext.
        /// </summary>
        /// <param name="context">Receives the CONTEXT; exactly its size for the program's bitness.</param>
        /// <param name="argumentCount">How many arguments the API takes, which a 32-bit (stdcall) API pops.</param>
        /// <returns>False if the stack isn't readable.</returns>
        bool TryCaptureCallerContext(Span<byte> context, int argumentCount);

        /// <summary>
        /// Loads CONTEXT sections into the CPU once the calling API returns, for
        /// SetThreadContext and RtlRestoreContext. With the control registers, the thread
        /// resumes where the CONTEXT says, not after the call.
        /// </summary>
        /// <param name="context">The CONTEXT; exactly its size for the program's bitness.</param>
        /// <param name="sections">The CONTEXT_* section flags to load, without the architecture bit.</param>
        void RestoreCallerContext(ReadOnlySpan<byte> context, uint sections);

        /// <summary>
        /// Registers a 64-bit table of RUNTIME_FUNCTIONs for code outside any image, as
        /// RtlAddFunctionTable does.
        /// </summary>
        /// <param name="functionTable">The table.</param>
        /// <param name="entryCount">How many entries it has.</param>
        /// <param name="baseAddress">The base its RVAs are relative to.</param>
        /// <returns>False if there are too many tables, or none of its entries.</returns>
        bool AddFunctionTable(ulong functionTable, uint entryCount, ulong baseAddress);

        /// <summary>
        /// Registers a callback that provides the RUNTIME_FUNCTIONs of a range of code, as
        /// RtlInstallFunctionTableCallback does. Exception dispatching and unwinding call it
        /// for frames in the range.
        /// </summary>
        /// <param name="tableIdentifier">The table's identifier; its two low bits must be set.</param>
        /// <param name="baseAddress">The range's start, and the base the RVAs are relative to.</param>
        /// <param name="length">The range's size.</param>
        /// <param name="callback">PRUNTIME_FUNCTION Callback(DWORD64 ControlPc, PVOID Context).</param>
        /// <param name="context">Passed to the callback.</param>
        /// <returns>False for a bad identifier, an empty range or too many tables.</returns>
        bool InstallFunctionTableCallback(ulong tableIdentifier, ulong baseAddress, uint length, ulong callback, ulong context);

        /// <summary>
        /// Removes a function table or callback, as RtlDeleteFunctionTable does.
        /// </summary>
        /// <param name="identifier">The table's address, or the callback's table identifier.</param>
        /// <returns>False if there's no such table.</returns>
        bool DeleteFunctionTable(ulong identifier);

        /// <summary>
        /// Finds the RUNTIME_FUNCTION covering an address, as RtlLookupFunctionEntry does:
        /// in an image's exception directory, otherwise in the registered function tables.
        /// For a callback table, the callback runs once the calling API returns, and its
        /// answer becomes the call's return value.
        /// </summary>
        /// <param name="controlPc">The address.</param>
        /// <param name="imageBase">The base the entry's RVAs are relative to, or 0.</param>
        /// <returns>The entry, or 0 (also until a callback replaces it).</returns>
        ulong LookupFunctionEntry(ulong controlPc, out ulong imageBase);

        /// <summary>
        /// Sets the filter called for exceptions that no handler handles.
        /// </summary>
        /// <param name="filter">Guest address of the filter function, or 0 for none.</param>
        /// <returns>The previous filter, or 0.</returns>
        ulong SetUnhandledExceptionFilter(ulong filter);

        /// <summary>
        /// Writes the CPU state of the program as a CONTEXT, as RtlCaptureContext does: as
        /// if the API call being made had just returned to its caller. Call it only from
        /// an API implementation with no arguments on the stack other than one pointer.
        /// </summary>
        /// <param name="context">Guest address of the CONTEXT to fill.</param>
        /// <returns>False if the CONTEXT isn't writable or the return address isn't readable.</returns>
        bool CaptureCallerContext(ulong context);

        /// <summary>
        /// Unwinds the stack, as RtlUnwind and RtlUnwindEx do. Unwinding starts once the
        /// API call that requested it returns, from the caller's frame.
        /// </summary>
        /// <remarks>
        /// <para>
        /// On 64-bit, every frame up to and including the target frame whose unwind data
        /// names an unwind handler has it called; execution then resumes in the target
        /// frame at <paramref name="targetIp"/>, with RAX set to <paramref name="returnValue"/>.
        /// </para>
        /// <para>
        /// On 32-bit, every fs:[0] record before the target has its handler called and is
        /// unlinked; then, as on Windows, the caller resumes as if the call had returned,
        /// with EAX set to <paramref name="returnValue"/>, and <paramref name="targetIp"/> is ignored.
        /// </para>
        /// </remarks>
        /// <param name="targetFrame">The establisher frame (64-bit) or registration record (32-bit) to unwind to; 0 to unwind everything.</param>
        /// <param name="targetIp">Where to resume (64-bit).</param>
        /// <param name="exceptionRecord">The exception being handled, or 0 for a STATUS_UNWIND record.</param>
        /// <param name="returnValue">The value RAX or EAX holds when execution resumes.</param>
        /// <param name="originalContext">A CONTEXT that receives the caller's registers (RtlUnwindEx), or 0.</param>
        void Unwind(ulong targetFrame, ulong targetIp, ulong exceptionRecord, ulong returnValue, ulong originalContext);
    }
}
