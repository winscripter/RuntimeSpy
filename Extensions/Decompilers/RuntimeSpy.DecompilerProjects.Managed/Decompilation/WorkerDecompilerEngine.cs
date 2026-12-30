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

using Microsoft.JSInterop;
using RuntimeSpy.DecompilerProjects.Managed.Decompilation.Analysis;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    /// <summary>
    /// Decompiles in a web worker, so the IDE stays responsive. One request runs at a time. Starting a worker takes
    /// seconds, so when a request is cancelled the worker gets a moment to finish it, and is stopped only if it does
    /// not. A worker takes a lot of memory, so an idle one is stopped too.
    /// </summary>
    public sealed class WorkerDecompilerEngine : IDecompilerEngine {
        internal const string MODULE = "./_content/RuntimeSpy.DecompilerProjects.Managed/decompiler.js";
        static readonly TimeSpan idleTime = TimeSpan.FromMinutes(2);
        static readonly TimeSpan cancelTime = TimeSpan.FromSeconds(1.5);

        readonly IJSRuntime js;
        readonly SemaphoreSlim turn = new(1, 1);
        readonly HashSet<string> sentFiles = [];
        IJSObjectReference? module;
        IJSObjectReference? worker;
        Task? loading;
        CancellationTokenSource? idle;

        public WorkerDecompilerEngine(IJSRuntime js) => this.js = js;

        public async Task<DecompiledCode> DecompileAsync(DecompilationRequest request, Action<string> reportStep, CancellationToken cancellationToken) {
            return DecompiledCode.Deserialize(await RunAsync(request.Files, "Decompiling...", reportStep, cancellationToken,
                "decompile", request.AssemblyPath, request.Token, (int)request.Language, request.Settings));
        }

        public async Task<AnalysisResult> AnalyzeAsync(AnalysisRequest request, Action<string> reportStep, CancellationToken cancellationToken) {
            return AnalysisResult.Deserialize(await RunAsync(request.Files, "Searching...", reportStep, cancellationToken,
                "analyze", request.AssemblyPath, request.Token, (int)request.Kind, string.Join('\n', request.Scope)));
        }

        async Task<string> RunAsync(IReadOnlyList<DecompilerFile> files, string step, Action<string> reportStep, CancellationToken cancellationToken, string function, params object?[] arguments) {
            reportStep("Waiting for the decompiler...");
            await turn.WaitAsync(cancellationToken);
            bool keepWorker = false;
            try {
                if (idle is not null) {
                    await idle.CancelAsync();
                }
                module ??= await js.InvokeAsync<IJSObjectReference>("import", MODULE);
                if (worker is null) {
                    worker = await module.InvokeAsync<IJSObjectReference>("createWorker");
                    loading = worker.InvokeVoidAsync("load", CancellationToken.None).AsTask();
                }
                if (!loading!.IsCompleted) {
                    reportStep("Starting the decompiler...");
                }
                try {
                    await loading.WaitAsync(cancellationToken);
                } catch (OperationCanceledException) {
                    keepWorker = true;      // it goes on starting, for the next request
                    throw;
                }
                foreach (DecompilerFile file in files) {
                    // The worker keeps the files, so the next request is faster.
                    if (!sentFiles.Contains(file.Version)) {
                        if (cancellationToken.IsCancellationRequested) {
                            keepWorker = true;
                            cancellationToken.ThrowIfCancellationRequested();
                        }
                        reportStep($"Loading {Path.GetFileName(file.Path)}...");
                        await worker.InvokeVoidAsync("addFile", CancellationToken.None, file.Path, file.Read());
                        sentFiles.Add(file.Version);
                    }
                }
                reportStep(step);
                Task<Reply> work = worker.InvokeAsync<Reply>(function, CancellationToken.None, arguments).AsTask();
                Reply reply;
                try {
                    reply = await work.WaitAsync(cancellationToken);
                } catch (OperationCanceledException) {
                    await Task.WhenAny(work, Task.Delay(cancelTime, CancellationToken.None));
                    keepWorker = work.IsCompletedSuccessfully;
                    throw;
                }
                keepWorker = true;
                return reply.Text ?? throw new InvalidOperationException(reply.Error);
            } finally {
                if (keepWorker) {
                    idle = new CancellationTokenSource();
                    _ = StopWhenIdleAsync(idle.Token);
                } else {
                    // It is still busy with a cancelled request, or it crashed, for example because it ran out of memory.
                    await StopAsync();
                }
                turn.Release();
            }
        }

        async Task StopWhenIdleAsync(CancellationToken cancellationToken) {
            try {
                await Task.Delay(idleTime, cancellationToken);
                await turn.WaitAsync(cancellationToken);
            } catch (OperationCanceledException) {
                return;
            }
            try {
                await StopAsync();
            } finally {
                turn.Release();
            }
        }

        async Task StopAsync() {
            IJSObjectReference? stopping = worker;
            worker = null;
            loading = null;
            sentFiles.Clear();
            if (stopping is null) {
                return;
            }
            try {
                await stopping.InvokeVoidAsync("terminate");
                await stopping.DisposeAsync();
            } catch (JSException ex) {
                Console.WriteLine(ex);
            }
        }

        /// <summary>
        /// The result, or why there is none.
        /// </summary>
        sealed class Reply {
            public string? Text { get; set; }
            public string? Error { get; set; }
        }
    }
}
