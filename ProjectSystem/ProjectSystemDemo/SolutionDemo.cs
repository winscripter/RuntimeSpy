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

using EnvDTE80;
using Microsoft.VisualStudio.Shell.Interop;
using RuntimeSpy.ProjectSystem.Core;
using Spectre.Console;
using System.Reflection;
using Zio;
using Zio.FileSystems;

namespace ProjectSystemDemo {
    /// <summary>
    /// Opens a solution with the project system and shows what it sees: the solution tree (projects with
    /// their own nested hierarchies, a solution folder, a solution item), the configurations, and a build
    /// followed by a launch of the startup project.
    /// </summary>
    /// <remarks>
    /// Everything lives in an in-memory file system, like the IDE's virtual disk; nothing on the host is read
    /// or written.
    /// </remarks>
    static class SolutionDemo {
        const string CSharpSdk = "{9A19103F-16F7-4668-BE54-9A1E7A4F7556}";

        public static async Task RunAsync() {
            MemoryFileSystem fileSystem = CreateSampleSolution();
            ConsoleUtilityService ui = new();
            DemoProjectFactory factory = new(fileSystem, ui);
            ProjectFactoryCatalog catalog = new([
                new Lazy<IVsProjectFactory, ProjectFactoryMetadata>(() => factory, new ProjectFactoryMetadata(Guid.Parse(CSharpSdk), "csproj", "CSharp"))
            ]);

            DemoSolution solution = new(new FileEntry(fileSystem, "/repos/Demo/Demo.sln"), DemoDte.Create(), ui, catalog);
            await solution.OpenAsync("/repos/Demo/Demo.sln");

            AnsiConsole.Write(new Rule("[yellow]Solution Explorer[/]").LeftJustified());
            AnsiConsole.Write(RenderSolution(solution));
            AnsiConsole.WriteLine();

            AnsiConsole.Write(new Rule("[yellow]Configurations[/]").LeftJustified());
            AnsiConsole.Write(RenderConfigurations((RuntimeSpy.ProjectSystem.Core.SolutionBuild)solution.SolutionBuild));
            AnsiConsole.WriteLine();

            AnsiConsole.Write(new Rule("[yellow]Build and run (Ctrl+F5)[/]").LeftJustified());
            RuntimeSpy.ProjectSystem.Core.SolutionBuild build = (RuntimeSpy.ProjectSystem.Core.SolutionBuild)solution.SolutionBuild;
            build.StartupProject = solution.ProjectNodes.First(x => x.Name == "App");
            bool built = await build.BuildAsync();
            AnsiConsole.MarkupLine(built ? "[green]Build succeeded.[/]" : "[red]Build failed.[/]");
            build.DebugLaunch((uint)__VSDBGLAUNCHFLAGS.DBGLAUNCH_NoDebug);
            AnsiConsole.WriteLine();

            AnsiConsole.Write(new Rule("[yellow]Adding a class and saving[/]").LeftJustified());
            DemoProject app = factory.Created.First(x => x.Name == "App");
            fileSystem.WriteAllText("/repos/Demo/App/Greeter.cs", "class Greeter { }");
            app.ProjectItems.AddFromFile("/repos/Demo/App/Greeter.cs");
            app.Save();
            await solution.SaveAsync();
            AnsiConsole.MarkupLine("Greeter.cs is a default item of the SDK-style project, so App.csproj does not list it:");
            AnsiConsole.Write(new Panel(Markup.Escape(fileSystem.ReadAllText("/repos/Demo/App/App.csproj"))).Header("App.csproj").RoundedBorder());

            Console.Write("Press Enter to go back.");
            Console.ReadLine();
        }

