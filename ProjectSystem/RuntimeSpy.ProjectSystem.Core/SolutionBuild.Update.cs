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
using Microsoft.VisualStudio.SolutionPersistence.Model;
using RuntimeSpy.ProjectSystem.Core.Utils;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace RuntimeSpy.ProjectSystem.Core {
    // How SolutionBuild builds, cleans, deploys and launches.
    //
    // As in Visual Studio, the build manager builds nothing itself. For every project it finds the active
    // project configuration (IVsGetCfgProvider / IVsCfgProvider2 -> IVsProjectCfg), asks it for its
    // IVsBuildableProjectCfg, starts the build, and moves on to the next project when the project reports
    // BuildEnd. Nothing waits: a project may finish at once or much later (when the build runs in the
    // virtual machine), so the browser thread is never blocked.
    partial class SolutionBuild {
        const uint OperationBuild = (uint)VSSOLNBUILDUPDATEFLAGS.SBF_OPERATION_BUILD;
        const uint OperationClean = (uint)VSSOLNBUILDUPDATEFLAGS.SBF_OPERATION_CLEAN;
        const uint OperationDeploy = (uint)VSSOLNBUILDUPDATEFLAGS.SBF_OPERATION_DEPLOY;
        const uint OperationLaunch = (uint)VSSOLNBUILDUPDATEFLAGS.SBF_OPERATION_LAUNCH;
        const uint OperationLaunchDebug = (uint)VSSOLNBUILDUPDATEFLAGS.SBF_OPERATION_LAUNCHDEBUG;
        const uint OperationForceUpdate = (uint)VSSOLNBUILDUPDATEFLAGS.SBF_OPERATION_FORCE_UPDATE;
        const uint OperationPublish = (uint)VSSOLNBUILDUPDATEFLAGS2.SBF_OPERATION_PUBLISH;

        UpdateOperation? currentUpdate;
        Task<bool>? lastStartedUpdate;      // the result of the update started last, even if it already finished

        Solution Solution => (Solution)parent;

        /// <summary>
        /// The output window pane builds write to, or null. The host sets it.
        /// </summary>
        public IVsOutputWindowPane? BuildOutputPane { get; set; }

        /// <summary>
        /// The update (build, clean, deploy...) running now, or null.
        /// </summary>
        public Task<bool>? CurrentUpdate => currentUpdate?.Completion;

        #region Configurations from the solution file

        /// <summary>
        /// <para>
        ///   Fills the solution configurations and their per-project contexts from the solution file. A
        ///   solution file with no configurations gets Debug|Any CPU and Release|Any CPU, as a new solution
        ///   does. The active configuration stays the same if the new list still has it; otherwise the first
        ///   Debug configuration (or the first one) becomes active.
        /// </para>
        /// </summary>
        /// <param name="model">The solution file, or null when the solution is closed.</param>
        internal void LoadConfigurations(SolutionModel? model) {
            string? previousName = activeConfiguration?.Name;
            string? previousPlatform = activeConfiguration?.PlatformName;

            configurations.Clear();
            IReadOnlyList<string> buildTypes = model?.BuildTypes is { Count: > 0 } types ? types : new[] { "Debug", "Release" };
            IReadOnlyList<string> platforms = model?.Platforms is { Count: > 0 } names ? names : new[] { "Any CPU" };

            foreach (string buildType in buildTypes) {
                foreach (string platform in platforms) {
                    SolutionConfigurationDTE configuration = new(configurations, buildType, platform);
                    configuration.SetContexts(CreateContexts(configuration, model, buildType, platform));
                    configurations.Add(configuration);
                }
            }

            SolutionConfigurationDTE? active = null;
            if (previousName is not null && previousPlatform is not null) {
                active = configurations.FindConfigurationOrDefault(previousName, previousPlatform);
            }
            active ??= configurations.FindConfigurationOrDefault("Debug", platforms[0]);
            activeConfiguration = active ?? (SolutionConfigurationDTE)configurations.Item(0);
        }

        IEnumerable<EnvDTE.SolutionContext> CreateContexts(SolutionConfigurationDTE configuration, SolutionModel? model, string buildType, string platform) {
            if (model is null) {
                yield break;
            }
            foreach (SolutionItemNode node in Solution.ProjectNodes) {
                if (node.Model is not SolutionProjectModel project) {
                    continue;
                }
                (string? projectBuildType, string? projectPlatform, bool build, bool deploy) = project.GetProjectConfiguration(buildType, platform);
                yield return new SolutionContext(
                    DTE,
                    configuration.SolutionContexts,
                    Solution.GetUniqueNameOf(node),
                    projectBuildType ?? buildType,
                    projectPlatform ?? platform,
                    build,
                    deploy);
            }
        }

        /// <summary>
        /// The project configuration name and platform a solution configuration builds a project with, and
        /// whether it builds and deploys it.
        /// </summary>
        (string Name, string Platform, bool Build, bool Deploy) GetProjectContext(SolutionItemNode node, SolutionConfigurationDTE solutionConfiguration) {
            SolutionContext? context = solutionConfiguration.FindContext(Solution.GetUniqueNameOf(node));
            if (context is not null) {
                return (context.ConfigurationName, context.PlatformName, context.ShouldBuild, context.ShouldDeploy);
            }
            // A project added since the configurations were read: same names, built, not deployed.
            return (solutionConfiguration.Name, solutionConfiguration.PlatformName, true, false);
        }

        #endregion

        #region Project configurations

        /// <summary>
        /// The configuration provider of a project: through IVsGetCfgProvider, IVsCfgProvider2 or
        /// VSHPROPID_ConfigurationProvider on its hierarchy, or through its automation object.
        /// </summary>
        static IVsCfgProvider2? GetCfgProvider(SolutionItemNode node) {
            object? hierarchy = node.NestedHierarchy;
            foreach (object? candidate in new[] { hierarchy, node.ExternalObject }) {
                if (candidate is IVsGetCfgProvider getProvider && getProvider.GetCfgProvider(out IVsCfgProvider provider) >= 0 && provider is IVsCfgProvider2 provider2) {
                    return provider2;
                }
                if (candidate is IVsCfgProvider2 direct) {
                    return direct;
                }
            }
            if (node.NestedHierarchy is { } nested
                && nested.GetProperty(VSItemID.Root, (int)__VSHPROPID.VSHPROPID_ConfigurationProvider, out object property) >= 0
                && property is IVsCfgProvider2 fromProperty) {
                return fromProperty;
            }
            return null;
        }

        /// <summary>
        /// The project configuration a solution configuration uses for a project, or null if the project has
        /// no configurations (or is unloaded).
        /// </summary>
        IVsProjectCfg? GetProjectCfg(SolutionItemNode node, SolutionConfigurationDTE solutionConfiguration) {
            if (node.ProjectUnloadStatus is not null || GetCfgProvider(node) is not { } provider) {
                return null;
            }
            (string name, string platform, _, _) = GetProjectContext(node, solutionConfiguration);
            // Solutions say "Any CPU", projects say "AnyCPU": try both spellings.
            foreach (string candidate in new[] { platform, platform.Replace(" ", string.Empty), "Any CPU" }) {
                if (provider.GetCfgOfName(name, candidate, out IVsCfg cfg) >= 0 && cfg is IVsProjectCfg projectCfg) {
                    return projectCfg;
                }
            }
            return null;
        }

        #endregion

        #region Starting updates

        /// <summary>
        /// One project and what to do with it.
        /// </summary>
        sealed class UpdateStep {
            public UpdateStep(SolutionItemNode node, IVsProjectCfg? cfg, uint action) {
                Node = node;
                Cfg = cfg;
                Action = action;
            }

            public SolutionItemNode Node { get; }
            public IVsProjectCfg? Cfg { get; }
            public uint Action { get; }
        }

        /// <summary>
        /// The projects to update, in build order (a project after the projects it depends on).
        /// </summary>
        /// <param name="requested">The projects asked for.</param>
        /// <param name="withDependencies">Whether to add the projects they depend on.</param>
        List<SolutionItemNode> InBuildOrder(IEnumerable<SolutionItemNode> requested, bool withDependencies) {
            HashSet<SolutionItemNode> wanted = new(requested);
            if (withDependencies) {
                Queue<SolutionItemNode> pending = new(wanted);
                while (pending.Count > 0) {
                    foreach (SolutionItemNode dependency in DirectDependencies(pending.Dequeue())) {
                        if (wanted.Add(dependency)) {
                            pending.Enqueue(dependency);
                        }
                    }
                }
            }

            List<SolutionItemNode> ordered = new();
            HashSet<SolutionItemNode> visited = new();
            foreach (SolutionItemNode node in Solution.ProjectNodes.Where(wanted.Contains)) {
                Visit(node);
            }
            return ordered;

            void Visit(SolutionItemNode node) {
                if (!visited.Add(node)) {
                    return;     // done already, or a dependency cycle: keep the solution order
                }
                foreach (SolutionItemNode dependency in DirectDependencies(node).Where(wanted.Contains)) {
                    Visit(dependency);
                }
                ordered.Add(node);
            }
        }

        /// <summary>
        /// The projects a project depends on, from the ProjectDependencies of the solution file.
        /// </summary>
        IEnumerable<SolutionItemNode> DirectDependencies(SolutionItemNode node) {
            if (node.Model is not SolutionProjectModel project || project.Dependencies is null) {
                yield break;
            }
            foreach (SolutionProjectModel dependency in project.Dependencies) {
                SolutionItemNode? found = Solution.ProjectNodes.FirstOrDefault(x => x.Model == dependency);
                if (found is not null) {
                    yield return found;
                }
            }
        }

        /// <summary>
        /// Starts an update of projects with the active solution configuration.
        /// </summary>
        /// <param name="projects">The projects, or null for every project the configuration builds.</param>
        /// <param name="withDependencies">Whether to add the projects they depend on.</param>
        /// <param name="flags">VSSOLNBUILDUPDATEFLAGS: the operations and the suppressed questions.</param>
        /// <param name="defaultQueryResults">VSSOLNBUILDQUERYRESULTS: the answers to the questions, since none is asked.</param>
        /// <param name="solutionConfiguration">The solution configuration, or null for the active one.</param>
        /// <returns>S_OK, E_FAIL if an update is already running, or E_ABORT if a listener cancelled it.</returns>
        int StartUpdate(IEnumerable<SolutionItemNode>? projects, bool withDependencies, uint flags, uint defaultQueryResults, SolutionConfigurationDTE? solutionConfiguration = null) {
            SolutionConfigurationDTE configuration = solutionConfiguration ?? activeConfiguration;
            bool everything = projects is null;
            List<SolutionItemNode> nodes = InBuildOrder(projects ?? Solution.ProjectNodes.Where(x => !x.IsVirtualProject), withDependencies);

            List<UpdateStep> steps = new();
            uint[] actions = { OperationClean, OperationBuild, OperationDeploy, OperationPublish };
            foreach (SolutionItemNode node in nodes) {
                (_, _, bool build, bool deploy) = GetProjectContext(node, configuration);
                IVsProjectCfg? cfg = GetProjectCfg(node, configuration);
                foreach (uint action in actions) {
                    if ((flags & action) == 0) {
                        continue;
                    }
                    bool included = action == OperationDeploy ? deploy : build;
                    if (!everything || included) {
                        steps.Add(new UpdateStep(node, cfg, action));
                    }
                }
            }
            return StartUpdate(steps, flags, defaultQueryResults, configuration);
        }

        int StartUpdate(List<UpdateStep> steps, uint flags, uint defaultQueryResults, SolutionConfigurationDTE configuration) {
            if (currentUpdate is not null) {
                return HResult.E_FAIL;
            }

            bool launching = (flags & (OperationLaunch | OperationLaunchDebug)) != 0;
            if (launching && (defaultQueryResults & (uint)VSSOLNBUILDQUERYRESULTS.VSSBQR_OUTOFDATE_QUERY_CANCEL) != 0) {
                return HResult.E_ABORT;
            }
            if (launching && (defaultQueryResults & (uint)VSSOLNBUILDQUERYRESULTS.VSSBQR_OUTOFDATE_QUERY_NO) != 0) {
                // "Don't build, just run."
                steps.RemoveAll(x => x.Action == OperationBuild);
            }

            if (steps.Any(x => x.Action == OperationBuild)
                && (defaultQueryResults & (uint)(VSSOLNBUILDQUERYRESULTS.VSSBQR_SAVEBEFOREBUILD_QUERY_NO | VSSOLNBUILDQUERYRESULTS.VSSBQR_SAVEBEFOREBUILD_QUERY_CANCEL)) == 0) {
                SaveDocumentsBeforeBuild(null!, VSItemID.Root, 0);
            }

            foreach (IVsUpdateSolutionEvents sink in Sinks<IVsUpdateSolutionEvents>()) {
                int cancel = 0;
                sink.UpdateSolution_Begin(ref cancel);
                if (cancel != 0) {
                    return HResult.E_ABORT;
                }
            }

            UpdateOperation update = new(this, steps, flags, defaultQueryResults, configuration);
            currentUpdate = update;
            lastStartedUpdate = update.Completion;
            BuildState = vsBuildState.vsBuildStateInProgress;
            update.Start();
            return HResult.S_OK;
        }

        #endregion

        #region The update loop

        /// <summary>
        /// One build/clean/deploy run. It starts a step, waits (without blocking) for the project to report
        /// that it is done, then starts the next one. A project that reports at once, from inside StartBuild,
        /// is handled by the same loop, so long chains of projects don't nest calls.
        /// </summary>
        sealed class UpdateOperation {
            readonly SolutionBuild owner;
            readonly List<UpdateStep> steps;
            readonly uint flags;
            readonly uint defaultQueryResults;
            readonly SolutionConfigurationDTE configuration;
            readonly TaskCompletionSource<bool> completion = new();
            readonly HashSet<SolutionItemNode> failedProjects = new();
            readonly HashSet<SolutionItemNode> skippedProjects = new();      // not built because a dependency failed
            int next;
            bool waiting;
            bool pumping;
            bool finished;
            Action? stopCurrent;

            public UpdateOperation(SolutionBuild owner, List<UpdateStep> steps, uint flags, uint defaultQueryResults, SolutionConfigurationDTE configuration) {
                this.owner = owner;
                this.steps = steps;
                this.flags = flags;
                this.defaultQueryResults = defaultQueryResults;
                this.configuration = configuration;
            }

            public Task<bool> Completion => completion.Task;
            public uint Flags => flags;
            public bool Cancelled { get; private set; }

            public void Start() {
                foreach (IVsUpdateSolutionEvents4 sink in owner.Sinks<IVsUpdateSolutionEvents4>()) {
                    sink.UpdateSolution_BeginFirstUpdateAction();
                }
                foreach (IVsUpdateSolutionEvents sink in owner.Sinks<IVsUpdateSolutionEvents>()) {
                    int cancel = 0;
                    sink.UpdateSolution_StartUpdate(ref cancel);
                    if (cancel != 0) {
                        Cancelled = true;
                    }
                }
                foreach (IVsUpdateSolutionEvents4 sink in owner.Sinks<IVsUpdateSolutionEvents4>()) {
                    sink.UpdateSolution_BeginUpdateAction(flags);
                }
                Pump();
            }

            public void Cancel() {
                if (finished || Cancelled) {
                    return;
                }
                Cancelled = true;
                foreach (IVsUpdateSolutionEvents sink in owner.Sinks<IVsUpdateSolutionEvents>()) {
                    sink.UpdateSolution_Cancel();
                }
                stopCurrent?.Invoke();
            }

            void Pump() {
                if (pumping) {
                    return;
                }
                pumping = true;
                try {
                    while (!waiting && !finished) {
                        if (Cancelled || next >= steps.Count) {
                            Finish();
                        } else {
                            RunStep(steps[next++]);
                        }
                    }
                } finally {
                    pumping = false;
                }
            }

            void RunStep(UpdateStep step) {
                // A project whose dependency failed to build is not built (as in Visual Studio).
                if (step.Action != OperationClean && owner.DirectDependencies(step.Node).Any(x => failedProjects.Contains(x) || skippedProjects.Contains(x))) {
                    skippedProjects.Add(step.Node);
                    return;
                }
                IVsHierarchy hierarchy = step.Node.NestedHierarchy!;
                foreach (IVsUpdateSolutionEvents2 sink in owner.Sinks<IVsUpdateSolutionEvents2>()) {
                    int cancel = 0;
                    sink.UpdateProjectCfg_Begin(hierarchy, step.Cfg, configuration, step.Action, ref cancel);
                    if (cancel != 0) {
                        Cancelled = true;
                        return;
                    }
                }

                waiting = true;
                if (!Begin(step)) {
                    StepDone(step, success: false);
                }
            }

            /// <summary>
            /// Starts the step on the project. Returns false if it could not start.
            /// </summary>
            bool Begin(UpdateStep step) {
                if (step.Cfg is null) {
                    // No configurations: nothing to build. Not a failure, as for a project VS can't build.
                    StepDone(step, success: true);
                    return true;
                }
                IVsOutputWindowPane? pane = owner.BuildOutputPane;
                switch (step.Action) {
                    case OperationBuild:
                    case OperationClean: {
                        if (step.Cfg.get_BuildableProjectCfg(out IVsBuildableProjectCfg buildable) < 0 || buildable is null) {
                            StepDone(step, success: true);
                            return true;
                        }
                        BuildCallback callback = new(this, step);
                        buildable.AdviseBuildStatusCallback(callback, out uint cookie);
                        callback.Release = () => buildable.UnadviseBuildStatusCallback(cookie);
                        stopCurrent = () => buildable.Stop(0);
                        uint options = (flags & OperationForceUpdate) != 0 ? (uint)BuildableProjectCfgOpts.Rebuild : 0;
                        int hr = step.Action == OperationClean ? buildable.StartClean(pane, options) : buildable.StartBuild(pane, options);
                        if (hr < 0) {
                            callback.Release();
                            return false;
                        }
                        return true;
                    }
                    case OperationDeploy: {
                        if (step.Cfg is not IVsDeployableProjectCfg deployable) {
                            StepDone(step, success: true);
                            return true;
                        }
                        DeployCallback callback = new(this, step);
                        deployable.AdviseDeployStatusCallback(callback, out uint cookie);
                        callback.Release = () => deployable.UnadviseDeployStatusCallback(cookie);
                        stopCurrent = () => deployable.StopDeploy(0);
                        if (deployable.StartDeploy(pane, 0) < 0) {
                            callback.Release();
                            return false;
                        }
                        return true;
                    }
                    case OperationPublish: {
                        if (step.Cfg is not IVsPublishableProjectCfg publishable) {
                            StepDone(step, success: true);
                            return true;
                        }
                        PublishCallback callback = new(this, step);
                        publishable.AdvisePublishStatusCallback(callback, out uint cookie);
                        callback.Release = () => publishable.UnadvisePublishStatusCallback(cookie);
                        stopCurrent = () => publishable.StopPublish(0);
                        if (publishable.StartPublish(pane, 0) < 0) {
                            callback.Release();
                            return false;
                        }
                        return true;
                    }
                }
                StepDone(step, success: true);
                return true;
            }

            /// <summary>
            /// Called when a project reports that a step is done (possibly from inside its Start* call).
            /// </summary>
            public void StepDone(UpdateStep step, bool success) {
                if (finished) {
                    return;
                }
                stopCurrent = null;
                if (!success) {
                    failedProjects.Add(step.Node);
                }
                if (step.Node.NestedHierarchy is { } hierarchy) {
                    foreach (IVsUpdateSolutionEvents2 sink in owner.Sinks<IVsUpdateSolutionEvents2>()) {
                        sink.UpdateProjectCfg_Done(hierarchy, step.Cfg, configuration, step.Action, success ? 1 : 0, Cancelled ? 1 : 0);
                    }
                }
                waiting = false;
                Pump();
            }

            void Finish() {
                finished = true;
                bool succeeded = failedProjects.Count == 0 && skippedProjects.Count == 0 && !Cancelled;

                foreach (IVsUpdateSolutionEvents4 sink in owner.Sinks<IVsUpdateSolutionEvents4>()) {
                    sink.UpdateSolution_EndUpdateAction(flags);
                    sink.UpdateSolution_EndLastUpdateAction();
                }

                bool built = steps.Any(x => x.Action == OperationBuild);
                if (built) {
                    owner.LastBuildInfo = failedProjects.Count;
                }
                if ((flags & OperationPublish) != 0) {
                    owner.LastPublishInfo = failedProjects.Count;
                }

                // Asynchronous listeners get to finish their own work before the update is reported done.
                IVsUpdateSolutionEventsAsync[] asyncSinks = owner.Sinks<IVsUpdateSolutionEventsAsync>().ToArray();
                int pendingAsync = asyncSinks.Length;
                if (pendingAsync == 0) {
                    Done();
                    return;
                }
                foreach (IVsUpdateSolutionEventsAsync sink in asyncSinks) {
                    sink.UpdateSolution_EndLastUpdateActionAsync(new AsyncCallback(() => {
                        if (--pendingAsync == 0) {
                            Done();
                        }
                    }));
                }

                void Done() {
                    owner.currentUpdate = null;
                    owner.BuildState = vsBuildState.vsBuildStateDone;
                    foreach (IVsUpdateSolutionEvents sink in owner.Sinks<IVsUpdateSolutionEvents>()) {
                        sink.UpdateSolution_Done(succeeded ? 1 : 0, built ? 1 : 0, Cancelled ? 1 : 0);
                    }

                    bool launch = (flags & (OperationLaunch | OperationLaunchDebug)) != 0;
                    bool continueOnError = (defaultQueryResults & (uint)VSSOLNBUILDQUERYRESULTS.VSSBQR_CONTLAUNCHONERROR_QUERY_NO) == 0;
                    bool launched = false;
                    if (launch && !Cancelled && (succeeded || continueOnError)) {
                        uint launchFlags = (flags & OperationLaunchDebug) != 0 ? 0 : (uint)__VSDBGLAUNCHFLAGS.DBGLAUNCH_NoDebug;
                        launched = owner.DebugLaunch(launchFlags) >= 0;
                    }
                    completion.TrySetResult(succeeded && (!launch || launched));
                }
            }

            sealed class AsyncCallback : IVsUpdateSolutionEventsAsyncCallback {
                readonly Action onComplete;
                bool completed;

                public AsyncCallback(Action onComplete) => this.onComplete = onComplete;

                public void CompleteLastUpdateAction() {
                    if (!completed) {
                        completed = true;
                        onComplete();
                    }
                }
            }

            abstract class StepCallback {
                readonly UpdateOperation operation;
                readonly UpdateStep step;
                bool done;

                protected StepCallback(UpdateOperation operation, UpdateStep step) {
                    this.operation = operation;
                    this.step = step;
                }

                public Action? Release { get; set; }

                protected bool Continue => !operation.Cancelled;

                protected void End(bool success) {
                    if (done) {
                        return;
                    }
                    done = true;
                    Release?.Invoke();
                    operation.StepDone(step, success);
                }
            }

            sealed class BuildCallback : StepCallback, IVsBuildStatusCallback {
                public BuildCallback(UpdateOperation operation, UpdateStep step) : base(operation, step) {
                }

                public int BuildBegin(ref int pfContinue) {
                    pfContinue = Continue ? 1 : 0;
                    return HResult.S_OK;
                }

                public int BuildEnd(int fSuccess) {
                    End(fSuccess != 0);
                    return HResult.S_OK;
                }

                public int Tick(ref int pfContinue) {
                    pfContinue = Continue ? 1 : 0;
                    return HResult.S_OK;
                }
            }

            sealed class DeployCallback : StepCallback, IVsDeployStatusCallback {
                public DeployCallback(UpdateOperation operation, UpdateStep step) : base(operation, step) {
                }

                public int OnStartDeploy(ref int pfContinue) {
                    pfContinue = Continue ? 1 : 0;
                    return HResult.S_OK;
                }

                public int OnEndDeploy(int fSuccessful) {
                    End(fSuccessful != 0);
                    return HResult.S_OK;
                }

                public int OnQueryContinueDeploy(ref int pfContinue) {
                    pfContinue = Continue ? 1 : 0;
                    return HResult.S_OK;
                }
            }

            sealed class PublishCallback : StepCallback, IVsPublishableProjectStatusCallback {
                public PublishCallback(UpdateOperation operation, UpdateStep step) : base(operation, step) {
                }

                public int PublishBegin(ref int pfContinue) {
                    pfContinue = Continue ? 1 : 0;
                    return HResult.S_OK;
                }

                public int PublishEnd(int fSuccess) {
                    End(fSuccess != 0);
                    return HResult.S_OK;
                }

                public int Tick(ref int pfContinue) {
                    pfContinue = Continue ? 1 : 0;
                    return HResult.S_OK;
                }
            }
        }

        #endregion

        #region Waiting

        /// <summary>
        /// <para>
        ///   Waits for an update the EnvDTE way (WaitForBuildToFinish). In the browser there is only one thread,
        ///   and the build needs it to make progress, so nothing waits there: the method returns at once and the
        ///   update carries on. Use <see cref="CurrentUpdate"/>, <see cref="BuildAsync"/> and friends to await it.
        /// </para>
        /// </summary>
        void WaitIfAsked(bool wait) {
            if (!wait || currentUpdate is not { } update || OperatingSystem.IsBrowser()) {
                return;
            }
#pragma warning disable VSTHRD002 // EnvDTE's WaitFor* parameters ask for exactly this; never reached in the browser.
            update.Completion.Wait();
#pragma warning restore VSTHRD002
        }

        Task<bool> WhenDoneAsync(int hr) {
            if (hr < 0) {
                return Task.FromResult(false);
            }
            return lastStartedUpdate ?? Task.FromResult(true);
        }

        /// <summary>
        /// Builds the solution with the active configuration.
        /// </summary>
        /// <returns>True if every project built.</returns>
        public Task<bool> BuildAsync() => WhenDoneAsync(StartSimpleUpdateSolutionConfiguration(OperationBuild, 0, 1));

        /// <summary>
        /// Cleans then builds every project.
        /// </summary>
        /// <returns>True if every project built.</returns>
        public Task<bool> RebuildAsync() => WhenDoneAsync(StartSimpleUpdateSolutionConfiguration(OperationClean | OperationBuild | OperationForceUpdate, 0, 1));

        /// <summary>
        /// Cleans the solution with the active configuration.
        /// </summary>
        /// <returns>True if every project was cleaned.</returns>
        public Task<bool> CleanAsync() => WhenDoneAsync(StartSimpleUpdateSolutionConfiguration(OperationClean, 0, 1));

        #endregion
    }
}
