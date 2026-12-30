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

using RuntimeSpy.DecompilerProjects.Managed.Decompilation;
using RuntimeSpy.DecompilerProjects.Managed.Decompilation.Analysis;
using System.Reflection.Metadata.Ecma335;
using System.Xml.Linq;

namespace RuntimeSpy.ProjectSystem.Core.Tests {
    /// <summary>
    /// Decompiles on the spot, as the worker does, and records the tabs.
    /// </summary>
    sealed class TestDecompiler : IDecompilerEngine, IDecompilerHost {
        public TestDecompiler() => Service = new DecompilerService(this, this);

        public DecompilerService Service { get; }
        public List<DecompilationDocument> Documents { get; } = new();
        public DecompilationRequest? LastRequest { get; private set; }

        public Task<DecompiledCode> DecompileAsync(DecompilationRequest request, Action<string> reportStep, CancellationToken cancellationToken) {
            reportStep("Decompiling...");
            LastRequest = request;
            AsmResolver files = new();
            foreach (DecompilerFile file in request.Files) {
                files.Add(file.Path, file.Read());
            }
            DecompilerSettings2 settings = new();
            settings.LoadFromXml2(XElement.Parse(request.Settings));
            return Task.FromResult(DecompiledCode.Deserialize(new CodeOut(settings, files).Decompile(request.AssemblyPath, MetadataTokens.EntityHandle(request.Token), request.Language, cancellationToken).Serialize()));
        }

        public AnalysisRequest? LastAnalysis { get; private set; }

        /// <summary>
        /// Analyses wait for this, if it is set.
        /// </summary>
        public Task? Delay { get; set; }

        public async Task<AnalysisResult> AnalyzeAsync(AnalysisRequest request, Action<string> reportStep, CancellationToken cancellationToken) {
            reportStep("Searching...");
            LastAnalysis = request;
            await (Delay ?? Task.CompletedTask).WaitAsync(cancellationToken);
            AsmResolver files = new();
            foreach (DecompilerFile file in request.Files) {
                files.Add(file.Path, file.Read());
            }
            return AnalysisResult.Deserialize(new Analyzer(files).Analyze(request.AssemblyPath, MetadataTokens.EntityHandle(request.Token), request.Kind, request.Scope).Serialize());
        }

        public int AnalyzerShown { get; private set; }

        public Task ShowAnalyzerAsync(AnalyzerTree analyzer) {
            AnalyzerShown++;
            return Task.CompletedTask;
        }

        /// <summary>
        /// The documents that asked for a tab of their own.
        /// </summary>
        public List<DecompilationDocument> NewTabs { get; } = new();

        public Task<bool> ShowAsync(DecompilationDocument document, bool newTab, DecompilationTab? tab = null) {
            LastTab = tab;
            if (newTab) {
                NewTabs.Add(document);
            }
            if (Documents.Any(x => x.Id == document.Id)) {
                return Task.FromResult(false);
            }
            Documents.Add(document);
            return Task.FromResult(true);
        }

        public DecompilationTab? LastTab { get; private set; }
        public List<string> Warnings { get; } = new();
        public IReadOnlyList<MissingAssembly>? ShownMissingAssemblies { get; private set; }

        public void Warn(string message) => Warnings.Add(message);

        public Task ShowMissingAssembliesAsync(string assemblyName, Func<IReadOnlyList<MissingAssembly>> find, Action<Action> add) {
            ShownMissingAssemblies = find();
            return Task.CompletedTask;
        }

        public Task<bool> ConfirmAsync(string message) => Task.FromResult(true);
    }
}