        /// <summary>
        /// A solution with App (depending on Lib) at the top, and Lib plus a solution item in a "Libraries" folder.
        /// </summary>
        static MemoryFileSystem CreateSampleSolution() {
            MemoryFileSystem fs = new();
            fs.CreateDirectory("/repos/Demo/App/Properties");
            fs.CreateDirectory("/repos/Demo/Lib/Models");
            fs.WriteAllText("/repos/Demo/App/App.csproj",
                """
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <OutputType>Exe</OutputType>
                    <TargetFramework>net10.0</TargetFramework>
                  </PropertyGroup>
                  <ItemGroup>
                    <ProjectReference Include="..\Lib\Lib.csproj" />
                  </ItemGroup>
                </Project>
                """);
            fs.WriteAllText("/repos/Demo/App/Program.cs", "System.Console.WriteLine(\"Hello!\");");
            fs.WriteAllText("/repos/Demo/App/Properties/launchSettings.json", "{ }");
            fs.WriteAllText("/repos/Demo/Lib/Lib.csproj",
                """
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <TargetFramework>net10.0</TargetFramework>
                  </PropertyGroup>
                </Project>
                """);
            fs.WriteAllText("/repos/Demo/Lib/Models/User.cs", "public class User { }");
            fs.WriteAllText("/repos/Demo/Lib/Strings.resx", "<root />");
            fs.WriteAllText("/repos/Demo/README.md", "# Demo");
            fs.WriteAllText("/repos/Demo/Demo.sln",
                """
                Microsoft Visual Studio Solution File, Format Version 12.00
                # Visual Studio Version 16
                VisualStudioVersion = 16.0.30000.0
                MinimumVisualStudioVersion = 10.0.40219.1
                Project("{9A19103F-16F7-4668-BE54-9A1E7A4F7556}") = "App", "App\App.csproj", "{1F0E2D3C-0000-4000-8000-000000000001}"
                	ProjectSection(ProjectDependencies) = postProject
                		{1F0E2D3C-0000-4000-8000-000000000002} = {1F0E2D3C-0000-4000-8000-000000000002}
                	EndProjectSection
                EndProject
                Project("{2150E333-8FDC-42A3-9474-1A3956D46DE8}") = "Libraries", "Libraries", "{1F0E2D3C-0000-4000-8000-000000000003}"
                	ProjectSection(SolutionItems) = preProject
                		README.md = README.md
                	EndProjectSection
                EndProject
                Project("{9A19103F-16F7-4668-BE54-9A1E7A4F7556}") = "Lib", "Lib\Lib.csproj", "{1F0E2D3C-0000-4000-8000-000000000002}"
                EndProject
                Global
                	GlobalSection(SolutionConfigurationPlatforms) = preSolution
                		Debug|Any CPU = Debug|Any CPU
                		Release|Any CPU = Release|Any CPU
                	EndGlobalSection
                	GlobalSection(NestedProjects) = preSolution
                		{1F0E2D3C-0000-4000-8000-000000000002} = {1F0E2D3C-0000-4000-8000-000000000003}
                	EndGlobalSection
                EndGlobal

                """.Replace("\n", "\r\n"));
            return fs;
        }

        #region Rendering

        static Tree RenderSolution(Solution solution) {
            Tree tree = new($"[bold]Solution '{Markup.Escape(solution.SolutionName)}'[/] ({solution.ProjectNodes.Count()} projects)");
            foreach (VSHierarchyNode child in solution.VSHierarchy.Root.Children) {
                AddSolutionNode(tree.AddNode(Label(child)), child);
            }
            return tree;

            static void AddSolutionNode(TreeNode parent, VSHierarchyNode node) {
                // A project's own files live in its nested hierarchy, not in the solution's tree.
                if (node is SolutionItemNode { IsProject: true, ExternalObject: Project project }) {
                    foreach (VSHierarchyNode item in project.Hierarchy.Root.Children) {
                        AddProjectNode(parent.AddNode(Label(item)), item);
                    }
                    return;
                }
                foreach (VSHierarchyNode child in node.Children) {
                    AddSolutionNode(parent.AddNode(Label(child)), child);
                }
            }

            static void AddProjectNode(TreeNode parent, VSHierarchyNode node) {
                foreach (VSHierarchyNode child in node.Children) {
                    AddProjectNode(parent.AddNode(Label(child)), child);
                }
            }
        }

        static string Label(VSHierarchyNode node) {
            string name = Markup.Escape(node.Name);
            return node switch {
                SolutionItemNode { IsProject: true } => $"[aqua]{name}[/] [grey](project)[/]",
                SolutionItemNode { IsFolder: true } => $"[yellow]{name}[/] [grey](solution folder)[/]",
                SolutionItemNode { IsFile: true } => $"{name} [grey](solution item)[/]",
                ProjectItemNode { IsFolder: true } => $"[yellow]{name}[/]",
                ProjectItemNode file => $"{name} [grey]({Markup.Escape(file.Item?.ItemType ?? "?")}{(file.Item?.IsImplicit == true ? ", default item" : string.Empty)})[/]",
                _ => name,
            };
        }

        static Table RenderConfigurations(RuntimeSpy.ProjectSystem.Core.SolutionBuild build) {
            Table table = new Table().AddColumn("Solution configuration").AddColumn("Project").AddColumn("Builds as").AddColumn("Build");
            SolutionConfigurationDTE active = (SolutionConfigurationDTE)build.ActiveConfiguration;
            foreach (SolutionConfigurationDTE configuration in build.SolutionConfigurations) {
                string name = Markup.Escape($"{configuration.Name}|{configuration.PlatformName}") + (configuration == active ? " [green](active)[/]" : string.Empty);
                foreach (EnvDTE.SolutionContext context in configuration.SolutionContexts) {
                    table.AddRow(name, Markup.Escape(context.ProjectName), Markup.Escape($"{context.ConfigurationName}|{context.PlatformName}"), context.ShouldBuild ? "yes" : "no");
                    name = string.Empty;
                }
            }
            return table;
        }

