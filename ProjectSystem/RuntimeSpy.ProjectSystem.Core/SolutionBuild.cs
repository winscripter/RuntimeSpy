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

using EnvDTE;
using EnvDTE80;
using Microsoft.VisualStudio.Shell.Interop;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace RuntimeSpy.ProjectSystem.Core {
    public class SolutionBuild : EnvDTE.SolutionBuild,
                                 SolutionBuild2,
                                 IVsSolutionBuildManager,
                                 IVsSolutionBuildManager2,
                                 IVsSolutionBuildManager3,
                                 IVsSolutionBuildManager4,
                                 IVsSolutionBuildManager5,
                                 IVsSolutionBuildManager6,
                                 IVsSolutionBuildManager7 {
        public void Build(bool WaitForBuildToFinish = false) => throw new NotImplementedException();
        public void Debug() => throw new NotImplementedException();
        public void Deploy(bool WaitForDeployToFinish = false) => throw new NotImplementedException();
        public void Clean(bool WaitForCleanToFinish = false) => throw new NotImplementedException();
        public void Run() => throw new NotImplementedException();
        public void BuildProject(string SolutionConfiguration, string ProjectUniqueName, bool WaitForBuildToFinish = false) => throw new NotImplementedException();

        public DTE DTE => throw new NotImplementedException();

        public EnvDTE.Solution Parent => throw new NotImplementedException();

        public EnvDTE.SolutionConfiguration ActiveConfiguration => throw new NotImplementedException();

        public BuildDependencies BuildDependencies => throw new NotImplementedException();

        public vsBuildState BuildState => throw new NotImplementedException();

        public int LastBuildInfo => throw new NotImplementedException();

        public object StartupProjects { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

        public EnvDTE.SolutionConfigurations SolutionConfigurations => throw new NotImplementedException();

        public void Publish(bool WaitForPublishToFinish = false) => throw new NotImplementedException();
        public void PublishProject(string SolutionConfiguration, string ProjectUniqueName, bool WaitForPublishToFinish = false) => throw new NotImplementedException();
        public void DeployProject(string SolutionConfiguration, string ProjectUniqueName, bool WaitForDeployToFinish = false) => throw new NotImplementedException();

        public int LastPublishInfo => throw new NotImplementedException();

        public vsPublishState PublishState => throw new NotImplementedException();

        public int DebugLaunch(uint grfLaunch) => throw new NotImplementedException();
        public int StartSimpleUpdateSolutionConfiguration(uint dwFlags, uint dwDefQueryResults, int fSuppressUI) => throw new NotImplementedException();
        public int AdviseUpdateSolutionEvents(IVsUpdateSolutionEvents pIVsUpdateSolutionEvents, out uint pdwCookie) => throw new NotImplementedException();
        public int UnadviseUpdateSolutionEvents(uint dwCookie) => throw new NotImplementedException();
        public int UpdateSolutionConfigurationIsActive(out int pfIsActive) => throw new NotImplementedException();
        public int CanCancelUpdateSolutionConfiguration(out int pfCanCancel) => throw new NotImplementedException();
        public int CancelUpdateSolutionConfiguration() => throw new NotImplementedException();
        public int QueryDebugLaunch(uint grfLaunch, out int pfCanLaunch) => throw new NotImplementedException();
        public int QueryBuildManagerBusy(out int pfBuildManagerBusy) => throw new NotImplementedException();
        public int FindActiveProjectCfg(nint pvReserved1, nint pvReserved2, IVsHierarchy pIVsHierarchy_RequestedProject, IVsProjectCfg[] ppIVsProjectCfg_Active) => throw new NotImplementedException();
        public int get_IsDebug(out int pfIsDebug) => throw new NotImplementedException();
        public int put_IsDebug(int fIsDebug) => throw new NotImplementedException();
        public int get_CodePage(out uint puiCodePage) => throw new NotImplementedException();
        public int put_CodePage(uint uiCodePage) => throw new NotImplementedException();
        public int StartSimpleUpdateProjectConfiguration(IVsHierarchy pIVsHierarchyToBuild, IVsHierarchy pIVsHierarchyDependent, string pszDependentConfigurationCanonicalName, uint dwFlags, uint dwDefQueryResults, int fSuppressUI) => throw new NotImplementedException();
        public int get_StartupProject(out IVsHierarchy ppHierarchy) => throw new NotImplementedException();
        public int set_StartupProject(IVsHierarchy pHierarchy) => throw new NotImplementedException();
        public int GetProjectDependencies(IVsHierarchy pHier, uint celt, IVsHierarchy[] rgpHier, uint[] pcActual) => throw new NotImplementedException();
        public int StartUpdateProjectConfigurations(uint cProjs, IVsHierarchy[] rgpHierProjs, uint dwFlags, int fSuppressUI) => throw new NotImplementedException();
        public int CalculateProjectDependencies() => throw new NotImplementedException();
        public int QueryProjectDependency(IVsHierarchy pHier, IVsHierarchy pHierDependentOn, out int pfIsDependentOn) => throw new NotImplementedException();
        public int SaveDocumentsBeforeBuild(IVsHierarchy pHier, uint itemid, uint docCookie) => throw new NotImplementedException();
        public int StartUpdateSpecificProjectConfigurations(uint cProjs, IVsHierarchy[] rgpHier, IVsCfg[] rgpcfg, uint[] rgdwCleanFlags, uint[] rgdwBuildFlags, uint[] rgdwDeployFlags, uint dwFlags, int fSuppressUI) => throw new NotImplementedException();
        public int AdviseUpdateSolutionEvents3(IVsUpdateSolutionEvents3 pIVsUpdateSolutionEvents3, out uint pdwCookie) => throw new NotImplementedException();
        public int UnadviseUpdateSolutionEvents3(uint dwCookie) => throw new NotImplementedException();
        public int AreProjectsUpToDate(uint dwOptions) => throw new NotImplementedException();
        public int HasHierarchyChangedSinceLastDTEE() => throw new NotImplementedException();
        public int QueryBuildManagerBusyEx(out uint pdwBuildManagerOperation) => throw new NotImplementedException();
        public int UpdateProjectDependencies(IVsHierarchy pHier) => throw new NotImplementedException();
        public void AdviseUpdateSolutionEvents4(IVsUpdateSolutionEvents4 pIVsUpdateSolutionEvents4, out uint pdwCookie) => throw new NotImplementedException();
        public void UnadviseUpdateSolutionEvents4(uint dwCookie) => throw new NotImplementedException();
        public void AdviseUpdateSolutionEventsAsync(IVsUpdateSolutionEventsAsync pIVsUpdateSolutionEventsAsync, out uint pdwCookie) => throw new NotImplementedException();
        public void UnadviseUpdateSolutionEventsAsync(uint dwCookie) => throw new NotImplementedException();
        public int FindActiveProjectCfgName(ref Guid rguidProjectID, out string pbstrProjectCfgCanonicalName) => throw new NotImplementedException();

        public int BuildId => throw new NotImplementedException();

        public void AdviseUpdateSolutionEventsEx(ref Guid guidActivityId, object pSink, out uint pdwCookie) => throw new NotImplementedException();
    }
}
