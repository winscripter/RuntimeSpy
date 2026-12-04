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

namespace DebugServer.COM {
#pragma warning disable IDE0079 // Remove unnecessary suppression
#pragma warning disable CA1069 // Enums values should not be duplicated

    public enum CorDebugIlToNativeMappingTypes {
        NO_MAPPING = -1,
        PROLOG = -2,
        EPILOG = -3
    }

    public enum CorDebugJITCompilerFlags {
        CORDEBUG_JIT_DEFAULT = 0x1,                  // Track info, enable optimizations
        CORDEBUG_JIT_DISABLE_OPTIMIZATION = 0x3,     // Includes track info, disable opts,
        CORDEBUG_JIT_ENABLE_ENC = 0x7                // Includes track & disable opt & Edit and Continue.
    }

    public enum CorDebugJITCompilerFlagsDecprecated {
        CORDEBUG_JIT_TRACK_DEBUG_INFO = 0x1,          // Use CORDEBUG_JIT_DEFAULT instead
    }

    public enum CorDebugNGENPolicy {
        DISABLE_LOCAL_NIC = 1 // indicates that the native image cache for a modern application should be ignored
    }

    public enum CorDebugBlockingReason {
        BLOCKING_NONE = 0x0,
        BLOCKING_MONITOR_CRITICAL_SECTION = 0x1,
        BLOCKING_MONITOR_EVENT = 0x2
    }

    public enum CorDebugPlatform {
        CORDB_PLATFORM_WINDOWS_X86,       // Windows on Intel x86
        CORDB_PLATFORM_WINDOWS_AMD64,     // Windows x64 (Amd64, Intel EM64T)
        CORDB_PLATFORM_WINDOWS_IA64,      // Windows on Intel IA-64
        CORDB_PLATFORM_MAC_PPC,           // Mac OS on PowerPC (Deprecated)
        CORDB_PLATFORM_MAC_X86,           // Mac OS on Intel x86 (Deprecated, use CORDB_PLATFORM_POSIX_X86)
        CORDB_PLATFORM_WINDOWS_ARM,       // Windows on ARM
        CORDB_PLATFORM_MAC_AMD64,         // Mac OS on Intel x64 (Deprecated, use CORDB_PLATFORM_POSIX_AMD64)
        CORDB_PLATFORM_WINDOWS_ARM64,     // Windows on ARM64

        CORDB_PLATFORM_POSIX_AMD64,       // Posix supporting OS on Intel x64
        CORDB_PLATFORM_POSIX_X86,         // Posix supporting OS on Intel x86
        CORDB_PLATFORM_POSIX_ARM,         // Posix supporting OS on ARM32
        CORDB_PLATFORM_POSIX_ARM64,       // Posix supporting OS on ARM64
        CORDB_PLATFORM_POSIX_LOONGARCH64, // Posix supporting OS on LoongArch64
        CORDB_PLATFORM_POSIX_RISCV64      // Posix supporting OS on RISC64
    }

    public enum LogSwitchCallReason {
        SWITCH_CREATE,
        SWITCH_MODIFY,
        SWITCH_DELETE
    }

    public enum LoggingLevelEnum {
        LTraceLevel0 = 0,
        LTraceLevel1,
        LTraceLevel2,
        LTraceLevel3,
        LTraceLevel4,
        LStatusLevel0 = 20,
        LStatusLevel1,
        LStatusLevel2,
        LStatusLevel3,
        LStatusLevel4,
        LWarningLevel = 40,
        LErrorLevel = 50,
        LPanicLevel = 100
    }

    public enum CorDebugStepReason {
        STEP_NORMAL,
        STEP_RETURN,
        STEP_CALL,
        STEP_EXCEPTION_FILTER,
        STEP_EXCEPTION_HANDLER,
        STEP_INTERCEPT,
        STEP_EXIT
    }

    public enum CorDebugExceptionUnwindCallbackType {
        DEBUG_EXCEPTION_UNWIND_BEGIN = 1, /* Fired at the beginning of the unwind */
        DEBUG_EXCEPTION_INTERCEPTED = 2   /* Fired after an exception has been intercepted */
    }

    public enum CorDebugExceptionCallbackType {
        DEBUG_EXCEPTION_FIRST_CHANCE = 1,        /* Fired when exception thrown */
        DEBUG_EXCEPTION_USER_FIRST_CHANCE = 2,   /* Fired when search reaches first user code */
        DEBUG_EXCEPTION_CATCH_HANDLER_FOUND = 3, /* Fired if & when search finds a handler */
        DEBUG_EXCEPTION_UNHANDLED = 4            /* Fired if search doesnt find a handler */
    }

