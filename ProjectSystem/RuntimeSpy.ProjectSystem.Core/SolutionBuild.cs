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
using Microsoft;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.SolutionPersistence.Model;
using RuntimeSpy.ProjectSystem.Core.Utils;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using VSLangProj;
using VSLangProj150;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// <para>
    ///   The solution build manager: EnvDTE.SolutionBuild and IVsSolutionBuildManager. It keeps the solution
    ///   configurations, the startup project and the build state, and runs builds, cleans, deploys and
    ///   launches through the projects' configuration objects (see SolutionBuild.Update.cs).
    /// </para>
    /// </summary>
    public partial class SolutionBuild : NotifyPropertyChanges,
                                         EnvDTE.SolutionBuild,
                                         SolutionBuild2,
                                         IVsSolutionBuildManager,
                                         IVsSolutionBuildManager2,
                                         IVsSolutionBuildManager3,
                                         IVsSolutionBuildManager4,
                                         IVsSolutionBuildManager5,
                                         IVsSolutionBuildManager6,
                                         IVsSolutionBuildManager7 {
        static readonly object syncRoot = new();

        readonly SolutionConfigurations configurations;
        readonly EnvDTE.Solution parent;
        readonly List<object?> sinks = new();      // every advised update event sink; the cookie is the index plus one
        SolutionConfigurationDTE activeConfiguration = null!;
        VSHierarchyNode? startupProject;
        vsPublishState publishState;
        vsBuildState buildState;
        int numProjsFailedToBuild;
        int numProjsFailedToPublish;
        bool buildIDHostInUse;
        uint codePage = 65001;      // UTF-8
        bool hierarchyChangedSinceLaunch;
        SolutionBuildDependencies? buildDependencies;

        public SolutionBuild(EnvDTE.Solution parent) {
            this.parent = parent;
            configurations = new(this);
            InitializeConfigurations();
            if (parent is Solution solution) {
                solution.VSHierarchy.AdviseHierarchyEvents(new HierarchyChangeTracker(this), out _);
            }
        }

        /// <summary>
        /// Adds two solution configurations:
        /// <list type="bullet">
        ///   <item>Debug|Any CPU</item>
        ///   <item>Release|Any CPU</item>
        /// </list>
        /// Then sets Debug|Any CPU as the active configuration. When a solution file is opened, the
        /// configurations are replaced by the ones it lists.
        /// </summary>
        void InitializeConfigurations() {
            SolutionConfigurationDTE defaultConfig = new(configurations, "Debug", "Any CPU");
            configurations.Add(defaultConfig);
            configurations.Add(new SolutionConfigurationDTE(configurations, "Release", "Any CPU"));
            activeConfiguration = defaultConfig;

            // When EnvDTE.SolutionContext.Activate() is called, we want the active configuration
            // to change too. We can do this using the event provided in SolutionConfigurations.
            configurations.ActiveConfigurationChanged += (sender, e) => {
                SolutionConfigurationDTE previous = activeConfiguration;
                foreach (IVsUpdateSolutionEvents3 sink in Sinks<IVsUpdateSolutionEvents3>()) {
                    sink.OnBeforeActiveSolutionCfgChange(previous, e.CurrentActiveConfiguration);
                }
                activeConfiguration = e.CurrentActiveConfiguration;
                foreach (SolutionItemNode node in Solution.ProjectNodes) {
                    if (node.NestedHierarchy is { } hierarchy) {
                        foreach (IVsUpdateSolutionEvents sink in Sinks<IVsUpdateSolutionEvents>()) {
                            sink.OnActiveProjectCfgChange(hierarchy);
                        }
                    }
                }
                foreach (IVsUpdateSolutionEvents3 sink in Sinks<IVsUpdateSolutionEvents3>()) {
                    sink.OnAfterActiveSolutionCfgChange(previous, activeConfiguration);
                }
            };
        }

        /// <summary>
        /// Whether the current solution configuration is Debug instead of Release.
        /// </summary>
        public bool IsDebug {
            get {
                SolutionConfigurationDTE scDTE = (SolutionConfigurationDTE)ActiveConfiguration;
                return "Debug".Equals(scDTE.Name, StringComparison.OrdinalIgnoreCase);
            }
            set {
                if (IsDebug != value) {
                    string name = value ? "Debug" : "Release";
                    SolutionConfigurationDTE configuration = configurations.FindConfiguration(name, ((SolutionConfigurationDTE)ActiveConfiguration).PlatformName);
                    configuration.Activate();
                }
            }
        }

        /// <summary>
        /// The current startup project: a project node of the solution hierarchy. Pressing F5 or Ctrl+F5 runs this project.
        /// </summary>
        /// <exception cref="InvalidOperationException">The node is not a project of the solution.</exception>
        public VSHierarchyNode? StartupProject {
            get {
                return startupProject;
            }
            set {
                if (value is not null && value is not SolutionItemNode { IsProject: true }) {
                    throw new InvalidOperationException("Unable to set startup project.  It must be a project node of the solution.");
                }

                if (startupProject != value) {
                    RaisePropertyChanging(nameof(StartupProject));
                    startupProject = value;
                    RaisePropertyChanged(nameof(StartupProject));
                }
            }
        }

        /// <summary>
        /// Boxed array of startup projects.  Only one is supported, and this is mostly a binding for <see cref="StartupProject"/>.
        /// The setter also takes the unique name of the project, as EnvDTE does.
        /// </summary>
        /// <exception cref="InvalidOperationException">The value is not a one-element array of a project node or unique name.</exception>
        public object StartupProjects {
            get => StartupProject is null ? Array.Empty<VSHierarchyNode>() : new[] { StartupProject };
            set {
                if (value is not Array array)
                    throw new InvalidOperationException("Value must be an array");
                if (array.Length == 0)
                    throw new InvalidOperationException("Array is empty");
                if (array.Length > 1)
                    throw new InvalidOperationException("Too many startup projects. Only one is supported.");
                switch (array.GetValue(0)) {
                    case VSHierarchyNode node:
                        StartupProject = node;
                        break;
                    case string uniqueName:
                        StartupProject = Solution.ProjectNodes.FirstOrDefault(x => string.Equals(Solution.GetUniqueNameOf(x), uniqueName, StringComparison.OrdinalIgnoreCase))
                            ?? throw new InvalidOperationException($"The solution has no project '{uniqueName}'.");
                        break;
                    default:
                        throw new InvalidOperationException("Startup project must be a VSHierarchyNode or a project unique name.");
                }
            }
        }

        #region EnvDTE: build, clean, deploy, run

        /// <summary>
        /// Builds the solution with the active configuration.
        /// </summary>
        /// <param name="WaitForBuildToFinish">Wait for the build (not possible in the browser; see <see cref="BuildAsync"/>).</param>
        public void Build(bool WaitForBuildToFinish = false) => StartAndWait(StartSimpleUpdateSolutionConfiguration(OperationBuild, 0, 1), WaitForBuildToFinish);

        /// <summary>
        /// Builds, then starts the startup project with the debugger.
        /// </summary>
        public void Debug() => StartAndWait(StartSimpleUpdateSolutionConfiguration(OperationBuild | OperationLaunchDebug, 0, 1), false);

        /// <summary>
        /// Builds, then starts the startup project without the debugger.
        /// </summary>
        public void Run() => StartAndWait(StartSimpleUpdateSolutionConfiguration(OperationBuild | OperationLaunch, 0, 1), false);

        public void Deploy(bool WaitForDeployToFinish = false) => StartAndWait(StartSimpleUpdateSolutionConfiguration(OperationDeploy, 0, 1), WaitForDeployToFinish);

        public void Clean(bool WaitForCleanToFinish = false) => StartAndWait(StartSimpleUpdateSolutionConfiguration(OperationClean, 0, 1), WaitForCleanToFinish);

        public void Publish(bool WaitForPublishToFinish = false) => StartAndWait(StartSimpleUpdateSolutionConfiguration(OperationPublish, 0, 1), WaitForPublishToFinish);

        public void BuildProject(string SolutionConfiguration, string ProjectUniqueName, bool WaitForBuildToFinish = false) {
            StartAndWait(StartProject(SolutionConfiguration, ProjectUniqueName, OperationBuild), WaitForBuildToFinish);
        }

        public void DeployProject(string SolutionConfiguration, string ProjectUniqueName, bool WaitForDeployToFinish = false) {
            StartAndWait(StartProject(SolutionConfiguration, ProjectUniqueName, OperationDeploy), WaitForDeployToFinish);
        }

        public void PublishProject(string SolutionConfiguration, string ProjectUniqueName, bool WaitForPublishToFinish = false) {
            StartAndWait(StartProject(SolutionConfiguration, ProjectUniqueName, OperationPublish), WaitForPublishToFinish);
        }

        /// <summary>
        /// Starts an operation on one project (and, for a build, the projects it depends on) with a named
        /// solution configuration ("Debug", or "Debug|Any CPU").
        /// </summary>
        /// <exception cref="ArgumentException">The configuration or the project does not exist.</exception>
        int StartProject(string solutionConfiguration, string projectUniqueName, uint operation) {
            SolutionConfigurationDTE configuration = FindSolutionConfiguration(solutionConfiguration);
            SolutionItemNode node = Solution.ProjectNodes.FirstOrDefault(x => string.Equals(Solution.GetUniqueNameOf(x), projectUniqueName, StringComparison.OrdinalIgnoreCase))
                ?? throw new ArgumentException($"The solution has no project '{projectUniqueName}'", nameof(projectUniqueName));
            return StartUpdate(new[] { node }, operation == OperationBuild, operation, 0, configuration);
        }

        SolutionConfigurationDTE FindSolutionConfiguration(string name) {
            if (string.IsNullOrEmpty(name)) {
                return activeConfiguration;
            }
            string configurationName = name;
            string? platform = null;
            if (SolutionConfiguration.TryParse(name, out SolutionConfiguration? parsed)) {
                configurationName = parsed.BuildConfiguration;
                platform = parsed.PlatformTarget;
            }
            foreach (SolutionConfigurationDTE candidate in configurations) {
                if (string.Equals(candidate.Name, configurationName, StringComparison.OrdinalIgnoreCase)
                    && (platform is null || string.Equals(candidate.PlatformName, platform, StringComparison.OrdinalIgnoreCase))) {
                    return candidate;
                }
            }
            throw new ArgumentException($"There is no solution configuration '{name}'", nameof(name));
        }

        void StartAndWait(int hr, bool wait) {
            System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(hr);
            WaitIfAsked(wait);
        }

        /// <summary>
        /// The build dependencies of every project, from the ProjectDependencies of the solution file.
        /// </summary>
        public EnvDTE.BuildDependencies BuildDependencies => buildDependencies ??= new SolutionBuildDependencies(this, Solution);

        #endregion

        #region IVsSolutionBuildManager: updates

        /// <summary>
        /// Updates every project the active configuration builds (or deploys).
        /// </summary>
        /// <param name="dwFlags">VSSOLNBUILDUPDATEFLAGS: the operations, and the questions not to ask.</param>
        /// <param name="dwDefQueryResults">VSSOLNBUILDQUERYRESULTS: the answers to use, since no question is ever asked.</param>
        /// <param name="fSuppressUI">Not used: there is no UI to suppress.</param>
        /// <returns>S_OK, E_FAIL if an update is running, or E_ABORT if it was cancelled before starting.</returns>
        public int StartSimpleUpdateSolutionConfiguration(uint dwFlags, uint dwDefQueryResults, int fSuppressUI) {
            return StartUpdate(null, false, dwFlags, dwDefQueryResults);
        }

        /// <summary>
        /// Updates one project and the projects it depends on.
        /// </summary>
        /// <param name="pIVsHierarchyToBuild">The project.</param>
        /// <param name="pIVsHierarchyDependent">Not used.</param>
        /// <param name="pszDependentConfigurationCanonicalName">Not used.</param>
        /// <param name="dwFlags">VSSOLNBUILDUPDATEFLAGS.</param>
        /// <param name="dwDefQueryResults">VSSOLNBUILDQUERYRESULTS.</param>
        /// <param name="fSuppressUI">Not used.</param>
        /// <returns>S_OK, E_INVALIDARG for an unknown project, E_FAIL if an update is running, or E_ABORT.</returns>
        public int StartSimpleUpdateProjectConfiguration(IVsHierarchy pIVsHierarchyToBuild, IVsHierarchy pIVsHierarchyDependent, string pszDependentConfigurationCanonicalName, uint dwFlags, uint dwDefQueryResults, int fSuppressUI) {
            SolutionItemNode? node = Solution.FindProjectNode(pIVsHierarchyToBuild);
            return node is null ? HResult.E_INVALIDARG : StartUpdate(new[] { node }, true, dwFlags, dwDefQueryResults);
        }

        /// <summary>
        /// Updates the given projects (not the projects they depend on), in dependency order.
        /// </summary>
        public int StartUpdateProjectConfigurations(uint cProjs, IVsHierarchy[] rgpHierProjs, uint dwFlags, int fSuppressUI) {
            List<SolutionItemNode> nodes = new();
            for (int i = 0; i < cProjs && i < rgpHierProjs.Length; i++) {
                SolutionItemNode? node = Solution.FindProjectNode(rgpHierProjs[i]);
                if (node is null) {
                    return HResult.E_INVALIDARG;
                }
                nodes.Add(node);
            }
            return StartUpdate(nodes, false, dwFlags, 0);
        }

        /// <summary>
        /// Updates given projects with given project configurations, choosing per project whether to clean,
        /// build and deploy (non-zero entries of the flag arrays).
        /// </summary>
        public int StartUpdateSpecificProjectConfigurations(uint cProjs, IVsHierarchy[] rgpHier, IVsCfg[] rgpcfg, uint[] rgdwCleanFlags, uint[] rgdwBuildFlags, uint[] rgdwDeployFlags, uint dwFlags, int fSuppressUI) {
            List<UpdateStep> steps = new();
            for (int i = 0; i < cProjs && i < rgpHier.Length; i++) {
                SolutionItemNode? node = Solution.FindProjectNode(rgpHier[i]);
                if (node is null) {
                    return HResult.E_INVALIDARG;
                }
                IVsProjectCfg? cfg = rgpcfg is not null && i < rgpcfg.Length ? rgpcfg[i] as IVsProjectCfg : GetProjectCfg(node, activeConfiguration);
                if (rgdwCleanFlags is not null && i < rgdwCleanFlags.Length && rgdwCleanFlags[i] != 0) {
                    steps.Add(new UpdateStep(node, cfg, OperationClean));
                }
                if (rgdwBuildFlags is not null && i < rgdwBuildFlags.Length && rgdwBuildFlags[i] != 0) {
                    steps.Add(new UpdateStep(node, cfg, OperationBuild));
                }
                if (rgdwDeployFlags is not null && i < rgdwDeployFlags.Length && rgdwDeployFlags[i] != 0) {
                    steps.Add(new UpdateStep(node, cfg, OperationDeploy));
                }
            }
            return StartUpdate(steps, dwFlags, 0, activeConfiguration);
        }

        public int QueryBuildManagerBusy(out int pfBuildManagerBusy) {
            pfBuildManagerBusy = currentUpdate is null ? 0 : 1;
            return HResult.S_OK;
        }

        /// <summary>
        /// The operations (VSSOLNBUILDUPDATEFLAGS) of the running update, or 0.
        /// </summary>
        public int QueryBuildManagerBusyEx(out uint pdwBuildManagerOperation) {
            pdwBuildManagerOperation = currentUpdate?.Flags ?? 0;
            return HResult.S_OK;
        }

        public int UpdateSolutionConfigurationIsActive(out int pfIsActive) => QueryBuildManagerBusy(out pfIsActive);

        /// <summary>
        /// Builds run in the browser's single thread, step by step; a running update can be cancelled.
        /// </summary>
        /// <param name="pfCanCancel">1 while an update runs.</param>
        /// <returns>S_OK</returns>
        public virtual int CanCancelUpdateSolutionConfiguration(out int pfCanCancel) {
            pfCanCancel = currentUpdate is null ? 0 : 1;
            return HResult.S_OK;
        }

        /// <summary>
        /// Cancels the running update: the project building now is told to stop, and no other project starts.
        /// </summary>
        /// <returns>S_OK</returns>
        public int CancelUpdateSolutionConfiguration() {
            currentUpdate?.Cancel();
            return HResult.S_OK;
        }

        /// <summary>
        /// Saves the open documents and the projects with unsaved changes before a build.
        /// </summary>
        /// <param name="pHier">A project to save, or null for all.</param>
        /// <param name="itemid">Not used.</param>
        /// <param name="docCookie">Not used.</param>
        /// <returns>S_OK</returns>
        public int SaveDocumentsBeforeBuild(IVsHierarchy pHier, uint itemid, uint docCookie) {
            DTE?.Documents?.SaveAll();
            IEnumerable<SolutionItemNode> projects = pHier is null ? Solution.ProjectNodes : Solution.ProjectNodes.Where(x => x.NestedHierarchy == pHier);
            foreach (SolutionItemNode node in projects) {
                if (node.ExternalObject is EnvDTE.Project project && !node.IsVirtualProject && project.IsDirty) {
                    project.Save();
                }
            }
            return HResult.S_OK;
        }

        #endregion

        #region IVsSolutionBuildManager: launching

        /// <summary>
        /// Starts the startup project, without building it first.
        /// </summary>
        /// <param name="grfLaunch">__VSDBGLAUNCHFLAGS; DBGLAUNCH_NoDebug runs it without the debugger.</param>
        /// <returns>S_OK, E_FAIL without a startup project or debuggable configuration, or the project's HRESULT.</returns>
        public int DebugLaunch(uint grfLaunch) {
            if (GetStartupDebuggableCfg() is not { } debuggable) {
                return HResult.E_FAIL;
            }
            hierarchyChangedSinceLaunch = false;
            return debuggable.DebugLaunch(grfLaunch);
        }

        public int QueryDebugLaunch(uint grfLaunch, out int pfCanLaunch) {
            pfCanLaunch = 0;
            if (GetStartupDebuggableCfg() is not { } debuggable) {
                return HResult.S_OK;
            }
            return debuggable.QueryDebugLaunch(grfLaunch, out pfCanLaunch);
        }

        IVsDebuggableProjectCfg? GetStartupDebuggableCfg() {
            return startupProject is SolutionItemNode node ? GetProjectCfg(node, activeConfiguration) as IVsDebuggableProjectCfg : null;
        }

        /// <summary>
        /// Whether projects were added to or removed from the solution since the last launch.
        /// </summary>
        /// <returns>S_OK if it changed, S_FALSE if not.</returns>
        public int HasHierarchyChangedSinceLastDTEE() => hierarchyChangedSinceLaunch ? HResult.S_OK : HResult.S_FALSE;

        sealed class HierarchyChangeTracker : VSHierarchyEvents {
            readonly SolutionBuild owner;

            public HierarchyChangeTracker(SolutionBuild owner) => this.owner = owner;

            public override int OnItemAdded(uint itemidParent, uint itemidSiblingPrev, uint itemidAdded) {
                owner.hierarchyChangedSinceLaunch = true;
                return HResult.S_OK;
            }

            public override int OnItemDeleted(uint itemid) {
                owner.hierarchyChangedSinceLaunch = true;
                if (owner.startupProject?.ItemID == itemid) {
                    owner.StartupProject = null;
                }
                return HResult.S_OK;
            }
        }

        #endregion

        #region IVsSolutionBuildManager: configurations and dependencies

        /// <summary>
        /// The active configuration of a project.
        /// </summary>
        /// <param name="pvReserved1">Reserved.</param>
        /// <param name="pvReserved2">Reserved.</param>
        /// <param name="pIVsHierarchy_RequestedProject">The project.</param>
        /// <param name="ppIVsProjectCfg_Active">One element, receiving the configuration.</param>
        /// <returns>S_OK, E_INVALIDARG for an unknown project, or E_FAIL if it has no configurations.</returns>
        public int FindActiveProjectCfg(nint pvReserved1, nint pvReserved2, IVsHierarchy pIVsHierarchy_RequestedProject, IVsProjectCfg[] ppIVsProjectCfg_Active) {
            SolutionItemNode? node = Solution.FindProjectNode(pIVsHierarchy_RequestedProject);
            if (node is null || ppIVsProjectCfg_Active is not { Length: > 0 }) {
                return HResult.E_INVALIDARG;
            }
            IVsProjectCfg? cfg = GetProjectCfg(node, activeConfiguration);
            ppIVsProjectCfg_Active[0] = cfg!;
            return cfg is null ? HResult.E_FAIL : HResult.S_OK;
        }

        /// <summary>
        /// The canonical name ("Debug|AnyCPU") of the active configuration of a project.
        /// </summary>
        public int FindActiveProjectCfgName(ref Guid rguidProjectID, out string pbstrProjectCfgCanonicalName) {
            pbstrProjectCfgCanonicalName = string.Empty;
            SolutionItemNode? node = Solution.FindProjectNode(rguidProjectID);
            if (node is null) {
                return HResult.E_INVALIDARG;
            }
            if (GetProjectCfg(node, activeConfiguration) is IVsProjectCfg cfg && cfg.get_CanonicalName(out string canonicalName) >= 0) {
                pbstrProjectCfgCanonicalName = canonicalName;
            } else {
                (string name, string platform, _, _) = GetProjectContext(node, activeConfiguration);
                pbstrProjectCfgCanonicalName = name + "|" + platform;
            }
            return HResult.S_OK;
        }

        /// <summary>
        /// The projects a project depends on directly. Call it with <paramref name="celt"/> 0 to get the count.
        /// </summary>
        public int GetProjectDependencies(IVsHierarchy pHier, uint celt, IVsHierarchy[] rgpHier, uint[] pcActual) {
            SolutionItemNode? node = Solution.FindProjectNode(pHier);
            if (node is null) {
                return HResult.E_INVALIDARG;
            }
            IVsHierarchy[] dependencies = DirectDependencies(node).Select(x => x.NestedHierarchy).OfType<IVsHierarchy>().ToArray();
            int count = celt == 0 || rgpHier is null ? dependencies.Length : (int)Math.Min(celt, (uint)Math.Min(dependencies.Length, rgpHier.Length));
            for (int i = 0; i < count && rgpHier is not null && celt > 0; i++) {
                rgpHier[i] = dependencies[i];
            }
            if (pcActual is { Length: > 0 }) {
                pcActual[0] = (uint)count;
            }
            return HResult.S_OK;
        }

        /// <summary>
        /// Whether <paramref name="pHier"/> depends on <paramref name="pHierDependentOn"/>, directly or through other projects.
        /// </summary>
        public int QueryProjectDependency(IVsHierarchy pHier, IVsHierarchy pHierDependentOn, out int pfIsDependentOn) {
            pfIsDependentOn = 0;
            SolutionItemNode? node = Solution.FindProjectNode(pHier);
            SolutionItemNode? other = Solution.FindProjectNode(pHierDependentOn);
            if (node is null || other is null) {
                return HResult.E_INVALIDARG;
            }
            pfIsDependentOn = InBuildOrder(new[] { node }, true).Contains(other) && node != other ? 1 : 0;
            return HResult.S_OK;
        }

        /// <summary>
        /// Dependencies come from the solution file, so there is nothing to recompute.
        /// </summary>
        public int UpdateProjectDependencies(IVsHierarchy pHier) => HResult.S_OK;

        internal void AddDependency(SolutionItemNode project, SolutionItemNode dependency) {
            if (project.Model is SolutionProjectModel model && dependency.Model is SolutionProjectModel required && project != dependency) {
                model.AddDependency(required);
                Solution.IsDirty = true;
            }
        }

        internal void RemoveDependency(SolutionItemNode project, SolutionItemNode dependency) {
            if (project.Model is SolutionProjectModel model && dependency.Model is SolutionProjectModel required && model.RemoveDependency(required)) {
                Solution.IsDirty = true;
            }
        }

        internal IEnumerable<SolutionItemNode> GetDirectDependencies(SolutionItemNode project) => DirectDependencies(project);

        #endregion

        #region Advising solution update events

        // Every kind of sink shares one list, so each cookie is unique whichever Advise* method gave it, and
        // AdviseUpdateSolutionEventsEx can take a sink that implements several of the interfaces.

        internal IEnumerable<T> Sinks<T>() where T : class {
            lock (syncRoot) {
                return sinks.OfType<T>().ToArray();
            }
        }

        uint AddSink(object sink) {
            lock (syncRoot) {
                sinks.Add(sink);
                return (uint)sinks.Count;
            }
        }

        bool RemoveSink(uint cookie) {
            lock (syncRoot) {
                if (cookie == 0 || cookie > sinks.Count || sinks[(int)cookie - 1] is null) {
                    return false;
                }
                sinks[(int)cookie - 1] = null;
                return true;
            }
        }

        /// <summary>
        /// Adds a custom <see cref="IVsUpdateSolutionEvents"/>, which implements an interface that handles receiving notifications when the solution
        /// gets updated.  This gives you a cookie, which you can then pass to the corresponding unadvise method to remove the interface from this
        /// instance, preventing it from being notified of further solution update events.
        /// </summary>
        /// <param name="pIVsUpdateSolutionEvents">The custom events instance that will be added.</param>
        /// <param name="pdwCookie">Cookie for this specific instance.</param>
        /// <returns>S_OK if everything went smoothly, or E_INVALIDARG if <paramref name="pIVsUpdateSolutionEvents"/> is null.</returns>
        public int AdviseUpdateSolutionEvents([DisallowNull] IVsUpdateSolutionEvents pIVsUpdateSolutionEvents, out uint pdwCookie) {
            if (pIVsUpdateSolutionEvents is null) {
                pdwCookie = 0;
                return HResult.E_INVALIDARG;
            }
            pdwCookie = AddSink(pIVsUpdateSolutionEvents);
            return HResult.S_OK;
        }

        /// <summary>
        /// Removes a custom <see cref="IVsUpdateSolutionEvents"/>, using a cookie for an instance that was previously obtained for
        /// the corresponding advise method.
        /// </summary>
        /// <param name="dwCookie">The target cookie.</param>
        /// <returns>E_INVALIDARG if cookie out of range, otherwise S_OK.</returns>
        public int UnadviseUpdateSolutionEvents(uint dwCookie) => RemoveSink(dwCookie) ? HResult.S_OK : HResult.E_INVALIDARG;

        /// <summary>
        /// Adds a custom <see cref="IVsUpdateSolutionEvents4"/>, which implements an interface that handles receiving notifications when the solution
        /// gets updated.  This gives you a cookie, which you can then pass to the corresponding unadvise method to remove the interface from this
        /// instance, preventing it from being notified of further solution update events.
        /// </summary>
        /// <param name="pIVsUpdateSolutionEvents4">The custom events instance that will be added.</param>
        /// <param name="pdwCookie">Cookie for this specific instance.</param>
        public void AdviseUpdateSolutionEvents4(IVsUpdateSolutionEvents4 pIVsUpdateSolutionEvents4, out uint pdwCookie) {
            Requires.NotNull(pIVsUpdateSolutionEvents4, nameof(pIVsUpdateSolutionEvents4));
            pdwCookie = AddSink(pIVsUpdateSolutionEvents4);
        }

        /// <summary>
        /// Removes a custom <see cref="IVsUpdateSolutionEvents4"/>, using a cookie for an instance that was previously obtained for
        /// the corresponding advise method.
        /// </summary>
        /// <param name="dwCookie">The target cookie.</param>
        /// <exception cref="ArgumentException">The cookie is not advised.</exception>
        public void UnadviseUpdateSolutionEvents4(uint dwCookie) {
            if (!RemoveSink(dwCookie)) {
                throw new ArgumentException("Argument out of range", nameof(dwCookie));
            }
        }

        /// <summary>
        /// Adds a custom <see cref="IVsUpdateSolutionEventsAsync"/>, which implements an interface that handles receiving notifications when the solution
        /// gets updated.  This gives you a cookie, which you can then pass to the corresponding unadvise method to remove the interface from this
        /// instance, preventing it from being notified of further solution update events.
        /// </summary>
        /// <param name="pIVsUpdateSolutionEventsAsync">The custom events instance that will be added.</param>
        /// <param name="pdwCookie">Cookie for this specific instance.</param>
        public void AdviseUpdateSolutionEventsAsync(IVsUpdateSolutionEventsAsync pIVsUpdateSolutionEventsAsync, out uint pdwCookie) {
            Requires.NotNull(pIVsUpdateSolutionEventsAsync, nameof(pIVsUpdateSolutionEventsAsync));
            pdwCookie = AddSink(pIVsUpdateSolutionEventsAsync);
        }

        /// <summary>
        /// Removes a custom <see cref="IVsUpdateSolutionEventsAsync"/>, using a cookie for an instance that was previously obtained for
        /// the corresponding advise method.
        /// </summary>
        /// <param name="dwCookie">The target cookie.</param>
        /// <exception cref="ArgumentException">The cookie is not advised.</exception>
        public void UnadviseUpdateSolutionEventsAsync(uint dwCookie) {
            if (!RemoveSink(dwCookie)) {
                throw new ArgumentException("Argument out of range", nameof(dwCookie));
            }
        }

        /// <summary>
        /// Adds a custom <see cref="IVsUpdateSolutionEvents3"/>, which implements an interface that handles receiving notifications when the solution
        /// gets updated.  This gives you a cookie, which you can then pass to the corresponding unadvise method to remove the interface from this
        /// instance, preventing it from being notified of further solution update events.
        /// </summary>
        /// <param name="pIVsUpdateSolutionEvents3">The custom events instance that will be added.</param>
        /// <param name="pdwCookie">Cookie for this specific instance.</param>
        /// <returns>S_OK if everything went smoothly, or E_INVALIDARG if <paramref name="pIVsUpdateSolutionEvents3"/> is null.</returns>
        public int AdviseUpdateSolutionEvents3([DisallowNull] IVsUpdateSolutionEvents3 pIVsUpdateSolutionEvents3, out uint pdwCookie) {
            if (pIVsUpdateSolutionEvents3 is null) {
                pdwCookie = 0;
                return HResult.E_INVALIDARG;
            }
            pdwCookie = AddSink(pIVsUpdateSolutionEvents3);
            return HResult.S_OK;
        }

        /// <summary>
        /// Removes a custom <see cref="IVsUpdateSolutionEvents3"/>, using a cookie for an instance that was previously obtained for
        /// the corresponding advise method.
        /// </summary>
        /// <param name="dwCookie">The target cookie.</param>
        /// <returns>E_INVALIDARG if cookie out of range, otherwise S_OK.</returns>
        public int UnadviseUpdateSolutionEvents3(uint dwCookie) => RemoveSink(dwCookie) ? HResult.S_OK : HResult.E_INVALIDARG;

        /// <summary>
        /// Adds a sink that implements any of the IVsUpdateSolutionEvents interfaces; it gets every event of
        /// each one it implements. <paramref name="guidActivityId"/> is not used.
        /// </summary>
        /// <param name="guidActivityId">The activity ID.</param>
        /// <param name="pSink">The sink.</param>
        /// <param name="pdwCookie">The cookie, for <see cref="UnadviseUpdateSolutionEvents(uint)"/>.</param>
        /// <exception cref="ArgumentException">The sink implements none of the interfaces.</exception>
        public void AdviseUpdateSolutionEventsEx(ref Guid guidActivityId, object pSink, out uint pdwCookie) {
            if (pSink is not (IVsUpdateSolutionEvents or IVsUpdateSolutionEvents3 or IVsUpdateSolutionEvents4 or IVsUpdateSolutionEventsAsync)) {
                throw new ArgumentException("The sink implements no IVsUpdateSolutionEvents interface", nameof(pSink));
            }
            pdwCookie = AddSink(pSink);
        }

        #endregion

        #region DTE properties

        /// <summary>
        /// Gets the hierarchy of the startup project: the hierarchy nested at <see cref="StartupProject"/>
        /// (a project node in the solution hierarchy).
        /// </summary>
        /// <param name="ppHierarchy">The hierarchy of the startup project, or null if there is none.</param>
        /// <returns>S_OK, or S_FALSE when there is no startup project.</returns>
        public int get_StartupProject(out IVsHierarchy ppHierarchy) {
            VSHierarchyNode? node = startupProject;
            IVsHierarchy? hierarchy = node is not null && node.IsAttached ? node.NestedHierarchy ?? node.Hierarchy : null;
            ppHierarchy = hierarchy!;
            return hierarchy is null ? HResult.S_FALSE : HResult.S_OK;
        }

        /// <summary>
        /// Sets the startup project from its hierarchy.
        /// </summary>
        /// <param name="pHierarchy">The hierarchy of the new startup project, or null to clear it.</param>
        /// <returns>S_OK, or E_INVALIDARG if the hierarchy is not a project of the solution.</returns>
        public int set_StartupProject(IVsHierarchy pHierarchy) {
            if (pHierarchy is null) {
                StartupProject = null;
                return HResult.S_OK;
            }
            SolutionItemNode? node = Solution.FindProjectNode(pHierarchy);
            if (node is null) {
                return HResult.E_INVALIDARG;
            }
            StartupProject = node;
            return HResult.S_OK;
        }

        /// <summary>
        /// The DTE of this instance. It just returns the DTE of the parent solution.
        /// </summary>
        public DTE DTE => parent.DTE;

        /// <summary>
        /// The parent instance. This exact SolutionBuild instance belongs to the parent.
        /// </summary>
        public EnvDTE.Solution Parent => parent;

        /// <summary>
        /// The current solution configuration. It is implemented as <see cref="SolutionConfigurationDTE"/>.
        /// </summary>
        public EnvDTE.SolutionConfiguration ActiveConfiguration => activeConfiguration;

        /// <summary>
        /// All solution configurations. Used by the Configuration Manager. These specify build rules
        /// for each individual project.
        /// </summary>
        public EnvDTE.SolutionConfigurations SolutionConfigurations => configurations;

        /// <summary>
        /// Places a 1 into <paramref name="pfIsDebug"/> if the current solution configuration is Debug, otherwise 0.
        /// </summary>
        /// <param name="pfIsDebug">
        /// <list type="bullet">
        ///   <item>1 - Debug sln configuration</item>
        ///   <item>0 - Release sln configuration (or possibly some other configuration)</item>
        /// </list>
        /// </param>
        /// <returns>Always S_OK</returns>
        public int get_IsDebug(out int pfIsDebug) {
            pfIsDebug = IsDebug ? 1 : 0;
            return HResult.S_OK;
        }

        public int put_IsDebug(int fIsDebug) {
            IsDebug = fIsDebug != 0;
            return HResult.S_OK;
        }

        /// <summary>
        /// The code page of build output. UTF-8 (65001) by default.
        /// </summary>
        public int get_CodePage(out uint puiCodePage) {
            puiCodePage = codePage;
            return HResult.S_OK;
        }

        public int put_CodePage(uint uiCodePage) {
            codePage = uiCodePage;
            return HResult.S_OK;
        }

        #endregion

        #region Build/Publish state

        /// <summary>
        /// Gets or sets the number of projects that failed to build during the last time a build was attempted.
        /// </summary>
        [Bindable(true)]
        public int LastBuildInfo {
            get => numProjsFailedToBuild;
            set {
                if (value != numProjsFailedToBuild) {
                    RaisePropertyChanging(nameof(LastBuildInfo));
                    numProjsFailedToBuild = value;
                    RaisePropertyChanged(nameof(LastBuildInfo));
                }
            }
        }

        /// <summary>
        /// Gets or sets the number of projects that failed to publish during the last time a publish was attempted.
        /// </summary>
        [Bindable(true)]
        public int LastPublishInfo {
            get => numProjsFailedToPublish;
            set {
                if (value != numProjsFailedToPublish) {
                    RaisePropertyChanging(nameof(LastPublishInfo));
                    numProjsFailedToPublish = value;
                    RaisePropertyChanged(nameof(LastPublishInfo));
                }
            }
        }

        /// <summary>
        /// When this project is being built, identifies the current state of the build operation.
        /// </summary>
        [Bindable(true)]
        public vsBuildState BuildState {
            get => buildState;
            set {
                if (buildState != value) {
                    RaisePropertyChanging(nameof(BuildState));
                    buildState = value;
                    RaisePropertyChanged(nameof(BuildState));
                }
            }
        }

        /// <summary>
        /// When this project is being published, identifies the current state of the publish operation.
        /// </summary>
        [Bindable(true)]
        public vsPublishState PublishState {
            get => publishState;
            set {
                if (publishState != value) {
                    RaisePropertyChanging(nameof(PublishState));
                    publishState = value;
                    RaisePropertyChanged(nameof(PublishState));
                }
            }
        }

        /// <summary>
        /// Gets the current build ID when there's a build happening right now.  0 when the solution isn't being built.
        /// </summary>
        public int BuildId { get; set; }

        /// <summary>
        /// Whether a <see cref="BuildIdHost"/> is in use by an existing build process.
        /// </summary>
        public bool BuildIDHostInUse => buildIDHostInUse;

        /// <summary>
        /// Reserves a <see cref="BuildId"/> for the time this build ID host is alive.
        /// </summary>
        /// <param name="buildID">Custom build ID</param>
        /// <returns>
        /// A Build ID host.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// Happens when a Build ID host is already in use. There may only be one per solution build.
        /// </exception>
        /// <remarks>
        /// Example of the Build ID Host pattern:
        /// <code>
        /// SolutionBuild solutionBuild = new(...);
        /// Console.WriteLine(solutionBuild.BuildId);       // Gives 0
        /// using (SolutionBuild.BuildIdHost host = solutionBuild.ReserveBuildID(20)) {
        ///     Console.WriteLine(solutionBuild.BuildId);       // Gives 20
        ///     /* Do work */
        /// }
        /// Console.WriteLine(solutionBuild.BuildId);       // Gives 0
        /// </code>
        /// This API is <b>not</b> part of the Visual Studio SDK.
        /// </remarks>
        public BuildIdHost ReserveBuildID(int buildID) {
            lock (syncRoot) {
                if (buildIDHostInUse)
                    throw new InvalidOperationException("A Build ID Host is already in use.  There may be a build process right now.");
                buildIDHostInUse = true;
                this.BuildId = buildID;
                return new BuildIdHost(this, buildID);
            }
        }

        void ReleaseBuildID() {
            lock (syncRoot) {
                BuildId = 0;
                buildIDHostInUse = false;
            }
        }

        #endregion

        #region Other stuff

        /// <summary>
        /// Checks if all projects are up to date.
        /// </summary>
        /// <param name="dwOptions">The options, they are ignored.</param>
        /// <returns>S_FALSE when at least one project isn't up to date.  Otherwise S_OK.</returns>
        public int AreProjectsUpToDate(uint dwOptions) {
            bool allUpToDate = Solution.ProjectNodes.All(x => x.ExternalObject is not IProjectEx project || project.IsUpToDate);
            return allUpToDate ? HResult.S_OK : HResult.S_FALSE;
        }

        /// <summary>
        /// Calculates the total number of **distinct** dependencies. Includes project and package references.
        /// </summary>
        /// <returns>The number of all unique dependencies.</returns>
        public int CalculateProjectDependencies() {
            Solution parent = (Solution)this.parent;
            VSHierarchy hierarchy = parent.VSHierarchy;
            HashSet<string> knownDeps = new();
            IterateNodes(hierarchy.Items);
            return knownDeps.Count;

            void IterateNodes(IEnumerable<VSHierarchyNode> nodes) {
                foreach (VSHierarchyNode node in nodes) {
                    if (node.ExternalObject is Project proj) {
                        References references = proj.References;
                        PackageReferences packageReferences = proj.PackageReferences;

                        if (references is not null) {
                            EnumerableFactory<Reference> refs = new(references.GetEnumerator);
                            foreach (Reference @ref in refs) {
                                knownDeps.Add(@ref.Name);
                            }
                        }

                        if (packageReferences is not null) {
                            int referenceCount = packageReferences.InstalledPackages.Length;
                            int discoveredPackages = 0;
                            foreach (object unknownReference in packageReferences.InstalledPackages) {
                                // VSLangProj150 (introduced in Visual Studio 2017) contains both
                                // a PackageReferences interface and a Reference6 interface,
                                // so it is likely that Reference6 is what each package truly is.
                                if (unknownReference is Reference6 r6) {
                                    discoveredPackages++;
                                    knownDeps.Add(r6.Name);
                                }
                            }

                            if (discoveredPackages == 0 && discoveredPackages < referenceCount) {
                                System.Diagnostics.Debug.WriteLine(
                                    "⚠️ Couldn't discover any package reference.  It seems that such an interface (VSLangProj150.PackageReferences) wasn't documented well."
                                    + " Found 0 out of " + referenceCount + " references.");
                            }
                        }
                    }

                    IterateNodes(node.Children);
                }
            }
        }

        #endregion

        public struct BuildIdHost : IDisposable {
            readonly SolutionBuild host;
            readonly int buildID;
            bool disposed;

            internal BuildIdHost(SolutionBuild host, int buildID) {
                this.host = host;
                this.buildID = buildID;
                disposed = false;
            }

            public readonly int CustomBuildID => buildID;

            public void Dispose() {
                if (disposed)
                    return;
                host.ReleaseBuildID();
                disposed = true;
            }
        }
    }
}
