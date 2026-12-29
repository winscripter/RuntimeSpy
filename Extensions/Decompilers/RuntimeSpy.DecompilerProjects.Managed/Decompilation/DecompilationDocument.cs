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

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    public enum DecompilationState {
        InProgress,

        /// <summary>
        /// The code is there, but it is so large that the user is asked whether to show it.
        /// </summary>
        Confirming,
        Completed,
        Failed,

        /// <summary>
        /// The user cancelled it, closed its tab, or did not want to see that much code. The tab goes back, or closes.
        /// </summary>
        Canceled
    }

    /// <summary>
    /// One decompilation and its result, as shown in a document tab.
    /// </summary>
    public sealed class DecompilationDocument {
        /// <summary>
        /// Code with more characters than this is shown only if the user agrees.
        /// </summary>
        public const int LARGE_LENGTH = 150_000;

        readonly Func<CancellationToken, Task<DecompiledCode>> decompile;
        readonly Func<string, Task<bool>> confirm;
        readonly CancellationTokenSource cancellation = new();

        /// <summary>
        /// Creates a document. Nothing runs before <see cref="RunAsync"/>.
        /// </summary>
        /// <param name="id">Identifies the document: opening the same one again shows the tab that is there.</param>
        /// <param name="title">The title of the tab.</param>
        /// <param name="language">The language of the code.</param>
        /// <param name="decompile">Does the work.</param>
        /// <param name="confirm">Asks the user a yes/no question.</param>
        public DecompilationDocument(string id, string title, DecompilationLanguage language, Func<CancellationToken, Task<DecompiledCode>> decompile, Func<string, Task<bool>> confirm) {
            Id = id;
            Title = title;
            Language = language;
            this.decompile = decompile;
            this.confirm = confirm;
        }

        public string Id { get; }
        public string Title { get; }
        public DecompilationLanguage Language { get; }
        public DecompilationState State { get; private set; }

        /// <summary>
        /// The code, once <see cref="State"/> is <see cref="DecompilationState.Completed"/>.
        /// </summary>
        public string? Text { get; private set; }

        /// <summary>
        /// The types and members the code names.
        /// </summary>
        public IReadOnlyList<CodeReference> References { get; private set; } = [];

        /// <summary>
        /// What those types and members are.
        /// </summary>
        public IReadOnlyList<CodeSymbol> Symbols { get; private set; } = [];

        /// <summary>
        /// The names of what the documentation of the symbols refers to, by ID.
        /// </summary>
        public IReadOnlyDictionary<string, StyledText> Links { get; private set; } = new Dictionary<string, StyledText>();

        /// <summary>
        /// Opens what a reference in the code refers to. The arguments are the reference, the tab the user clicked it
        /// in, and whether to use a new tab instead.
        /// </summary>
        public Func<CodeReference, DecompilationTab, bool, Task>? Follow { get; init; }

        /// <summary>
        /// The token of the type or member whose definition to scroll to, or 0.
        /// </summary>
        public int RevealToken { get; init; }

        /// <summary>
        /// The type or member whose first use to scroll to, after the definition of <see cref="RevealToken"/>, or null
        /// for that definition. The values are the path of its assembly and its token.
        /// </summary>
        public (string Path, int Token)? RevealUse { get; init; }

        /// <summary>
        /// Opens the Analyzer window with what a reference in the code refers to.
        /// </summary>
        public Func<CodeReference, Task>? Analyze { get; init; }

        /// <summary>
        /// Finds the line to scroll to, once the code is there.
        /// </summary>
        /// <param name="request">The document whose <see cref="RevealToken"/> and <see cref="RevealUse"/> to look for. It may be another request for the same code.</param>
        /// <returns>The line, from 0, or null if there is nothing to scroll to.</returns>
        public int? FindRevealedLine(DecompilationDocument request) {
            CodeReference? found = request.RevealToken == 0 ? null
                : References.FirstOrDefault(x => x.IsDefinition && x.Token == request.RevealToken);
            if (request.RevealUse is (string path, int token)) {
                int start = found?.Start ?? 0;
                // "new Foo" names a constructor, and opens the type.
                found = References.FirstOrDefault(x => !x.IsDefinition && x.Start >= start && x.Path == path && (x.Token == token || x.OpenToken == token)) ?? found;
            }
            return found is null ? null : Text.AsSpan(0, found.Start).Count('\n');
        }

        /// <summary>
        /// What went wrong, when <see cref="State"/> is <see cref="DecompilationState.Failed"/>.
        /// </summary>
        public string? Error { get; private set; }

        /// <summary>
        /// What the decompiler is doing at the moment, for the user.
        /// </summary>
        public string? Step { get; private set; }

        /// <summary>
        /// Raised when <see cref="State"/> or <see cref="Step"/> changes.
        /// </summary>
        public event Action? Changed;

        /// <summary>
        /// Decompiles, unless it was cancelled already. Call it again to retry after it failed.
        /// </summary>
        /// <returns>A task that completes when the state is final. It does not fail.</returns>
        public async Task RunAsync() {
            if (State == DecompilationState.Canceled) {
                return;
            }
            SetState(DecompilationState.InProgress);
            try {
                DecompiledCode code = await decompile(cancellation.Token);
                string text = code.Text;
                if (text.Length > LARGE_LENGTH) {
                    SetState(DecompilationState.Confirming);
                    if (!await confirm($"The decompiled code is very large ({text.Length:N0} characters). It might slow down your system. Would you like to continue?")) {
                        Cancel();
                    }
                }
                if (State != DecompilationState.Canceled) {
                    Text = text;
                    References = code.References;
                    Symbols = code.Symbols;
                    Links = code.Links;
                    SetState(DecompilationState.Completed);
                }
            } catch (OperationCanceledException) when (cancellation.IsCancellationRequested) {
                SetState(DecompilationState.Canceled);
            } catch (Exception ex) {
                Console.WriteLine(ex);
                Error = ex.Message;
                SetState(DecompilationState.Failed);
            }
        }

        /// <summary>
        /// Stops the decompilation. Does nothing once the code is shown.
        /// </summary>
        public void Cancel() {
            if (State is DecompilationState.Completed or DecompilationState.Canceled) {
                return;
            }
            SetState(DecompilationState.Canceled);
            cancellation.Cancel();
        }

        internal void SetStep(string step) {
            if (State == DecompilationState.InProgress) {
                Step = step;
                Changed?.Invoke();
            }
        }

        void SetState(DecompilationState state) {
            if (State != state && State != DecompilationState.Canceled) {
                State = state;
                Changed?.Invoke();
            }
        }
    }
}