    public enum CorDebugExceptionFlags {
        DEBUG_EXCEPTION_NONE = 0,
        DEBUG_EXCEPTION_CAN_BE_INTERCEPTED = 0x0001 /* Indicates interceptable exception */
    }

    public enum CorDebugCreateProcessFlags {
        DEBUG_NO_SPECIAL_OPTIONS = 0x0000
    }

    public enum CorDebugHandleType {
        HANDLE_STRONG = 1,
        HANDLE_WEAK_TRACK_RESURRECTION = 2,
        HANDLE_PINNED = 3
    }

    public enum CorDebugThreadState {
        THREAD_RUN,
        THREAD_SUSPEND
    }

    public enum CorDebugInterfaceVersion {
        CorDebugInvalidVersion = 0,
        CorDebugVersion_1_0 = CorDebugInvalidVersion + 1,
        ver_ICorDebugManagedCallback = CorDebugVersion_1_0,
        ver_ICorDebugUnmanagedCallback = CorDebugVersion_1_0,
        ver_ICorDebug = CorDebugVersion_1_0,
        ver_ICorDebugController = CorDebugVersion_1_0,
        ver_ICorDebugAppDomain = CorDebugVersion_1_0,
        ver_ICorDebugAssembly = CorDebugVersion_1_0,
        ver_ICorDebugProcess = CorDebugVersion_1_0,
        ver_ICorDebugBreakpoint = CorDebugVersion_1_0,
        ver_ICorDebugFunctionBreakpoint = CorDebugVersion_1_0,
        ver_ICorDebugModuleBreakpoint = CorDebugVersion_1_0,
        ver_ICorDebugValueBreakpoint = CorDebugVersion_1_0,
        ver_ICorDebugStepper = CorDebugVersion_1_0,
        ver_ICorDebugRegisterSet = CorDebugVersion_1_0,
        ver_ICorDebugThread = CorDebugVersion_1_0,
        ver_ICorDebugChain = CorDebugVersion_1_0,
        ver_ICorDebugFrame = CorDebugVersion_1_0,
        ver_ICorDebugILFrame = CorDebugVersion_1_0,
        ver_ICorDebugNativeFrame = CorDebugVersion_1_0,
        ver_ICorDebugModule = CorDebugVersion_1_0,
        ver_ICorDebugFunction = CorDebugVersion_1_0,
        ver_ICorDebugCode = CorDebugVersion_1_0,
        ver_ICorDebugClass = CorDebugVersion_1_0,
        ver_ICorDebugEval = CorDebugVersion_1_0,
        ver_ICorDebugValue = CorDebugVersion_1_0,
        ver_ICorDebugGenericValue = CorDebugVersion_1_0,
        ver_ICorDebugReferenceValue = CorDebugVersion_1_0,
        ver_ICorDebugHeapValue = CorDebugVersion_1_0,
        ver_ICorDebugObjectValue = CorDebugVersion_1_0,
        ver_ICorDebugBoxValue = CorDebugVersion_1_0,
        ver_ICorDebugStringValue = CorDebugVersion_1_0,
        ver_ICorDebugArrayValue = CorDebugVersion_1_0,
        ver_ICorDebugContext = CorDebugVersion_1_0,
        ver_ICorDebugEnum = CorDebugVersion_1_0,
        ver_ICorDebugObjectEnum = CorDebugVersion_1_0,
        ver_ICorDebugBreakpointEnum = CorDebugVersion_1_0,
        ver_ICorDebugStepperEnum = CorDebugVersion_1_0,
        ver_ICorDebugProcessEnum = CorDebugVersion_1_0,
        ver_ICorDebugThreadEnum = CorDebugVersion_1_0,
        ver_ICorDebugFrameEnum = CorDebugVersion_1_0,
        ver_ICorDebugChainEnum = CorDebugVersion_1_0,
        ver_ICorDebugModuleEnum = CorDebugVersion_1_0,
        ver_ICorDebugValueEnum = CorDebugVersion_1_0,
        ver_ICorDebugCodeEnum = CorDebugVersion_1_0,
        ver_ICorDebugTypeEnum = CorDebugVersion_1_0,
        ver_ICorDebugErrorInfoEnum = CorDebugVersion_1_0,
        ver_ICorDebugAppDomainEnum = CorDebugVersion_1_0,
        ver_ICorDebugAssemblyEnum = CorDebugVersion_1_0,
        ver_ICorDebugEditAndContinueErrorInfo = CorDebugVersion_1_0,
        ver_ICorDebugEditAndContinueSnapshot = CorDebugVersion_1_0,

