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
using Microsoft.JSInterop;
using RuntimeSpy;
using RuntimeSpy.UI.Razor.Components;
using RuntimeSpy.UI.Razor.Iron;
using RuntimeSpy.VirtualMachine;
using System.Text;
using Zio;

namespace devenv.Programs {
    /// <summary>
    /// Runs programs from the VM's disk, each in a terminal window of its own.
    /// </summary>
    /// <remarks>
    /// Only console programs for now. All of them run in <see cref="VM.Instance"/>, which gets
    /// the browser's thread for a slice of time at a time while any of them has something to do.
    /// </remarks>
    public sealed class ProgramService {
        const string Caption = "RuntimeSpy";
        const string KeepWindowsOpenKey = "runtimespy.keepConsoleWindowsOpen";

        /// <summary>
        /// STATUS_CONTROL_C_EXIT: how a program ends when the user presses Ctrl+C or closes its console.
        /// </summary>
        const uint ControlCExit = 0xC000013A;

        const string Red = "\u001B[91m";
        const string ResetStyle = "\u001B[0m";

        readonly IronRuntime iron;
        readonly IJSRuntime js;
        readonly VMRunner runner = new(VM.Instance);
        readonly List<Session> sessions = new();

        public ProgramService(IronRuntime iron, IJSRuntime js) {
            this.iron = iron;
            this.js = js;
            runner.SliceCompleted = UpdateTerminalsAsync;
        }

        /// <summary>
        /// Whether a terminal stays open after its program has exited, until the user presses
        /// a key. Otherwise, it closes at once.
        /// </summary>
        public bool KeepWindowsOpen { get; private set; }

        /// <summary>
        /// Reads <see cref="KeepWindowsOpen"/> as saved earlier.
        /// </summary>
        /// <returns>A task that completes when it's read.</returns>
        public async Task LoadSettingsAsync() {
            try {
                KeepWindowsOpen = await js.InvokeAsync<string?>("localStorage.getItem", KeepWindowsOpenKey) == "true";
            } catch (JSException e) {
                // Storage may be turned off. The default does.
                Console.WriteLine(e);
            }
        }

        /// <summary>
        /// Changes <see cref="KeepWindowsOpen"/> for programs that exit from now on, and saves it.
        /// </summary>
        /// <param name="value">Whether terminals stay open.</param>
        /// <returns>A task that completes when it's saved.</returns>
        public async Task SetKeepWindowsOpenAsync(bool value) {
            KeepWindowsOpen = value;
            try {
                await js.InvokeVoidAsync("localStorage.setItem", KeepWindowsOpenKey, value ? "true" : "false");
            } catch (JSException e) {
                // It applies until the page is closed.
                Console.WriteLine(e);
            }
        }

        /// <summary>
        /// Whether a file is one <see cref="RunAsync"/> is for, going by its name.
        /// </summary>
        public static bool IsProgram(string fileName) => fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Runs a program in a new terminal window. If it can't be run, such as because it isn't
        /// a console program, a message box says why.
        /// </summary>
        /// <param name="path">Where it is on the VM's disk.</param>
        public async Task RunAsync(UPath path) {
            string imagePath = ExplorerPaths.ToDisplay(path);

            if (FindProblem(imagePath) is string problem) {
                await ShowErrorAsync(problem);
                return;
            }

            Session session = new();
            session.Console.Input.InputAvailable += runner.Wake;
            session.Console.Input.Interrupted += () => EndPrograms(session);

            try {
                session.Window = await iron.CreateWindowAsync<ProgramConsoleView>(
                    new IronWindowOptions { Title = imagePath, Width = 610, Height = 240 },
                    new Dictionary<string, object?> {
                        [nameof(ProgramConsoleView.InputReceived)] = (Action<string>)(text => OnInput(session, text))
                    });
                session.Window.Closed += (_, _) => OnClosed(session);
                session.Terminal = session.Window.GetComponent<ProgramConsoleView>().Terminal;
                await session.Terminal.WhenAttached;
                await session.Terminal.FocusAsync();

                // Closed before the program even started.
                if (session.Window.IsClosed) {
                    return;
                }

                session.Process = VM.Instance.StartProcess(new VMProcessStartInfo(imagePath) {
                    Console = session.Console,
                    CurrentDirectory = ExplorerPaths.ToDisplay(path.GetDirectory())
                });
            } catch (Exception e) {
                Console.WriteLine(e);
                if (session.Window != null) {
                    await session.Window.CloseAsync();
                }
                await ShowErrorAsync($"{imagePath} couldn't be started.\n\n{e.Message}");
                return;
            }

            sessions.Add(session);
            _ = KeepRunningAsync();
        }

