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

using RuntimeSpy.Contracts.VirtualMachine;
using RuntimeSpy.VirtualMachine.Memory;
using RuntimeSpy.VirtualMachine.X86;
using System.Buffers.Binary;

namespace RuntimeSpy.VirtualMachine.Exceptions {
    /// <summary>
    /// Dispatches Windows exceptions to the program's handlers, the way
    /// KiUserExceptionDispatcher and RtlDispatchException do.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The order is: vectored handlers, then the frame-based handlers, then the
    /// unhandled exception filter. If nothing handles the exception, the process ends
    /// with the exception code as its exit code, as on Windows. Frame-based handlers
    /// are the chain that starts at fs:[0] on 32-bit, and on 64-bit the language
    /// handlers named by each frame's unwind data (.pdata), found by unwinding the
    /// stack one frame at a time.
    /// </para>
    /// <para>
    /// Handlers jump to an __except or catch block by unwinding (RtlUnwind on 32-bit,
    /// RtlUnwindEx on 64-bit): the frames in between get their unwind handlers called,
    /// then execution resumes. Unwinding is an operation of its own, alongside dispatching,
    /// whose handlers return to the same thunk. An unwind with STATUS_UNWIND_CONSOLIDATE
    /// (C++ catch blocks) calls the record's callback at the target frame, which says where
    /// to go on. A frame walk that reaches the thunk goes on to the frame beyond the
    /// operation that called the handler, as Windows' dispatcher frames lead on. Collided
    /// unwinds aren't supported yet.
    /// </para>
    /// <para>
    /// The EXCEPTION_RECORD, CONTEXT and EXCEPTION_POINTERS are written to the guest
    /// stack below the faulting stack pointer. Handlers are guest code, so the
    /// dispatcher never calls them directly: it sets the CPU up to call one with a
    /// return address pointing at the exception-return thunk, and continues when the
    /// CPU reaches that thunk (<see cref="OnHandlerReturned"/>). Managed code therefore
    /// never runs guest code inside itself.
    /// </para>
    /// <para>
    /// Exceptions raised while a handler runs are dispatched as nested exceptions, up
    /// to <see cref="MaxNestingDepth"/> deep. Handlers that never return, because they
    /// jump back into the program instead, leave their dispatch behind; such dispatches
    /// are recognized by the stack pointer having moved above them, and dropped.
    /// </para>
    /// </remarks>
    internal sealed class ExceptionDispatcher : IVMExceptionService, ICpuFaultSink {
        // Exception codes (ntstatus.h).
        public const uint STATUS_ACCESS_VIOLATION = 0xC0000005;
        public const uint STATUS_GUARD_PAGE_VIOLATION = 0x80000001;
        public const uint STATUS_STACK_OVERFLOW = 0xC00000FD;
        public const uint STATUS_BREAKPOINT = 0x80000003;
        public const uint STATUS_ILLEGAL_INSTRUCTION = 0xC000001D;
        public const uint STATUS_INTEGER_DIVIDE_BY_ZERO = 0xC0000094;
        public const uint STATUS_NONCONTINUABLE_EXCEPTION = 0xC0000025;
        public const uint STATUS_INVALID_DISPOSITION = 0xC0000026;
        public const uint STATUS_UNWIND = 0xC0000027;
        public const uint STATUS_BAD_STACK = 0xC0000028;

        /// <summary>
        /// An unwind's record code that asks for a callback once the target is reached
        /// (ExceptionInformation[0]), which says where to go on: how C++ runs catch blocks.
        /// </summary>
        public const uint STATUS_UNWIND_CONSOLIDATE = 0x80000029;
        public const uint STATUS_INVALID_UNWIND_TARGET = 0xC0000029;

        // Exception flags (winnt.h).
        private const uint EXCEPTION_NONCONTINUABLE = 0x1;
        private const uint EXCEPTION_UNWINDING = 0x2;
        private const uint EXCEPTION_EXIT_UNWIND = 0x4;
        private const uint EXCEPTION_TARGET_UNWIND = 0x20;

        // Return values of vectored handlers and filters, and of frame-based handlers.
        private const int EXCEPTION_CONTINUE_EXECUTION = -1;
        private const int ExceptionContinueExecution = 0;
        private const int ExceptionContinueSearch = 1;

        // Access kinds in an access violation's first parameter.
        private const ulong EXCEPTION_READ_FAULT = 0;
        private const ulong EXCEPTION_WRITE_FAULT = 1;
        private const ulong EXCEPTION_EXECUTE_FAULT = 8;

        /// <summary>
        /// The end of the frame-based handler chain.
        /// </summary>
        private const uint EndOfChain = 0xFFFFFFFF;

        public const int MaxNestingDepth = 32;
        public const int MaxVectoredHandlers = 1024;

        /// <summary>
        /// Most 64-bit frames walked for one exception, so a corrupt stack can't loop forever.
        /// </summary>
        public const int MaxFrames = 1024;

        /// <summary>
        /// Size of DISPATCHER_CONTEXT on AMD64; 32-bit handlers get an unused slot of the same size.
        /// </summary>
        private const int DispatcherContextSize = 0x50;

        private enum Stage {
            Vectored,
            Frames,
            Filter,
            Done
        }

        /// <summary>
        /// An operation that calls guest handlers: dispatching an exception, or unwinding.
        /// </summary>
        private abstract class Operation {
            /// <summary>
            /// Stack pointer above which the operation's structures live. Each handler is
            /// called with the stack starting here.
            /// </summary>
            public ulong CallFrame { get; set; }

            public ulong RecordAddress { get; set; }
            public ulong ContextAddress { get; set; }
            public ulong DispatcherContextAddress { get; set; }

            /// <summary>
            /// A function table callback the walk called, or whose answer it has, for a
            /// frame in code outside any image.
            /// </summary>
            public PendingLookup? Lookup { get; set; }
        }

        /// <summary>
        /// A walk's call to a function table callback (RtlInstallFunctionTableCallback):
        /// the walk stops at the frame until the callback returns its RUNTIME_FUNCTION,
        /// then looks at the frame again.
        /// </summary>
        private sealed class PendingLookup {
            public ulong ControlPc { get; init; }
            public ulong ImageBase { get; init; }

            /// <summary>
            /// The callback's answer: a RUNTIME_FUNCTION, or 0.
            /// </summary>
            public ulong FunctionEntry { get; set; }

            /// <summary>
            /// Whether the callback has returned.
            /// </summary>
            public bool Done { get; set; }
        }

        private enum LookupResult {
            /// <summary>
            /// The frame's function has unwind data.
            /// </summary>
            Found,

            /// <summary>
            /// It doesn't: it's a leaf function.
            /// </summary>
            Leaf,

            /// <summary>
            /// A function table callback was called; the walk continues when it returns.
            /// </summary>
            Waiting,
        }

        /// <summary>
        /// One exception being dispatched.
        /// </summary>
        private sealed class Dispatch : Operation {
            public Dispatch(VMExceptionInfo exception, ulong[] vectoredHandlers) {
                Exception = exception;
                VectoredHandlers = vectoredHandlers;
            }

            public VMExceptionInfo Exception { get; }

            /// <summary>
            /// The vectored handlers registered when dispatching started.
            /// </summary>
            public ulong[] VectoredHandlers { get; }

            public ulong PointersAddress { get; set; }

            /// <summary>
            /// The CONTEXT of the frame that raised the exception, kept apart from the guest
            /// copy handlers get: they may write over that one (C++ handlers pass it to
            /// RtlUnwindEx as its scratch CONTEXT). An unwind that passes this dispatch goes
            /// on from here, as Windows restores the raising frame from its own saved state.
            /// </summary>
            public byte[]? RaisedContext { get; set; }

            public Stage Stage { get; set; }

            /// <summary>
            /// The stage of the handler that is running, whose result comes next.
            /// </summary>
            public Stage Pending { get; set; }

            public int VectoredIndex { get; set; }

            /// <summary>
            /// 32-bit: the frame-based registration record being tried, and the one after it.
            /// </summary>
            public ulong Frame { get; set; }
            public ulong NextFrame { get; set; }