        CorDebugVersion_1_1 = CorDebugVersion_1_0 + 1,
        // no interface definitions in v1.1

        CorDebugVersion_2_0 = CorDebugVersion_1_1 + 1,

        ver_ICorDebugManagedCallback2 = CorDebugVersion_2_0,
        ver_ICorDebugAppDomain2 = CorDebugVersion_2_0,
        ver_ICorDebugAssembly2 = CorDebugVersion_2_0,
        ver_ICorDebugProcess2 = CorDebugVersion_2_0,
        ver_ICorDebugStepper2 = CorDebugVersion_2_0,
        ver_ICorDebugRegisterSet2 = CorDebugVersion_2_0,
        ver_ICorDebugThread2 = CorDebugVersion_2_0,
        ver_ICorDebugILFrame2 = CorDebugVersion_2_0,
        ver_ICorDebugInternalFrame = CorDebugVersion_2_0,
        ver_ICorDebugModule2 = CorDebugVersion_2_0,
        ver_ICorDebugFunction2 = CorDebugVersion_2_0,
        ver_ICorDebugCode2 = CorDebugVersion_2_0,
        ver_ICorDebugClass2 = CorDebugVersion_2_0,
        ver_ICorDebugValue2 = CorDebugVersion_2_0,
        ver_ICorDebugEval2 = CorDebugVersion_2_0,
        ver_ICorDebugObjectValue2 = CorDebugVersion_2_0,

        // CLR v4 - next major CLR version after CLR v2
        // Includes Silverlight 4
        CorDebugVersion_4_0 = CorDebugVersion_2_0 + 1,

        ver_ICorDebugThread3 = CorDebugVersion_4_0,
        ver_ICorDebugThread4 = CorDebugVersion_4_0,
        ver_ICorDebugStackWalk = CorDebugVersion_4_0,
        ver_ICorDebugNativeFrame2 = CorDebugVersion_4_0,
        ver_ICorDebugInternalFrame2 = CorDebugVersion_4_0,
        ver_ICorDebugRuntimeUnwindableFrame = CorDebugVersion_4_0,
        ver_ICorDebugHeapValue3 = CorDebugVersion_4_0,
        ver_ICorDebugBlockingObjectEnum = CorDebugVersion_4_0,
        ver_ICorDebugValue3 = CorDebugVersion_4_0,

        CorDebugVersion_4_5 = CorDebugVersion_4_0 + 1,

        ver_ICorDebugComObjectValue = CorDebugVersion_4_5,
        ver_ICorDebugAppDomain3 = CorDebugVersion_4_5,
        ver_ICorDebugCode3 = CorDebugVersion_4_5,
        ver_ICorDebugILFrame3 = CorDebugVersion_4_5,

        CorDebugLatestVersion = CorDebugVersion_4_5

    }

    public enum CorDebugGenerationTypes {
        CorDebug_Gen0 = 0,
        CorDebug_Gen1 = 1,
        CorDebug_Gen2 = 2,
        CorDebug_LOH = 3,
        CorDebug_POH = 4,
        CorDebug_NonGC = 0x7FFFFFFF,
    }

    public enum CorDebugGCType {
        CorDebugWorkstationGC,
        CorDebugServerGC
    }

    public enum CorGCReferenceType : uint {
        CorHandleStrong = 1 << 0,
        CorHandleStrongPinning = 1 << 1,
        CorHandleWeakShort = 1 << 2,
        CorHandleWeakLong = 1 << 3,
        CorHandleWeakRefCount = 1 << 4,
        CorHandleStrongRefCount = 1 << 5,
        CorHandleStrongDependent = 1 << 6,
        CorHandleStrongAsyncPinned = 1 << 7,
        CorHandleStrongSizedByref = 1 << 8,
        CorHandleWeakNativeCom = 1 << 9,
        CorHandleWeakWinRT = CorHandleWeakNativeCom,

        CorReferenceStack = 0x80000001,
        CorReferenceFinalizer = 80000002,

