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
using Xunit;

namespace RuntimeSpy.ProjectSystem.Core.Tests {
    public class SolutionBuildTests {
        const uint Build = (uint)VSSOLNBUILDUPDATEFLAGS.SBF_OPERATION_BUILD;
        const uint Clean = (uint)VSSOLNBUILDUPDATEFLAGS.SBF_OPERATION_CLEAN;

        static SolutionBuild BuildOf(SolutionFixture fixture) => (SolutionBuild)fixture.Solution.SolutionBuild;

        #region Configurations

        [Fact]
        public void Configurations_ComeFromTheSolutionFile() {
            SolutionFixture fixture = SolutionFixture.Opened();
            SolutionBuild build = BuildOf(fixture);

            Assert.Equal(2, build.SolutionConfigurations.Count);
            SolutionConfigurationDTE active = (SolutionConfigurationDTE)build.ActiveConfiguration;
            Assert.Equal("Debug", active.Name);
            Assert.Equal("Any CPU", active.PlatformName);
            Assert.Equal(2, active.SolutionContexts.Count);
            SolutionContext app = active.FindContext("App\\App.csproj")!;
            Assert.Equal("Debug", app.ConfigurationName);
            Assert.True(app.ShouldBuild);
        }

        [Fact]
        public void ClosingTheSolution_GoesBackToTheDefaultConfigurations() {
            SolutionFixture fixture = SolutionFixture.Opened();
            fixture.Solution.Close();

            SolutionConfigurationDTE active = (SolutionConfigurationDTE)BuildOf(fixture).ActiveConfiguration;
            Assert.Equal("Debug", active.Name);
            Assert.Equal(0, active.SolutionContexts.Count);
        }

        [Fact]
        public void ActivatingRelease_BuildsTheReleaseProjectConfigurations() {
            SolutionFixture fixture = SolutionFixture.Opened();
            SolutionBuild build = BuildOf(fixture);

            build.IsDebug = false;
            build.Build();

            Assert.Contains("build:App:Release", fixture.Factory.Log.Entries);
            Assert.Equal(0, build.FindActiveProjectCfgName(ref Unsafe(SolutionFixture.AppId), out string name));
            Assert.Equal("Release|AnyCPU", name);
        }

        static ref Guid Unsafe(Guid guid) => ref new Guid[] { guid }[0];

        #endregion

        #region Building

        [Fact]
        public void Build_BuildsDependenciesFirst_AndReportsSuccess() {
            SolutionFixture fixture = SolutionFixture.Opened(appDependsOnLib: true);
            SolutionBuild build = BuildOf(fixture);

            Task<bool> result = build.BuildAsync();

            Assert.True(result.IsCompletedSuccessfully && result.Result);
            Assert.Equal(new[] { "build:Lib:Debug", "build:App:Debug" }, fixture.Factory.Log.Entries);
            Assert.Equal(0, build.LastBuildInfo);
            Assert.Equal(EnvDTE.vsBuildState.vsBuildStateDone, build.BuildState);
        }

        [Fact]
        public void Build_FailedDependency_SkipsTheProjectsThatNeedIt() {
            SolutionFixture fixture = SolutionFixture.Opened(appDependsOnLib: true);
            fixture.Factory.Log.Failing.Add("Lib");

            Task<bool> result = BuildOf(fixture).BuildAsync();

            Assert.False(result.Result);
            Assert.Equal(new[] { "build:Lib:Debug" }, fixture.Factory.Log.Entries);
            Assert.Equal(1, BuildOf(fixture).LastBuildInfo);
        }

        [Fact]
        public void Rebuild_CleansThenBuildsEachProject_WithTheRebuildOption() {
            SolutionFixture fixture = SolutionFixture.Opened(appDependsOnLib: true);

            Assert.True(BuildOf(fixture).RebuildAsync().Result);

            Assert.Equal(new[] { "clean:Lib:Debug", "build:Lib:Debug:rebuild", "clean:App:Debug", "build:App:Debug:rebuild" }, fixture.Factory.Log.Entries);
        }

