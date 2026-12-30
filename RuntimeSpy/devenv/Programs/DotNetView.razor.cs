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

using devenv.Explorer;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using RuntimeSpy;
using RuntimeSpy.UI.Razor.Iron;
using RuntimeSpy.VirtualMachine.DotNet;
using System.Diagnostics;
using System.Text.Json;

namespace devenv.Programs {
    /// <summary>
    /// Installs and uninstalls the .NET runtimes and SDKs of <see cref="VM.Instance"/>.
    /// </summary>
    public partial class DotNetView {
        enum Kind { Runtime, AspNetCore, Sdk }

        /// <summary>
        /// The version of .NET to suggest: the one that is known to run in the VM.
        /// </summary>
        const string SuggestedVersion = "6.";

        /// <summary>
        /// One for as long as the disk exists: it remembers by how much the disk has grown.
        /// </summary>
        static readonly DotNetInstaller installer = new(VM.Instance.Disk);

        static IronWindow? window;

        IReadOnlyList<DotNetInstallation> installations = [];
        string[] versions = [];
        string? version;
        Kind kind;
        int bitness = 64;

        ElementReference fileInput;
        CancellationTokenSource? work;
        double progress;
        long lastRender;
        string status = "";
        bool isError;
        bool isDisposed;

        bool IsBusy => work != null;

        /// <summary>
        /// Opens the window, or brings it to the front if it's open.
        /// </summary>
        /// <param name="iron">The windowing system.</param>
        /// <returns>A task that completes when it's shown.</returns>
        public static async Task ShowAsync(IronRuntime iron) {
            if (window is { IsClosed: false }) {
                await window.FocusAsync();
                return;
            }

            window = await iron.CreateWindowAsync<DotNetView>(new IronWindowOptions { Title = ".NET", Width = 680, Height = 420 });
        }

        protected override async Task OnInitializedAsync() {
            ExplorerOperations.DiskChanged += OnDiskChanged;
            installations = installer.GetInstallations();
            await LoadVersionsAsync();
        }

        /// <summary>
        /// Closing the window cancels what it's doing.
        /// </summary>
        public void Dispose() {
            isDisposed = true;
            ExplorerOperations.DiskChanged -= OnDiskChanged;
            work?.Cancel();
        }

        void OnDiskChanged() {
            // While installing, half of a version would be listed.
            if (!IsBusy) {
                installations = installer.GetInstallations();
                _ = InvokeAsync(StateHasChanged);
            }
        }

        async Task LoadVersionsAsync() {
            (Kind, int) wanted = (kind, bitness);
            versions = [];
            version = null;

            try {
                string[] found = kind == Kind.Sdk ? await DotNetDownloads.GetSdksAsync(Http) : await DotNetDownloads.GetRuntimesAsync(Http, bitness);

                // The user may have picked something else in the meantime.
                if (wanted == (kind, bitness)) {
                    versions = found;
                    version = found.FirstOrDefault(v => v.StartsWith(SuggestedVersion, StringComparison.Ordinal)) ?? found.FirstOrDefault();
                }
            } catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException) {
                Console.WriteLine(e);
                ShowStatus("The list of versions couldn't be downloaded. A .zip file can still be installed.", true);
            }
        }

        Task InstallRuntimeAsync() {
            string wanted = version!;
            int wantedBitness = bitness;
            bool withAspNetCore = kind == Kind.AspNetCore;

            return WorkAsync(async cancellationToken => {
                Stream[] packages = await DotNetDownloads.DownloadRuntimeAsync(Http, wanted, wantedBitness, withAspNetCore,
                    (done, total) => Report($"Downloading .NET {wanted}: {FormatSize(done)} of {FormatSize(total)}", total == 0 ? 0 : (double)done / total), cancellationToken);
                await installer.InstallPackagesAsync(packages, wanted, wantedBitness, value => Report($"Installing .NET {wanted}", value), cancellationToken);
                return ($".NET {wanted} is installed.", wantedBitness);
            });
        }

        async Task PickFileAsync() => await JS.InvokeVoidAsync("DomClick", fileInput);

        Task InstallFileAsync() {
            return WorkAsync(async cancellationToken => {
                await using BlobStream file = await BlobStream.OpenAsync(JS, fileInput);
                int installedBitness = await installer.InstallArchiveAsync(file, file.Name, value => Report($"Installing {file.Name}", value), cancellationToken);
                return ($"{file.Name} is installed.", installedBitness);
            });
        }

        /// <summary>
        /// Installs something, and shows how it goes.
        /// </summary>
        /// <param name="install">Installs it, and returns what to tell the user, and whether it's for 32-bit or 64-bit programs.</param>
        async Task WorkAsync(Func<CancellationToken, Task<(string Message, int Bitness)>> install) {
            if (IsBusy) {
                return;
            }

            using CancellationTokenSource cancellation = new();
            work = cancellation;
            progress = 0;
            ShowStatus("", false);

            try {
                (string message, int installedBitness) = await install(cancellation.Token);
                await Environment.AddDotNetAsync(ExplorerPaths.ToDisplay(DotNetInstaller.GetRoot(installedBitness)), installedBitness);
                ShowStatus(message, false);
            } catch (OperationCanceledException) when (cancellation.IsCancellationRequested) {
                ShowStatus("Canceled. Nothing was installed.", false);
            } catch (HttpRequestException e) {
                Console.WriteLine(e);
                ShowStatus("The download failed. Check your connection and try again.", true);
            } catch (Exception e) {
                Console.WriteLine(e);
                ShowStatus($"It couldn't be installed. {(e is OutOfMemoryException ? "There isn't enough memory for it." : e.Message)}", true);
            } finally {
                work = null;
                // Lists what's installed again, here too.
                ExplorerOperations.NotifyDiskChanged();
            }
        }

        async Task UninstallAsync(DotNetInstallation installation) {
            string title = $"{GetTitle(installation.Name)} {installation.Version}";
            IronDialogResult answer = await IronMessageBox.ShowAsync($"Uninstall {title} ({installation.Bitness}-bit)?", "RuntimeSpy",
                IronMessageBoxButtons.YesNo, IronMessageBoxIcon.Question);

            // The box isn't modal, so something may have been started meanwhile.
            if (answer != IronDialogResult.Yes || IsBusy) {
                return;
            }

            try {
                installer.Uninstall(installation);
                ShowStatus($"{title} is uninstalled.", false);
            } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
                ShowStatus($"{title} couldn't be uninstalled completely. End the programs that use it and try again. {e.Message}", true);
            }
            ExplorerOperations.NotifyDiskChanged();
        }

        void Report(string text, double value) {
            status = text;
            progress = value;

            // Downloads report very often.
            if (!isDisposed && Stopwatch.GetElapsedTime(lastRender) > TimeSpan.FromMilliseconds(100)) {
                lastRender = Stopwatch.GetTimestamp();
                StateHasChanged();
            }
        }

        void ShowStatus(string text, bool error) {
            status = text;
            isError = error;
        }

        static string GetTitle(string name) {
            return name switch {
                DotNetInstallation.Runtime => ".NET Runtime",
                DotNetInstallation.Sdk => ".NET SDK",
                "Microsoft.AspNetCore.App" => "ASP.NET Core Runtime",
                "Microsoft.WindowsDesktop.App" => "Windows Desktop Runtime",
                _ => name
            };
        }

        static string FormatSize(long bytes) => $"{bytes / (1024.0 * 1024):N0} MB";
    }
}