        // Used for EnumHandles
        CorHandleStrongOnly = 0x1E3,
        CorHandleWeakOnly = 0x21C,
        CorHandleAll = 0x7FFFFFFF
    }

    public enum CorDebugRecordFormat {
        FORMAT_WINDOWS_EXCEPTIONRECORD32 = 1,
        FORMAT_WINDOWS_EXCEPTIONRECORD64 = 2,
    }

    public enum CorDebugDecodeEventFlagsWindows {
        IS_FIRST_CHANCE = 1,
    }

    public enum CorDebugDebugEventKind {
        DEBUG_EVENT_KIND_MODULE_LOADED = 1,
        DEBUG_EVENT_KIND_MODULE_UNLOADED = 2,
        DEBUG_EVENT_KIND_MANAGED_EXCEPTION_FIRST_CHANCE = 3,
        DEBUG_EVENT_KIND_MANAGED_EXCEPTION_USER_FIRST_CHANCE = 4,
        DEBUG_EVENT_KIND_MANAGED_EXCEPTION_CATCH_HANDLER_FOUND = 5,
        DEBUG_EVENT_KIND_MANAGED_EXCEPTION_UNHANDLED = 6
    }

    public enum CorDebugStateChange {
        PROCESS_RUNNING = 0x0000001, // The process reached a new memory state via
                                     // forward execution.
        FLUSH_ALL = 0x0000002, // The process' memory might be arbitrarily
                               // different than it was before.
    }

    public enum CorDebugCodeInvokeKind {
        CODE_INVOKE_KIND_NONE,     // if there is any managed code invoked by this method, it will have
                                   // have to be located by explicit events/breakpoints later
                                   // OR we may just miss some of the managed code this method calls
                                   // because there is no easy way to stop on it
                                   // OR the method may never invoke managed code
        CODE_INVOKE_KIND_RETURN,   // This method will invoke managed code via a return instruction,
                                   // Stepping out should arrive at the next managed code
        CODE_INVOKE_KIND_TAILCALL, // This method will invoke managed code via a tail-call. Single-stepping
                                   // + stepping over any call instructions should arrive at managed code
    }

    public enum CorDebugCodeInvokePurpose {
        CODE_INVOKE_PURPOSE_NONE,
        CODE_INVOKE_PURPOSE_NATIVE_TO_MANAGED_TRANSITION,  // The managed code will run any managed entrypoint
                                                           // such as a reverse p-invoke. Any more detailed purpose
                                                           // is unknown by the runtime.
        CODE_INVOKE_PURPOSE_CLASS_INIT,                    // The managed code will run a static constructor
        CODE_INVOKE_PURPOSE_INTERFACE_DISPATCH,            // The managed code will run the implementation for
                                                           // some interface method that was called
    }

    public enum WriteableMetadataUpdateMode {
        LegacyCompatPolicy,
        AlwaysShowUpdates
    }

    public enum CorDebugUnmappedStop {
        STOP_NONE = 0x0,
        STOP_PROLOG = 0x01,
        STOP_EPILOG = 0x02,
        STOP_NO_MAPPING_INFO = 0x04,
        STOP_OTHER_UNMAPPED = 0x08,
        STOP_UNMANAGED = 0x10,

        STOP_ALL = 0xffff,

    }

    public enum CorDebugIntercept {
        INTERCEPT_NONE = 0x0,
        INTERCEPT_CLASS_INIT = 0x01,
        INTERCEPT_EXCEPTION_FILTER = 0x02,
        INTERCEPT_SECURITY = 0x04,
        INTERCEPT_CONTEXT_POLICY = 0x08,
        INTERCEPT_INTERCEPTION = 0x10,
        INTERCEPT_ALL = 0xffff
    }

    public enum CorDebugRegister {
        // registers (potentially) available on all architectures
        // Note that these overlap with the architecture-specific
        // registers
        //
        // NOTE: On IA64, REGISTER_FRAME_POINTER represents the BSP register.

        REGISTER_INSTRUCTION_POINTER = 0,
        REGISTER_STACK_POINTER,
        REGISTER_FRAME_POINTER,


        // X86 registers

        REGISTER_X86_EIP = 0,
        REGISTER_X86_ESP,
        REGISTER_X86_EBP,

        REGISTER_X86_EAX,
        REGISTER_X86_ECX,
        REGISTER_X86_EDX,
        REGISTER_X86_EBX,