        [Fact]
        public void Build_WaitsForProjectsThatFinishLater_WithoutBlocking() {
            SolutionFixture fixture = SolutionFixture.Opened(appDependsOnLib: true);
            SolutionBuild build = BuildOf(fixture);
            fixture.Factory.Log.Deferred = true;

            Task<bool> result = build.BuildAsync();

            Assert.False(result.IsCompleted);
            Assert.Equal(new[] { "build:Lib:Debug" }, fixture.Factory.Log.Entries);
            build.QueryBuildManagerBusy(out int busy);
            Assert.Equal(1, busy);
            Assert.NotEqual(0, build.StartSimpleUpdateSolutionConfiguration(Build, 0, 1));

            fixture.Factory.Log.CompletePending();
            Assert.Equal(new[] { "build:Lib:Debug", "build:App:Debug" }, fixture.Factory.Log.Entries);
            fixture.Factory.Log.CompletePending();

            Assert.True(result.IsCompleted && result.Result);
            build.QueryBuildManagerBusy(out busy);
            Assert.Equal(0, busy);
        }

        [Fact]
        public void Cancel_StopsTheRunningProjectAndStartsNoOther() {
            SolutionFixture fixture = SolutionFixture.Opened(appDependsOnLib: true);
            SolutionBuild build = BuildOf(fixture);
            UpdateRecorder recorder = new();
            build.AdviseUpdateSolutionEvents(recorder, out _);
            fixture.Factory.Log.Deferred = true;

            Task<bool> result = build.BuildAsync();
            build.CancelUpdateSolutionConfiguration();
            fixture.Factory.Log.CompletePending();

            Assert.False(result.Result);
            Assert.Equal(new[] { "build:Lib:Debug", "stop:Lib" }, fixture.Factory.Log.Entries);
            Assert.Contains("Cancel", recorder.Events);
            Assert.Equal("Done(0,1,1)", recorder.Events.Last());
        }

        [Fact]
        public void UpdateEvents_ArriveInVisualStudioOrder() {
            SolutionFixture fixture = SolutionFixture.Opened(appDependsOnLib: true);
            SolutionBuild build = BuildOf(fixture);
            UpdateRecorder recorder = new();
            build.AdviseUpdateSolutionEvents(recorder, out uint cookie);

            build.Build();

            Assert.NotEqual(0u, cookie);
            Assert.Equal(new[] { "Begin", "StartUpdate", "ProjectBegin:Lib", "ProjectDone:Lib:1", "ProjectBegin:App", "ProjectDone:App:1", "Done(1,1,0)" }, recorder.Events);
        }

        [Fact]
        public void UpdateSolution_Begin_CanCancelBeforeAnythingStarts() {
            SolutionFixture fixture = SolutionFixture.Opened();
            SolutionBuild build = BuildOf(fixture);
            build.AdviseUpdateSolutionEvents(new UpdateRecorder { CancelBegin = true }, out _);

            Assert.Equal(unchecked((int)0x80004004), build.StartSimpleUpdateSolutionConfiguration(Build, 0, 1));
            Assert.Empty(fixture.Factory.Log.Entries);
        }

        [Fact]
        public void BuildProject_BuildsOneProjectAndItsDependencies() {
            SolutionFixture fixture = SolutionFixture.Opened(appDependsOnLib: true);
            SolutionBuild build = BuildOf(fixture);

            build.BuildProject("Release|Any CPU", "Lib\\Lib.csproj");
            Assert.Equal(new[] { "build:Lib:Release" }, fixture.Factory.Log.Entries);

            fixture.Factory.Log.Entries.Clear();
            build.BuildProject("Debug", "App\\App.csproj");
            Assert.Equal(new[] { "build:Lib:Debug", "build:App:Debug" }, fixture.Factory.Log.Entries);
        }

        [Fact]
        public void Deploy_OnlyDeploysProjectsTheConfigurationDeploys() {
            SolutionFixture fixture = SolutionFixture.Opened();
            SolutionBuild build = BuildOf(fixture);
            SolutionConfigurationDTE active = (SolutionConfigurationDTE)build.ActiveConfiguration;
            active.FindContext("App\\App.csproj")!.ShouldDeploy = true;

            build.Deploy();

            Assert.Equal(new[] { "deploy:App" }, fixture.Factory.Log.Entries);
        }

        #endregion

        #region Launching

