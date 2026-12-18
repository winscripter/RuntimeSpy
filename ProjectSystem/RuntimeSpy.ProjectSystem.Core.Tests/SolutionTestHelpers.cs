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
using System.Reflection;
using Zio;
using Zio.FileSystems;

namespace RuntimeSpy.ProjectSystem.Core.Tests {
    /// <summary>
    /// An in-memory file system with a small solution, and a <see cref="Solution"/> to open it with.
    /// </summary>
    /// <remarks>
    /// <para>
    ///   /src/Demo.sln holds App (top level), a solution folder Libs with Lib inside it, and readme.md as
    ///   a solution item of Libs. /templates/Console.csproj is a single-file project template.
    /// </para>
    /// </remarks>
    sealed class SolutionFixture {
        public const string CSharp = "{9A19103F-16F7-4668-BE54-9A1E7A4F7556}";
        public const string VisualBasic = "{778DAE3C-4631-46EA-AA77-85C1314464D9}";
        public const string SolutionFolderType = "{2150E333-8FDC-42A3-9474-1A3956D46DE8}";

        public static readonly Guid AppId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        public static readonly Guid LibId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        public static readonly Guid LibsFolderId = Guid.Parse("33333333-3333-3333-3333-333333333333");

        public SolutionFixture(string? extraProjects = null, string? extraNesting = null) {
            FileSystem.CreateDirectory("/src/App");
            FileSystem.CreateDirectory("/src/Lib");
            FileSystem.CreateDirectory("/templates");
            FileSystem.WriteAllText("/src/App/App.csproj", "<Project />");
            FileSystem.WriteAllText("/src/Lib/Lib.csproj", "<Project />");
            FileSystem.WriteAllText("/src/readme.md", "hello");
            FileSystem.WriteAllText("/templates/Console.csproj", "<Project Template=\"true\" />");
            FileSystem.WriteAllText("/src/Demo.sln", BuildSln(extraProjects, extraNesting));

            Factory = new FakeProjectFactory(FileSystem);
            ProjectFactoryCatalog catalog = new(new[] {
                new Lazy<IVsProjectFactory, ProjectFactoryMetadata>(() => Factory, new ProjectFactoryMetadata(Guid.Parse(CSharp), "csproj", "CSharp", "/templates", "/templates"))
            });
            Solution = new TestSolution(new FileEntry(FileSystem, "/src/Demo.sln"), DteProxy.Create(), Ui, catalog);
            ((IVsSolution)Solution).AdviseSolutionEvents(Events, out uint cookie);
            EventsCookie = cookie;
        }

        public MemoryFileSystem FileSystem { get; } = new();
        public FakeProjectFactory Factory { get; }
        public RecordingUi Ui { get; } = new();
        public TestSolution Solution { get; }
        public EventRecorder Events { get; } = new();
        public uint EventsCookie { get; }

        /// <summary>
        /// Creates the fixture and opens /src/Demo.sln.
        /// </summary>
        public static SolutionFixture Opened(string? extraProjects = null, string? extraNesting = null) {
            SolutionFixture fixture = new(extraProjects, extraNesting);
            fixture.Solution.Open("/src/Demo.sln");
            return fixture;
        }

        public static string ProjectEntry(string typeGuid, string name, string path, Guid id) {
            return $"Project(\"{typeGuid}\") = \"{name}\", \"{path}\", \"{id.ToString("B").ToUpperInvariant()}\"\r\nEndProject\r\n";
        }

        static string BuildSln(string? extraProjects, string? extraNesting) {
            return "Microsoft Visual Studio Solution File, Format Version 12.00\r\n"
                + "# Visual Studio Version 16\r\n"
                + "VisualStudioVersion = 16.0.30000.0\r\n"
                + "MinimumVisualStudioVersion = 10.0.40219.1\r\n"
                + ProjectEntry(CSharp, "App", "App\\App.csproj", AppId)
                + $"Project(\"{SolutionFolderType}\") = \"Libs\", \"Libs\", \"{LibsFolderId.ToString("B").ToUpperInvariant()}\"\r\n"
                + "\tProjectSection(SolutionItems) = preProject\r\n"
                + "\t\treadme.md = readme.md\r\n"
                + "\tEndProjectSection\r\n"
                + "EndProject\r\n"
                + ProjectEntry(CSharp, "Lib", "Lib\\Lib.csproj", LibId)
                + (extraProjects ?? string.Empty)
                + "Global\r\n"
                + "\tGlobalSection(SolutionConfigurationPlatforms) = preSolution\r\n"
                + "\t\tDebug|Any CPU = Debug|Any CPU\r\n"
                + "\tEndGlobalSection\r\n"
                + "\tGlobalSection(NestedProjects) = preSolution\r\n"
                + $"\t\t{LibId.ToString("B").ToUpperInvariant()} = {LibsFolderId.ToString("B").ToUpperInvariant()}\r\n"
                + (extraNesting ?? string.Empty)
                + "\tEndGlobalSection\r\n"
                + "EndGlobal\r\n";
        }

        public SolutionItemNode NodeOf(Guid projectID) => Solution.FindProjectNode(projectID) ?? throw new InvalidOperationException($"No project {projectID}");

        public static int Count(IEnumHierarchies enumerator) {
            int count = 0;
            IVsHierarchy[] one = new IVsHierarchy[1];
            while (enumerator.Next(1, one, out uint fetched) == 0 && fetched == 1) {
                count++;
            }
            return count;
        }
    }