        REGISTER_X86_ESI,
        REGISTER_X86_EDI,

        REGISTER_X86_FPSTACK_0,
        REGISTER_X86_FPSTACK_1,
        REGISTER_X86_FPSTACK_2,
        REGISTER_X86_FPSTACK_3,
        REGISTER_X86_FPSTACK_4,
        REGISTER_X86_FPSTACK_5,
        REGISTER_X86_FPSTACK_6,
        REGISTER_X86_FPSTACK_7,


        // AMD64 registers

        REGISTER_AMD64_RIP = 0,
        REGISTER_AMD64_RSP,
        REGISTER_AMD64_RBP,

        REGISTER_AMD64_RAX,
        REGISTER_AMD64_RCX,
        REGISTER_AMD64_RDX,
        REGISTER_AMD64_RBX,

        REGISTER_AMD64_RSI,
        REGISTER_AMD64_RDI,

        REGISTER_AMD64_R8,
        REGISTER_AMD64_R9,
        REGISTER_AMD64_R10,
        REGISTER_AMD64_R11,
        REGISTER_AMD64_R12,
        REGISTER_AMD64_R13,
        REGISTER_AMD64_R14,
        REGISTER_AMD64_R15,

        // Xmm FP

        REGISTER_AMD64_XMM0,
        REGISTER_AMD64_XMM1,
        REGISTER_AMD64_XMM2,
        REGISTER_AMD64_XMM3,
        REGISTER_AMD64_XMM4,
        REGISTER_AMD64_XMM5,
        REGISTER_AMD64_XMM6,
        REGISTER_AMD64_XMM7,
        REGISTER_AMD64_XMM8,
        REGISTER_AMD64_XMM9,
        REGISTER_AMD64_XMM10,
        REGISTER_AMD64_XMM11,
        REGISTER_AMD64_XMM12,
        REGISTER_AMD64_XMM13,
        REGISTER_AMD64_XMM14,
        REGISTER_AMD64_XMM15,


        // IA64 registers

        REGISTER_IA64_BSP = REGISTER_FRAME_POINTER,

        // To get a particular general register, add the register number
        // to REGISTER_IA64_R0.  The same also goes for floating point
        // registers.
        //
        // For example, if you need REGISTER_IA64_R83,
        // use REGISTER_IA64_R0 + 83.
        REGISTER_IA64_R0 = REGISTER_IA64_BSP + 1,
        REGISTER_IA64_F0 = REGISTER_IA64_R0 + 128,


        // ARM registers (@ARMTODO: FP?)

        REGISTER_ARM_PC = 0,
        REGISTER_ARM_SP,
        REGISTER_ARM_R0,
        REGISTER_ARM_R1,
        REGISTER_ARM_R2,
        REGISTER_ARM_R3,
        REGISTER_ARM_R4,
        REGISTER_ARM_R5,
        REGISTER_ARM_R6,
        REGISTER_ARM_R7,
        REGISTER_ARM_R8,
        REGISTER_ARM_R9,
        REGISTER_ARM_R10,
        REGISTER_ARM_R11,
        REGISTER_ARM_R12,
        REGISTER_ARM_LR,
        REGISTER_ARM_D0,
        REGISTER_ARM_D1,
        REGISTER_ARM_D2,
        REGISTER_ARM_D3,
        REGISTER_ARM_D4,
        REGISTER_ARM_D5,
        REGISTER_ARM_D6,
        REGISTER_ARM_D7,
        REGISTER_ARM_D8,
        REGISTER_ARM_D9,
        REGISTER_ARM_D10,
        REGISTER_ARM_D11,
        REGISTER_ARM_D12,
        REGISTER_ARM_D13,
        REGISTER_ARM_D14,
        REGISTER_ARM_D15,
        REGISTER_ARM_D16,
        REGISTER_ARM_D17,
        REGISTER_ARM_D18,
        REGISTER_ARM_D19,
        REGISTER_ARM_D20,
        REGISTER_ARM_D21,
        REGISTER_ARM_D22,
        REGISTER_ARM_D23,
        REGISTER_ARM_D24,
        REGISTER_ARM_D25,
        REGISTER_ARM_D26,
        REGISTER_ARM_D27,
        REGISTER_ARM_D28,
        REGISTER_ARM_D29,
        REGISTER_ARM_D30,
        REGISTER_ARM_D31,


        // ARM64 registers