        [Fact]
        public void Run_BuildsThenLaunchesTheStartupProjectWithoutDebugging() {
            SolutionFixture fixture = SolutionFixture.Opened(appDependsOnLib: true);
            SolutionBuild build = BuildOf(fixture);
            Assert.Equal(0, build.set_StartupProject(fixture.NodeOf(SolutionFixture.AppId).NestedHierarchy!));

            build.Run();

            Assert.Equal(new[] { "build:Lib:Debug", "build:App:Debug", "launch:App:" + (uint)__VSDBGLAUNCHFLAGS.DBGLAUNCH_NoDebug }, fixture.Factory.Log.Entries);
        }

        [Fact]
        public void Debug_WithAFailedBuild_DoesNotLaunchWhenToldNotTo() {
            SolutionFixture fixture = SolutionFixture.Opened();
            SolutionBuild build = BuildOf(fixture);
            build.StartupProject = fixture.NodeOf(SolutionFixture.AppId);
            fixture.Factory.Log.Failing.Add("App");

            build.StartSimpleUpdateSolutionConfiguration(Build | (uint)VSSOLNBUILDUPDATEFLAGS.SBF_OPERATION_LAUNCHDEBUG, (uint)VSSOLNBUILDQUERYRESULTS.VSSBQR_CONTLAUNCHONERROR_QUERY_NO, 1);

            Assert.DoesNotContain(fixture.Factory.Log.Entries, x => x.StartsWith("launch:", StringComparison.Ordinal));
        }

        [Fact]
        public void DebugLaunch_WithoutAStartupProject_Fails() {
            SolutionFixture fixture = SolutionFixture.Opened();

            Assert.NotEqual(0, BuildOf(fixture).DebugLaunch(0));
            BuildOf(fixture).QueryDebugLaunch(0, out int canLaunch);
            Assert.Equal(0, canLaunch);
        }

        [Fact]
        public void RemovingTheStartupProject_ClearsIt() {
            SolutionFixture fixture = SolutionFixture.Opened();
            SolutionBuild build = BuildOf(fixture);
            build.StartupProject = fixture.NodeOf(SolutionFixture.AppId);

            fixture.Solution.RemoveNode(fixture.NodeOf(SolutionFixture.AppId));

            Assert.Null(build.StartupProject);
            Assert.Equal(0, build.HasHierarchyChangedSinceLastDTEE());
        }

        #endregion

        #region Dependencies

        [Fact]
        public void Dependencies_ComeFromTheSolutionFile() {
            SolutionFixture fixture = SolutionFixture.Opened(appDependsOnLib: true);
            SolutionBuild build = BuildOf(fixture);
            IVsHierarchy app = fixture.NodeOf(SolutionFixture.AppId).NestedHierarchy!;
            IVsHierarchy lib = fixture.NodeOf(SolutionFixture.LibId).NestedHierarchy!;

            IVsHierarchy[] found = new IVsHierarchy[4];
            uint[] count = new uint[1];
            build.GetProjectDependencies(app, 4, found, count);
            build.QueryProjectDependency(app, lib, out int appNeedsLib);
            build.QueryProjectDependency(lib, app, out int libNeedsApp);

            Assert.Equal(1u, count[0]);
            Assert.Same(lib, found[0]);
            Assert.Equal(1, appNeedsLib);
            Assert.Equal(0, libNeedsApp);
            Assert.Equal(new object[] { "Lib\\Lib.csproj" }, (object[])build.BuildDependencies.Item("App\\App.csproj").RequiredProjects);
        }

        [Fact]
        public void BuildDependencies_ChangesAreSavedWithTheSolution() {
            SolutionFixture fixture = SolutionFixture.Opened();
            EnvDTE.BuildDependency app = BuildOf(fixture).BuildDependencies.Item("App\\App.csproj");

            app.AddProject("Lib\\Lib.csproj");
            Assert.True(fixture.Solution.IsDirty);
            fixture.Solution.SaveSolutionFile();
            fixture.Solution.Close();
            fixture.Solution.Open("/src/Demo.sln");

            Assert.Equal(new[] { "build:Lib:Debug", "build:App:Debug" }, BuildAndLog(fixture));
            BuildOf(fixture).BuildDependencies.Item("App\\App.csproj").RemoveAllProjects();
            Assert.Empty((object[])BuildOf(fixture).BuildDependencies.Item("App\\App.csproj").RequiredProjects);

            static IEnumerable<string> BuildAndLog(SolutionFixture fixture) {
                BuildOf(fixture).Build();
                return fixture.Factory.Log.Entries.Where(x => x.StartsWith("build:", StringComparison.Ordinal));
            }
        }

