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

using devenv.Layout;
using Microsoft.JSInterop;
using RuntimeSpy;
using RuntimeSpy.Contracts.Application.Extensibility;
using RuntimeSpy.Contracts.Application.Menus;
using RuntimeSpy.Contracts.Application.ToolBars;
using RuntimeSpy.Debugger.Base;
using RuntimeSpy.Debugger.Base.Razor;
using RuntimeSpy.Extensions.Decompilers.Disassembly;
using RuntimeSpy.Extensions.RubberDuck;
using RuntimeSpy.UI.Razor;
using RuntimeSpy.UI.Razor.Iron;
using RuntimeSpy.VirtualMachine;
using System.ComponentModel.Composition.Hosting;
using System.ComponentModel.Composition.Primitives;
using System.Reflection;
using Zio;

namespace devenv.AppMain {
    /// <summary>
    /// Discovers &amp; starts up all needed services.  Single-instance only.
    /// </summary>
    public static class Boot {
        /// <summary>
        /// The composition container.  It is only available after the environment has initialized.
        /// </summary>
        public static CompositionContainer? CompositionContainer { get; set; }

        static readonly Assembly[] assembliesNeededForMEFInitializer = [
            typeof(DebuggerStatusBarUpdaterServiceImpl).Assembly
        ];

        static readonly object syncRoot = new();
        static bool didInitializeApp;

        /// <summary>
        /// <para>
        /// Main routine to initialize the development environment.  It discovers all services across
        /// all core assemblies, starts up the MEF, warms up, and orchestrates the entire startup process.
        /// </para>
        /// <para>
        /// This method should only be called once across the application lifetime.  Any attempt to
        /// call this method twice would lead to an <see cref="InvalidOperationException"/>.
        /// </para>
        /// </summary>
        /// <exception cref="InvalidOperationException"></exception>
        public static async Task InitializeApp(IJSRuntime jsRuntime, IToolBarService toolBarService, IronRuntime ironRuntime, HttpClient httpClient) {
            lock (syncRoot) {
                if (didInitializeApp)
                    throw new InvalidOperationException("The development environment had already started up.");
                didInitializeApp = true;
            }

            await InitializeIron(jsRuntime, toolBarService, ironRuntime);
            await InitializeExtensions();
            await InitializeVirtualMachine(httpClient);
            await InitializeFileExplorer(ironRuntime);
            await InitializeLockFeature();
            await InitializeMEF();

            IDebuggerStatusBarUpdaterService svc = CompositionContainer!.GetExportedValue<IDebuggerStatusBarUpdaterService>()!;
            svc.SetDebuggerStatusBar();
        }

        static async Task InitializeIron(IJSRuntime jsRuntime, IToolBarService toolBarService, IronRuntime ironRuntime) {
            RsRazorApplication app = new(jsRuntime, toolBarService, ironRuntime);
            await app.InitAsync();
            await app.Shell.SetTitleAsync("RuntimeSpy");
            if (!app.TrySetAsGlobalInstance()) {
                throw new Exception("The application could not be set as global");
            }
            await app.StartupAsync();
        }

        static async Task InitializeExtensions() {
            RsRazorApplication app = RsRazorApplication.Instance!;
            ExtensionServices services = new(app.ToolBarService, app.MenuService);

            RubberDuckExtension rdx = new();
            rdx.Execute(services);

            DisassemblerExtension dx = new();
            dx.Execute(services);

            BlazorInitializer.Initialize(services);
        }