            /// <summary>
            /// 64-bit: the registers of the frame the walk has reached. Each step unwinds
            /// them to the caller's.
            /// </summary>
            public UnwindContext? Walk { get; set; }
            public int FramesWalked { get; set; }
        }

        /// <summary>
        /// A request to unwind, made by RtlUnwind or RtlUnwindEx. It starts once the call returns.
        /// </summary>
        private sealed class UnwindRequest {
            public ulong TargetFrame { get; set; }
            public ulong TargetIp { get; set; }
            public ulong ExceptionRecord { get; set; }
            public ulong ReturnValue { get; set; }
            public ulong OriginalContext { get; set; }
        }

        /// <summary>
        /// One unwind in progress: frames between the caller of RtlUnwind(Ex) and the
        /// target frame get their unwind handlers called, then execution resumes.
        /// </summary>
        private sealed class UnwindOperation : Operation {
            public UnwindOperation(UnwindRequest request, byte[] capturedContext) {
                Request = request;
                CapturedContext = capturedContext;
            }

            public UnwindRequest Request { get; }

            /// <summary>
            /// The CONTEXT captured when unwinding started. On 64-bit it's the template for
            /// the CONTEXT each handler gets; on 32-bit it's where execution resumes.
            /// </summary>
            public byte[] CapturedContext { get; }

            /// <summary>
            /// The record's flags before unwinding; each handler sees these plus the unwind flags.
            /// </summary>
            public uint BaseFlags { get; set; }

            /// <summary>
            /// 64-bit: the registers of the frame being unwound, which becomes the frame
            /// execution resumes in once it's the target.
            /// </summary>
            public UnwindContext? Context { get; set; }

            /// <summary>
            /// 64-bit, for <see cref="Diagnostic"/>: the last frames the walk went through, as
            /// "RIP/RSP", and where it went on from an exception's CONTEXT.
            /// </summary>
            public Queue<string> RecentFrames { get; } = new();

            /// <summary>
            /// 64-bit: the unwind reached its target and its consolidation callback is running
            /// (STATUS_UNWIND_CONSOLIDATE): when it returns, the target frame resumes at the
            /// address it returns.
            /// </summary>
            public bool Consolidating { get; set; }

            /// <summary>
            /// 64-bit: the target frame's registers while the consolidation callback runs.
            /// </summary>
            public UnwindContext? ConsolidationTarget { get; set; }

            /// <summary>
            /// 64-bit: the caller's registers and the frame of the handler that is running.
            /// </summary>
            public UnwindContext? PendingCaller { get; set; }
            public ulong PendingFrame { get; set; }

            /// <summary>
            /// 32-bit: the record after the one whose handler is running, which becomes the
            /// head of the chain once that handler returns.
            /// </summary>
            public ulong PendingNext { get; set; }

            public int FramesWalked { get; set; }
        }

        private readonly Cpu cpu;
        private readonly GuestMemory memory;
        private readonly IVMProcessService process;
        private readonly int pointerSize;
        private readonly ulong returnThunk;
        private readonly Action<VMExceptionInfo> terminate;
        private readonly GuestCallQueue calls;

        // The program's unhandled exception filter, called by UnhandledExceptionFilter
        // once the API call returns, and the EXCEPTION_POINTERS to call it with.
        private ulong pendingFilter;
        private ulong pendingFilterPointers;

        // A function table callback RtlLookupFunctionEntry calls once the API call returns,
        // with its arguments.
        private ulong pendingLookupCallback;
        private ulong pendingLookupPc;
        private ulong pendingLookupContext;

        // CONTEXT sections SetThreadContext or RtlRestoreContext load once the call returns.
        private byte[]? pendingRestore;
        private uint pendingRestoreSections;

        private readonly FunctionTables functionTables = new();

        private readonly List<(ulong Handle, ulong Handler)> vectoredHandlers = new();
        // Each thread's dispatches and unwinds in progress, innermost on top.
        private readonly Dictionary<uint, Stack<Operation>> operations = new();

        /// <summary>
        /// The running thread's dispatches and unwinds in progress.
        /// </summary>
        private Stack<Operation> Active {
            get {
                uint thread = process.CurrentThreadId;

                if (!operations.TryGetValue(thread, out Stack<Operation>? stack)) {
                    stack = new Stack<Operation>();
                    operations.Add(thread, stack);
                }

                return stack;
            }
        }

        /// <summary>
        /// Forgets an exited thread's dispatches and unwinds in progress.
        /// </summary>
        /// <param name="threadId">The thread's ID.</param>
        public void ReleaseThread(uint threadId) {
            operations.Remove(threadId);
        }

        /// <summary>
        /// The running thread's TEB: its stack bounds and, on 32-bit, the head of its
        /// frame-based handler chain.
        /// </summary>
        private ulong Teb => process.CurrentThreadEnvironmentBlock;
        private ulong nextHandle = 1;
        private ulong unhandledFilter;
        private VMExceptionInfo? pendingRaise;
        private UnwindRequest? pendingUnwind;

        /// <summary>
        /// Creates the dispatcher for a process.
        /// </summary>
        /// <param name="cpu">The CPU running the program.</param>
        /// <param name="memory">The program's memory.</param>
        /// <param name="process">The process, for finding the image that code belongs to.</param>
        /// <param name="bitness">The program's bitness: 32 or 64.</param>
        /// <param name="returnThunk">The thunk handlers return to.</param>
        /// <param name="terminate">Ends the process for an exception nothing handled.</param>
        /// <param name="calls">Calls the unhandled exception filter for UnhandledExceptionFilter.</param>
        public ExceptionDispatcher(Cpu cpu, GuestMemory memory, IVMProcessService process, int bitness, ulong returnThunk, Action<VMExceptionInfo> terminate,
            GuestCallQueue calls) {
            this.cpu = cpu;
            this.memory = memory;
            this.process = process;
            pointerSize = bitness / 8;
            this.returnThunk = returnThunk;
            this.terminate = terminate;
            this.calls = calls;
        }

        /// <inheritdoc/>
        public int FilterUnhandledException(ulong exceptionPointers) {
            const int ExceptionContinueSearch = 0;
            const int ExceptionExecuteHandler = 1;

            if (process.IsBeingDebugged)
                return ExceptionContinueSearch;

            if (unhandledFilter == 0)
                return ExceptionExecuteHandler;

            pendingFilter = unhandledFilter;
            pendingFilterPointers = exceptionPointers;

            // What the call returns if the filter can't even be called.
            return ExceptionExecuteHandler;
        }

        /// <inheritdoc/>
        public ulong AddVectoredExceptionHandler(bool first, ulong handler) {
            if (vectoredHandlers.Count >= MaxVectoredHandlers)
                return 0;

            ulong handle = nextHandle++;

            if (first)
                vectoredHandlers.Insert(0, (handle, handler));
            else
                vectoredHandlers.Add((handle, handler));

            return handle;
        }

        /// <inheritdoc/>
        public bool RemoveVectoredExceptionHandler(ulong handle) {
            int index = vectoredHandlers.FindIndex(h => h.Handle == handle);

            if (index < 0)
                return false;

            vectoredHandlers.RemoveAt(index);
            return true;
        }

        /// <inheritdoc/>
        public void RaiseException(uint code, uint flags, ReadOnlySpan<ulong> arguments) {
            int count = Math.Min(arguments.Length, ExceptionLayouts.MaxParameters);

            // The address is filled in once the call returns, when dispatching starts.
            pendingRaise = new VMExceptionInfo(code, flags & EXCEPTION_NONCONTINUABLE, 0, arguments.Slice(0, count).ToArray());
        }

        /// <inheritdoc/>
        public void FailFast(uint code, ulong address, ReadOnlySpan<ulong> arguments) {
            int count = Math.Min(arguments.Length, ExceptionLayouts.MaxParameters);
            Terminate(new VMExceptionInfo(code, EXCEPTION_NONCONTINUABLE, address, arguments.Slice(0, count).ToArray()));
        }

        /// <inheritdoc/>
        public ulong SetUnhandledExceptionFilter(ulong filter) {
            ulong previous = unhandledFilter;
            unhandledFilter = filter;
            return previous;
        }

