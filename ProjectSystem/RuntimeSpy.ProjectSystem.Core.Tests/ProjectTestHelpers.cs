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
using Zio;
using Zio.FileSystems;

namespace RuntimeSpy.ProjectSystem.Core.Tests {
    /// <summary>
    /// A C# project for tests: MSBuildProject with a recording build and launch.
    /// </summary>
    sealed class TestCSharpProject : MSBuildProject {
        public TestCSharpProject(UPath projectFile, IFileSystem fileSystem, IProjectSystemUtilityService utilityService) : base(projectFile, fileSystem, utilityService) {
        }

        public override string Kind => ProjectGuids.CSharpSdkBased;

        public List<string> Log { get; } = new();

        /// <summary>
        /// When set, builds finish only when the test completes this source.
        /// </summary>
        public TaskCompletionSource<bool>? PendingBuild { get; set; }

        protected override bool CanBuild => true;

        protected override Task<bool> BuildAsync(ProjectBuildRequest request, CancellationToken cancellationToken) {
            Log.Add($"{request.Kind}:{request.Configuration}|{request.Platform}");
            return PendingBuild?.Task ?? Task.FromResult(true);
        }

        protected override bool CanLaunch(string configuration, string platform) => true;

        protected override int Launch(string configuration, string platform, uint launchFlags) {
            Log.Add($"Launch:{configuration}|{platform}:{launchFlags}");
            return 0;
        }
    }

    sealed class TestCSharpProjectFactory : VSProjectFactory {
        readonly IProjectSystemUtilityService ui;

        public TestCSharpProjectFactory(IFileSystem fileSystem, IProjectSystemUtilityService ui) : base(fileSystem, "csproj") => this.ui = ui;

        public List<TestCSharpProject> Created { get; } = new();

        protected override object OpenProject(UPath projectFile, string projectName, uint createFlags) {
            TestCSharpProject project = new(projectFile, FileSystem, ui);
            project.Load();
            Created.Add(project);
            return project;
        }
    }

    /// <summary>
    /// A file system with an SDK-style project /p/App/App.csproj and a few files around it.
    /// </summary>
    sealed class ProjectFixture {
        public const string SdkProject = "<Project Sdk=\"Microsoft.NET.Sdk\">\r\n  <PropertyGroup>\r\n    <TargetFramework>net10.0</TargetFramework>\r\n    <RootNamespace>App</RootNamespace>\r\n  </PropertyGroup>\r\n</Project>\r\n";

        public ProjectFixture(string projectXml = SdkProject, string projectFile = "/p/App/App.csproj") {
            FileSystem.CreateDirectory("/p/App/Models");
            FileSystem.CreateDirectory("/p/App/bin/Debug");
            FileSystem.CreateDirectory("/p/App/obj");
            FileSystem.CreateDirectory("/p/App/.vs");
            FileSystem.CreateDirectory("/p/Shared");
            FileSystem.WriteAllText(projectFile, projectXml);
            FileSystem.WriteAllText("/p/App/Program.cs", "class Program {}");
            FileSystem.WriteAllText("/p/App/Models/User.cs", "class User {}");
            FileSystem.WriteAllText("/p/App/Strings.resx", "<root />");
            FileSystem.WriteAllText("/p/App/readme.txt", "hello");
            FileSystem.WriteAllText("/p/App/bin/Debug/App.dll", "binary");
            FileSystem.WriteAllText("/p/App/obj/Generated.cs", "class Generated {}");
            FileSystem.WriteAllText("/p/App/.vs/state.json", "{}");
            FileSystem.WriteAllText("/p/App/App.csproj.user", "<Project />");
            FileSystem.WriteAllText("/p/Shared/Common.cs", "class Common {}");
            Project = new TestCSharpProject(projectFile, FileSystem, Ui);
            Project.Load();
        }

        public MemoryFileSystem FileSystem { get; } = new();
        public RecordingUi Ui { get; } = new();
        public TestCSharpProject Project { get; }

        public string ProjectXml => FileSystem.ReadAllText(Project.ProjectFile);

        public ProjectItemNode Node(string path) => Project.FindNode(path) ?? throw new InvalidOperationException($"No item {path}");

        /// <summary>
        /// Loads the project file again, into a new project object.
        /// </summary>
        public TestCSharpProject Reload() {
            TestCSharpProject project = new(Project.ProjectFile, FileSystem, Ui);
            project.Load();
            return project;
        }
    }
}