        /// <summary>
        /// How long programs have run for so far, out of the time that passed.
        /// </summary>
        public TimeSpan BusyTime => runner.BusyTime;

        /// <summary>
        /// Ends a process at once. If it's a terminal's program, the terminal closes or says so.
        /// </summary>
        /// <param name="process">The process.</param>
        public void EndProcess(VMProcess process) {
            VM.Instance.TerminateProcess(process, 1);
            _ = KeepRunningAsync();
        }

        /// <summary>
        /// Why a program can't be run, or null if nothing speaks against it.
        /// </summary>
        static string? FindProblem(string imagePath) {
            VMImageInfo info;

            try {
                info = VM.Instance.GetImageInfo(imagePath);
            } catch (Exception e) when (e is ArgumentException or IOException or InvalidOperationException or BadImageFormatException) {
                return e is BadImageFormatException ? $"{imagePath} isn't a valid 32-bit or 64-bit Windows program." : e.Message;
            }

            if (info.IsDll) {
                return $"{imagePath} is a DLL, which can't be run by itself.";
            }

            return info.Subsystem switch {
                VMSubsystem.WindowsConsole => null,
                VMSubsystem.WindowsGui => $"{imagePath} is a program with a graphical user interface (GUI).\n\nOnly console programs can be run for now.",
                VMSubsystem.Native => $"{imagePath} is a native program, such as a driver, which runs without the Windows subsystem.\n\nOnly console programs can be run for now.",
                _ => $"{imagePath} is for a subsystem that isn't supported ({(int)info.Subsystem}).\n\nOnly console programs can be run for now."
            };
        }

        static Task ShowErrorAsync(string message) {
            return IronMessageBox.ShowAsync(message, Caption, IronMessageBoxButtons.OK, IronMessageBoxIcon.Error);
        }

        void OnInput(Session session, string text) {
            if (session.IsReported) {
                // "Press any key to close this window".
                _ = session.Window!.CloseAsync();
                return;
            }

            session.Console.Input.Type(text);

            // The echo has to show even while the VM has nothing to run.
            _ = UpdateTerminalAsync(session);
        }

        void OnClosed(Session session) {
            session.IsClosed = true;
            sessions.Remove(session);
            EndPrograms(session);
        }

        /// <summary>
        /// Ends the program of a terminal, and the ones it started that share the terminal.
        /// </summary>
        void EndPrograms(Session session) {
            foreach (VMProcess process in VM.Instance.Processes.ToArray()) {
                if (process.Console == session.Console) {
                    VM.Instance.TerminateProcess(process, ControlCExit);
                }
            }
            _ = KeepRunningAsync();
        }

        /// <summary>
        /// Runs the VM until no program has anything left to run.
        /// </summary>
        async Task KeepRunningAsync() {
            // One that's about to stop notices the program that was just started or ended.
            if (runner.IsRunning) {
                return;
            }
            try {
                await runner.Start();
            } catch (Exception e) {
                // Only if the runner itself fails; programs' failures are theirs.
                Console.WriteLine(e);
            }
        }

        /// <summary>
        /// Shows what the programs wrote during the last slice, and closes the terminals of those
        /// that have ended, or says so in them.
        /// </summary>
        async Task UpdateTerminalsAsync() {
            foreach (Session session in sessions.ToArray()) {
                if (session.Process is { HasExited: true } process && !session.HasEnded) {
                    session.HasEnded = true;
                    OnProgramEnded(session, process);

                    // It may have created or changed files.
                    ExplorerOperations.NotifyDiskChanged();
                }
                await UpdateTerminalAsync(session);

                // Programs it started may still use the terminal, and closing it would end them.
                if (session.HasEnded && !session.IsReported && !VM.Instance.Processes.Any(p => p.Console == session.Console)) {
                    await CloseTerminalAsync(session);
                }
            }
        }