        /// <inheritdoc/>
        public void Unwind(ulong targetFrame, ulong targetIp, ulong exceptionRecord, ulong returnValue, ulong originalContext) {
            pendingUnwind = new UnwindRequest {
                TargetFrame = targetFrame,
                TargetIp = targetIp,
                ExceptionRecord = exceptionRecord,
                ReturnValue = returnValue,
                OriginalContext = originalContext,
            };
        }

        /// <summary>
        /// Starts what an API call that has just returned asked for, if anything:
        /// dispatching an exception (RaiseException) or unwinding (RtlUnwind, RtlUnwindEx).
        /// The CPU is then exactly as after the call, so continuing an exception resumes
        /// right after it, and unwinding starts from the caller's frame.
        /// </summary>
        public void StartPendingOperation() {
            if (pendingRaise is not null) {
                VMExceptionInfo exception = pendingRaise.WithAddress(cpu.Rip);
                pendingRaise = null;
                BeginDispatch(exception);
            } else if (pendingUnwind is not null) {
                UnwindRequest request = pendingUnwind;
                pendingUnwind = null;
                BeginUnwind(request);
            } else if (pendingFilter != 0) {
                StartUnhandledFilter();
            } else if (pendingLookupCallback != 0) {
                StartLookupCallback();
            } else if (pendingRestore is not null) {
                RestorePendingContext();
            }
        }

        /// <inheritdoc/>
        public bool AddFunctionTable(ulong functionTable, uint entryCount, ulong baseAddress) {
            return functionTables.TryAdd(memory, functionTable, entryCount, baseAddress);
        }

        /// <inheritdoc/>
        public bool InstallFunctionTableCallback(ulong tableIdentifier, ulong baseAddress, uint length, ulong callback, ulong context) {
            return functionTables.TryAddCallback(tableIdentifier, baseAddress, length, callback, context);
        }

        /// <inheritdoc/>
        public bool DeleteFunctionTable(ulong identifier) {
            return functionTables.Remove(identifier);
        }

        /// <inheritdoc/>
        public ulong LookupFunctionEntry(ulong controlPc, out ulong imageBase) {
            if (process.TryFindImage(controlPc, out imageBase, out _))
                return Unwinder.TryLookupFunctionEntry(memory, imageBase, controlPc, out ulong entry) ? entry : 0;

            switch (functionTables.Find(memory, controlPc, out imageBase, out ulong functionEntry, out ulong callback, out ulong context)) {
                case FunctionTableMatch.Entry:
                    return functionEntry;
                case FunctionTableMatch.Callback:
                    pendingLookupCallback = callback;
                    pendingLookupPc = controlPc;
                    pendingLookupContext = context;
                    return 0;
                default:
                    imageBase = 0;
                    return 0;
            }
        }

        /// <inheritdoc/>
        public bool TryCaptureCallerContext(Span<byte> context, int argumentCount) {
            ExceptionLayouts.WriteContext(context, cpu, pointerSize);

            // The CPU is at the API's entry: the return address is on top of the stack. On
            // 32-bit, the API (stdcall) also pops its arguments when it returns.
            ulong sp = StackPointer;
            ulong returnAddress;

            if (pointerSize == 4) {
                if (!memory.TryReadUInt32(sp, out uint address))
                    return false;

                returnAddress = address;
            } else if (!memory.TryReadUInt64(sp, out returnAddress)) {
                return false;
            }

            ulong callerSp = sp + (ulong)pointerSize + (pointerSize == 4 ? (ulong)(4 * argumentCount) : 0);
            ExceptionLayouts.SetInstructionAndStackPointer(context, pointerSize, returnAddress, callerSp);
            return true;
        }

        /// <inheritdoc/>
        public void RestoreCallerContext(ReadOnlySpan<byte> context, uint sections) {
            pendingRestore = context.ToArray();
            pendingRestoreSections = sections;
        }

        /// <summary>
        /// Loads the CONTEXT sections SetThreadContext or RtlRestoreContext asked for over
        /// the CPU's state, which is the caller's right after the call: sections that
        /// weren't asked for keep it. With the control registers, the thread resumes where
        /// the CONTEXT says.
        /// </summary>
        private void RestorePendingContext() {
            byte[] requested = pendingRestore!;
            pendingRestore = null;

            byte[] state = new byte[ExceptionLayouts.GetContextSize(pointerSize)];
            ExceptionLayouts.WriteContext(state, cpu, pointerSize);
            ExceptionLayouts.CopySections(requested, state, pendingRestoreSections, pointerSize);
            ExceptionLayouts.ReadContext(state, cpu, pointerSize);
        }

        /// <summary>
        /// Calls a function table callback for RtlLookupFunctionEntry, and makes the
        /// RUNTIME_FUNCTION it returns the call's return value.
        /// </summary>
        private void StartLookupCallback() {
            ulong entry = 0;
            GuestCall call = new(pendingLookupCallback, new[] { pendingLookupPc, pendingLookupContext }, mustSucceed: false, returned: value => entry = value);

            pendingLookupCallback = 0;
            calls.Start(new[] { call }, _ => cpu.Regs.Rax = entry);
        }

        /// <summary>
        /// Finds a frame's unwind data: in its image's exception directory, otherwise in
        /// the function tables the program registered. A callback table is called for it,
        /// and the walk waits; looked at again, the frame then gets the callback's answer.
        /// </summary>
        /// <param name="operation">The dispatch or unwind walking the frame.</param>
        /// <param name="controlPc">The frame's instruction address.</param>
        /// <param name="imageBase">The base its unwind data is relative to.</param>
        /// <param name="functionEntry">Its RUNTIME_FUNCTION, for <see cref="LookupResult.Found"/>.</param>
        /// <returns>What was found.</returns>
        private LookupResult LookupFunction(Operation operation, ulong controlPc, out ulong imageBase, out ulong functionEntry) {
            functionEntry = 0;

            if (process.TryFindImage(controlPc, out imageBase, out _))
                return Unwinder.TryLookupFunctionEntry(memory, imageBase, controlPc, out functionEntry) ? LookupResult.Found : LookupResult.Leaf;

            if (operation.Lookup is { Done: true } answered && answered.ControlPc == controlPc) {
                operation.Lookup = null;
                imageBase = answered.ImageBase;
                functionEntry = answered.FunctionEntry;
                return functionEntry != 0 ? LookupResult.Found : LookupResult.Leaf;
            }

            switch (functionTables.Find(memory, controlPc, out imageBase, out functionEntry, out ulong callback, out ulong context)) {
                case FunctionTableMatch.Entry:
                    return functionEntry != 0 ? LookupResult.Found : LookupResult.Leaf;

                case FunctionTableMatch.Callback:
                    operation.Lookup = new PendingLookup { ControlPc = controlPc, ImageBase = imageBase };

                    if (TryCallGuest(operation.CallFrame, callback, new[] { controlPc, context }))
                        return LookupResult.Waiting;

                    operation.Lookup = null;
                    return LookupResult.Leaf;

                default:
                    return LookupResult.Leaf;
            }
        }

        /// <summary>
        /// Calls the program's unhandled exception filter for UnhandledExceptionFilter, and
        /// makes its result the API call's return value: EXCEPTION_CONTINUE_SEARCH becomes
        /// EXCEPTION_EXECUTE_HANDLER, as Windows' default handling would have it.
        /// </summary>
        private void StartUnhandledFilter() {
            int result = 1;
            GuestCall call = new(pendingFilter, new[] { pendingFilterPointers }, mustSucceed: false, returned: value => result = (int)(uint)value);

            pendingFilter = 0;
            pendingFilterPointers = 0;

            calls.Start(new[] { call }, _ => cpu.Regs.Rax = (uint)(result == 0 ? 1 : result));
        }