        REGISTER_ARM64_PC = 0,
        REGISTER_ARM64_SP,
        REGISTER_ARM64_FP,
        REGISTER_ARM64_X0,
        REGISTER_ARM64_X1,
        REGISTER_ARM64_X2,
        REGISTER_ARM64_X3,
        REGISTER_ARM64_X4,
        REGISTER_ARM64_X5,
        REGISTER_ARM64_X6,
        REGISTER_ARM64_X7,
        REGISTER_ARM64_X8,
        REGISTER_ARM64_X9,
        REGISTER_ARM64_X10,
        REGISTER_ARM64_X11,
        REGISTER_ARM64_X12,
        REGISTER_ARM64_X13,
        REGISTER_ARM64_X14,
        REGISTER_ARM64_X15,
        REGISTER_ARM64_X16,
        REGISTER_ARM64_X17,
        REGISTER_ARM64_X18,
        REGISTER_ARM64_X19,
        REGISTER_ARM64_X20,
        REGISTER_ARM64_X21,
        REGISTER_ARM64_X22,
        REGISTER_ARM64_X23,
        REGISTER_ARM64_X24,
        REGISTER_ARM64_X25,
        REGISTER_ARM64_X26,
        REGISTER_ARM64_X27,
        REGISTER_ARM64_X28,
        REGISTER_ARM64_LR,

        REGISTER_ARM64_V0,
        REGISTER_ARM64_V1,
        REGISTER_ARM64_V2,
        REGISTER_ARM64_V3,
        REGISTER_ARM64_V4,
        REGISTER_ARM64_V5,
        REGISTER_ARM64_V6,
        REGISTER_ARM64_V7,
        REGISTER_ARM64_V8,
        REGISTER_ARM64_V9,
        REGISTER_ARM64_V10,
        REGISTER_ARM64_V11,
        REGISTER_ARM64_V12,
        REGISTER_ARM64_V13,
        REGISTER_ARM64_V14,
        REGISTER_ARM64_V15,
        REGISTER_ARM64_V16,
        REGISTER_ARM64_V17,
        REGISTER_ARM64_V18,
        REGISTER_ARM64_V19,
        REGISTER_ARM64_V20,
        REGISTER_ARM64_V21,
        REGISTER_ARM64_V22,
        REGISTER_ARM64_V23,
        REGISTER_ARM64_V24,
        REGISTER_ARM64_V25,
        REGISTER_ARM64_V26,
        REGISTER_ARM64_V27,
        REGISTER_ARM64_V28,
        REGISTER_ARM64_V29,
        REGISTER_ARM64_V30,
        REGISTER_ARM64_V31,

        // LoongArch64 registers
        REGISTER_LOONGARCH64_PC = 0,
        REGISTER_LOONGARCH64_SP,
        REGISTER_LOONGARCH64_FP,
        REGISTER_LOONGARCH64_RA,
        REGISTER_LOONGARCH64_TP,
        REGISTER_LOONGARCH64_A0,
        REGISTER_LOONGARCH64_A1,
        REGISTER_LOONGARCH64_A2,
        REGISTER_LOONGARCH64_A3,
        REGISTER_LOONGARCH64_A4,
        REGISTER_LOONGARCH64_A5,
        REGISTER_LOONGARCH64_A6,
        REGISTER_LOONGARCH64_A7,
        REGISTER_LOONGARCH64_T0,
        REGISTER_LOONGARCH64_T1,
        REGISTER_LOONGARCH64_T2,
        REGISTER_LOONGARCH64_T3,
        REGISTER_LOONGARCH64_T4,
        REGISTER_LOONGARCH64_T5,
        REGISTER_LOONGARCH64_T6,
        REGISTER_LOONGARCH64_T7,
        REGISTER_LOONGARCH64_T8,
        REGISTER_LOONGARCH64_X0,
        REGISTER_LOONGARCH64_S0,
        REGISTER_LOONGARCH64_S1,
        REGISTER_LOONGARCH64_S2,
        REGISTER_LOONGARCH64_S3,
        REGISTER_LOONGARCH64_S4,
        REGISTER_LOONGARCH64_S5,
        REGISTER_LOONGARCH64_S6,
        REGISTER_LOONGARCH64_S7,
        REGISTER_LOONGARCH64_S8,