        void OnProgramEnded(Session session, VMProcess process) {
            string? error = DescribeError(process);

            if (KeepWindowsOpen) {
                session.Console.WriteText(DescribeExit(process, error));
                session.IsReported = true;
            }

            if (process.UnhandledException != null || process.Failure is VMBreakpointException) {
                _ = ShowCrashAsync(process, error!);
            } else if (error != null && !KeepWindowsOpen) {
                // The terminal won't be there to say it.
                _ = ShowErrorAsync($"{process.ImagePath}\n\n{error}");
            }
        }

        async Task ShowCrashAsync(VMProcess process, string error) {
            try {
                await iron.CreateWindowAsync<AppCrashed>(new IronWindowOptions {
                    Title = "App Error",
                    CanMaximize = false,
                    CanMinimize = false,
                    Width = 365,
                    Height = 325
                }, new Dictionary<string, object?> {
                    [nameof(AppCrashed.ErrorDetails)] = process.UnhandledException?.ToString() ?? error,
                    [nameof(AppCrashed.AppName)] = process.ImagePath,
                    [nameof(AppCrashed.ExitCode)] = (int?)process.ExitCode ?? 0
                });
            } catch (Exception e) {
                Console.WriteLine(e);
            }
        }

        static async Task CloseTerminalAsync(Session session) {
            try {
                await session.Window!.CloseAsync();
            } catch (Exception e) {
                // Mustn't stop the VM, which runs other programs too.
                Console.WriteLine(e);
            }
        }

        static async Task UpdateTerminalAsync(Session session) {
            if (session.IsClosed || session.Terminal == null || session.Console.TakeOutput() is not byte[] bytes) {
                return;
            }
            try {
                await session.Terminal.WriteBytesAsync(bytes);
            } catch (Exception e) {
                // Mustn't stop the VM, which runs other programs too.
                Console.WriteLine(e);
            }
        }

        /// <summary>
        /// Says what went wrong in a program that has ended, or returns null if nothing did.
        /// </summary>
        static string? DescribeError(VMProcess process) {
            if (process.MissingImport != null) {
                return $"The program couldn't start: {process.MissingImport}";
            }
            if (process.Failure is VMBreakpointException) {
                return "The program stopped at a breakpoint, and there is no debugger yet.";
            }
            if (process.Failure != null) {
                return $"The virtual machine can't run this program: {process.Failure.Message}";
            }
            if (process.UnhandledException != null) {
                return $"The program crashed with an unhandled {process.UnhandledException}";
            }
            return null;
        }

        /// <summary>
        /// Says how a program ended, like Visual Studio's debug console does.
        /// </summary>
        static string DescribeExit(VMProcess process, string? error) {
            StringBuilder text = new("\r\n");

            if (error != null) {
                text.Append(Red).Append(RemoveControlCharacters(error)).Append(ResetStyle).Append("\r\n");
            }

            text.Append(RemoveControlCharacters($"{process.ImagePath} (process {process.Id}) exited"));

            if (process.ExitCode is uint code) {
                text.Append($" with code {(int)code} (0x{code:x})");
            }

            return text.Append(".\r\nPress any key to close this window . . .").ToString();
        }

        /// <summary>
        /// Removes what the terminal would act on: names in it come from the program's file.
        /// </summary>
        static string RemoveControlCharacters(string text) => string.Concat(text.Where(c => !char.IsControl(c)));

        /// <summary>
        /// A program and its terminal window.
        /// </summary>
        sealed class Session {
            public ProgramConsole Console { get; } = new();

            public IronWindow? Window { get; set; }

            public ConsoleComponent? Terminal { get; set; }

            public VMProcess? Process { get; set; }

            /// <summary>
            /// Whether the program has ended, and this was dealt with.
            /// </summary>
            public bool HasEnded { get; set; }

            /// <summary>
            /// Whether the terminal says that the program ended, and waits for a key to close.
            /// </summary>
            public bool IsReported { get; set; }

            public bool IsClosed { get; set; }
        }
    }
}