        /// <inheritdoc/>
        public void OnFault(ulong instructionAddress, Exception fault) {
            VMExceptionInfo exception = fault switch {
                VMAccessViolationException accessViolation => new VMExceptionInfo(
                    accessViolation.Kind switch {
                        MemoryFaultKind.GuardPage => STATUS_GUARD_PAGE_VIOLATION,
                        MemoryFaultKind.StackOverflow => STATUS_STACK_OVERFLOW,
                        _ => STATUS_ACCESS_VIOLATION,
                    },
                    0, instructionAddress,
                    new[] { GetAccessKindParameter(accessViolation.Access), accessViolation.Address }),
                CpuException { Fault: Fault.DivideError } => new VMExceptionInfo(STATUS_INTEGER_DIVIDE_BY_ZERO, 0, instructionAddress, Array.Empty<ulong>()),
                CpuException { Fault: Fault.Breakpoint } => new VMExceptionInfo(STATUS_BREAKPOINT, 0, instructionAddress, new ulong[] { 0 }),
                _ => new VMExceptionInfo(STATUS_ILLEGAL_INSTRUCTION, 0, instructionAddress, Array.Empty<ulong>()),
            };

            BeginDispatch(exception);
        }

        /// <summary>
        /// Continues dispatching once a handler has returned to the exception-return
        /// thunk: continues execution, tries the next handler, or ends the process.
        /// </summary>
        public void OnHandlerReturned() {
            DropAbandonedDispatches();

            if (Active.Count == 0) {
                // The program reached the thunk without a handler having been called.
                Terminate(new VMExceptionInfo(STATUS_INVALID_DISPOSITION, EXCEPTION_NONCONTINUABLE, cpu.Rip, Array.Empty<ulong>()));
                return;
            }

            // A function table callback the walk called has returned: the walk goes on
            // from the frame it stopped at.
            if (Active.Peek().Lookup is { Done: false } lookup) {
                lookup.FunctionEntry = cpu.Regs.Rax;
                lookup.Done = true;

                if (Active.Peek() is UnwindOperation unwinding)
                    ContinueUnwind64(unwinding);
                else
                    CallNextHandler((Dispatch)Active.Peek());

                return;
            }

            // A consolidation callback returns where to go on, not a disposition.
            if (Active.Peek() is UnwindOperation { Consolidating: true } consolidating) {
                FinishConsolidation(consolidating, cpu.Regs.Rax);
                return;
            }

            int result = (int)(uint)cpu.Regs.Rax;

            if (Active.Peek() is UnwindOperation unwind) {
                OnUnwindHandlerReturned(unwind, result);
                return;
            }

            Dispatch dispatch = (Dispatch)Active.Peek();

            switch (dispatch.Pending) {
                case Stage.Vectored:
                    if (result == EXCEPTION_CONTINUE_EXECUTION) {
                        Continue(dispatch);
                    } else {
                        dispatch.VectoredIndex++;
                        CallNextHandler(dispatch);
                    }
                    return;

                case Stage.Frames:
                    if (result == ExceptionContinueExecution) {
                        Continue(dispatch);
                    } else if (result == ExceptionContinueSearch) {
                        // 32-bit: move along the chain. 64-bit: the walk has already
                        // unwound past the handler's frame.
                        dispatch.Frame = dispatch.NextFrame;
                        CallNextHandler(dispatch);
                    } else {
                        // Nested-exception and collided-unwind dispositions need unwinding,
                        // which doesn't exist yet.
                        Terminate(new VMExceptionInfo(STATUS_INVALID_DISPOSITION, EXCEPTION_NONCONTINUABLE, dispatch.Exception.Address, Array.Empty<ulong>()));
                    }
                    return;

                default:
                    if (result == EXCEPTION_CONTINUE_EXECUTION)
                        Continue(dispatch);
                    else
                        Terminate(dispatch.Exception);
                    return;
            }
        }

        private void BeginDispatch(VMExceptionInfo exception) {
            // Every exception, handled or not: the one before a crash usually explains it.
            if (Diagnostic is not null)
                Diagnostic($"Exception dispatched on thread 0x{process.CurrentThreadId:X}: {exception}{DescribeDelayLoad(exception)}{DescribeCxxObject(exception)}");

            DropAbandonedDispatches();

            if (Active.Count >= MaxNestingDepth) {
                Terminate(exception);
                return;
            }

            int contextSize = ExceptionLayouts.GetContextSize(pointerSize);
            int recordSize = ExceptionLayouts.GetRecordSize(pointerSize);

            // Below the stack pointer, each 16-byte aligned: CONTEXT, EXCEPTION_RECORD,
            // EXCEPTION_POINTERS, and the DISPATCHER_CONTEXT frame-based handlers get.
            ulong top = StackPointer & ~0xFUL;
            Dispatch dispatch = new(exception, vectoredHandlers.Select(h => h.Handler).ToArray());
            dispatch.ContextAddress = (top - (ulong)contextSize) & ~0xFUL;
            dispatch.RecordAddress = (dispatch.ContextAddress - (ulong)recordSize) & ~0xFUL;
            dispatch.PointersAddress = (dispatch.RecordAddress - 16) & ~0xFUL;
            dispatch.DispatcherContextAddress = (dispatch.PointersAddress - DispatcherContextSize) & ~0xFUL;
            dispatch.CallFrame = dispatch.DispatcherContextAddress;

            Span<byte> context = stackalloc byte[contextSize];
            ExceptionLayouts.WriteContext(context, cpu, pointerSize);
            dispatch.RaisedContext = context.ToArray();

            Span<byte> record = stackalloc byte[recordSize];
            ExceptionLayouts.WriteRecord(record, exception, pointerSize);

            // A stack too small for these is fatal, as on Windows.
            if (top < 0x1000
                || !memory.TryWrite(dispatch.ContextAddress, context)
                || !memory.TryWrite(dispatch.RecordAddress, record)
                || !memory.TryWritePointer(dispatch.PointersAddress, dispatch.RecordAddress, pointerSize)
                || !memory.TryWritePointer(dispatch.PointersAddress + (ulong)pointerSize, dispatch.ContextAddress, pointerSize)
                || !memory.TryWritePointer(dispatch.DispatcherContextAddress, 0, pointerSize)) {
                Terminate(exception);
                return;
            }

            Active.Push(dispatch);
            CallNextHandler(dispatch);
        }

        private void CallNextHandler(Dispatch dispatch) {
            while (true) {
                switch (dispatch.Stage) {
                    case Stage.Vectored:
                        if (dispatch.VectoredIndex < dispatch.VectoredHandlers.Length) {
                            CallHandler(dispatch, Stage.Vectored, dispatch.VectoredHandlers[dispatch.VectoredIndex], dispatch.PointersAddress);
                            return;
                        }

                        dispatch.Stage = Stage.Filter;

                        if (pointerSize == 4) {
                            if (memory.TryReadUInt32(Teb, out uint head)) {
                                dispatch.Stage = Stage.Frames;
                                dispatch.Frame = head;
                            }
                        } else if (TryStartFrameWalk(dispatch)) {
                            dispatch.Stage = Stage.Frames;
                        }
                        continue;

                    case Stage.Frames when pointerSize == 4:
                        if (!TryReadFrame(dispatch.Frame, out ulong next, out ulong handler)) {
                            dispatch.Stage = Stage.Filter;
                            continue;
                        }

                        dispatch.NextFrame = next;
                        CallHandler(dispatch, Stage.Frames, handler,
                            dispatch.RecordAddress, dispatch.Frame, dispatch.ContextAddress, dispatch.DispatcherContextAddress);
                        return;

                    case Stage.Frames:
                        if (!TryFindNextLanguageHandler(dispatch, out ulong languageHandler, out ulong establisherFrame, out bool waiting)) {
                            // A function table callback runs first; the walk resumes when it returns.
                            if (waiting)
                                return;

                            dispatch.Stage = Stage.Filter;
                            continue;
                        }

                        CallHandler(dispatch, Stage.Frames, languageHandler,
                            dispatch.RecordAddress, establisherFrame, dispatch.ContextAddress, dispatch.DispatcherContextAddress);
                        return;

                    case Stage.Filter:
                        dispatch.Stage = Stage.Done;

                        if (unhandledFilter != 0) {
                            CallHandler(dispatch, Stage.Filter, unhandledFilter, dispatch.PointersAddress);
                            return;
                        }
                        continue;

                    default:
                        Terminate(dispatch.Exception);
                        return;
                }
            }
        }