        static async Task InitializeVirtualMachine(HttpClient http) {
            RsRazorApplication app = RsRazorApplication.Instance!;
            bool vmIsStable;

            await using (IronWaitDialog wait = app.Iron.StartWaitDialog("RuntimeSpy", new IronWaitDialogProgress("Initializing virtual machine",
                                                                                                                ProgressText: "Creating virtual machine",
                                                                                                                StatusBarText: "Getting ready"))) {
                await app.Iron.Shell.SetCursorAsync("wait");

                Console.WriteLine($"VM has {VM.Instance.RAM} bytes of RAM");

                wait.Report(wait.Progress with { ProgressText = "Warming up", StatusBarText = "Warming up" });

                byte[] vminit32 = await http.GetByteArrayAsync("vmfiles/vminit32.exe");
                byte[] vminit64 = await http.GetByteArrayAsync("vmfiles/vminit64.exe");
                VM.Instance.Disk.FileSystem.CreateDirectory("/C");
                VM.Instance.Disk.FileSystem.CreateDirectory("/C/System");

                using (Stream vminit32Stream = VM.Instance.Disk.FileSystem.CreateFile("/C/System/vminit32.exe")) {
                    vminit32Stream.Write(vminit32);
                }
                using (Stream vminit64Stream = VM.Instance.Disk.FileSystem.CreateFile("/C/System/vminit64.exe")) {
                    vminit64Stream.Write(vminit64);
                }

                VMProcess procvminit32 = VM.Instance.StartProcess("C:\\System\\vminit32.exe");
                VMProcess procvminit64 = VM.Instance.StartProcess("C:\\System\\vminit64.exe");

                for (int i = 0; i < 100; i++) {
                    if (VM.Instance.Halted)
                        break;
                    VM.Instance.Step();
                }

                vmIsStable = procvminit32.ExitCode == 123456789 && procvminit64.ExitCode == 123456789;
            }

            await app.Iron.Shell.ResetCursorAsync();

            // Shown after the wait dialog is closed, so the error doesn't sit under a "busy" dialog.
            if (!vmIsStable) {
                await IronMessageBox.ShowAsync(
                    """
                    The virtual machine is unstable.

                    Warm-up programs did not exit with the correct exit code; this suggests that
                    this release may have a broken VM implementation.
                    """,
                    "RuntimeSpy",
                    IronMessageBoxButtons.OK,
                    IronMessageBoxIcon.Error
                );
            }
        }

        static async Task InitializeFileExplorer(IronRuntime iron) {
            RsRazorApplication app = RsRazorApplication.Instance!;
            AddFileExplorer();
            await app.ToolBarService.UpdateAsync();

            void AddFileExplorer() {
                // First, we put the item itself.
                ToolBarItem explorer = new("🗂️", "File Explorer", false);
                explorer.OnClick += async (sender, e) => await iron.Documents.OpenAsync<devenv.Explorer.FileExplorerView>("vm-explorer", "File Explorer");
                app.ToolBarService.GetOrAddGroup(3).Add(explorer);

                // Then we add it in the menu.
                if (app.MenuService.TryGet(KnownMenuIds.View, out IMenu? view)) {
                    IMenuItem explorerItem = view.GetOrAddGroup(5).CreateNewClickableMenu(0, "File Explorer");
                    explorerItem.Icon = "🗂️";
                    explorerItem.Shortcut = MenuShortcut.Parse("Ctrl+Alt+E");
                    explorerItem.Clicked += _ => iron.Documents.OpenAsync<devenv.Explorer.FileExplorerView>("vm-explorer", "File Explorer");
                }
            }
        }

        static async Task InitializeLockFeature() {
            RsRazorApplication app = RsRazorApplication.Instance!;

            app.MenuService.TryGet(KnownMenuIds.View, out IMenu? viewMenu);
            IMenuItem lockMenu = viewMenu!.GetOrAddGroup(1).CreateNewClickableMenu(3, "Lock");
            lockMenu.Clicked += (e) => {
                MainLayout.Instance.ShowLockScreen = true;
                MainLayout.Instance.Update();
                return Task.CompletedTask;
            };
        }

        static async Task InitializeMEF() {
            ComposablePartCatalog[] catalogs = [.. assembliesNeededForMEFInitializer.Select(x => new AssemblyCatalog(x))];
            var catalog = new AggregateCatalog(catalogs);

            var container = new CompositionContainer(catalog);
            CompositionContainer = container;
        }
    }
}
