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

using RuntimeSpy.DecompilerProjects.Managed.Decompilation.Analysis;
using RuntimeSpy.Text.Razor;
using RuntimeSpy.UI.Razor.Iron;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    /// <summary>
    /// Something to decompile, for <see cref="DecompilerService.OpenAsync"/>.
    /// </summary>
    public sealed class DecompilationTarget {
        /// <summary>
        /// Identifies the code, language included. Opening the same one again shows what is there.
        /// </summary>
        public required string Id { get; init; }

        /// <summary>
        /// The name for the tab.
        /// </summary>
        public required string Name { get; init; }
        public required DecompilationLanguage Language { get; init; }

        /// <summary>
        /// Creates the request. Called when the tab is there, as finding the files takes a moment.
        /// </summary>
        public required Func<DecompilationRequest> CreateRequest { get; init; }

        /// <inheritdoc cref="DecompilationDocument.Follow"/>
        public Func<CodeReference, DecompilationTab, bool, Task>? Follow { get; init; }

        /// <inheritdoc cref="DecompilationDocument.RevealToken"/>
        public int RevealToken { get; init; }

        /// <inheritdoc cref="DecompilationDocument.RevealUse"/>
        public (string Path, int Token)? RevealUse { get; init; }

        /// <inheritdoc cref="DecompilationDocument.Analyze"/>
        public Func<CodeReference, Task>? Analyze { get; init; }
    }

    /// <summary>
    /// The windows decompilation needs from the IDE.
    /// </summary>
    public interface IDecompilerHost {
        /// <summary>
        /// Shows a document in a tab, straight away, and follows its state. If that tab shows it already, the tab is just selected.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <param name="newTab">Whether it gets a tab of its own. Otherwise it replaces what <paramref name="tab"/> shows.</param>
        /// <param name="tab">The tab to use, or null for the shared one.</param>
        /// <returns>False if the tab shows a document with the same ID already; that one stays.</returns>
        Task<bool> ShowAsync(DecompilationDocument document, bool newTab, DecompilationTab? tab = null);

        /// <summary>
        /// Shows a warning with Yes and No.
        /// </summary>
        /// <returns>Whether the user chose Yes.</returns>
        Task<bool> ConfirmAsync(string message);

        /// <summary>
        /// Shows a warning that does not get in the way, and goes away by itself.
        /// </summary>
        void Warn(string message);

        /// <summary>
        /// Shows a window with the assemblies that an assembly needs and that were not found.
        /// </summary>
        /// <param name="assemblyName">The file name of the assembly.</param>
        /// <param name="find">Finds the missing assemblies.</param>
        /// <param name="add">Lets the user add an assembly to the project, then calls its argument.</param>
        Task ShowMissingAssembliesAsync(string assemblyName, Func<IReadOnlyList<MissingAssembly>> find, Action<Action> add);

        /// <summary>
        /// Shows the Analyzer window.
        /// </summary>
        /// <param name="analyzer">What it shows.</param>
        Task ShowAnalyzerAsync(AnalyzerTree analyzer);
    }

    /// <summary>
    /// Shows decompiled code in document tabs of iron.
    /// </summary>
    public sealed class IronDecompilerHost : IDecompilerHost {
        const string SHARED_TAB = "decompiled";

        readonly Dictionary<string, DecompilationTab> tabs = [];
        readonly IronRuntime iron;
        readonly Func<Task<TextEditorHost>> getEditor;

        /// <param name="iron">The windows of the IDE.</param>
        /// <param name="getEditor">Gets the text editor that shows the code.</param>
        public IronDecompilerHost(IronRuntime iron, Func<Task<TextEditorHost>> getEditor) {
            this.iron = iron;
            this.getEditor = getEditor;
        }

        public async Task<bool> ShowAsync(DecompilationDocument document, bool newTab, DecompilationTab? tab = null) {
            string id = newTab ? document.Id : tabs.FirstOrDefault(x => x.Value == tab).Key ?? SHARED_TAB;
            if (tabs.TryGetValue(id, out tab) && iron.Documents.TryGet(id, out IronDocumentTab? open)) {
                bool isShown = tab.Document.Id == document.Id && tab.Document.State is not (DecompilationState.Failed or DecompilationState.Canceled);
                if (!isShown) {
                    tab.Show(document);
                } else if (tab.Document.FindRevealedLine(document) is int line && line != tab.Line) {
                    tab.JumpTo(line);
                }
                await open.SelectAsync();
                return !isShown;
            }

            tab = new DecompilationTab(document);
            tabs[id] = tab;
            IronDocumentTab window = await iron.Documents.OpenAsync<DecompilationTabView>(id, document.Title, new Dictionary<string, object?> {
                [nameof(DecompilationTabView.Tab)] = tab,
                [nameof(DecompilationTabView.GetEditor)] = getEditor,
                // Clicking through the tree leaves the focus there.
                [nameof(DecompilationTabView.AutoFocus)] = newTab
            });
            window.Closed += (sender, e) => OnClosed();
            tab.Replaced += () => _ = window.SetTitleAsync(tab.Document.Title);
            tab.Canceled += () => _ = window.CloseAsync();
            if (window.IsClosed) {
                OnClosed();
            } else if (tab.Document.State == DecompilationState.Canceled) {
                await window.CloseAsync();
            } else if (tab.Document != document) {
                await window.SetTitleAsync(tab.Document.Title);     // replaced while the tab was opening
            }
            return true;

            void OnClosed() {
                if (tabs.GetValueOrDefault(id) == tab) {
                    tabs.Remove(id);
                }
                tab.Close();
            }
        }

        public async Task<bool> ConfirmAsync(string message) {
            return await iron.ShowMessageBoxAsync(message, "RuntimeSpy", IronMessageBoxButtons.YesNo, IronMessageBoxIcon.Warning) == IronDialogResult.Yes;
        }

        public void Warn(string message) => iron.Notifications.ShowWarning(message);

        public Task ShowMissingAssembliesAsync(string assemblyName, Func<IReadOnlyList<MissingAssembly>> find, Action<Action> add) {
            return iron.CreateWindowAsync<MissingAssembliesView>(new IronWindowOptions {
                Title = $"Missing Assemblies - {assemblyName}",
                Width = 560,
                Height = 380,
                IsToolWindow = true,
                CanMinimize = false
            }, new Dictionary<string, object?> {
                [nameof(MissingAssembliesView.Find)] = find,
                [nameof(MissingAssembliesView.Add)] = add
            });
        }

        public Task ShowAnalyzerAsync(AnalyzerTree analyzer) {
            const string id = "analyzer";
            return iron.Dock.TryGet(id, out IronToolWindow? window)
                ? window.ShowAsync()
                : iron.Dock.AddAsync<AnalyzerView>(id, "Analyzer", IronDockSide.Bottom, new Dictionary<string, object?> { [nameof(AnalyzerView.Tree)] = analyzer });
        }
    }

    /// <summary>
    /// Opens decompilations: shows the tab first, then does the work.
    /// </summary>
    public sealed class DecompilerService {
        const string MISSING_ASSEMBLIES = "This assembly depends on other assemblies that you haven't referenced. Decompilation may be incorrect. "
            + "To fix, right click on the assembly, select \"View missing assemblies\", then add them to the Assemblies list and try again.";

        readonly IDecompilerEngine engine;
        readonly IDecompilerHost host;

        public DecompilerService(IDecompilerEngine engine, IDecompilerHost host) {
            this.engine = engine;
            this.host = host;
        }

        /// <summary>
        /// What the Analyzer window shows.
        /// </summary>
        public AnalyzerTree Analyzer { get; } = new();

        /// <summary>
        /// Shows the Analyzer window.
        /// </summary>
        public Task ShowAnalyzerAsync() => host.ShowAnalyzerAsync(Analyzer);

        /// <summary>
        /// Shows a type or member in the Analyzer window, where the user picks what to find out about it.
        /// </summary>
        /// <param name="source">Where it comes from.</param>
        /// <param name="path">The path of its assembly.</param>
        /// <param name="token">Its metadata token.</param>
        /// <param name="title">Its name, until more is known.</param>
        /// <returns>A task that completes when it is ready.</returns>
        public async Task AnalyzeAsync(IAnalyzerSource source, string path, int token, string title) {
            Task added = Analyzer.AddAsync(source, path, token, title);
            await ShowAnalyzerAsync();
            await added;
        }

        /// <summary>
        /// Runs an analysis. See <see cref="IDecompilerEngine.AnalyzeAsync"/>.
        /// </summary>
        internal Task<AnalysisResult> RunAsync(AnalysisRequest request, Action<string> reportStep, CancellationToken cancellationToken) {
            return engine.AnalyzeAsync(request, reportStep, cancellationToken);
        }

        /// <summary>
        /// Shows the assemblies that an assembly needs and that were not found. See <see cref="IDecompilerHost.ShowMissingAssembliesAsync"/>.
        /// </summary>
        public Task ShowMissingAssembliesAsync(string assemblyName, Func<IReadOnlyList<MissingAssembly>> find, Action<Action> add) {
            return host.ShowMissingAssembliesAsync(assemblyName, find, add);
        }

        // The comments ILSpy leaves in C# where it had to guess. Most code does not use every reference, so a missing
        // one does not matter without them.
        static bool IsAffected(string text) {
            return text.Contains("or missing references)", StringComparison.Ordinal)
                || text.Contains("Could not decode attribute arguments", StringComparison.Ordinal);
        }

        /// <summary>
        /// Decompiles something in a tab.
        /// </summary>
        /// <param name="target">What to decompile.</param>
        /// <param name="newTab">Whether to use a new tab, instead of <paramref name="tab"/>.</param>
        /// <param name="tab">The tab to use, or null for the one decompilations share.</param>
        /// <returns>A task that completes when the decompilation is over, however it ended.</returns>
        public async Task OpenAsync(DecompilationTarget target, bool newTab, DecompilationTab? tab = null) {
            string title = $"{target.Name} [{(target.Language == DecompilationLanguage.IL ? "IL" : "C#")}]";
            DecompilationRequest? request = null;
            DecompilationDocument document = null!;
            document = new DecompilationDocument(target.Id, title, target.Language, DecompileAsync, host.ConfirmAsync) {
                Follow = target.Follow,
                RevealToken = target.RevealToken,
                RevealUse = target.RevealUse,
                Analyze = target.Analyze
            };
            if (await host.ShowAsync(document, newTab, tab)) {
                await document.RunAsync();
                if (document is { State: DecompilationState.Completed, Text: string text } && request!.Missing.Count > 0 && IsAffected(text)) {
                    host.Warn(MISSING_ASSEMBLIES);
                }
            }

            async Task<DecompiledCode> DecompileAsync(CancellationToken cancellationToken) {
                await Task.Delay(1, cancellationToken);     // lets the browser draw the tab
                document.SetStep("Finding referenced assemblies...");
                await Task.Delay(1, cancellationToken);
                return await engine.DecompileAsync(request = target.CreateRequest(), document.SetStep, cancellationToken);
            }
        }
    }
}