        REGISTER_LOONGARCH64_F0,
        REGISTER_LOONGARCH64_F1,
        REGISTER_LOONGARCH64_F2,
        REGISTER_LOONGARCH64_F3,
        REGISTER_LOONGARCH64_F4,
        REGISTER_LOONGARCH64_F5,
        REGISTER_LOONGARCH64_F6,
        REGISTER_LOONGARCH64_F7,
        REGISTER_LOONGARCH64_F8,
        REGISTER_LOONGARCH64_F9,
        REGISTER_LOONGARCH64_F10,
        REGISTER_LOONGARCH64_F11,
        REGISTER_LOONGARCH64_F12,
        REGISTER_LOONGARCH64_F13,
        REGISTER_LOONGARCH64_F14,
        REGISTER_LOONGARCH64_F15,
        REGISTER_LOONGARCH64_F16,
        REGISTER_LOONGARCH64_F17,
        REGISTER_LOONGARCH64_F18,
        REGISTER_LOONGARCH64_F19,
        REGISTER_LOONGARCH64_F20,
        REGISTER_LOONGARCH64_F21,
        REGISTER_LOONGARCH64_F22,
        REGISTER_LOONGARCH64_F23,
        REGISTER_LOONGARCH64_F24,
        REGISTER_LOONGARCH64_F25,
        REGISTER_LOONGARCH64_F26,
        REGISTER_LOONGARCH64_F27,
        REGISTER_LOONGARCH64_F28,
        REGISTER_LOONGARCH64_F29,
        REGISTER_LOONGARCH64_F30,
        REGISTER_LOONGARCH64_F31,

        REGISTER_RISCV64_PC = 0,
        REGISTER_RISCV64_SP,
        REGISTER_RISCV64_FP,
        REGISTER_RISCV64_RA,
        REGISTER_RISCV64_GP,
        REGISTER_RISCV64_TP,
        REGISTER_RISCV64_T0,
        REGISTER_RISCV64_T1,
        REGISTER_RISCV64_T2,
        REGISTER_RISCV64_S1,
        REGISTER_RISCV64_A0,
        REGISTER_RISCV64_A1,
        REGISTER_RISCV64_A2,
        REGISTER_RISCV64_A3,
        REGISTER_RISCV64_A4,
        REGISTER_RISCV64_A5,
        REGISTER_RISCV64_A6,
        REGISTER_RISCV64_A7,
        REGISTER_RISCV64_S2,
        REGISTER_RISCV64_S3,
        REGISTER_RISCV64_S4,
        REGISTER_RISCV64_S5,
        REGISTER_RISCV64_S6,
        REGISTER_RISCV64_S7,
        REGISTER_RISCV64_S8,
        REGISTER_RISCV64_S9,
        REGISTER_RISCV64_S10,
        REGISTER_RISCV64_S11,
        REGISTER_RISCV64_T3,
        REGISTER_RISCV64_T4,
        REGISTER_RISCV64_T5,
        REGISTER_RISCV64_T6,
        REGISTER_RISCV64_F0,
        REGISTER_RISCV64_F1,
        REGISTER_RISCV64_F2,
        REGISTER_RISCV64_F3,
        REGISTER_RISCV64_F4,
        REGISTER_RISCV64_F5,
        REGISTER_RISCV64_F6,
        REGISTER_RISCV64_F7,
        REGISTER_RISCV64_F8,
        REGISTER_RISCV64_F9,
        REGISTER_RISCV64_F10,
        REGISTER_RISCV64_F11,
        REGISTER_RISCV64_F12,
        REGISTER_RISCV64_F13,
        REGISTER_RISCV64_F14,
        REGISTER_RISCV64_F15,
        REGISTER_RISCV64_F16,
        REGISTER_RISCV64_F17,
        REGISTER_RISCV64_F18,
        REGISTER_RISCV64_F19,
        REGISTER_RISCV64_F20,
        REGISTER_RISCV64_F21,
        REGISTER_RISCV64_F22,
        REGISTER_RISCV64_F23,
        REGISTER_RISCV64_F24,
        REGISTER_RISCV64_F25,
        REGISTER_RISCV64_F26,
        REGISTER_RISCV64_F27,
        REGISTER_RISCV64_F28,
        REGISTER_RISCV64_F29,
        REGISTER_RISCV64_F30,
        REGISTER_RISCV64_F31

        // other architectures here

    }