        /// <summary>
        /// Calls a handler for a dispatch; see <see cref="TryCallGuest"/>.
        /// </summary>
        private void CallHandler(Dispatch dispatch, Stage stage, ulong handler, params ulong[] arguments) {
            dispatch.Pending = stage;

            if (!TryCallGuest(dispatch.CallFrame, handler, arguments))
                Terminate(dispatch.Exception);
        }

        /// <summary>
        /// Sets the CPU up to call a handler, returning to the exception-return thunk.
        /// On 32-bit, arguments go on the stack (handlers are stdcall or cdecl; the stack
        /// is reset before the next call either way). On 64-bit, they go in RCX, RDX, R8
        /// and R9, with 32 bytes of shadow space above the return address.
        /// </summary>
        /// <param name="callFrame">Where the stack starts for the call; the operation's structures are above it.</param>
        /// <param name="handler">The guest function to call.</param>
        /// <param name="arguments">Its arguments, at most four.</param>
        /// <returns>False if the stack isn't writable.</returns>
        private bool TryCallGuest(ulong callFrame, ulong handler, ulong[] arguments) {
            ulong sp = callFrame;
            bool written = true;

            if (pointerSize == 4) {
                sp -= (ulong)(4 * arguments.Length);

                for (int i = 0; i < arguments.Length; i++)
                    written &= memory.TryWriteUInt32(sp + (ulong)(4 * i), (uint)arguments[i]);

                sp -= 4;
                written &= memory.TryWriteUInt32(sp, (uint)returnThunk);
            } else {
                // Registers in argument order: RCX, RDX, R8, R9.
                ReadOnlySpan<int> registers = stackalloc int[] { 1, 2, 8, 9 };

                for (int i = 0; i < arguments.Length; i++)
                    cpu.Regs[registers[i]] = arguments[i];

                sp -= 32 + 8;
                written &= memory.TryWritePointer(sp, returnThunk, 8);
            }

            if (!written)
                return false;

            cpu.Regs.Rsp = sp;
            cpu.Flags.DF = false; // The ABI requires the direction flag to be clear on calls.
            cpu.Rip = handler;
            return true;
        }

        private void Continue(Dispatch dispatch) {
            Active.Pop();

            // As in RtlDispatchException, a vectored handler may continue any exception;
            // only frame handlers and the unhandled filter can't continue noncontinuable ones.
            if (dispatch.Pending != Stage.Vectored && (dispatch.Exception.Flags & EXCEPTION_NONCONTINUABLE) != 0) {
                // Windows raises STATUS_NONCONTINUABLE_EXCEPTION here; until exception
                // records can be chained, the process ends with it.
                Terminate(new VMExceptionInfo(STATUS_NONCONTINUABLE_EXCEPTION, EXCEPTION_NONCONTINUABLE, dispatch.Exception.Address, Array.Empty<ulong>()));
                return;
            }

            // The handler may have changed the CONTEXT; that's how it decides where to resume.
            Span<byte> context = stackalloc byte[ExceptionLayouts.GetContextSize(pointerSize)];

            if (!memory.TryRead(dispatch.ContextAddress, context)) {
                Terminate(dispatch.Exception);
                return;
            }

            ExceptionLayouts.ReadContext(context, cpu, pointerSize);
        }

        /// <summary>
        /// Reads a frame-based registration record: { Next, Handler }. Like Windows,
        /// records must be aligned and lie on the thread's stack; the chain ends at
        /// 0xFFFFFFFF or at the first invalid record.
        /// </summary>
        private bool TryReadFrame(ulong frame, out ulong next, out ulong handler) {
            next = 0;
            handler = 0;

            if (frame == EndOfChain || frame == 0 || (frame & 3) != 0)
                return false;

            Span<byte> bytes = stackalloc byte[8];

            if (!memory.TryReadUInt32(Teb + 4, out uint stackBase)
                || !memory.TryReadUInt32(Teb + 8, out uint stackLimit)
                || frame < stackLimit
                || frame + 8 > stackBase
                || !memory.TryRead(frame, bytes))
                return false;

            next = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
            handler = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(4));
            return true;
        }

        /// <summary>
        /// 64-bit: starts the frame walk at the faulting frame, as the CONTEXT describes it.
        /// </summary>
        /// <param name="dispatch">The dispatch.</param>
        /// <returns>False if the CONTEXT can't be read.</returns>
        private bool TryStartFrameWalk(Dispatch dispatch) {
            Span<byte> context = stackalloc byte[ExceptionLayouts.GetContextSize(pointerSize)];

            if (!memory.TryRead(dispatch.ContextAddress, context))
                return false;

            dispatch.Walk = ExceptionLayouts.ReadUnwindContext(context);
            return true;
        }

        /// <summary>
        /// 64-bit: walks up the stack, one frame at a time, until a function whose unwind
        /// data names an exception handler (UNW_FLAG_EHANDLER), as RtlDispatchException
        /// does. Code without unwind data (leaf functions, import thunks) is unwound by
        /// popping the return address. Writes the DISPATCHER_CONTEXT for the handler.
        /// </summary>
        /// <param name="dispatch">The dispatch; its walk is left at the handler's caller.</param>
        /// <param name="handler">The language handler to call.</param>
        /// <param name="establisherFrame">The handler's function's frame pointer.</param>
        /// <param name="waiting">Whether the walk stopped to call a function table callback.</param>
        /// <returns>False once the walk leaves the stack, reaches bad unwind data or runs out of frames, or stops to wait.</returns>
        private bool TryFindNextLanguageHandler(Dispatch dispatch, out ulong handler, out ulong establisherFrame, out bool waiting) {
            handler = 0;
            establisherFrame = 0;
            waiting = false;

            UnwindContext? walk = dispatch.Walk;

            if (walk is null || !memory.TryReadUInt64(Teb + 0x08, out ulong stackBase) || !memory.TryReadUInt64(Teb + 0x10, out ulong stackLimit))
                return false;

            Span<byte> context = stackalloc byte[DispatcherContextSize];

            while (dispatch.FramesWalked++ < MaxFrames) {
                // An exception raised inside a handler (a catch block that throws again, say):
                // the walk goes on past the operation that called the handler.
                if (walk.Rip == returnThunk) {
                    if (!TryGetFrameBeyondThunk(walk.Rsp, out UnwindContext? beyond))
                        return false;

                    walk = beyond;
                    dispatch.Walk = walk;
                    continue;
                }

                ulong controlPc = walk.Rip;

                if (controlPc == 0 || walk.Rsp < stackLimit || walk.Rsp >= stackBase || (walk.Rsp & 7) != 0)
                    return false;

                LookupResult lookup = LookupFunction(dispatch, controlPc, out ulong imageBase, out ulong functionEntry);

                if (lookup == LookupResult.Waiting) {
                    // Looked at again once the callback returns.
                    dispatch.FramesWalked--;
                    waiting = true;
                    return false;
                }

                if (lookup == LookupResult.Leaf) {
                    if (!Unwinder.TryUnwindLeaf(memory, walk))
                        return false;

                    continue;
                }

                if (!Unwinder.TryVirtualUnwind(memory, Unwinder.UNW_FLAG_EHANDLER, imageBase, controlPc, functionEntry, walk,
                        out handler, out ulong handlerData, out establisherFrame))
                    return false;

                // Like Windows, a frame outside the stack ends the search.
                if (establisherFrame < stackLimit || establisherFrame >= stackBase || (establisherFrame & 7) != 0)
                    return false;

                if (handler == 0)
                    continue;

                // DISPATCHER_CONTEXT: ControlPc, ImageBase, FunctionEntry, EstablisherFrame,
                // TargetIp, ContextRecord, LanguageHandler, HandlerData, HistoryTable,
                // ScopeIndex and Fill0.
                context.Clear();
                BinaryPrimitives.WriteUInt64LittleEndian(context.Slice(0x00), controlPc);
                BinaryPrimitives.WriteUInt64LittleEndian(context.Slice(0x08), imageBase);
                BinaryPrimitives.WriteUInt64LittleEndian(context.Slice(0x10), functionEntry);
                BinaryPrimitives.WriteUInt64LittleEndian(context.Slice(0x18), establisherFrame);
                BinaryPrimitives.WriteUInt64LittleEndian(context.Slice(0x28), dispatch.ContextAddress);
                BinaryPrimitives.WriteUInt64LittleEndian(context.Slice(0x30), handler);
                BinaryPrimitives.WriteUInt64LittleEndian(context.Slice(0x38), handlerData);

                return memory.TryWrite(dispatch.DispatcherContextAddress, context);
            }

            return false;
        }