        #endregion

        #region Sinks and build IDs

        [Fact]
        public void Unadvise_WithAnUnknownCookie_Fails() {
            SolutionBuild build = BuildOf(SolutionFixture.Opened());
            build.AdviseUpdateSolutionEvents3(new UpdateRecorder(), out uint cookie);

            Assert.Equal(0, build.UnadviseUpdateSolutionEvents3(cookie));
            Assert.NotEqual(0, build.UnadviseUpdateSolutionEvents3(cookie));
            Assert.NotEqual(0, build.UnadviseUpdateSolutionEvents(0));
        }

        [Fact]
        public void ConfigurationChange_RaisesBeforeAndAfter() {
            SolutionFixture fixture = SolutionFixture.Opened();
            SolutionBuild build = BuildOf(fixture);
            UpdateRecorder recorder = new();
            build.AdviseUpdateSolutionEvents3(recorder, out _);

            build.IsDebug = false;

            Assert.Equal(new[] { "BeforeCfg:Debug>Release", "AfterCfg:Debug>Release" }, recorder.Events);
        }

        [Fact]
        public void ReserveBuildID_CanBeUsedAgainAfterDispose() {
            SolutionBuild build = BuildOf(SolutionFixture.Opened());

            using (build.ReserveBuildID(20)) {
                Assert.Equal(20, build.BuildId);
            }
            using (build.ReserveBuildID(21)) {
                Assert.Equal(21, build.BuildId);
            }
            Assert.Equal(0, build.BuildId);
        }

        #endregion

        sealed class UpdateRecorder : IVsUpdateSolutionEvents2, IVsUpdateSolutionEvents3 {
            public List<string> Events { get; } = new();
            public bool CancelBegin { get; set; }

            public int UpdateSolution_Begin(ref int pfCancelUpdate) {
                Events.Add("Begin");
                pfCancelUpdate = CancelBegin ? 1 : 0;
                return 0;
            }

            public int UpdateSolution_Done(int fSucceeded, int fModified, int fCancelCommand) {
                Events.Add($"Done({fSucceeded},{fModified},{fCancelCommand})");
                return 0;
            }

            public int UpdateSolution_StartUpdate(ref int pfCancelUpdate) {
                Events.Add("StartUpdate");
                return 0;
            }

            public int UpdateSolution_Cancel() {
                Events.Add("Cancel");
                return 0;
            }

            public int OnActiveProjectCfgChange(IVsHierarchy pIVsHierarchy) => 0;

            public int UpdateProjectCfg_Begin(IVsHierarchy pHierProj, IVsCfg pCfgProj, IVsCfg pCfgSln, uint dwAction, ref int pfCancel) {
                Events.Add("ProjectBegin:" + ((FakeProject)pHierProj).Root.Name);
                return 0;
            }

            public int UpdateProjectCfg_Done(IVsHierarchy pHierProj, IVsCfg pCfgProj, IVsCfg pCfgSln, uint dwAction, int fSuccess, int fCancel) {
                Events.Add($"ProjectDone:{((FakeProject)pHierProj).Root.Name}:{fSuccess}");
                return 0;
            }

            public int OnBeforeActiveSolutionCfgChange(IVsCfg pOldActiveSlnCfg, IVsCfg pNewActiveSlnCfg) {
                Events.Add($"BeforeCfg:{Name(pOldActiveSlnCfg)}>{Name(pNewActiveSlnCfg)}");
                return 0;
            }

            public int OnAfterActiveSolutionCfgChange(IVsCfg pOldActiveSlnCfg, IVsCfg pNewActiveSlnCfg) {
                Events.Add($"AfterCfg:{Name(pOldActiveSlnCfg)}>{Name(pNewActiveSlnCfg)}");
                return 0;
            }

            static string Name(IVsCfg cfg) {
                cfg.get_DisplayName(out string name);
                return name;
            }
        }
    }
}
