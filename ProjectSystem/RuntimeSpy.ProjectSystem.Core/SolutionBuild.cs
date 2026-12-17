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
using RuntimeSpy.ProjectSystem.Core.Utils;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using VSLangProj;
using VSLangProj150;

namespace RuntimeSpy.ProjectSystem.Core {
    public class SolutionBuild : NotifyPropertyChanges,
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
        SolutionConfigurationDTE activeConfiguration = null!;
        VSHierarchyNode? startupProject;
        vsPublishState publishState;
        vsBuildState buildState;
        int numProjsFailedToBuild;
        int numProjsFailedToPublish;
        bool buildIDHostInUse;
        readonly List<IVsUpdateSolutionEvents?> updateSolutionEvents = new();
        readonly List<IVsUpdateSolutionEvents3?> updateSolutionEvents3 = new();
        readonly List<IVsUpdateSolutionEvents4?> updateSolutionEvents4 = new();
        readonly List<IVsUpdateSolutionEventsAsync?> updateSolutionEventsAsync = new();

        public SolutionBuild(EnvDTE.Solution parent) {
            this.parent = parent;
            configurations = new(this);
            InitializeConfigurations();
        }

        /// <summary>
        /// Adds two solution configurations:
        /// <list type="bullet">
        ///   <item>Debug|Any CPU</item>
        ///   <item>Release|Any CPU</item>
        /// </list>
        /// Then sets Debug|Any CPU as the active configuration.
        /// </summary>
        void InitializeConfigurations() {
            SolutionConfigurationDTE defaultConfig = new(configurations, "Debug", "Any CPU");
            configurations.Add(defaultConfig);
            configurations.Add(new SolutionConfigurationDTE(configurations, "Release", "Any CPU"));
            activeConfiguration = defaultConfig;

            // When EnvDTE.SolutionContext.Activate() is called, we want the active configuration
            // to change too. We can do this using the event provided in SolutionConfigurations.
            configurations.ActiveConfigurationChanged += (sender, e) => {
                activeConfiguration = e.CurrentActiveConfiguration;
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
        /// The current startup project. Pressing F5 or Ctrl+F5 runs this project.
        /// </summary>
        public VSHierarchyNode? StartupProject {
            get {
                return startupProject;
            }
            set {
                if (value is not null) {
                    if (value.ExternalObject is null)
                        throw new InvalidOperationException("Unable to set startup project.  It cannot be identified.");
                    if (value.ExternalObject is not EnvDTE.Project prj)
                        throw new InvalidOperationException("Unable to set startup project.  It's must implement EnvDTE.Project.");
                    if (prj is not Project)
                        throw new InvalidOperationException("Unable to set startup project.  It must inherit from the Project class.");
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
        /// </summary>
        public object StartupProjects {
            get => new[] { StartupProject };
            set {
                if (value is not Array array)
                    throw new InvalidOperationException("Value must be an array");
                if (array.Length == 0)
                    throw new InvalidOperationException("Array is empty");
                if (array.Length > 1)
                    throw new InvalidOperationException("Too many startup projects. Only one is supported.");
                if (array.GetValue(0) is not VSHierarchyNode node)
                    throw new InvalidOperationException("Startup project must be a VSHierarchyNode.");
                StartupProject = node;
            }
        }

        public void Build(bool WaitForBuildToFinish = false) => throw new NotImplementedException();
        public void Debug() => throw new NotImplementedException();
        public void Deploy(bool WaitForDeployToFinish = false) => throw new NotImplementedException();
        public void Clean(bool WaitForCleanToFinish = false) => throw new NotImplementedException();
        public void Run() => throw new NotImplementedException();
        public void BuildProject(string SolutionConfiguration, string ProjectUniqueName, bool WaitForBuildToFinish = false) => throw new NotImplementedException();

        public EnvDTE.BuildDependencies BuildDependencies => throw new NotImplementedException();

        public void Publish(bool WaitForPublishToFinish = false) => throw new NotImplementedException();
        public void PublishProject(string SolutionConfiguration, string ProjectUniqueName, bool WaitForPublishToFinish = false) => throw new NotImplementedException();
        public void DeployProject(string SolutionConfiguration, string ProjectUniqueName, bool WaitForDeployToFinish = false) => throw new NotImplementedException();
        public int DebugLaunch(uint grfLaunch) => throw new NotImplementedException();
        public int StartSimpleUpdateSolutionConfiguration(uint dwFlags, uint dwDefQueryResults, int fSuppressUI) => throw new NotImplementedException();
        public int UpdateSolutionConfigurationIsActive(out int pfIsActive) => throw new NotImplementedException();
        public int QueryDebugLaunch(uint grfLaunch, out int pfCanLaunch) => throw new NotImplementedException();
        public int QueryBuildManagerBusy(out int pfBuildManagerBusy) => throw new NotImplementedException();
        public int FindActiveProjectCfg(nint pvReserved1, nint pvReserved2, IVsHierarchy pIVsHierarchy_RequestedProject, IVsProjectCfg[] ppIVsProjectCfg_Active) => throw new NotImplementedException();
        public int StartSimpleUpdateProjectConfiguration(IVsHierarchy pIVsHierarchyToBuild, IVsHierarchy pIVsHierarchyDependent, string pszDependentConfigurationCanonicalName, uint dwFlags, uint dwDefQueryResults, int fSuppressUI) => throw new NotImplementedException();
        public int GetProjectDependencies(IVsHierarchy pHier, uint celt, IVsHierarchy[] rgpHier, uint[] pcActual) => throw new NotImplementedException();
        public int StartUpdateProjectConfigurations(uint cProjs, IVsHierarchy[] rgpHierProjs, uint dwFlags, int fSuppressUI) => throw new NotImplementedException();
        public int QueryProjectDependency(IVsHierarchy pHier, IVsHierarchy pHierDependentOn, out int pfIsDependentOn) => throw new NotImplementedException();
        public int SaveDocumentsBeforeBuild(IVsHierarchy pHier, uint itemid, uint docCookie) => throw new NotImplementedException();
        public int StartUpdateSpecificProjectConfigurations(uint cProjs, IVsHierarchy[] rgpHier, IVsCfg[] rgpcfg, uint[] rgdwCleanFlags, uint[] rgdwBuildFlags, uint[] rgdwDeployFlags, uint dwFlags, int fSuppressUI) => throw new NotImplementedException();
        public int HasHierarchyChangedSinceLastDTEE() => throw new NotImplementedException();
        public int QueryBuildManagerBusyEx(out uint pdwBuildManagerOperation) => throw new NotImplementedException();
        public int UpdateProjectDependencies(IVsHierarchy pHier) => throw new NotImplementedException();
        public int FindActiveProjectCfgName(ref Guid rguidProjectID, out string pbstrProjectCfgCanonicalName) => throw new NotImplementedException();

        #region Unsupported

        public void AdviseUpdateSolutionEventsEx(ref Guid guidActivityId, object pSink, out uint pdwCookie) => throw new NotImplementedException();

        /// <summary>
        /// This isn't supported.  There cannot be a background solution configuration process, single the Blazor WebAssembly environment is single-threaded.
        /// </summary>
        /// <param name="pfCanCancel">A 0 is moved here.</param>
        /// <returns>S_OK</returns>
        public virtual int CanCancelUpdateSolutionConfiguration(out int pfCanCancel) {
            pfCanCancel = 0;
            return HResult.S_OK;
        }

        /// <summary>
        /// This isn't supported.  There cannot be a background solution configuration process, single the Blazor WebAssembly environment is single-threaded.
        /// </summary>
        /// <returns>S_OK</returns>
        public int CancelUpdateSolutionConfiguration() => HResult.S_OK;

        #endregion

        #region Advising solution events

        /// <summary>
        /// Adds a custom <see cref="IVsUpdateSolutionEvents"/>, which implements an interface that handles receiving notifications when the solution
        /// gets updated.  This gives you a cookie, which you can then pass to the corresponding unadvise method to remove the interface from this
        /// instance, preventing it from being notified of further solution update events.
        /// </summary>
        /// <param name="pIVsUpdateSolutionEvents">The custom events instance that will be added.</param>
        /// <param name="pdwCookie">Cookie for this specific instance.</param>
        /// <returns>S_OK if everything went smoothly, or E_INVALIDARG if <paramref name="pIVsUpdateSolutionEvents"/> is null.</returns>
        public int AdviseUpdateSolutionEvents([DisallowNull] IVsUpdateSolutionEvents pIVsUpdateSolutionEvents, out uint pdwCookie) {
            lock (syncRoot) {
                if (pIVsUpdateSolutionEvents is null) {
                    pdwCookie = uint.MaxValue;
                    return HResult.E_INVALIDARG;
                }

                updateSolutionEvents.Add(pIVsUpdateSolutionEvents);
                pdwCookie = (uint)updateSolutionEvents.Count - 1;
                return HResult.S_OK;
            }
        }
        
        /// <summary>
        /// Removes a custom <see cref="IVsUpdateSolutionEvents"/>, using a cookie for an instance that was previously obtained for
        /// the corresponding advise method.
        /// </summary>
        /// <param name="dwCookie">The target cookie.</param>
        /// <returns>E_INVALIDARG if cookie out of range, otherwise S_OK.</returns>
        public int UnadviseUpdateSolutionEvents(uint dwCookie) {
            lock (syncRoot) {
                if (dwCookie >= updateSolutionEvents.Count)
                    return HResult.E_INVALIDARG;
                updateSolutionEvents[(int)dwCookie] = null;
                return HResult.S_OK;
            }
        }

        /// <summary>
        /// Adds a custom <see cref="IVsUpdateSolutionEvents4"/>, which implements an interface that handles receiving notifications when the solution
        /// gets updated.  This gives you a cookie, which you can then pass to the corresponding unadvise method to remove the interface from this
        /// instance, preventing it from being notified of further solution update events.
        /// </summary>
        /// <param name="pIVsUpdateSolutionEvents4">The custom events instance that will be added.</param>
        /// <param name="pdwCookie">Cookie for this specific instance.</param>
        public void AdviseUpdateSolutionEvents4(IVsUpdateSolutionEvents4 pIVsUpdateSolutionEvents4, out uint pdwCookie) {
            lock (syncRoot) {
                Requires.NotNull(pIVsUpdateSolutionEvents4, nameof(pIVsUpdateSolutionEvents4));
                updateSolutionEvents4.Add(pIVsUpdateSolutionEvents4);
                pdwCookie = (uint)updateSolutionEvents4.Count - 1;
            }
        }

        /// <summary>
        /// Removes a custom <see cref="IVsUpdateSolutionEvents4"/>, using a cookie for an instance that was previously obtained for
        /// the corresponding advise method.
        /// </summary>
        /// <param name="dwCookie">The target cookie.</param>
        public void UnadviseUpdateSolutionEvents4(uint dwCookie) {
            lock (syncRoot) {
                if (dwCookie >= updateSolutionEvents.Count) {
                    throw new ArgumentException("Argument out of range");
                }

                updateSolutionEvents4[(int)dwCookie] = null;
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
            lock (syncRoot) {
                Requires.NotNull(pIVsUpdateSolutionEventsAsync, nameof(pIVsUpdateSolutionEventsAsync));
                updateSolutionEventsAsync.Add(pIVsUpdateSolutionEventsAsync);
                pdwCookie = (uint)updateSolutionEventsAsync.Count - 1;
            }
        }

        /// <summary>
        /// Removes a custom <see cref="IVsUpdateSolutionEventsAsync"/>, using a cookie for an instance that was previously obtained for
        /// the corresponding advise method.
        /// </summary>
        /// <param name="dwCookie">The target cookie.</param>
        public void UnadviseUpdateSolutionEventsAsync(uint dwCookie) {
            lock (syncRoot) {
                if (dwCookie >= updateSolutionEvents.Count) {
                    throw new ArgumentException("Argument out of range");
                }

                updateSolutionEventsAsync[(int)dwCookie] = null;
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
            lock (syncRoot) {
                if (pIVsUpdateSolutionEvents3 is null) {
                    pdwCookie = uint.MaxValue;
                    return HResult.E_INVALIDARG;
                }

                updateSolutionEvents3.Add(pIVsUpdateSolutionEvents3);
                pdwCookie = (uint)updateSolutionEvents3.Count - 1;
                return HResult.S_OK;
            }
        }

        /// <summary>
        /// Removes a custom <see cref="IVsUpdateSolutionEvents3"/>, using a cookie for an instance that was previously obtained for
        /// the corresponding advise method.
        /// </summary>
        /// <param name="dwCookie">The target cookie.</param>
        /// <returns>E_INVALIDARG if cookie out of range, otherwise S_OK.</returns>
        public int UnadviseUpdateSolutionEvents3(uint dwCookie) {
            lock (syncRoot) {
                if (dwCookie >= updateSolutionEvents.Count)
                    return HResult.E_INVALIDARG;
                updateSolutionEvents3[(int)dwCookie] = null;
                return HResult.S_OK;
            }
        }

        #endregion

        #region DTE properties

        /// <summary>
        /// Gets the hierarchy of the startup project: the hierarchy nested at <see cref="StartupProject"/>
        /// (a project node in the solution hierarchy), or else the hierarchy that node belongs to (the root of
        /// a project hierarchy).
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
        /// Sets the startup project from its hierarchy. Only <see cref="VSHierarchy"/> instances are accepted;
        /// the root item stands for the project and must have a <see cref="Project"/> as its VSHPROPID_ExtObject.
        /// </summary>
        /// <param name="pHierarchy">The hierarchy of the new startup project, or null to clear it.</param>
        /// <returns>S_OK, or E_INVALIDARG if the hierarchy cannot be used as a startup project.</returns>
        public int set_StartupProject(IVsHierarchy pHierarchy) {
            if (pHierarchy is null) {
                StartupProject = null;
                return HResult.S_OK;
            }
            if (pHierarchy is not VSHierarchy hierarchy) {
                return HResult.E_INVALIDARG;
            }
            try {
                StartupProject = hierarchy.Root;
            } catch (InvalidOperationException) {
                return HResult.E_INVALIDARG;
            }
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

        public int get_CodePage(out uint puiCodePage) => throw new NotImplementedException();
        public int put_CodePage(uint uiCodePage) => throw new NotImplementedException();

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

        #endregion

        #region Other stuff

        /// <summary>
        /// Checks if all projects are up to date.
        /// </summary>
        /// <param name="dwOptions">The options, they are ignored.</param>
        /// <returns>S_FALSE when at least one project isn't up to date.  Otherwise S_OK.</returns>
        public int AreProjectsUpToDate(uint dwOptions) {
            return HaveAny(((Solution)parent).VSHierarchy.Root) ? HResult.S_OK : HResult.S_FALSE;

            static bool HaveAny(VSHierarchyNode node) {
                if (node is IProjectEx pEx && !pEx.IsUpToDate)
                    return false;

                foreach (VSHierarchyNode child in node.Children)
                    if (!HaveAny(child))
                        return false;

                return true;
            }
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
                host.BuildId = 0;
                disposed = true;
            }
        }
    }
}
