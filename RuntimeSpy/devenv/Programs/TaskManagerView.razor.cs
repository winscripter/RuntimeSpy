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

using Microsoft.AspNetCore.Components.Web;
using RuntimeSpy;
using RuntimeSpy.UI.Razor.Iron;
using RuntimeSpy.VirtualMachine;
using System.Diagnostics;

namespace devenv.Programs {
    /// <summary>
    /// The VM's Task Manager: the processes that run in <see cref="VM.Instance"/>, what they
    /// use, and a way to end them.
    /// </summary>
    public partial class TaskManagerView {
        static readonly Column[] COLUMNS = [
            new("Name", null, false, r => r.Name),
            new("PID", "60px", true, r => r.Process.Id),
            new("Status", "75px", false, r => r.IsBusy ? 0 : 1),
            new("CPU", "60px", true, r => r.Cpu),
            new("Memory", "80px", true, r => r.Memory),
            new("Threads", "70px", true, r => r.Threads),
            new("Type", "60px", false, r => r.Process.Bitness)
        ];

        static IronWindow? window;

        readonly PeriodicTimer timer = new(TimeSpan.FromSeconds(1));
        readonly List<double> cpuHistory = [];
        readonly List<double> memoryHistory = [];

        /// <summary>
        /// How many instructions each process had executed at the last look.
        /// </summary>
        Dictionary<VMProcess, ulong> lastInstructions = [];
        ulong lastTotalInstructions;
        TimeSpan lastBusyTime;
        long lastLook;

        Row[] rows = [];
        VMProcess? selected;
        double cpu;
        double speed;
        long memory;

        bool showPerformance;
        Column? sortColumn;
        bool sortDescending;

        /// <summary>
        /// Opens the Task Manager, or brings it to the front if it's open.
        /// </summary>
        /// <param name="iron">The windowing system.</param>
        /// <returns>A task that completes when it's shown.</returns>
        public static async Task ShowAsync(IronRuntime iron) {
            if (window is { IsClosed: false }) {
                await window.FocusAsync();
                return;
            }

            window = await iron.CreateWindowAsync<TaskManagerView>(new IronWindowOptions { Title = "Task Manager", Width = 640, Height = 420 });
        }

        protected override void OnInitialized() {
            // Usage is what happens between two looks, so the first shows none yet.
            foreach (VMProcess process in VM.Instance.Processes) {
                lastInstructions[process] = process.InstructionsRetired;
            }
            lastTotalInstructions = VM.Instance.InstructionsRetired;
            lastBusyTime = Programs.BusyTime;
            lastLook = Stopwatch.GetTimestamp();

            Look();
            _ = RefreshAsync();
        }

        public void Dispose() => timer.Dispose();

        async Task RefreshAsync() {
            try {
                while (await timer.WaitForNextTickAsync()) {
                    Look();
                    StateHasChanged();
                }
            } catch (Exception e) {
                Console.WriteLine(e);
            }
        }

        /// <summary>
        /// Measures what the VM and its processes did since the last time.
        /// </summary>
        void Look() {
            VirtualMachine vm = VM.Instance;
            double seconds = Stopwatch.GetElapsedTime(lastLook).TotalSeconds;
            TimeSpan busyTime = Programs.BusyTime;
            ulong totalInstructions = vm.InstructionsRetired;
            ulong executed = totalInstructions - lastTotalInstructions;

            // The time programs ran for, out of the time that passed; each has the part of it
            // that it has of the instructions.
            cpu = seconds <= 0 ? 0 : Math.Clamp((busyTime - lastBusyTime).TotalSeconds / seconds * 100, 0, 100);
            speed = seconds <= 0 ? 0 : executed / seconds / 1_000_000;
            memory = vm.CommittedPages * (vm.RAM / vm.TotalPages);

            Dictionary<VMProcess, ulong> instructions = [];
            List<Row> current = [];

            foreach (VMProcess process in vm.Processes) {
                ulong retired = process.InstructionsRetired;
                ulong delta = retired - lastInstructions.GetValueOrDefault(process);
                instructions[process] = retired;
                current.Add(new Row(process, GetName(process), delta > 0, executed == 0 ? 0 : cpu * delta / executed,
                    process.CommittedBytes, process.ThreadCount));
            }

            rows = Sort(current);
            lastInstructions = instructions;
            lastTotalInstructions = totalInstructions;
            lastBusyTime = busyTime;
            lastLook = Stopwatch.GetTimestamp();

            if (selected is { HasExited: true }) {
                selected = null;
            }

            AddToHistory(cpuHistory, cpu);
            AddToHistory(memoryHistory, 100.0 * memory / vm.RAM);
        }

        static string GetName(VMProcess process) => process.ImagePath[(process.ImagePath.LastIndexOf('\\') + 1)..];

        static void AddToHistory(List<double> history, double value) {
            history.Add(value);

            if (history.Count > UsageGraph.Intervals + 1) {
                history.RemoveAt(0);
            }
        }

        /// <summary>
        /// Sorts by a column, the other way round if it's sorted by it already. Numbers start
        /// with the highest.
        /// </summary>
        void SortBy(Column column) {
            sortDescending = column == sortColumn ? !sortDescending : column.IsNumber;
            sortColumn = column;
            rows = Sort(rows);
        }

        Row[] Sort(IEnumerable<Row> unsorted) {
            if (sortColumn == null) {
                return unsorted.ToArray(); // As they started.
            }
            return (sortDescending ? unsorted.OrderByDescending(sortColumn.Key) : unsorted.OrderBy(sortColumn.Key)).ToArray();
        }

        void OnKey(KeyboardEventArgs e) {
            int index = Array.FindIndex(rows, r => r.Process == selected);

            switch (e.Key) {
                case "ArrowDown" when index < rows.Length - 1:
                    selected = rows[index + 1].Process;
                    break;
                case "ArrowUp" when index > 0:
                    selected = rows[index - 1].Process;
                    break;
                case "Delete":
                    EndSelected();
                    break;
            }
        }

        void EndSelected() {
            if (selected == null) {
                return;
            }

            Programs.EndProcess(selected);
            rows = rows.Where(r => !r.Process.HasExited).ToArray();
            memory = VM.Instance.CommittedPages * (VM.Instance.RAM / VM.Instance.TotalPages);
            selected = null;
        }

        static string FormatPercent(double value) => $"{value:N0}%";

        static string FormatMemoryPercent(double value) => FormatSize((long)(value / 100 * VM.Instance.RAM));

        static string FormatSize(long bytes) => $"{bytes / (1024.0 * 1024.0):N1} MB";

        /// <summary>
        /// A process as it was at the last look.
        /// </summary>
        sealed record Row(VMProcess Process, string Name, bool IsBusy, double Cpu, long Memory, int Threads);

        /// <summary>
        /// A column of the list, and what it sorts by.
        /// </summary>
        sealed record Column(string Title, string? Width, bool IsNumber, Func<Row, IComparable> Key);
    }
}