        /// <inheritdoc/>
        public bool CaptureCallerContext(ulong context) {
            Span<byte> buffer = stackalloc byte[ExceptionLayouts.GetContextSize(pointerSize)];
            ExceptionLayouts.WriteContext(buffer, cpu, pointerSize);

            // The CPU is at the API's entry: the return address is on top of the stack.
            // On 32-bit, the API (stdcall, one argument) also pops that argument.
            ulong sp = StackPointer;
            ulong returnAddress;

            if (pointerSize == 4) {
                if (!memory.TryReadUInt32(sp, out uint address))
                    return false;

                returnAddress = address;
            } else if (!memory.TryReadUInt64(sp, out returnAddress)) {
                return false;
            }

            // After returning, the stack pointer is 8 bytes higher either way: a 4-byte
            // return address and a 4-byte argument (32-bit), or an 8-byte return address (64-bit).
            ExceptionLayouts.SetInstructionAndStackPointer(buffer, pointerSize, returnAddress, sp + 8);
            return memory.TryWrite(context, buffer);
        }

        /// <summary>
        /// Starts unwinding from the caller of RtlUnwind(Ex), whose state the CPU holds now.
        /// Writes the CONTEXT and DISPATCHER_CONTEXT unwind handlers get, and an
        /// EXCEPTION_RECORD (STATUS_UNWIND) if the caller didn't pass one.
        /// </summary>
        /// <param name="request">What to unwind to.</param>
        private void BeginUnwind(UnwindRequest request) {
            DropAbandonedDispatches();

            if (Active.Count >= MaxNestingDepth) {
                FailUnwind(STATUS_BAD_STACK);
                return;
            }

            int contextSize = ExceptionLayouts.GetContextSize(pointerSize);
            int recordSize = ExceptionLayouts.GetRecordSize(pointerSize);

            byte[] captured = new byte[contextSize];
            ExceptionLayouts.WriteContext(captured, cpu, pointerSize);

            // Below the stack pointer, each 16-byte aligned: CONTEXT, EXCEPTION_RECORD
            // (if needed) and DISPATCHER_CONTEXT.
            ulong top = StackPointer & ~0xFUL;
            UnwindOperation unwind = new(request, captured);
            unwind.ContextAddress = (top - (ulong)contextSize) & ~0xFUL;
            ulong ownRecord = (unwind.ContextAddress - (ulong)recordSize) & ~0xFUL;
            unwind.DispatcherContextAddress = (ownRecord - DispatcherContextSize) & ~0xFUL;
            unwind.CallFrame = unwind.DispatcherContextAddress;

            // RtlUnwindEx hands the captured context back through OriginalContext.
            if (request.OriginalContext != 0)
                memory.TryWrite(request.OriginalContext, captured);

            if (request.ExceptionRecord != 0) {
                unwind.RecordAddress = request.ExceptionRecord;

                if (!memory.TryReadUInt32(request.ExceptionRecord + 4, out uint baseFlags)) {
                    FailUnwind(STATUS_BAD_STACK);
                    return;
                }

                unwind.BaseFlags = baseFlags;
            } else {
                byte[] record = new byte[recordSize];
                ExceptionLayouts.WriteRecord(record, new VMExceptionInfo(STATUS_UNWIND, 0, cpu.Rip, Array.Empty<ulong>()), pointerSize);

                if (!memory.TryWrite(ownRecord, record)) {
                    FailUnwind(STATUS_BAD_STACK);
                    return;
                }

                unwind.RecordAddress = ownRecord;
            }

            if (!memory.TryWrite(unwind.ContextAddress, captured)) {
                FailUnwind(STATUS_BAD_STACK);
                return;
            }

            if (pointerSize == 8)
                unwind.Context = ExceptionLayouts.ReadUnwindContext(captured);

            Active.Push(unwind);

            if (pointerSize == 4)
                ContinueUnwind32(unwind);
            else
                ContinueUnwind64(unwind);
        }

        /// <summary>
        /// 32-bit: calls the handler of the record at the head of the fs:[0] chain with
        /// EXCEPTION_UNWINDING, or finishes once the head is the target frame (or the end
        /// of the chain, for an exit unwind with no target).
        /// </summary>
        /// <param name="unwind">The unwind.</param>
        private void ContinueUnwind32(UnwindOperation unwind) {
            ulong target = unwind.Request.TargetFrame;

            if (!memory.TryReadUInt32(Teb, out uint head)) {
                FailUnwind(STATUS_BAD_STACK);
                return;
            }

            if (head == target || (head == EndOfChain && target == 0)) {
                FinishUnwind32(unwind);
                return;
            }

            // The target must be on the chain, above every record unwound before it.
            if (head == EndOfChain || (target != 0 && head > target)) {
                FailUnwind(STATUS_INVALID_UNWIND_TARGET);
                return;
            }

            if (!TryReadFrame(head, out ulong next, out ulong handler)) {
                FailUnwind(STATUS_BAD_STACK);
                return;
            }

            uint flags = unwind.BaseFlags | EXCEPTION_UNWINDING | (target == 0 ? EXCEPTION_EXIT_UNWIND : 0);
            unwind.PendingNext = next;

            if (!memory.TryWriteUInt32(unwind.RecordAddress + 4, flags) ||
                !TryCallGuest(unwind.CallFrame, handler, new[] { unwind.RecordAddress, head, unwind.ContextAddress, unwind.DispatcherContextAddress }))
                FailUnwind(STATUS_BAD_STACK);
        }

        /// <summary>
        /// 32-bit: resumes the caller of RtlUnwind, as if it had returned, with EAX set to
        /// the return value. Handlers may have changed the CONTEXT they were given.
        /// </summary>
        /// <param name="unwind">The unwind.</param>
        private void FinishUnwind32(UnwindOperation unwind) {
            Active.Pop();

            byte[] context = new byte[ExceptionLayouts.GetContextSize(pointerSize)];

            if (!memory.TryRead(unwind.ContextAddress, context)) {
                FailUnwind(STATUS_BAD_STACK);
                return;
            }

            ExceptionLayouts.ReadContext(context, cpu, pointerSize);
            cpu.Regs.Rax = (uint)unwind.Request.ReturnValue;
        }