    public enum CorDebugUserState {
        USER_STOP_REQUESTED = 0x01,
        USER_SUSPEND_REQUESTED = 0x02,
        USER_BACKGROUND = 0x04,
        USER_UNSTARTED = 0x08,
        USER_STOPPED = 0x10,
        USER_WAIT_SLEEP_JOIN = 0x20,
        USER_SUSPENDED = 0x40,

        // An "unsafe point" is a place where the thread may block a Garbage Collection (GC).
        // Debug events may be dispatched from unsafe points, but suspending a thread at
        // an unsafe spot will very likely cause a deadlock (until the thread is resumed).
        // This is a function of the thread's IP and the available GC info. The exact details
        // of what is safe and unsafe is unspecified and highly determined by jit/gc implementation details.
        USER_UNSAFE_POINT = 0x80,

        // indicates that this thread is a threadpool thread
        USER_THREADPOOL = 0x100,
    }

    public enum CorDebugSetContextFlag {
        SET_CONTEXT_FLAG_ACTIVE_FRAME = 0x1,
        SET_CONTEXT_FLAG_UNWIND_FRAME = 0x2,
    }

    public enum CorDebugChainReason {
        // Note that the first five line up with CorDebugIntercept
        CHAIN_NONE = 0x000,
        CHAIN_CLASS_INIT = 0x001,
        CHAIN_EXCEPTION_FILTER = 0x002,
        CHAIN_SECURITY = 0x004,
        CHAIN_CONTEXT_POLICY = 0x008,
        CHAIN_INTERCEPTION = 0x010,
        CHAIN_PROCESS_START = 0x020,
        CHAIN_THREAD_START = 0x040,
        CHAIN_ENTER_MANAGED = 0x080,
        CHAIN_ENTER_UNMANAGED = 0x100,
        CHAIN_DEBUGGER_EVAL = 0x200,
        CHAIN_CONTEXT_SWITCH = 0x400,
        CHAIN_FUNC_EVAL = 0x800,
    }

    public enum CorDebugInternalFrameType {
        // This is a 'null' value for GetFrameType and is included for completeness sake.
        // ICorDebugInternalFrame::GetFrameType() should never actually return this.
        STUBFRAME_NONE = 0x00000000,

        // This frame is a M2U stub-frame. This could include both PInvoke
        // and COM-interop calls.
        STUBFRAME_M2U = 0x0000001,

        // This is a U2M stub frame.
        STUBFRAME_U2M = 0x0000002,

        // AppDomain transition.
        STUBFRAME_APPDOMAIN_TRANSITION = 0x00000003,

        // LightWeight method calls.
        STUBFRAME_LIGHTWEIGHT_FUNCTION = 0x00000004,

        // Start of Func-eval. This is included for CHF callbacks.
        // Funcevals also have a chain CHAIN_FUNC_EVAL (legacy from v1.0)
        STUBFRAME_FUNC_EVAL = 0x00000005,

        // Start of an internal call into the CLR.
        STUBFRAME_INTERNALCALL = 0x00000006,

        // start of a class initialization; corresponds to CHAIN_CLASS_INIT
        STUBFRAME_CLASS_INIT = 0x00000007,

        // an exception is thrown; corresponds to CHAIN_EXCEPTION_FILTER
        STUBFRAME_EXCEPTION = 0x00000008,

        // a frame used for code-access security purposes; corresponds to CHAIN_SECURITY
        STUBFRAME_SECURITY = 0x00000009,

        // a frame used to mark that the runtime is jitting a managed method
        STUBFRAME_JIT_COMPILATION = 0x0000000a,
    }

    public enum CorDebugMappingResult {
        MAPPING_PROLOG = 0x1,
        MAPPING_EPILOG = 0x2,
        MAPPING_NO_INFO = 0x4,
        MAPPING_UNMAPPED_ADDRESS = 0x8,
        MAPPING_EXACT = 0x10,
        MAPPING_APPROXIMATE = 0x20,
    }

    public enum ILCodeKind {
        ILCODE_ORIGINAL_IL = 0x1,
        ILCODE_REJIT_IL = 0x2,
    }

    public enum VariableLocationType {
        VLT_REGISTER,             // variable is in a register
        VLT_REGISTER_RELATIVE,    // variable is in a register-relative memory
                                  // location
        VLT_INVALID
    }

    public enum CorDebugMDAFlags {
        // If this flag is high, then the thread may have slipped since the MDA was fired.
        MDA_FLAG_SLIP = 0x2
    }
}
