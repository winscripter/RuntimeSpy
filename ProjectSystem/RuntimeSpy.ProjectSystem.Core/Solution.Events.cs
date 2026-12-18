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

using Microsoft.VisualStudio.Shell.Interop;
using RuntimeSpy.ProjectSystem.Core.Utils;
using System;
using System.Linq;

namespace RuntimeSpy.ProjectSystem.Core {
    // Raising IVsSolutionEvents, and the IVsSolution members about event sinks and batch actions.
    partial class Solution {
        IVsSolutionEvents[] GetSinks() => solutionEvents.Where(x => x is not null).ToArray()!;

        void RaiseAfterOpenSolution(bool newSolution) {
            foreach (IVsSolutionEvents sink in GetSinks()) {
                sink.OnAfterOpenSolution(null!, newSolution ? 1 : 0);
            }
        }

        /// <summary>
        /// Asks every sink whether the solution may close.
        /// </summary>
        /// <returns>False if a sink cancelled.</returns>
        bool QueryCloseSolution() {
            foreach (IVsSolutionEvents sink in GetSinks()) {
                int cancel = 0;
                sink.OnQueryCloseSolution(null!, ref cancel);
                if (cancel != 0) {
                    return false;
                }
            }
            return true;
        }

        void RaiseBeforeCloseSolution() {
            foreach (IVsSolutionEvents sink in GetSinks()) {
                sink.OnBeforeCloseSolution(null!);
            }
        }

        void RaiseAfterCloseSolution() {
            foreach (IVsSolutionEvents sink in GetSinks()) {
                sink.OnAfterCloseSolution(null!);
            }
        }

        void RaiseAfterOpenProject(IVsHierarchy hierarchy, bool added) {
            foreach (IVsSolutionEvents sink in GetSinks()) {
                sink.OnAfterOpenProject(hierarchy, added ? 1 : 0);
            }
        }

        bool QueryCloseProject(IVsHierarchy hierarchy, bool removing) {
            foreach (IVsSolutionEvents sink in GetSinks()) {
                int cancel = 0;
                sink.OnQueryCloseProject(hierarchy, removing ? 1 : 0, ref cancel);
                if (cancel != 0) {
                    return false;
                }
            }
            return true;
        }

        void RaiseBeforeCloseProject(IVsHierarchy hierarchy, bool removed) {
            foreach (IVsSolutionEvents sink in GetSinks()) {
                sink.OnBeforeCloseProject(hierarchy, removed ? 1 : 0);
            }
        }

        bool QueryUnloadProject(IVsHierarchy realHierarchy) {
            foreach (IVsSolutionEvents sink in GetSinks()) {
                int cancel = 0;
                sink.OnQueryUnloadProject(realHierarchy, ref cancel);
                if (cancel != 0) {
                    return false;
                }
            }
            return true;
        }

        void RaiseBeforeUnloadProject(IVsHierarchy realHierarchy, IVsHierarchy stubHierarchy) {
            foreach (IVsSolutionEvents sink in GetSinks()) {
                sink.OnBeforeUnloadProject(realHierarchy, stubHierarchy);
            }
        }

        void RaiseAfterLoadProject(IVsHierarchy stubHierarchy, IVsHierarchy realHierarchy) {
            foreach (IVsSolutionEvents sink in GetSinks()) {
                sink.OnAfterLoadProject(stubHierarchy, realHierarchy);
            }
        }

        /// <summary>
        /// Advises a sink. <paramref name="guidCallerId"/> is not used.
        /// </summary>
        /// <param name="guidCallerId">The ID of the caller.</param>
        /// <param name="pSink">The sink; it must implement <see cref="IVsSolutionEvents"/>.</param>
        /// <param name="pdwCookie">The cookie for unadvising.</param>
        /// <returns>S_OK, or E_NOINTERFACE.</returns>
        public int AdviseSolutionEventsEx(ref Guid guidCallerId, object pSink, out uint pdwCookie) {
            if (pSink is not IVsSolutionEvents events) {
                pdwCookie = 0;
                return HResult.E_NOINTERFACE;
            }
            return ((IVsSolution)this).AdviseSolutionEvents(events, out pdwCookie);
        }

        #region Batch project actions

        // Batch actions let VS load or unload many projects in one go. Projects load synchronously here,
        // so there is never a batch running.

        /// <summary>
        /// Not supported: projects load synchronously, so there is nothing to batch.
        /// </summary>
        /// <returns>E_NOTIMPL</returns>
        public int BatchProjectAction(uint action, uint dwFlags, uint dwNumProjects, Guid[] rgProjects, out IVsBatchProjectActionContext pContext) {
            pContext = null!;
            return HResult.E_NOTIMPL;
        }

        public int IsBatchProjectActionBlocking(uint action, uint dwFlags, uint dwNumProjects, Guid[] rgProjects, out int pfIsBlocking) {
            pfIsBlocking = 0;
            return HResult.S_OK;
        }

        public int GetCurrentBatchProjectAction(out IVsBatchProjectActionContext pContext) {
            pContext = null!;
            return HResult.S_OK;
        }

        #endregion
    }
}