    sealed class TestSolution : Solution {
        public TestSolution(FileEntry fileEntry, IPsDTE dte, IProjectSystemUtilityService ui, ProjectFactoryCatalog catalog) : base(fileEntry, dte, ui, catalog) {
        }

        public int UserOptionsWritten { get; private set; }

        public override int WriteUserOptsFile() {
            UserOptionsWritten++;
            return 0;
        }
    }

    /// <summary>
    /// The project hierarchy the fake factory makes. It implements IVsProject so the solution can ask
    /// it for its project file, as it does with real projects.
    /// </summary>
    sealed class FakeProject : VSHierarchy, IVsProject {
        public FakeProject(string name, string file) : base(name) => File = file;

        public string File { get; }

        public int GetMkDocument(uint itemid, out string pbstrMkDocument) {
            pbstrMkDocument = File;
            return 0;
        }

        public int IsDocumentInProject(string pszMkDocument, out int pfFound, VSDOCUMENTPRIORITY[] pdwPriority, out uint pitemid) {
            pfFound = 0;
            pitemid = 0;
            return 0;
        }

        public int OpenItem(uint itemid, ref Guid rguidLogicalView, nint punkDocDataExisting, out IVsWindowFrame ppWindowFrame) {
            ppWindowFrame = null!;
            return 0;
        }

        public int GetItemContext(uint itemid, out Microsoft.VisualStudio.OLE.Interop.IServiceProvider ppSP) {
            ppSP = null!;
            return 0;
        }

        public int GenerateUniqueItemName(uint itemidLoc, string pszExt, string pszSuggestedRoot, out string pbstrItemName) {
            pbstrItemName = string.Empty;
            return 0;
        }

        public int AddItem(uint itemidLoc, VSADDITEMOPERATION dwAddItemOperation, string pszItemName, uint cFilesToOpen, string[] rgpszFilesToOpen, nint hwndDlgOwner, VSADDRESULT[] pResult) => 0;
    }

    sealed class FakeProjectFactory : VSProjectFactory {
        public FakeProjectFactory(IFileSystem fileSystem) : base(fileSystem, "csproj") {
        }

        public int Opened { get; private set; }

        protected override object OpenProject(UPath projectFile, string projectName, uint createFlags) {
            Opened++;
            return new FakeProject(projectName, projectFile.ToString());
        }
    }

    sealed class RecordingUi : IProjectSystemUtilityService {
        public List<VSHierarchyNode>? LastUnsaved { get; private set; }

        public void ShowSaveAllChanges(IEnumerable<VSHierarchyNode> unsavedFilesAndProjects, Action onSave, Action onDontSave, Action onCancel) {
            LastUnsaved = unsavedFilesAndProjects.ToList();
            onSave();
        }

        public void ShowNewProjectDialog(string? title, string? templateDirectory, string? expand, string? select, uint flags, Action<string, string, string> onCreate) {
        }

        public void ShowOpenSolutionDialog(string? startDirectory, bool defaultToAllProjectsFilter, Action<string> onOpen) {
        }

        public void ShowBrowseForProject(string? title, string? startDirectory, Guid preferredProjectType, Action<string> onSelected) {
        }
    }

    sealed class EventRecorder : IVsSolutionEvents {
        public int ProjectsOpened;
        public int ProjectsClosed;
        public int ProjectsLoaded;
        public int ProjectsUnloaded;
        public int SolutionsOpened;
        public int SolutionsClosed;
        public bool CancelProjectClose;

        public int OnAfterOpenProject(IVsHierarchy pHierarchy, int fAdded) {
            ProjectsOpened++;
            return 0;
        }

        public int OnQueryCloseProject(IVsHierarchy pHierarchy, int fRemoving, ref int pfCancel) {
            pfCancel = CancelProjectClose ? 1 : 0;
            return 0;
        }

        public int OnBeforeCloseProject(IVsHierarchy pHierarchy, int fRemoved) {
            ProjectsClosed++;
            return 0;
        }

        public int OnAfterLoadProject(IVsHierarchy pStubHierarchy, IVsHierarchy pRealHierarchy) {
            ProjectsLoaded++;
            return 0;
        }

        public int OnQueryUnloadProject(IVsHierarchy pRealHierarchy, ref int pfCancel) => 0;

        public int OnBeforeUnloadProject(IVsHierarchy pRealHierarchy, IVsHierarchy pStubHierarchy) {
            ProjectsUnloaded++;
            return 0;
        }

        public int OnAfterOpenSolution(object pUnkReserved, int fNewSolution) {
            SolutionsOpened++;
            return 0;
        }

        public int OnQueryCloseSolution(object pUnkReserved, ref int pfCancel) => 0;
        public int OnBeforeCloseSolution(object pUnkReserved) => 0;

        public int OnAfterCloseSolution(object pUnkReserved) {
            SolutionsClosed++;
            return 0;
        }
    }

    /// <summary>
    /// A DTE that only tracks whether a solution is open; every other member returns a default value.
    /// </summary>
    public class DteProxy : DispatchProxy {
        bool open;

        public static IPsDTE Create() => DispatchProxy.Create<IPsDTE, DteProxy>();

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) {
            switch (targetMethod!.Name) {
                case "get_IsSolutionOpen":
                    return open;
                case "set_IsSolutionOpen":
                    open = (bool)args![0]!;
                    return null;
                case "NotifySolutionOpen":
                    open = true;
                    return null;
                case "CloseSolution":
                    open = false;
                    return null;
            }
            Type type = targetMethod.ReturnType;
            return type.IsValueType && type != typeof(void) ? Activator.CreateInstance(type) : null;
        }
    }
}
