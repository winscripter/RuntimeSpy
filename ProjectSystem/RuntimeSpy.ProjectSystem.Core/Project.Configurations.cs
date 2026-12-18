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
using Microsoft.VisualStudio.Shell.Interop;
using RuntimeSpy.ProjectSystem.Core.Utils;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// What a build does.
    /// </summary>
    public enum ProjectBuildKind {
        /// <summary>
        /// Build what is out of date.
        /// </summary>
        Build,

        /// <summary>
        /// Build everything again.
        /// </summary>
        Rebuild,

        /// <summary>
        /// Delete the outputs.
        /// </summary>
        Clean
    }

    /// <summary>
    /// A request to build a project configuration, as given to <see cref="Project.BuildAsync"/>.
    /// </summary>
    public sealed class ProjectBuildRequest {
        public ProjectBuildRequest(string configuration, string platform, ProjectBuildKind kind, IVsOutputWindowPane? outputPane) {
            Configuration = configuration;
            Platform = platform;
            Kind = kind;
            OutputPane = outputPane;
        }

        /// <summary>
        /// The configuration name, such as Debug.
        /// </summary>
        public string Configuration { get; }

        /// <summary>
        /// The platform name, such as AnyCPU.
        /// </summary>
        public string Platform { get; }

        public ProjectBuildKind Kind { get; }

        /// <summary>
        /// The output window pane to write build output to, or null.
        /// </summary>
        public IVsOutputWindowPane? OutputPane { get; }
    }

    // Configurations (Debug|AnyCPU...), building and launching.
    //
    // The project is its own configuration provider (IVsGetCfgProvider), which is how the solution build
    // manager finds what to build. The configuration objects turn the IVs* build protocol (advise a callback,
    // StartBuild, BuildBegin/BuildEnd) into one call to BuildAsync.
    partial class Project : IVsGetCfgProvider {
        ProjectConfigurationProvider? configurationProvider;
        ProjectConfigurationManager? configurationManager;

        #region Hooks for building and launching

        /// <summary>
        /// Whether the project can be built. False by default: the solution build then skips the project.
        /// </summary>
        protected virtual bool CanBuild => false;

        /// <summary>
        /// Builds, rebuilds or cleans a configuration. Called only when <see cref="CanBuild"/> is true. The
        /// task may complete at once or later (a build running in the virtual machine); nothing waits for it.
        /// </summary>
        /// <param name="request">What to build.</param>
        /// <param name="cancellationToken">Signalled when the user stops the build.</param>
        /// <returns>True if the build succeeded.</returns>
        protected virtual Task<bool> BuildAsync(ProjectBuildRequest request, CancellationToken cancellationToken) => Task.FromResult(true);

        /// <summary>
        /// Whether a configuration can be started (Debug or Ctrl+F5). False by default.
        /// </summary>
        /// <param name="configuration">The configuration name.</param>
        /// <param name="platform">The platform name.</param>
        /// <returns>True if <see cref="Launch"/> can start it.</returns>
        protected virtual bool CanLaunch(string configuration, string platform) => false;

        /// <summary>
        /// Starts a configuration.
        /// </summary>
        /// <param name="configuration">The configuration name.</param>
        /// <param name="platform">The platform name.</param>
        /// <param name="launchFlags">__VSDBGLAUNCHFLAGS; DBGLAUNCH_NoDebug starts it without the debugger.</param>
        /// <returns>An HRESULT. E_NOTIMPL by default.</returns>
        protected virtual int Launch(string configuration, string platform, uint launchFlags) => HResult.E_NOTIMPL;

        internal bool CanBuildInternal => CanBuild;
        internal Task<bool> BuildInternalAsync(ProjectBuildRequest request, CancellationToken cancellationToken) => BuildAsync(request, cancellationToken);
        internal bool CanLaunchInternal(string configuration, string platform) => CanLaunch(configuration, platform);
        internal int LaunchInternal(string configuration, string platform, uint launchFlags) => Launch(configuration, platform, launchFlags);

        #endregion

        internal ProjectConfigurationProvider ConfigurationProvider => configurationProvider ??= new ProjectConfigurationProvider(this);

        public int GetCfgProvider(out IVsCfgProvider ppCfgProvider) {
            ppCfgProvider = ConfigurationProvider;
            return HResult.S_OK;
        }

        /// <summary>
        /// The configurations of the project, as EnvDTE sees them.
        /// </summary>
        public ConfigurationManager ConfigurationManager => configurationManager ??= new ProjectConfigurationManager(this);
    }

    /// <summary>
    /// The configurations of a project: every configuration name with every platform name of its model.
    /// </summary>
    sealed class ProjectConfigurationProvider : IVsCfgProvider2, IVsProjectCfgProvider {
        readonly Project project;
        readonly Dictionary<string, ProjectConfiguration> configurations = new(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<uint, IVsCfgProviderEvents> sinks = new();
        uint nextCookie = 1;

        public ProjectConfigurationProvider(Project project) => this.project = project;

        public Project Project => project;

        ProjectModel Model => project.Model;

        static string Key(string name, string platform) => name + "|" + platform.Replace(" ", string.Empty);

        /// <summary>
        /// Every configuration, configuration names first.
        /// </summary>
        public IEnumerable<ProjectConfiguration> All {
            get {
                foreach (string name in Model.EffectiveConfigurations) {
                    foreach (string platform in Model.EffectivePlatforms) {
                        yield return Get(name, platform);
                    }
                }
            }
        }

        ProjectConfiguration Get(string name, string platform) {
            string key = Key(name, platform);
            if (!configurations.TryGetValue(key, out ProjectConfiguration? configuration)) {
                configuration = new ProjectConfiguration(this, name, platform);
                configurations.Add(key, configuration);
            }
            return configuration;
        }

        /// <summary>
        /// The configuration with this name and platform ("Any CPU" and "AnyCPU" are the same), or null.
        /// </summary>
        public ProjectConfiguration? Find(string name, string platform) {
            string wanted = Key(name, platform);
            return All.FirstOrDefault(x => string.Equals(Key(x.Name, x.Platform), wanted, StringComparison.OrdinalIgnoreCase));
        }

        public int GetCfgs(uint celt, IVsCfg[] rgpcfg, uint[] pcActual, uint[] prgfFlags) {
            ProjectConfiguration[] all = All.ToArray();
            for (int i = 0; i < celt && rgpcfg is not null && i < rgpcfg.Length && i < all.Length; i++) {
                rgpcfg[i] = all[i];
            }
            if (pcActual is { Length: > 0 }) {
                pcActual[0] = celt == 0 ? (uint)all.Length : (uint)Math.Min(celt, all.Length);
            }
            if (prgfFlags is { Length: > 0 }) {
                prgfFlags[0] = 0;
            }
            return HResult.S_OK;
        }

        public int GetCfgNames(uint celt, string[] rgbstr, uint[] pcActual) => Fill(Model.EffectiveConfigurations, celt, rgbstr, pcActual);
        public int GetPlatformNames(uint celt, string[] rgbstr, uint[] pcActual) => Fill(Model.EffectivePlatforms, celt, rgbstr, pcActual);
        public int GetSupportedPlatformNames(uint celt, string[] rgbstr, uint[] pcActual) => Fill(SupportedPlatforms, celt, rgbstr, pcActual);

        public static IReadOnlyList<string> SupportedPlatforms { get; } = new[] { "AnyCPU", "x86", "x64", "ARM64" };

        static int Fill(IReadOnlyList<string> names, uint celt, string[] rgbstr, uint[] pcActual) {
            for (int i = 0; i < celt && rgbstr is not null && i < rgbstr.Length && i < names.Count; i++) {
                rgbstr[i] = names[i];
            }
            if (pcActual is { Length: > 0 }) {
                pcActual[0] = celt == 0 ? (uint)names.Count : (uint)Math.Min(celt, names.Count);
            }
            return HResult.S_OK;
        }

        public int GetCfgOfName(string pszCfgName, string pszPlatformName, out IVsCfg ppCfg) {
            ppCfg = Find(pszCfgName, pszPlatformName)!;
            return ppCfg is null ? HResult.E_INVALIDARG : HResult.S_OK;
        }

        /// <summary>
        /// Opens a configuration by its canonical name, such as Debug|AnyCPU.
        /// </summary>
        public int OpenProjectCfg(string szProjectCfgCanonicalName, out IVsProjectCfg ppIVsProjectCfg) {
            ppIVsProjectCfg = null!;
            if (!SolutionConfiguration.TryParse(szProjectCfgCanonicalName, out SolutionConfiguration? parsed)) {
                return HResult.E_INVALIDARG;
            }
            ppIVsProjectCfg = Find(parsed.BuildConfiguration, parsed.PlatformTarget)!;
            return ppIVsProjectCfg is null ? HResult.E_INVALIDARG : HResult.S_OK;
        }

        public int get_UsesIndependentConfigurations(out int pfUsesIndependentConfigurations) {
            pfUsesIndependentConfigurations = 1;
            return HResult.S_OK;
        }

        #region Changing configurations

        /// <summary>
        /// Writes the effective lists into the model, so a change to an empty (default) list keeps the defaults.
        /// </summary>
        void Materialize() {
            if (Model.Configurations.Count == 0) {
                Model.Configurations.AddRange(Model.EffectiveConfigurations);
            }
            if (Model.Platforms.Count == 0) {
                Model.Platforms.AddRange(Model.EffectivePlatforms);
            }
        }

        static bool Contains(List<string> names, string name) => names.Any(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));

        public int AddCfgsOfCfgName(string pszCfgName, string pszCloneCfgName, int fPrivate) {
            if (string.IsNullOrWhiteSpace(pszCfgName)) {
                return HResult.E_INVALIDARG;
            }
            Materialize();
            if (Contains(Model.Configurations, pszCfgName)) {
                return HResult.S_OK;
            }
            Model.Configurations.Add(pszCfgName);
            project.IsDirty = true;
            Raise(x => x.OnCfgNameAdded(pszCfgName));
            return HResult.S_OK;
        }

        public int DeleteCfgsOfCfgName(string pszCfgName) {
            Materialize();
            if (Model.Configurations.Count <= 1 || Model.Configurations.RemoveAll(x => string.Equals(x, pszCfgName, StringComparison.OrdinalIgnoreCase)) == 0) {
                return HResult.E_INVALIDARG;
            }
            project.IsDirty = true;
            Raise(x => x.OnCfgNameDeleted(pszCfgName));
            return HResult.S_OK;
        }

        public int RenameCfgsOfCfgName(string pszOldName, string pszNewName) {
            Materialize();
            int index = Model.Configurations.FindIndex(x => string.Equals(x, pszOldName, StringComparison.OrdinalIgnoreCase));
            if (index < 0 || string.IsNullOrWhiteSpace(pszNewName) || Contains(Model.Configurations, pszNewName)) {
                return HResult.E_INVALIDARG;
            }
            Model.Configurations[index] = pszNewName;
            project.IsDirty = true;
            Raise(x => x.OnCfgNameRenamed(pszOldName, pszNewName));
            return HResult.S_OK;
        }

        public int AddCfgsOfPlatformName(string pszPlatformName, string pszClonePlatformName) {
            if (string.IsNullOrWhiteSpace(pszPlatformName)) {
                return HResult.E_INVALIDARG;
            }
            Materialize();
            if (Contains(Model.Platforms, pszPlatformName)) {
                return HResult.S_OK;
            }
            Model.Platforms.Add(pszPlatformName);
            project.IsDirty = true;
            Raise(x => x.OnPlatformNameAdded(pszPlatformName));
            return HResult.S_OK;
        }

        public int DeleteCfgsOfPlatformName(string pszPlatformName) {
            Materialize();
            if (Model.Platforms.Count <= 1 || Model.Platforms.RemoveAll(x => string.Equals(x, pszPlatformName, StringComparison.OrdinalIgnoreCase)) == 0) {
                return HResult.E_INVALIDARG;
            }
            project.IsDirty = true;
            Raise(x => x.OnPlatformNameDeleted(pszPlatformName));
            return HResult.S_OK;
        }

        /// <summary>
        /// Every VSCFGPROPID_Supports* property is true: configurations and platforms can be added, deleted
        /// and renamed.
        /// </summary>
        public int GetCfgProviderProperty(int propid, out object pvar) {
            pvar = true;
            return HResult.S_OK;
        }

        public int AdviseCfgProviderEvents(IVsCfgProviderEvents pCPE, out uint pdwCookie) {
            pdwCookie = 0;
            if (pCPE is null) {
                return HResult.E_INVALIDARG;
            }
            pdwCookie = nextCookie++;
            sinks.Add(pdwCookie, pCPE);
            return HResult.S_OK;
        }

        public int UnadviseCfgProviderEvents(uint dwCookie) => sinks.Remove(dwCookie) ? HResult.S_OK : HResult.E_INVALIDARG;

        void Raise(Action<IVsCfgProviderEvents> action) {
            foreach (IVsCfgProviderEvents sink in sinks.Values.ToArray()) {
                action(sink);
            }
        }

        #endregion
    }

    /// <summary>
    /// One configuration of a project (such as Debug|AnyCPU): what the solution build manager builds and launches.
    /// </summary>
    sealed class ProjectConfiguration : IVsProjectCfg2, IVsBuildableProjectCfg, IVsDebuggableProjectCfg {
        readonly ProjectConfigurationProvider provider;
        readonly Dictionary<uint, IVsBuildStatusCallback> callbacks = new();
        uint nextCookie = 1;
        CancellationTokenSource? running;
        ProjectConfigurationDTE? automation;

        public ProjectConfiguration(ProjectConfigurationProvider provider, string name, string platform) {
            this.provider = provider;
            Name = name;
            Platform = platform;
        }

        Project Project => provider.Project;
        public string Name { get; }
        public string Platform { get; }
        public string CanonicalName => Name + "|" + Platform;

        public ProjectConfigurationDTE Automation => automation ??= new ProjectConfigurationDTE(Project, this);

        #region IVsCfg / IVsProjectCfg

        public int get_DisplayName(out string pbstrDisplayName) {
            pbstrDisplayName = CanonicalName;
            return HResult.S_OK;
        }

        public int get_CanonicalName(out string pbstrCanonicalName) {
            pbstrCanonicalName = CanonicalName;
            return HResult.S_OK;
        }

        public int get_IsDebugOnly(out int pfIsDebugOnly) {
            pfIsDebugOnly = string.Equals(Name, "Debug", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            return HResult.S_OK;
        }

        public int get_IsReleaseOnly(out int pfIsReleaseOnly) {
            pfIsReleaseOnly = string.Equals(Name, "Release", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            return HResult.S_OK;
        }

        public int get_ProjectCfgProvider(out IVsProjectCfgProvider ppIVsProjectCfgProvider) {
            ppIVsProjectCfgProvider = provider;
            return HResult.S_OK;
        }

        /// <summary>
        /// The configuration itself when the project can build; null otherwise (the solution build skips it).
        /// </summary>
        public int get_BuildableProjectCfg(out IVsBuildableProjectCfg ppIVsBuildableProjectCfg) {
            ppIVsBuildableProjectCfg = Project.CanBuildInternal ? this : null!;
            return Project.CanBuildInternal ? HResult.S_OK : HResult.S_FALSE;
        }

        public int get_ProjectCfg(out IVsProjectCfg ppIVsProjectCfg) {
            ppIVsProjectCfg = this;
            return HResult.S_OK;
        }

        public int get_TargetCodePage(out uint puiTargetCodePage) {
            puiTargetCodePage = 65001;
            return HResult.S_OK;
        }

        public int get_IsPackaged(out int pfIsPackaged) {
            pfIsPackaged = 0;
            return HResult.S_OK;
        }

        public int get_IsSpecifyingOutputSupported(out int pfIsSpecifyingOutputSupported) {
            pfIsSpecifyingOutputSupported = 0;
            return HResult.S_OK;
        }

        public int OutputsRequireAppRoot(out int pfRequiresAppRoot) {
            pfRequiresAppRoot = 0;
            return HResult.S_OK;
        }

        public int get_IsPrivate(out int pfPrivate) {
            pfPrivate = 0;
            return HResult.S_OK;
        }

        public int get_CfgType(ref Guid iidCfg, out nint ppCfg) {
            Guid iid = iidCfg;
            ppCfg = GetType().GetInterfaces().Any(x => x.GUID == iid) ? ObjectHandleTable.GetHandle(this) : 0;
            return ppCfg == 0 ? HResult.E_NOINTERFACE : HResult.S_OK;
        }

        // Outputs, output groups and web roots are not modelled: the build hooks do not report them.
        public int EnumOutputs(out IVsEnumOutputs ppIVsEnumOutputs) { ppIVsEnumOutputs = null!; return HResult.E_NOTIMPL; }
        public int OpenOutput(string szOutputCanonicalName, out IVsOutput ppIVsOutput) { ppIVsOutput = null!; return HResult.E_NOTIMPL; }
        public int get_Platform(out Guid pguidPlatform) { pguidPlatform = Guid.Empty; return HResult.E_NOTIMPL; }
        public int get_UpdateSequenceNumber(Microsoft.VisualStudio.OLE.Interop.ULARGE_INTEGER[] puliUSN) => HResult.E_NOTIMPL;
        public int get_RootURL(out string pbstrRootURL) { pbstrRootURL = string.Empty; return HResult.E_NOTIMPL; }
        public int get_VirtualRoot(out string pbstrVRoot) { pbstrVRoot = string.Empty; return HResult.E_NOTIMPL; }
        public int OpenOutputGroup(string szCanonicalName, out IVsOutputGroup ppIVsOutputGroup) { ppIVsOutputGroup = null!; return HResult.E_NOTIMPL; }

        public int get_OutputGroups(uint celt, IVsOutputGroup[] rgpcfg, uint[] pcActual) {
            if (pcActual is { Length: > 0 }) {
                pcActual[0] = 0;
            }
            return HResult.S_OK;
        }

        #endregion

        #region IVsBuildableProjectCfg

        public int AdviseBuildStatusCallback(IVsBuildStatusCallback pIVsBuildStatusCallback, out uint pdwCookie) {
            pdwCookie = 0;
            if (pIVsBuildStatusCallback is null) {
                return HResult.E_INVALIDARG;
            }
            pdwCookie = nextCookie++;
            callbacks.Add(pdwCookie, pIVsBuildStatusCallback);
            return HResult.S_OK;
        }

        public int UnadviseBuildStatusCallback(uint dwCookie) => callbacks.Remove(dwCookie) ? HResult.S_OK : HResult.E_INVALIDARG;

        public int StartBuild(IVsOutputWindowPane pIVsOutputWindowPane, uint dwOptions) {
            ProjectBuildKind kind = (dwOptions & (uint)BuildableProjectCfgOpts.Rebuild) != 0 ? ProjectBuildKind.Rebuild : ProjectBuildKind.Build;
            return Start(kind, pIVsOutputWindowPane);
        }

        public int StartClean(IVsOutputWindowPane pIVsOutputWindowPane, uint dwOptions) => Start(ProjectBuildKind.Clean, pIVsOutputWindowPane);

        /// <summary>
        /// Runs <see cref="Project.BuildAsync"/>, telling the advised callbacks BuildBegin and, when the task
        /// ends, BuildEnd.
        /// </summary>
        int Start(ProjectBuildKind kind, IVsOutputWindowPane? pane) {
            if (running is not null) {
                return HResult.E_FAIL;
            }
            IVsBuildStatusCallback[] targets = callbacks.Values.ToArray();
            foreach (IVsBuildStatusCallback callback in targets) {
                int go = 1;
                callback.BuildBegin(ref go);
                if (go == 0) {
                    End(targets, false);
                    return HResult.S_OK;
                }
            }

            CancellationTokenSource cancellation = new();
            running = cancellation;
            Task<bool> build;
            try {
                build = Project.BuildInternalAsync(new ProjectBuildRequest(Name, Platform, kind, pane), cancellation.Token);
            } catch (Exception ex) when (ex is not OutOfMemoryException) {
                build = Task.FromException<bool>(ex);
            }

            if (build.IsCompleted) {
                Finish(build);
            } else {
                TaskScheduler scheduler = SynchronizationContext.Current is null ? TaskScheduler.Default : TaskScheduler.FromCurrentSynchronizationContext();
                // Nothing waits for the continuation: the callbacks report the result.
                _ = build.ContinueWith(Finish, CancellationToken.None, TaskContinuationOptions.None, scheduler);
            }
            return HResult.S_OK;

            void Finish(Task<bool> task) {
                running = null;
                cancellation.Dispose();
#pragma warning disable VSTHRD002 // The task has finished here, so Result does not wait.
                End(targets, task.Status == TaskStatus.RanToCompletion && task.Result);
#pragma warning restore VSTHRD002
            }
        }

        static void End(IVsBuildStatusCallback[] targets, bool success) {
            foreach (IVsBuildStatusCallback callback in targets) {
                callback.BuildEnd(success ? 1 : 0);
            }
        }

        public int Stop(int fSync) {
            running?.Cancel();
            return HResult.S_OK;
        }

        public int QueryStatus(out int pfBuildDone) {
            pfBuildDone = running is null ? 1 : 0;
            return HResult.S_OK;
        }

        public int QueryStartBuild(uint dwOptions, int[] pfSupported, int[] pfReady) => QueryStart(Project.CanBuildInternal, pfSupported, pfReady);
        public int QueryStartClean(uint dwOptions, int[] pfSupported, int[] pfReady) => QueryStart(Project.CanBuildInternal, pfSupported, pfReady);
        public int QueryStartUpToDateCheck(uint dwOptions, int[] pfSupported, int[] pfReady) => QueryStart(false, pfSupported, pfReady);

        int QueryStart(bool supported, int[] pfSupported, int[] pfReady) {
            if (pfSupported is { Length: > 0 }) {
                pfSupported[0] = supported ? 1 : 0;
            }
            if (pfReady is { Length: > 0 }) {
                pfReady[0] = supported && running is null ? 1 : 0;
            }
            return HResult.S_OK;
        }

        /// <summary>
        /// Not supported: up-to-date checks are part of building here.
        /// </summary>
        public int StartUpToDateCheck(IVsOutputWindowPane pIVsOutputWindowPane, uint dwOptions) => HResult.E_NOTIMPL;

        /// <summary>
        /// Not supported: nothing may block the browser's only thread. Use the BuildEnd callback.
        /// </summary>
        public int Wait(uint dwMilliseconds, int fTickWhenMessageQNotEmpty) => HResult.E_NOTIMPL;

        #endregion

        #region IVsDebuggableProjectCfg

        public int DebugLaunch(uint grfLaunch) => Project.LaunchInternal(Name, Platform, grfLaunch);

        public int QueryDebugLaunch(uint grfLaunch, out int pfCanLaunch) {
            pfCanLaunch = Project.CanLaunchInternal(Name, Platform) ? 1 : 0;
            return HResult.S_OK;
        }

        #endregion

        public override string ToString() => CanonicalName;
    }

    /// <summary>
    /// The configurations of a project as EnvDTE sees them.
    /// </summary>
    sealed class ProjectConfigurationManager : ConfigurationManager {
        readonly Project project;

        public ProjectConfigurationManager(Project project) => this.project = project;

        ProjectConfigurationProvider Provider => project.ConfigurationProvider;

        IEnumerable<EnvDTE.Configuration> All => Provider.All.Select(x => (EnvDTE.Configuration)x.Automation);

        public IEnumerator GetEnumerator() => All.ToList().GetEnumerator();

        /// <summary>
        /// Gets a configuration by its 1-based index, or by name and platform.
        /// </summary>
        /// <exception cref="ArgumentException">No configuration matches.</exception>
        public EnvDTE.Configuration Item(object index, string Platform = "") {
            if (index is int i) {
                EnvDTE.Configuration[] all = All.ToArray();
                if (i >= 1 && i <= all.Length) {
                    return all[i - 1];
                }
            } else if (index is string name) {
                string platform = string.IsNullOrEmpty(Platform) ? project.Model.EffectivePlatforms[0] : Platform;
                if (Provider.Find(name, platform) is { } found) {
                    return found.Automation;
                }
            }
            throw new ArgumentException($"There is no configuration '{index}'", nameof(index));
        }

        public Configurations ConfigurationRow(string Name) => new ProjectConfigurationsDTE(project, Name, vsConfigurationType.vsConfigurationTypeProject, x => string.Equals(x.Name, Name, StringComparison.OrdinalIgnoreCase));

        public Configurations Platform(string Name) => new ProjectConfigurationsDTE(project, Name, vsConfigurationType.vsConfigurationTypeProject, x => string.Equals(x.Platform.Replace(" ", string.Empty), Name.Replace(" ", string.Empty), StringComparison.OrdinalIgnoreCase));

        /// <exception cref="ArgumentException">The name is not valid.</exception>
        public Configurations AddConfigurationRow(string NewName, string ExistingName, bool Propagate) {
            ThrowIfFailed(Provider.AddCfgsOfCfgName(NewName, ExistingName, 0));
            return ConfigurationRow(NewName);
        }

        public void DeleteConfigurationRow(string Name) => ThrowIfFailed(Provider.DeleteCfgsOfCfgName(Name));

        public Configurations AddPlatform(string NewName, string ExistingName, bool Propagate) {
            ThrowIfFailed(Provider.AddCfgsOfPlatformName(NewName, ExistingName));
            return Platform(NewName);
        }

        public void DeletePlatform(string Name) => ThrowIfFailed(Provider.DeleteCfgsOfPlatformName(Name));

        static void ThrowIfFailed(int hr) {
            if (hr < 0) {
                throw new ArgumentException("The configuration change is not valid");
            }
        }

        public DTE DTE => project.DTE;
        public object Parent => project;
        public int Count => All.Count();
        public object ConfigurationRowNames => project.Model.EffectiveConfigurations.Cast<object>().ToArray();
        public object PlatformNames => project.Model.EffectivePlatforms.Cast<object>().ToArray();
        public object SupportedPlatforms => ProjectConfigurationProvider.SupportedPlatforms.Cast<object>().ToArray();

        /// <summary>
        /// The configuration the active solution configuration builds the project with; the first one while
        /// the project is not part of a solution.
        /// </summary>
        public EnvDTE.Configuration ActiveConfiguration {
            get {
                if (project.OwnerSolution?.SolutionBuildManager is IVsSolutionBuildManager manager) {
                    IVsProjectCfg[] active = new IVsProjectCfg[1];
                    if (manager.FindActiveProjectCfg(0, 0, project.Hierarchy, active) >= 0 && active[0] is ProjectConfiguration configuration) {
                        return configuration.Automation;
                    }
                }
                return Provider.All.First().Automation;
            }
        }
    }

    /// <summary>
    /// A configuration of a project, as EnvDTE sees it.
    /// </summary>
    sealed class ProjectConfigurationDTE : EnvDTE.Configuration {
        readonly Project project;
        readonly ProjectConfiguration configuration;
        DTEPropertyCollection? properties;

        public ProjectConfigurationDTE(Project project, ProjectConfiguration configuration) {
            this.project = project;
            this.configuration = configuration;
        }

        public DTE DTE => project.DTE;
        public ConfigurationManager Collection => project.ConfigurationManager;
        public string ConfigurationName => configuration.Name;
        public string PlatformName => configuration.Platform;
        public vsConfigurationType Type => vsConfigurationType.vsConfigurationTypeProject;
        public object Owner => project;

        /// <summary>
        /// ConfigurationName, PlatformName and OutputPath (from the model, bin\Name\ by default).
        /// </summary>
        public EnvDTE.Properties Properties => properties ??= new DTEPropertyCollection(project.DTE, this)
            .Add("ConfigurationName", () => ConfigurationName)
            .Add("PlatformName", () => PlatformName)
            .Add("OutputPath", () => project.Model.GetProperty("OutputPath") ?? "bin\\" + ConfigurationName + "\\");

        public bool IsBuildable => project.CanBuildInternal;
        public bool IsRunable => project.CanLaunchInternal(ConfigurationName, PlatformName);
        public bool IsDeployable => false;
        public object Object => configuration;
        public object get_Extender(string ExtenderName) => null!;
        public object ExtenderNames => Array.Empty<object>();
        public string ExtenderCATID => string.Empty;
        public OutputGroups OutputGroups => new EmptyOutputGroups(this);
    }

    /// <summary>
    /// One row (configuration name) or column (platform) of a project's configurations.
    /// </summary>
    sealed class ProjectConfigurationsDTE : Configurations {
        readonly Project project;
        readonly Func<ProjectConfiguration, bool> filter;

        public ProjectConfigurationsDTE(Project project, string name, vsConfigurationType type, Func<ProjectConfiguration, bool> filter) {
            this.project = project;
            this.filter = filter;
            Name = name;
            Type = type;
        }

        IEnumerable<EnvDTE.Configuration> All => project.ConfigurationProvider.All.Where(filter).Select(x => (EnvDTE.Configuration)x.Automation);

        public IEnumerator GetEnumerator() => All.ToList().GetEnumerator();

        /// <summary>
        /// Gets a configuration by its 1-based index, or by the other half of its name.
        /// </summary>
        /// <exception cref="ArgumentException">No configuration matches.</exception>
        public EnvDTE.Configuration Item(object index) {
            EnvDTE.Configuration[] all = All.ToArray();
            EnvDTE.Configuration? found = index switch {
                int i when i >= 1 && i <= all.Length => all[i - 1],
                string name => all.FirstOrDefault(x => string.Equals(x.PlatformName, name, StringComparison.OrdinalIgnoreCase) || string.Equals(x.ConfigurationName, name, StringComparison.OrdinalIgnoreCase)),
                _ => null,
            };
            return found ?? throw new ArgumentException($"There is no configuration '{index}'", nameof(index));
        }

        public DTE DTE => project.DTE;
        public object Parent => project.ConfigurationManager;
        public int Count => All.Count();
        public string Name { get; }
        public vsConfigurationType Type { get; }
    }

    /// <summary>
    /// No output groups: outputs are not modelled.
    /// </summary>
    sealed class EmptyOutputGroups : OutputGroups {
        public EmptyOutputGroups(EnvDTE.Configuration parent) => Parent = parent;

        public IEnumerator GetEnumerator() => Array.Empty<OutputGroup>().GetEnumerator();

        /// <exception cref="ArgumentException">Always: there are no output groups.</exception>
        public OutputGroup Item(object index) => throw new ArgumentException("The configuration has no output groups", nameof(index));

        public DTE DTE => Parent.DTE;
        public EnvDTE.Configuration Parent { get; }
        public int Count => 0;
    }
}