        /// <summary>
        /// 64-bit: walks up from the frame the unwind has reached, as RtlUnwindEx does,
        /// until a frame whose unwind data names an unwind handler (UNW_FLAG_UHANDLER), then
        /// calls it with EXCEPTION_UNWINDING, plus EXCEPTION_TARGET_UNWIND for the target
        /// frame. Finishes once the target frame is reached.
        /// </summary>
        /// <param name="unwind">The unwind.</param>
        private void ContinueUnwind64(UnwindOperation unwind) {
            ulong target = unwind.Request.TargetFrame;
            UnwindContext context = unwind.Context!;

            if (!TryGetStackBounds(out ulong stackBase, out ulong stackLimit)) {
                FailUnwind(STATUS_BAD_STACK);
                return;
            }

            while (unwind.FramesWalked++ < MaxFrames) {
                NoteUnwindFrame(unwind, $"0x{context.Rip:X}/0x{context.Rsp:X}");

                // A handler called by the dispatcher returns to the exception-return thunk.
                // On Windows the dispatcher's own frames are next, and they unwind to the
                // frame that raised the exception; so continue from the exception's CONTEXT.
                if (context.Rip == returnThunk) {
                    NoteUnwindFrame(unwind, "(on beyond the thunk)");

                    if (!TryGetFrameBeyondThunk(context.Rsp, out UnwindContext? beyond)) {
                        FailUnwind(STATUS_BAD_STACK);
                        return;
                    }

                    context = beyond;
                    unwind.Context = context;
                    continue;
                }

                ulong controlPc = context.Rip;

                if (context.Rsp < stackLimit || context.Rsp >= stackBase || (context.Rsp & 7) != 0) {
                    FailUnwind(STATUS_BAD_STACK);
                    return;
                }

                LookupResult lookup = LookupFunction(unwind, controlPc, out ulong imageBase, out ulong functionEntry);

                if (lookup == LookupResult.Waiting) {
                    // Looked at again once the callback returns.
                    unwind.FramesWalked--;
                    unwind.Context = context;
                    return;
                }

                if (lookup == LookupResult.Leaf) {
                    if (!Unwinder.TryUnwindLeaf(memory, context)) {
                        FailUnwind(STATUS_BAD_STACK);
                        return;
                    }

                    continue;
                }

                UnwindContext caller = context.Clone();

                if (!Unwinder.TryVirtualUnwind(memory, Unwinder.UNW_FLAG_UHANDLER, imageBase, controlPc, functionEntry, caller,
                        out ulong handler, out ulong handlerData, out ulong frame) ||
                    frame < stackLimit || frame >= stackBase || (frame & 7) != 0 || (target != 0 && frame > target)) {
                    FailUnwind(STATUS_BAD_STACK);
                    return;
                }

                if (handler != 0) {
                    uint flags = unwind.BaseFlags | EXCEPTION_UNWINDING
                        | (target == 0 ? EXCEPTION_EXIT_UNWIND : 0)
                        | (frame == target ? EXCEPTION_TARGET_UNWIND : 0);

                    // The handler gets the frame's own registers, with RAX set to the
                    // return value, as on Windows.
                    context.Gpr[0] = unwind.Request.ReturnValue;
                    byte[] handlerContext = (byte[])unwind.CapturedContext.Clone();
                    ExceptionLayouts.WriteUnwindContext(handlerContext, context);

                    unwind.Context = context;
                    unwind.PendingCaller = caller;
                    unwind.PendingFrame = frame;

                    if (!memory.TryWrite(unwind.ContextAddress, handlerContext) ||
                        !memory.TryWriteUInt32(unwind.RecordAddress + 4, flags) ||
                        !TryWriteDispatcherContext(unwind.DispatcherContextAddress, controlPc, imageBase, functionEntry, frame,
                            unwind.Request.TargetIp, unwind.ContextAddress, handler, handlerData) ||
                        !TryCallGuest(unwind.CallFrame, handler, new[] { unwind.RecordAddress, frame, unwind.ContextAddress, unwind.DispatcherContextAddress }))
                        FailUnwind(STATUS_BAD_STACK);

                    return;
                }

                if (frame == target) {
                    FinishUnwind64(unwind, context);
                    return;
                }

                context = caller;
                unwind.Context = context;
            }

            FailUnwind(STATUS_BAD_STACK);
        }

        /// <summary>
        /// 64-bit: resumes in the target frame at the target address, with RAX set to the
        /// return value. The frame's nonvolatile registers are as unwinding its callees
        /// restored them.
        /// </summary>
        /// <param name="unwind">The unwind.</param>
        /// <param name="context">The target frame's registers.</param>
        private void FinishUnwind64(UnwindOperation unwind, UnwindContext context) {
            context.Gpr[0] = unwind.Request.ReturnValue;

            // C++ exception handling: the callback runs the catch block and says where to go on.
            if (memory.TryReadUInt32(unwind.RecordAddress, out uint code) && code == STATUS_UNWIND_CONSOLIDATE) {
                StartConsolidation(unwind, context);
                return;
            }

            Active.Pop();
            context.Rip = unwind.Request.TargetIp;

            for (int i = 0; i < 16; i++) {
                cpu.Regs[i] = context.Gpr[i];
                cpu.Xmm[i] = context.Xmm[i];
            }

            cpu.Rip = context.Rip;
        }

        /// <summary>
        /// 64-bit: an unwind with STATUS_UNWIND_CONSOLIDATE has reached its target frame, so
        /// instead of resuming at the target address, it calls the callback in the record's
        /// ExceptionInformation[0] with the record, as RtlRestoreContext does. The callback
        /// (for C++, __CxxCallCatchBlock) runs with the target frame's registers, on the stack
        /// below the unwind's structures, which the frames it unwound leave intact; what it
        /// returns is where the target frame resumes.
        /// </summary>
        /// <param name="unwind">The unwind.</param>
        /// <param name="context">The target frame's registers.</param>
        private void StartConsolidation(UnwindOperation unwind, UnwindContext context) {
            // EXCEPTION_RECORD64: ExceptionInformation starts at 0x20.
            if (!memory.TryReadUInt64(unwind.RecordAddress + 0x20, out ulong callback) || callback == 0) {
                FailUnwind(STATUS_BAD_STACK);
                return;
            }

            unwind.Consolidating = true;
            unwind.ConsolidationTarget = context;

            for (int i = 0; i < 16; i++) {
                cpu.Regs[i] = context.Gpr[i];
                cpu.Xmm[i] = context.Xmm[i];
            }

            if (!TryCallGuest(unwind.CallFrame, callback, new[] { unwind.RecordAddress }))
                FailUnwind(STATUS_BAD_STACK);
        }

        /// <summary>
        /// 64-bit: the consolidation callback has returned the address to go on at: the
        /// target frame resumes there, with the registers it had.
        /// </summary>
        /// <param name="unwind">The unwind.</param>
        /// <param name="resumeAt">What the callback returned.</param>
        private void FinishConsolidation(UnwindOperation unwind, ulong resumeAt) {
            Active.Pop();
            UnwindContext target = unwind.ConsolidationTarget!;

            for (int i = 0; i < 16; i++) {
                cpu.Regs[i] = target.Gpr[i];
                cpu.Xmm[i] = target.Xmm[i];
            }

            cpu.Rip = resumeAt;
        }

        /// <summary>
        /// 64-bit: what a frame walk that reaches the exception-return thunk continues with,
        /// as Windows' dispatcher, unwinder and consolidation frames lead on: for a dispatch,
        /// the frame that raised its exception; for a consolidation callback, the unwind's
        /// target frame; for an unwind's handler, the caller of RtlUnwindEx. It's the
        /// innermost operation whose structures lie above the thunk's stack pointer.
        /// </summary>
        /// <param name="rsp">The stack pointer at the thunk.</param>
        /// <param name="context">The registers to go on with: a copy the walk may change.</param>
        /// <returns>False if no operation is there.</returns>
        private bool TryGetFrameBeyondThunk(ulong rsp, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out UnwindContext? context) {
            foreach (Operation operation in Active) {
                if (operation.CallFrame < rsp)
                    continue;

                switch (operation) {
                    case Dispatch { RaisedContext: byte[] raised }:
                        context = ExceptionLayouts.ReadUnwindContext(raised);
                        return true;
                    case UnwindOperation { Consolidating: true, ConsolidationTarget: UnwindContext target }:
                        context = target.Clone();
                        return true;
                    case UnwindOperation started:
                        context = ExceptionLayouts.ReadUnwindContext(started.CapturedContext);
                        return true;
                }
            }

            context = null;
            return false;
        }

        /// <summary>
        /// Continues unwinding once an unwind handler has returned. Only
        /// ExceptionContinueSearch is accepted; collided unwinds aren't supported yet.
        /// </summary>
        /// <param name="unwind">The unwind.</param>
        /// <param name="result">The handler's disposition.</param>
        private void OnUnwindHandlerReturned(UnwindOperation unwind, int result) {
            if (result != ExceptionContinueSearch) {
                FailUnwind(STATUS_INVALID_DISPOSITION);
                return;
            }

            if (pointerSize == 4) {
                // The record is unwound: unlink it, as Windows does after calling its handler.
                if (!memory.TryWriteUInt32(Teb, (uint)unwind.PendingNext)) {
                    FailUnwind(STATUS_BAD_STACK);
                    return;
                }

                ContinueUnwind32(unwind);
                return;
            }

            if (unwind.PendingFrame == unwind.Request.TargetFrame) {
                FinishUnwind64(unwind, unwind.Context!);
                return;
            }

            unwind.Context = unwind.PendingCaller;
            ContinueUnwind64(unwind);
        }

