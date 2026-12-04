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

#pragma warning disable IDE0018

using DebugServer.COM;
using DebugServer.Protocol;
using DebugServer.Protocol.COR;
using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace DebugServer.COR {
    class CORDebugManagedCallback : ICorDebugManagedCallback, ICorDebugManagedCallback2, ICorDebugManagedCallback3, ICorDebugManagedCallback4 {
        readonly ICORListener corListener;

        public CORDebugManagedCallback(ICORListener corListener) => this.corListener = corListener;

        void SendHRFailEvent(int hr) {
            COMError comError = new() {
                HRESULT = hr
            };
            corListener.COMError(comError);
        }

        void ServerManagedError(Exception ex) {
            string text = ex.Message;
            string stackTrace = ex.StackTrace ?? "???";
            string exceptionType = ex.GetType().ToString();
            DebugServerManagedFailure failure = new() {
                ExceptionType = exceptionType,
                StackTrace = stackTrace,
                Text = text
            };
            try {
                corListener.DebugServerManagedFailure(failure);
            } catch {
            }
        }

        int GetAppDomainID(ICorDebugAppDomain appDomain) {
            
        }

        public int Breakpoint(ICorDebugAppDomain pAppDomain, ICorDebugThread pThread, ICorDebugBreakpoint pBreakpoint) {
            try {
                uint bBreakpointActive;
                uint dwAppDomainId;
                uint dwThreadId;
                int hrCurrent;

                // breakpoint info
                if (HRUtils.IsHRESULTIndicatingFailure(hrCurrent = pBreakpoint.IsActive(out bBreakpointActive))) {
                    SendHRFailEvent(hrCurrent);
                    return hrCurrent;
                }
                bool breakpointActive = bBreakpointActive != 0;

                // app domain
                if (HRUtils.IsHRESULTIndicatingFailure(hrCurrent = pAppDomain.GetID(out dwAppDomainId))) {
                    SendHRFailEvent(hrCurrent);
                    return hrCurrent;
                }
                int appDomainId = unchecked((int)dwAppDomainId);

                // thread
                if (HRUtils.IsHRESULTIndicatingFailure(hrCurrent = pThread.GetID(out dwThreadId))) {
                    SendHRFailEvent(hrCurrent);
                    return hrCurrent;
                }
                int threadId = unchecked((int)dwThreadId);

                CORBreakpointHit breakpointHit = new() {
                    AppDomainID = appDomainId,
                    ThreadID = threadId,
                    IsBreakpointActive = breakpointActive
                };

                corListener.BreakpointHit(breakpointHit);
                return 0;
            }
            catch (Exception ex) {
                ServerManagedError(ex);
                return HRUtils.E_FAIL;
            }
        }

        public int StepComplete(ICorDebugAppDomain pAppDomain, ICorDebugThread pThread, ICorDebugStepper pStepper, CorDebugStepReason reason) => throw new System.NotImplementedException();
        public int Break(ICorDebugAppDomain pAppDomain, ICorDebugThread thread) => throw new System.NotImplementedException();
        public int Exception(ICorDebugAppDomain pAppDomain, ICorDebugThread pThread, uint unhandled) => throw new System.NotImplementedException();
        public int EvalComplete(ICorDebugAppDomain pAppDomain, ICorDebugThread pThread, ICorDebugEval pEval) => throw new System.NotImplementedException();
        public int EvalException(ICorDebugAppDomain pAppDomain, ICorDebugThread pThread, ICorDebugEval pEval) => throw new System.NotImplementedException();
        public int CreateProcess(ICorDebugProcess pProcess) => throw new System.NotImplementedException();
        public int ExitProcess(ICorDebugProcess pProcess) => throw new System.NotImplementedException();
        public int CreateThread(ICorDebugAppDomain pAppDomain, ICorDebugThread thread) => throw new System.NotImplementedException();
        public int ExitThread(ICorDebugAppDomain pAppDomain, ICorDebugThread thread) => throw new System.NotImplementedException();
        public int LoadModule(ICorDebugAppDomain pAppDomain, ICorDebugModule pModule) => throw new System.NotImplementedException();
        public int UnloadModule(ICorDebugAppDomain pAppDomain, ICorDebugModule pModule) => throw new System.NotImplementedException();
        public int LoadClass(ICorDebugAppDomain pAppDomain, ICorDebugClass c) => throw new System.NotImplementedException();
        public int UnloadClass(ICorDebugAppDomain pAppDomain, ICorDebugClass c) => throw new System.NotImplementedException();
        public int DebuggerError(ICorDebugProcess pProcess, int errorHR, uint errorCode) => throw new System.NotImplementedException();
        public int LogMessage(ICorDebugAppDomain pAppDomain, ICorDebugThread pThread, int lLevel, [MarshalAs(UnmanagedType.LPWStr)] string pLogSwitchName, [MarshalAs(UnmanagedType.LPWStr)] string pMessage) => throw new System.NotImplementedException();
        public int LogSwitch(ICorDebugAppDomain pAppDomain, ICorDebugThread pThread, int lLevel, ulong ulReason, [MarshalAs(UnmanagedType.LPWStr)] string pLogSwitchName, [MarshalAs(UnmanagedType.LPWStr)] string pParentName) => throw new System.NotImplementedException();
        public int CreateAppDomain(ICorDebugProcess pProcess, ICorDebugAppDomain pAppDomain) => throw new System.NotImplementedException();
        public int ExitAppDomain(ICorDebugProcess pProcess, ICorDebugAppDomain pAppDomain) => throw new System.NotImplementedException();
        public int LoadAssembly(ICorDebugAppDomain pAppDomain, ICorDebugAssembly pAssembly) => throw new System.NotImplementedException();
        public int UnloadAssembly(ICorDebugAppDomain pAppDomain, ICorDebugAssembly pAssembly) => throw new System.NotImplementedException();
        public int ControlCTrap(ICorDebugProcess pProcess) => throw new System.NotImplementedException();
        public int NameChange(ICorDebugAppDomain pAppDomain, ICorDebugThread pThread) => throw new System.NotImplementedException();
        public int UpdateModuleSymbols(ICorDebugAppDomain pAppDomain, ICorDebugModule pModule, IStream pSymbolStream) => throw new System.NotImplementedException();
        public int EditAndContinueRemap(ICorDebugAppDomain pAppDomain, ICorDebugThread pThread, ICorDebugFunction pFunction, uint fAccurate) => throw new System.NotImplementedException();
        public int BreakpointSetError(ICorDebugAppDomain pAppDomain, ICorDebugThread pThread, ICorDebugBreakpoint pBreakpoint, uint dwError) => throw new System.NotImplementedException();
        public int FunctionRemapOpportunity(ICorDebugAppDomain pAppDomain, ICorDebugThread pThread, ICorDebugFunction pOldFunction, ICorDebugFunction pNewFunction, uint oldILOffset) => throw new System.NotImplementedException();
        public int CreateConnection(ICorDebugProcess pProcess, int dwConnectionId, [MarshalAs(UnmanagedType.LPWStr)] string pConnName) => throw new System.NotImplementedException();
        public int ChangeConnection(ICorDebugProcess pProcess, int dwConnectionId) => throw new System.NotImplementedException();
        public int DestroyConnection(ICorDebugProcess pProcess, int dwConnectionId) => throw new System.NotImplementedException();
        public int Exception(ICorDebugAppDomain pAppDomain, ICorDebugThread pThread, ICorDebugFrame pFrame, uint nOffset, CorDebugExceptionCallbackType dwEventType, uint dwFlags) => throw new System.NotImplementedException();
        public int ExceptionUnwind(ICorDebugAppDomain pAppDomain, ICorDebugThread pThread, CorDebugExceptionUnwindCallbackType dwEventType, uint dwFlags) => throw new System.NotImplementedException();
        public int FunctionRemapComplete(ICorDebugAppDomain pAppDomain, ICorDebugThread pThread, ICorDebugFunction pFunction) => throw new System.NotImplementedException();
        public int MDANotification(ICorDebugController pController, ICorDebugThread pThread, ICorDebugMDA pMDA) => throw new System.NotImplementedException();
        public int CustomNotification(ICorDebugThread pThread, ICorDebugAppDomain pAppDomain) => throw new System.NotImplementedException();

        public int BeforeGarbageCollection(ICorDebugProcess pProcess) {
            try {
                uint dwPID;
                int hrCurrent;

                if (HRUtils.IsHRESULTIndicatingFailure(hrCurrent = pProcess.GetID(out dwPID))) {
                    SendHRFailEvent(hrCurrent);
                    return hrCurrent;
                }
                int processID = unchecked((int)dwPID);

                CORGarbageCollectionEvent gce = new() {
                    IsBefore = true,
                    ProcessID = processID
                };

                corListener.GarbageCollectionEvent(gce);
                return 0;
            } catch (Exception ex) {
                ServerManagedError(ex);
                return HRUtils.E_FAIL;
            }
        }

        public int AfterGarbageCollection(ICorDebugProcess pProcess) {
            try {
                uint dwPID;
                int hrCurrent;

                if (HRUtils.IsHRESULTIndicatingFailure(hrCurrent = pProcess.GetID(out dwPID))) {
                    SendHRFailEvent(hrCurrent);
                    return hrCurrent;
                }
                int processID = unchecked((int)dwPID);

                CORGarbageCollectionEvent gce = new() {
                    IsBefore = false,
                    ProcessID = processID
                };

                corListener.GarbageCollectionEvent(gce);
                return 0;
            } catch (Exception ex) {
                ServerManagedError(ex);
                return HRUtils.E_FAIL;
            }
        }

        public int DataBreakpoint(ICorDebugProcess pProcess, ICorDebugThread pThread, nint pContext, uint contextSize) => throw new System.NotImplementedException();
    }
}