        #endregion

        #region The pieces a host provides

        sealed class DemoSolution : Solution {
            public DemoSolution(FileEntry fileEntry, IPsDTE dte, IProjectSystemUtilityService ui, ProjectFactoryCatalog catalog) : base(fileEntry, dte, ui, catalog) {
            }

            public override int WriteUserOptsFile() => 0;
        }

        /// <summary>
        /// A C# project. Its "build" and "launch" just print what a real project type would do in the VM.
        /// </summary>
        sealed class DemoProject : MSBuildProject {
            public DemoProject(UPath projectFile, IFileSystem fileSystem, IProjectSystemUtilityService ui) : base(projectFile, fileSystem, ui) {
            }

            public override string Kind => ProjectGuids.CSharpSdkBased;

            protected override bool CanBuild => true;

            protected override async Task<bool> BuildAsync(ProjectBuildRequest request, CancellationToken cancellationToken) {
                AnsiConsole.MarkupLine($"  {request.Kind} [aqua]{Markup.Escape(Name)}[/] ({Markup.Escape(request.Configuration)}|{Markup.Escape(request.Platform)}): {Model.Items.Count(x => x.ItemType == ProjectItemTypes.Compile)} source file(s)");
                await Task.Delay(150, cancellationToken);
                return true;
            }

            protected override bool CanLaunch(string configuration, string platform) => Model.GetProperty("OutputType") == "Exe";

            protected override int Launch(string configuration, string platform, uint launchFlags) {
                bool debugging = (launchFlags & (uint)__VSDBGLAUNCHFLAGS.DBGLAUNCH_NoDebug) == 0;
                AnsiConsole.MarkupLine($"  Starting [aqua]{Markup.Escape(Name)}[/] ({configuration}|{platform}) {(debugging ? "with" : "without")} the debugger.");
                return 0;
            }
        }

        sealed class DemoProjectFactory : VSProjectFactory {
            readonly IProjectSystemUtilityService ui;

            public DemoProjectFactory(IFileSystem fileSystem, IProjectSystemUtilityService ui) : base(fileSystem, "csproj") => this.ui = ui;

            public List<DemoProject> Created { get; } = [];

            protected override object OpenProject(UPath projectFile, string projectName, uint createFlags) {
                DemoProject project = new(projectFile, FileSystem, ui);
                project.Load();
                Created.Add(project);
                return project;
            }
        }

        /// <summary>
        /// The windows the project system asks the host for. A console has none, so it just says what it would show.
        /// </summary>
        sealed class ConsoleUtilityService : IProjectSystemUtilityService {
            public void ShowSaveAllChanges(IEnumerable<VSHierarchyNode> unsavedFilesAndProjects, Action onSave, Action onDontSave, Action onCancel) => onSave();
            public void ShowNewProjectDialog(string? title, string? templateDirectory, string? expand, string? select, uint flags, Action<string, string, string> onCreate) { }
            public void ShowOpenSolutionDialog(string? startDirectory, bool defaultToAllProjectsFilter, Action<string> onOpen) { }
            public void ShowBrowseForProject(string? title, string? startDirectory, Guid preferredProjectType, Action<string> onSelected) { }
            public void ShowAddProjectItemDialog(AddProjectItemDialogOptions options, Action<AddProjectItemDialogResult> onAdd) { }

            public IVsWindowFrame? OpenDocument(string path, Guid editorType, string? physicalView, Guid logicalView) {
                AnsiConsole.MarkupLine($"  (would open [underline]{Markup.Escape(path)}[/] in an editor)");
                return null;
            }
        }

        /// <summary>
        /// A DTE that only tracks whether a solution is open; the console has no other IDE parts.
        /// </summary>
        public class DemoDte : DispatchProxy {
            bool open;

            public static IPsDTE Create() => Create<IPsDTE, DemoDte>();

            protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) {
                switch (targetMethod!.Name) {
                    case "get_IsSolutionOpen": return open;
                    case "set_IsSolutionOpen": open = (bool)args![0]!; return null;
                    case "NotifySolutionOpen": open = true; return null;
                    case "CloseSolution": open = false; return null;
                }
                Type type = targetMethod.ReturnType;
                return type.IsValueType && type != typeof(void) ? Activator.CreateInstance(type) : null;
            }
        }

        #endregion
    }
}