        /// <summary>
        /// Writes an AMD64 DISPATCHER_CONTEXT.
        /// </summary>
        /// <returns>False if it isn't writable.</returns>
        private bool TryWriteDispatcherContext(ulong address, ulong controlPc, ulong imageBase, ulong functionEntry, ulong establisherFrame,
            ulong targetIp, ulong contextRecord, ulong languageHandler, ulong handlerData) {
            Span<byte> context = stackalloc byte[DispatcherContextSize];
            context.Clear();

            BinaryPrimitives.WriteUInt64LittleEndian(context.Slice(0x00), controlPc);
            BinaryPrimitives.WriteUInt64LittleEndian(context.Slice(0x08), imageBase);
            BinaryPrimitives.WriteUInt64LittleEndian(context.Slice(0x10), functionEntry);
            BinaryPrimitives.WriteUInt64LittleEndian(context.Slice(0x18), establisherFrame);
            BinaryPrimitives.WriteUInt64LittleEndian(context.Slice(0x20), targetIp);
            BinaryPrimitives.WriteUInt64LittleEndian(context.Slice(0x28), contextRecord);
            BinaryPrimitives.WriteUInt64LittleEndian(context.Slice(0x30), languageHandler);
            BinaryPrimitives.WriteUInt64LittleEndian(context.Slice(0x38), handlerData);

            return memory.TryWrite(address, context);
        }

        /// <summary>
        /// Reads the thread's stack bounds from the TEB.
        /// </summary>
        /// <param name="stackBase">One past the highest stack address.</param>
        /// <param name="stackLimit">The lowest stack address.</param>
        /// <returns>False if the TEB can't be read.</returns>
        private bool TryGetStackBounds(out ulong stackBase, out ulong stackLimit) {
            if (pointerSize == 4) {
                bool read = memory.TryReadUInt32(Teb + 4, out uint high) & memory.TryReadUInt32(Teb + 8, out uint low);
                stackBase = high;
                stackLimit = low;
                return read;
            }

            return memory.TryReadUInt64(Teb + 0x08, out stackBase) & memory.TryReadUInt64(Teb + 0x10, out stackLimit);
        }

        /// <summary>
        /// Ends the process because unwinding went wrong, as Windows does by raising
        /// <paramref name="status"/> from inside the unwind.
        /// </summary>
        /// <param name="status">The status, such as STATUS_BAD_STACK.</param>
        /// <param name="line">Where it was found out, for <see cref="Diagnostic"/>; filled in by the compiler.</param>
        private void FailUnwind(uint status, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0) {
            string frame = string.Empty;

            if (Active.Count > 0 && Active.Peek() is UnwindOperation { Context: UnwindContext context } unwind) {
                frame = $", at the frame with RIP 0x{context.Rip:X} and RSP 0x{context.Rsp:X}";

                if (unwind.RecentFrames.Count > 0)
                    frame += ". Target frame 0x" + unwind.Request.TargetFrame.ToString("X") + ", the frames walked last (RIP/RSP): " + string.Join(" ", unwind.RecentFrames);
            }

            Diagnostic?.Invoke($"Unwinding failed with 0x{status:X8} (ExceptionDispatcher.cs line {line}){frame}.");
            Terminate(new VMExceptionInfo(status, EXCEPTION_NONCONTINUABLE, cpu.Rip, Array.Empty<ulong>()));
        }

        /// <summary>
        /// Told why exception handling ended the process, for the host: such as which check
        /// an unwind failed. The program never sees it.
        /// </summary>
        internal Action<string>? Diagnostic { get; set; }

        /// <summary>
        /// For the delay-load helper's exceptions (module or procedure not found), what it
        /// couldn't load, from the DelayLoadInfo its parameter points to; otherwise empty.
        /// </summary>
        private string DescribeDelayLoad(VMExceptionInfo exception) {
            const uint ModuleNotFound = 0xC06D007E;
            const uint ProcedureNotFound = 0xC06D007F;

            if (exception.Code is not (ModuleNotFound or ProcedureNotFound) || exception.Parameters.Count == 0)
                return string.Empty;

            // DelayLoadInfo: cb, pidd, ppfn, szDll, then DelayLoadProc { fImportByName, szProcName or dwOrdinal }.
            ulong info = exception.Parameters[0];
            int size = pointerSize;
            ulong dllField = info + (ulong)(size == 8 ? 24 : 12);
            ulong byNameField = info + (ulong)(size == 8 ? 32 : 16);
            ulong procField = info + (ulong)(size == 8 ? 40 : 20);

            string dll = TryReadPointer(dllField, out ulong dllName) ? ReadAscii(dllName) : "?";
            string procedure = "?";

            if (memory.TryReadUInt32(byNameField, out uint byName) && TryReadPointer(procField, out ulong proc))
                procedure = byName != 0 ? ReadAscii(proc) : $"#{(uint)proc}";

            return $" (delay load of {dll}!{procedure})";
        }

        /// <summary>
        /// For an MSVC C++ exception (0xE06D7363), the start of what was thrown, as 32-bit
        /// words: an error object's fields (an HRESULT, a resource ID) are there. Errors are
        /// often thrown as pointers (such as EEMessageException*), so this also shows the
        /// object the thrown value points to. Otherwise empty.
        /// </summary>
        private string DescribeCxxObject(VMExceptionInfo exception) {
            const uint CxxException = 0xE06D7363;

            if (exception.Code != CxxException || exception.Parameters.Count < 2)
                return string.Empty;

            ulong thrown = exception.Parameters[1];
            string pointed = TryReadPointer(thrown, out ulong target) && target != 0 ? $" (pointed-to object at 0x{target:X}:{DumpWords(target, 128)})" : string.Empty;
            return $"{pointed} (thrown value:{DumpWords(thrown, 32)})";
        }

        /// <summary>
        /// Guest memory as 32-bit words, for a diagnostic; " unreadable" if it can't be read.
        /// </summary>
        private string DumpWords(ulong address, int length) {
            Span<byte> bytes = stackalloc byte[128];
            bytes = bytes.Slice(0, Math.Min(length, 128));

            if (!memory.TryRead(address, bytes))
                return " unreadable";

            System.Text.StringBuilder words = new();

            for (int i = 0; i + 4 <= bytes.Length; i += 4)
                words.Append(' ').Append(BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(i)).ToString("X8"));

            return words.ToString();
        }

        private bool TryReadPointer(ulong address, out ulong value) {
            if (pointerSize == 8)
                return memory.TryReadUInt64(address, out value);

            bool read = memory.TryReadUInt32(address, out uint narrow);
            value = narrow;
            return read;
        }

        /// <summary>
        /// A short ASCII string from guest memory, for a diagnostic: at most 128 characters, "?" if unreadable.
        /// </summary>
        private string ReadAscii(ulong address) {
            Span<byte> one = stackalloc byte[1];
            System.Text.StringBuilder text = new();

            while (text.Length < 128 && memory.TryRead(address + (ulong)text.Length, one) && one[0] != 0)
                text.Append((char)one[0]);

            return text.Length == 0 ? "?" : text.ToString();
        }

        /// <summary>
        /// Remembers a step of an unwind's walk for <see cref="Diagnostic"/>: the last 24.
        /// </summary>
        private void NoteUnwindFrame(UnwindOperation unwind, string step) {
            if (Diagnostic is null)
                return;

            if (unwind.RecentFrames.Count == 24)
                unwind.RecentFrames.Dequeue();

            unwind.RecentFrames.Enqueue(step);
        }

        /// <summary>
        /// Drops dispatches whose handlers never returned: the stack pointer is above
        /// their structures, so the program has moved on.
        /// </summary>
        private void DropAbandonedDispatches() {
            ulong sp = StackPointer;

            while (Active.Count > 0 && Active.Peek().CallFrame < sp)
                Active.Pop();
        }

        private ulong StackPointer => pointerSize == 4 ? cpu.Regs.Esp : cpu.Regs.Rsp;

        private void Terminate(VMExceptionInfo exception) {
            Active.Clear();
            pendingRaise = null;
            terminate(exception);
        }

        private static ulong GetAccessKindParameter(MemoryAccessKind access) => access switch {
            MemoryAccessKind.Read => EXCEPTION_READ_FAULT,
            MemoryAccessKind.Write => EXCEPTION_WRITE_FAULT,
            _ => EXCEPTION_EXECUTE_FAULT,
        };
    }
}
