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

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using RuntimeSpy;
using RuntimeSpy.ProjectSystem.Core;
using RuntimeSpy.UI.Razor.Iron;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using Zio;

namespace devenv.Explorer {
    /// <summary>
    /// A Windows Explorer style browser for the VM disk (drive C:).
    /// </summary>
    /// <remarks>
    /// Show it in an iron surface, for example:
    /// <code>
    /// await iron.Documents.OpenAsync&lt;FileExplorerView&gt;("explorer", "File Explorer");
    /// await iron.CreateWindowAsync&lt;FileExplorerView&gt;(new IronWindowOptions { Title = "File Explorer", Width = 820, Height = 520 },
    ///     new Dictionary&lt;string, object?&gt; { [nameof(FileExplorerView.InitialPath)] = @"C:\System" });
    /// </code>
    /// The title of the hosting window or tab follows the current folder.
    /// </remarks>
    public partial class FileExplorerView : IDisposable {
        const string Caption = "File Explorer";

        readonly HashSet<UPath> selected = new();
        readonly Stack<UPath> backHistory = new();
        readonly Stack<UPath> forwardHistory = new();

        ElementReference root;
        ElementReference list;
        ElementReference fileMenuButton;
        ElementReference editMenuButton;
        ElementReference viewMenuButton;
        ElementReference renameInput;
        InputFile? uploadInput;

        UPath current = ExplorerPaths.DriveRoot;
        List<ExplorerItem> items = new();
        List<ExplorerItem> visible = new();
        string addressText = "";
        string searchText = "";

        ExplorerViewMode viewMode = ExplorerViewMode.Details;
        ExplorerSortColumn sortColumn = ExplorerSortColumn.Name;
        bool sortAscending = true;
        bool showRibbon = true;
        bool showNavigationPane = true;

        int focusIndex = -1;
        int anchorIndex = -1;
        int pendingSingleSelect = -1;
        bool scrollToFocus;

        UPath? renaming;
        string renameText = "";
        bool focusRenameInput;

        List<UPath>? dragging;
        UPath? dropTarget;
        UPath? dropFolder;          // the folder something was just dropped on, if not on the background
        UPath uploadFolder;         // where the dropped files that are on their way go
        int droppedCount;

        int version;
        string lastTitle = "";

        [Inject]
        IronRuntime Iron { get; set; } = default!;

        [Inject]
        devenv.Editor.TextEditorService TextEditor { get; set; } = default!;

        [Inject]
        devenv.Programs.ProgramService Programs { get; set; } = default!;

        [Inject]
        IJSRuntime JS { get; set; } = default!;

        /// <summary>
        /// The folder to show first, as a Windows path such as <c>C:\System</c>. Defaults to C:\.
        /// </summary>
        [Parameter]
        public string? InitialPath { get; set; }

        /// <summary>
        /// Whether the ribbon starts visible. It can be toggled from the View menu.
        /// </summary>
        [Parameter]
        public bool ShowRibbon { get; set; } = true;

        /// <summary>
        /// The iron window or tab this explorer is shown in, if any. Its title follows the current folder.
        /// </summary>
        [CascadingParameter]
        public IronContentHandle? Host { get; set; }

        ExplorerOperations Operations { get; } = new(VM.Instance.Disk);

        bool HasSelection => selected.Count > 0;

        bool CanGoBack => backHistory.Count > 0;

        bool CanGoForward => forwardHistory.Count > 0;

        bool CanGoUp => current != ExplorerPaths.DriveRoot;

        int DiskPercent => Operations.QuotaBytes == 0 ? 0 : (int)Math.Round(Operations.UsedBytes * 100.0 / Operations.QuotaBytes);

        /// <summary>
        /// The total size of the selection when it holds only files, like Explorer's status bar.
        /// </summary>
        long? SelectedFilesSize {
            get {
                List<ExplorerItem> s = SelectedItems();
                return s.Count > 0 && s.All(i => !i.IsDirectory) ? s.Sum(i => i.Size) : null;
            }
        }

        // ---------------------------------------------------------------- Lifecycle

        protected override void OnInitialized() {
            showRibbon = ShowRibbon;
            if (InitialPath != null && ExplorerPaths.TryParseFolder(Operations.FileSystem, InitialPath, out UPath start)) {
                current = start;
            }
            Load();
            ExplorerClipboard.Changed += OnSharedStateChanged;
            ExplorerOperations.DiskChanged += OnDiskChanged;
        }

        protected override async Task OnAfterRenderAsync(bool firstRender) {
            if (firstRender) {
                await JS.InvokeVoidAsync("DomInitExplorer", root);
                await list.FocusAsync(preventScroll: true);
            }
            if (focusRenameInput) {
                focusRenameInput = false;
                string name = renameText;
                bool isFile = renaming is UPath r && Operations.FileSystem.FileExists(r);
                int dot = name.LastIndexOf('.');
                await JS.InvokeVoidAsync("DomFocusAndSelect", renameInput, isFile && dot > 0 ? dot : -1);
            }
            if (scrollToFocus) {
                scrollToFocus = false;
                await JS.InvokeVoidAsync("DomScrollChildIntoView", list, focusIndex);
            }
            await UpdateHostTitleAsync();
        }

        public void Dispose() {
            ExplorerClipboard.Changed -= OnSharedStateChanged;
            ExplorerOperations.DiskChanged -= OnDiskChanged;
        }

        void OnSharedStateChanged() {
            _ = InvokeAsync(StateHasChanged);
        }

        void OnDiskChanged() {
            _ = InvokeAsync(() => {
                Load();
                StateHasChanged();
            });
        }

        async Task UpdateHostTitleAsync() {
            string title = ExplorerPaths.GetDisplayName(current);
            if (title == lastTitle) {
                return;
            }
            lastTitle = title;
            if (Host is IronDocumentTab tab) {
                await tab.SetTitleAsync(title);
            } else if (Host is IronWindow window) {
                await window.SetTitleAsync(title);
            }
        }

        // ---------------------------------------------------------------- Listing

        /// <summary>
        /// Lists the current folder again, keeping the selection of items that still exist.
        /// If the folder itself is gone (for example deleted by a program in the VM), goes up
        /// to the nearest folder that still exists.
        /// </summary>
        void Load() {
            IFileSystem fs = Operations.FileSystem;
            while (current != ExplorerPaths.DriveRoot && !fs.DirectoryExists(current)) {
                current = current.GetDirectory();
            }
            items = fs.EnumeratePaths(current, "*", SearchOption.TopDirectoryOnly, SearchTarget.Both)
                .Select(p => ExplorerItem.Read(fs, p))
                .ToList();
            addressText = ExplorerPaths.ToDisplay(current);
            if (renaming is UPath r && !items.Any(i => i.Path == r)) {
                renaming = null;
            }
            version++;
            UpdateVisible();
        }

        /// <summary>
        /// Applies the search filter and the sort order to the listed items.
        /// </summary>
        void UpdateVisible() {
            UPath? focused = focusIndex >= 0 && focusIndex < visible.Count ? visible[focusIndex].Path : null;

            IEnumerable<ExplorerItem> query = items;
            if (!string.IsNullOrWhiteSpace(searchText)) {
                string needle = searchText.Trim();
                query = query.Where(i => i.Name.Contains(needle, StringComparison.OrdinalIgnoreCase));
            }
            List<ExplorerItem> sorted = query.ToList();
            sorted.Sort(CompareItems);
            visible = sorted;

            // Never keep hidden items selected: Delete must only act on what the user sees.
            selected.IntersectWith(visible.Select(i => i.Path));
            focusIndex = focused is UPath f ? visible.FindIndex(i => i.Path == f) : -1;
            if (anchorIndex >= visible.Count) {
                anchorIndex = -1;
            }
        }

        int CompareItems(ExplorerItem a, ExplorerItem b) {
            // Folders always come first, as in Explorer.
            if (a.IsDirectory != b.IsDirectory) {
                return a.IsDirectory ? -1 : 1;
            }
            int result = sortColumn switch {
                ExplorerSortColumn.Modified => a.Modified.CompareTo(b.Modified),
                ExplorerSortColumn.Type => string.Compare(a.TypeName, b.TypeName, StringComparison.OrdinalIgnoreCase),
                ExplorerSortColumn.Size => a.Size.CompareTo(b.Size),
                _ => 0
            };
            if (result == 0) {
                result = NaturalCompare(a.Name, b.Name);
            }
            return sortAscending ? result : -result;
        }

        /// <summary>
        /// Compares names the way Explorer does, with numbers by value: "file2" before "file10".
        /// </summary>
        static int NaturalCompare(string x, string y) {
            int i = 0;
            int j = 0;
            while (i < x.Length && j < y.Length) {
                if (char.IsDigit(x[i]) && char.IsDigit(y[j])) {
                    int si = i;
                    int sj = j;
                    while (i < x.Length && char.IsDigit(x[i])) {
                        i++;
                    }
                    while (j < y.Length && char.IsDigit(y[j])) {
                        j++;
                    }
                    string nx = x.Substring(si, i - si).TrimStart('0');
                    string ny = y.Substring(sj, j - sj).TrimStart('0');
                    int c = nx.Length != ny.Length ? nx.Length.CompareTo(ny.Length) : string.CompareOrdinal(nx, ny);
                    if (c != 0) {
                        return c;
                    }
                } else {
                    int c = char.ToUpperInvariant(x[i]).CompareTo(char.ToUpperInvariant(y[j]));
                    if (c != 0) {
                        return c;
                    }
                    i++;
                    j++;
                }
            }
            return (x.Length - i).CompareTo(y.Length - j);
        }

        void SortBy(ExplorerSortColumn column) {
            if (sortColumn == column) {
                sortAscending = !sortAscending;
            } else {
                sortColumn = column;
                sortAscending = column != ExplorerSortColumn.Modified;
            }
            UpdateVisible();
        }

        string SortArrow(ExplorerSortColumn column) {
            return sortColumn != column ? "" : sortAscending ? "▲" : "▼";
        }

        List<ExplorerItem> SelectedItems() {
            return visible.Where(i => selected.Contains(i.Path)).ToList();
        }

        string SelectionStatusText() {
            string text = $"{selected.Count} {(selected.Count == 1 ? "item" : "items")} selected";
            return SelectedFilesSize is long size ? text + "  " + ExplorerPaths.FormatSize(size) : text;
        }

        static string Tooltip(ExplorerItem item) {
            StringBuilder sb = new();
            sb.Append(item.Name).Append('\n').Append("Type: ").Append(item.TypeName);
            if (!item.IsDirectory) {
                sb.Append('\n').Append("Size: ").Append(ExplorerPaths.FormatSize(item.Size));
            }
            sb.Append('\n').Append("Date modified: ").Append(item.Modified.ToString("g", CultureInfo.CurrentCulture));
            return sb.ToString();
        }

        // ---------------------------------------------------------------- Navigation

        Task NavigateAsync(UPath folder) {
            return NavigateCoreAsync(folder, addToHistory: true, select: null);
        }

        async Task NavigateCoreAsync(UPath folder, bool addToHistory, UPath? select) {
            await CommitRenameAsync();
            if (!Operations.FileSystem.DirectoryExists(folder)) {
                await ShowErrorAsync($"'{ExplorerPaths.ToDisplay(folder)}' is unavailable. It may have been moved or deleted.");
                Load();
                return;
            }
            if (folder != current) {
                if (addToHistory) {
                    backHistory.Push(current);
                    forwardHistory.Clear();
                }
                current = folder;
                selected.Clear();
                focusIndex = -1;
                anchorIndex = -1;
                searchText = "";
            }
            Load();
            if (select is UPath s) {
                SelectPaths(new[] { s });
            }
        }

        async Task GoBackAsync() {
            if (backHistory.Count > 0) {
                UPath from = current;
                forwardHistory.Push(current);
                await NavigateCoreAsync(backHistory.Pop(), addToHistory: false, select: from);
            }
        }

        async Task GoForwardAsync() {
            if (forwardHistory.Count > 0) {
                UPath from = current;
                backHistory.Push(current);
                await NavigateCoreAsync(forwardHistory.Pop(), addToHistory: false, select: from);
            }
        }

        async Task GoUpAsync() {
            if (CanGoUp) {
                // Select the folder we came from, as Explorer does.
                await NavigateCoreAsync(current.GetDirectory(), addToHistory: true, select: current);
            }
        }

        Task RefreshAsync() {
            Operations.RecalculateUsage();
            Load();
            return Task.CompletedTask;
        }

        async Task OnAddressKeyDownAsync(KeyboardEventArgs e) {
            if (e.Key == "Enter") {
                if (ExplorerPaths.TryParseFolder(Operations.FileSystem, addressText, out UPath folder)) {
                    await NavigateAsync(folder);
                    await list.FocusAsync();
                } else {
                    string typed = addressText;
                    await ShowErrorAsync($"Windows can't find '{typed}'. Check the spelling and try again.");
                }
            } else if (e.Key == "Escape") {
                ResetAddress();
                await list.FocusAsync();
            }
        }

        void ResetAddress() {
            addressText = ExplorerPaths.ToDisplay(current);
        }

        async Task OnSearchKeyDown(KeyboardEventArgs e) {
            if (e.Key == "Escape") {
                searchText = "";
                UpdateVisible();
                await list.FocusAsync();
            } else if (e.Key == "Enter" || e.Key == "ArrowDown") {
                if (visible.Count > 0) {
                    SelectOnly(0);
                }
                await list.FocusAsync();
            }
        }

        // ---------------------------------------------------------------- Selection

        void SelectOnly(int index) {
            selected.Clear();
            if (index >= 0 && index < visible.Count) {
                selected.Add(visible[index].Path);
            }
            focusIndex = index;
            anchorIndex = index;
            scrollToFocus = true;
        }

        void ToggleSelection(int index) {
            UPath path = visible[index].Path;
            if (!selected.Remove(path)) {
                selected.Add(path);
            }
            focusIndex = index;
            anchorIndex = index;
        }

        void SelectRange(int from, int to, bool additive) {
            if (!additive) {
                selected.Clear();
            }
            int start = Math.Max(0, Math.Min(from, to));
            int end = Math.Min(visible.Count - 1, Math.Max(from, to));
            for (int i = start; i <= end; i++) {
                selected.Add(visible[i].Path);
            }
            focusIndex = to;
            scrollToFocus = true;
        }

        void SelectAll() {
            selected.Clear();
            selected.UnionWith(visible.Select(i => i.Path));
        }

        void SelectNone() {
            selected.Clear();
        }

        void InvertSelection() {
            HashSet<UPath> all = visible.Select(i => i.Path).ToHashSet();
            all.ExceptWith(selected);
            selected.Clear();
            selected.UnionWith(all);
        }

        void SelectPaths(IEnumerable<UPath> paths) {
            selected.Clear();
            foreach (UPath p in paths) {
                if (visible.Any(i => i.Path == p)) {
                    selected.Add(p);
                }
            }
            focusIndex = visible.FindIndex(i => selected.Contains(i.Path));
            anchorIndex = focusIndex;
            scrollToFocus = focusIndex >= 0;
        }

        void OnItemMouseDown(MouseEventArgs e, int index) {
            UPath path = visible[index].Path;
            pendingSingleSelect = -1;
            if (e.Button == 2) {
                // Right click keeps a selection the item is part of, for the context menu.
                if (!selected.Contains(path)) {
                    SelectOnly(index);
                }
                return;
            }
            if (e.Button != 0) {
                return;
            }
            if (e.CtrlKey) {
                ToggleSelection(index);
            } else if (e.ShiftKey) {
                SelectRange(anchorIndex >= 0 ? anchorIndex : index, index, additive: false);
            } else if (selected.Contains(path)) {
                // Wait for the click: this may be the start of dragging the whole selection.
                pendingSingleSelect = index;
                focusIndex = index;
                anchorIndex = index;
            } else {
                SelectOnly(index);
            }
        }

        void OnItemClick(MouseEventArgs e, int index) {
            if (pendingSingleSelect == index && !e.CtrlKey && !e.ShiftKey) {
                SelectOnly(index);
            }
            pendingSingleSelect = -1;
        }

        void OnBackgroundMouseDown(MouseEventArgs e) {
            if (e.Button == 0 && !e.CtrlKey && !e.ShiftKey) {
                SelectNone();
                focusIndex = -1;
            }
        }

        // ---------------------------------------------------------------- Keyboard

        async Task OnRootKeyDownAsync(KeyboardEventArgs e) {
            if (e.Key == "F5") {
                await RefreshAsync();
            } else if (e.AltKey && e.Key == "ArrowLeft") {
                await GoBackAsync();
            } else if (e.AltKey && e.Key == "ArrowRight") {
                await GoForwardAsync();
            } else if (e.AltKey && e.Key == "ArrowUp") {
                await GoUpAsync();
            }
        }

        async Task OnListKeyDownAsync(KeyboardEventArgs e) {
            if (renaming != null || e.AltKey) {
                // Typing in the rename box, or a navigation key the root handles.
                if (e.AltKey && e.Key == "Enter") {
                    await ShowPropertiesAsync();
                }
                return;
            }
            string key = e.Key;
            if (e.CtrlKey) {
                switch (key.ToUpperInvariant()) {
                    case "A":
                        SelectAll();
                        break;
                    case "C":
                        CutOrCopy(cut: false);
                        break;
                    case "X":
                        CutOrCopy(cut: true);
                        break;
                    case "V":
                        await PasteAsync(current);
                        break;
                }
                return;
            }
            switch (key) {
                case "Enter":
                    await OpenSelectionAsync();
                    return;
                case "Backspace":
                    await GoBackOrUpAsync();
                    return;
                case "Delete":
                    await DeleteSelectedAsync();
                    return;
                case "F2":
                    BeginRenameSelected();
                    return;
                case "ArrowDown":
                case "ArrowRight" when viewMode == ExplorerViewMode.LargeIcons:
                    MoveFocus(focusIndex + 1, e.ShiftKey);
                    return;
                case "ArrowUp":
                case "ArrowLeft" when viewMode == ExplorerViewMode.LargeIcons:
                    MoveFocus(focusIndex < 0 ? 0 : focusIndex - 1, e.ShiftKey);
                    return;
                case "PageDown":
                    MoveFocus(focusIndex + 10, e.ShiftKey);
                    return;
                case "PageUp":
                    MoveFocus(focusIndex - 10, e.ShiftKey);
                    return;
                case "Home":
                    MoveFocus(0, e.ShiftKey);
                    return;
                case "End":
                    MoveFocus(visible.Count - 1, e.ShiftKey);
                    return;
                case "Escape":
                    SelectNone();
                    return;
            }
            if (key.Length == 1 && key != " ") {
                JumpToLetter(key);
            }
        }

        async Task GoBackOrUpAsync() {
            if (CanGoBack) {
                await GoBackAsync();
            } else {
                await GoUpAsync();
            }
        }

        void MoveFocus(int index, bool extend) {
            if (visible.Count == 0) {
                return;
            }
            index = Math.Clamp(index, 0, visible.Count - 1);
            if (extend && anchorIndex >= 0) {
                SelectRange(anchorIndex, index, additive: false);
            } else {
                SelectOnly(index);
            }
        }

        /// <summary>
        /// Typing a letter selects the next item whose name starts with it, as in Explorer.
        /// </summary>
        void JumpToLetter(string letter) {
            for (int step = 1; step <= visible.Count; step++) {
                int i = (Math.Max(focusIndex, -1) + step) % visible.Count;
                if (visible[i].Name.StartsWith(letter, StringComparison.OrdinalIgnoreCase)) {
                    SelectOnly(i);
                    return;
                }
            }
        }

        // ---------------------------------------------------------------- Opening

        async Task OpenSelectionAsync() {
            ExplorerItem? item = focusIndex >= 0 && focusIndex < visible.Count && selected.Contains(visible[focusIndex].Path)
                ? visible[focusIndex]
                : SelectedItems().FirstOrDefault();
            if (item != null) {
                await OpenAsync(item);
            }
        }

        async Task EditAsync(ExplorerItem item) {
            try {
                await TextEditor.OpenFileAsync(item.Path);
            } catch (Exception e) {
                Console.WriteLine(e);
                await IronMessageBox.ShowAsync(e.Message, "File Explorer", IronMessageBoxButtons.OK, IronMessageBoxIcon.Error);
            }
        }

        async Task OpenAsync(ExplorerItem item) {
            if (renaming != null) {
                return;
            }
            if (item.IsDirectory) {
                await NavigateAsync(item.Path);
                return;
            }
            if (devenv.Programs.ProgramService.IsProgram(item.Name)) {
                await Programs.RunAsync(item.Path);
                return;
            }
            await PreviewAsync(item);
        }

        async Task PreviewAsync(ExplorerItem item) {
            await Iron.CreateWindowAsync<FilePreviewView>(
                new IronWindowOptions { Title = item.Name, Width = 760, Height = 480 },
                new Dictionary<string, object?> {
                    [nameof(FilePreviewView.FileSystem)] = Operations.FileSystem,
                    [nameof(FilePreviewView.Path)] = item.Path
                });
        }

        async Task OpenInNewWindowAsync(UPath folder) {
            await Iron.CreateWindowAsync<FileExplorerView>(
                new IronWindowOptions { Title = ExplorerPaths.GetDisplayName(folder), Width = 820, Height = 520 },
                new Dictionary<string, object?> {
                    [nameof(InitialPath)] = ExplorerPaths.ToDisplay(folder),
                    [nameof(ShowRibbon)] = showRibbon
                });
        }

        // ---------------------------------------------------------------- Rename

        void BeginRenameSelected() {
            List<ExplorerItem> s = SelectedItems();
            if (s.Count == 1) {
                BeginRename(s[0].Path);
            }
        }

        void BeginRename(UPath path) {
            renaming = path;
            renameText = path.GetName();
            focusRenameInput = true;
        }

        async Task OnRenameKeyDownAsync(KeyboardEventArgs e) {
            if (e.Key == "Enter") {
                await CommitRenameAsync();
                await list.FocusAsync();
            } else if (e.Key == "Escape") {
                renaming = null;
                await list.FocusAsync();
            }
        }

        async Task CommitRenameAsync() {
            if (renaming is not UPath path) {
                return;
            }
            // Clear first: removing the input makes it fire blur, which calls this again.
            renaming = null;
            string text = renameText;
            try {
                UPath renamed = Operations.Rename(path, text);
                Load();
                SelectPaths(new[] { renamed });
            } catch (Exception e) when (e is ExplorerException or IOException or UnauthorizedAccessException) {
                await ShowErrorAsync(e.Message);
                // Let the user fix the name, as Explorer does.
                if (Operations.FileSystem.FileExists(path) || Operations.FileSystem.DirectoryExists(path)) {
                    BeginRename(path);
                    renameText = text;
                    StateHasChanged();
                }
            }
        }

        // ---------------------------------------------------------------- Create, delete

        async Task NewFolderAsync() {
            await RunAsync(() => {
                UPath folder = Operations.CreateFolder(current);
                Load();
                SelectPaths(new[] { folder });
                BeginRename(folder);
            });
        }

        async Task NewTextFileAsync() {
            await RunAsync(() => {
                UPath file = Operations.CreateTextFile(current);
                Load();
                SelectPaths(new[] { file });
                BeginRename(file);
            });
        }

        async Task DeleteSelectedAsync() {
            List<ExplorerItem> targets = SelectedItems();
            if (targets.Count == 0) {
                return;
            }
            string question = targets.Count == 1
                ? $"Are you sure you want to permanently delete this {(targets[0].IsDirectory ? "folder" : "file")}?\n\n{targets[0].Name}"
                : $"Are you sure you want to permanently delete these {targets.Count} items?";
            IronDialogResult answer = await Iron.ShowMessageBoxAsync(
                question,
                targets.Count == 1 ? (targets[0].IsDirectory ? "Delete Folder" : "Delete File") : "Delete Multiple Items",
                IronMessageBoxButtons.YesNo,
                IronMessageBoxIcon.Warning);
            if (answer != IronDialogResult.Yes) {
                return;
            }
            await RunAsync(() => {
                Operations.Delete(targets.Select(t => t.Path));
                selected.Clear();
                Load();
            });
            StateHasChanged();
        }

        // ---------------------------------------------------------------- Clipboard, drag and drop

        void CutOrCopy(bool cut) {
            List<ExplorerItem> s = SelectedItems();
            if (s.Count > 0) {
                ExplorerClipboard.Set(s.Select(i => i.Path), cut);
            }
        }

        async Task PasteAsync(UPath targetFolder) {
            if (!ExplorerClipboard.HasItems) {
                return;
            }
            bool move = ExplorerClipboard.IsCut;
            List<UPath> sources = ExplorerClipboard.Paths.ToList();
            await RunAsync(() => {
                List<UPath> results = Operations.Transfer(sources, targetFolder, move);
                if (move) {
                    // Cut items can only be pasted once, as in Explorer.
                    ExplorerClipboard.Clear();
                }
                Load();
                if (targetFolder == current) {
                    SelectPaths(results);
                }
            });
        }

        void OnDragStart(int index) {
            pendingSingleSelect = -1;
            if (!selected.Contains(visible[index].Path)) {
                SelectOnly(index);
            }
            dragging = SelectedItems().Select(i => i.Path).ToList();
            StorageDrag.Paths = dragging;       // for Solution Explorer
        }

        void OnDragEnd() {
            dragging = null;
            dropTarget = null;
            StorageDrag.Paths = [];
        }

        void OnDragEnterItem(ExplorerItem item) {
            dropTarget = dragging != null && item.IsDirectory && !dragging.Contains(item.Path) ? item.Path : null;
        }

        Task DropOnItemAsync(ExplorerItem item) {
            return item.IsDirectory ? DropIntoAsync(item.Path) : Task.CompletedTask;
        }

        // Runs after the folder below the mouse, if any, got the event.
        void OnDrop(DragEventArgs e) {
            uploadFolder = dropFolder ?? current;
            dropFolder = null;
            droppedCount = e.DataTransfer.Files.Length;
        }

        async Task DropIntoAsync(UPath folder) {
            if (dragging == null) {
                dropFolder = folder;    // files from the user's computer; their contents follow, see UploadDroppedAsync
                return;
            }
            List<UPath>? sources = dragging;
            dragging = null;
            dropTarget = null;
            if (sources == null || sources.Count == 0 || sources.Contains(folder)) {
                return;
            }
            await RunAsync(() => {
                Operations.Transfer(sources, folder, move: true);
                Load();
            });
        }

        // ---------------------------------------------------------------- Upload, download

        Task UploadAsync(InputFileChangeEventArgs e) => UploadAsync(e, current);

        async Task UploadDroppedAsync(InputFileChangeEventArgs e) {
            int count = droppedCount;
            if (e.FileCount > 0) {
                await UploadAsync(e, uploadFolder);
            }
            if (e.FileCount < count) {
                await Iron.ShowMessageBoxAsync("Folders cannot be dropped here. Drop the files in them instead.", Caption, IronMessageBoxButtons.OK, IronMessageBoxIcon.Information);
            }
        }

        async Task UploadAsync(InputFileChangeEventArgs e, UPath folder) {
            IReadOnlyList<IBrowserFile> files = e.GetMultipleFiles(Math.Max(1, e.FileCount));
            if (files.Count == 0) {
                return;
            }
            List<UPath> uploaded = new();
            string? problem = null;
            await using (IronWaitDialog wait = Iron.StartWaitDialog(Caption,
                new IronWaitDialogProgress("Uploading files...", IsCancelable: true, TotalSteps: files.Count))) {
                for (int i = 0; i < files.Count; i++) {
                    if (wait.IsCancellationRequested) {
                        break;
                    }
                    IBrowserFile file = files[i];
                    wait.Report(wait.Progress with { ProgressText = file.Name, CurrentStep = i });
                    if (file.Size > Operations.FreeBytes) {
                        problem = $"There is not enough space on {ExplorerPaths.DriveLabel} for '{file.Name}' ({ExplorerPaths.FormatSize(file.Size)}).\n\n"
                            + $"Only {ExplorerPaths.FormatSize(Operations.FreeBytes)} is free.";
                        break;
                    }
                    try {
                        using MemoryStream buffer = new();
                        await using (Stream stream = file.OpenReadStream(maxAllowedSize: file.Size)) {
                            await stream.CopyToAsync(buffer, wait.CancellationToken);
                        }
                        uploaded.Add(Operations.WriteNewFile(folder, file.Name, buffer.ToArray()));
                    } catch (OperationCanceledException) {
                        break;
                    } catch (Exception ex) when (ex is ExplorerException or IOException) {
                        problem = ex.Message;
                        break;
                    }
                }
            }
            Load();
            if (folder == current) {
                SelectPaths(uploaded);
            }
            if (problem != null) {
                await ShowErrorAsync(problem);
            }
        }

        async Task ChooseFilesToUploadAsync() {
            if (uploadInput?.Element is ElementReference input) {
                await JS.InvokeVoidAsync("DomClick", input);
            }
        }

        /// <summary>
        /// Downloads a single file as is, and folders or several items as one .zip file.
        /// </summary>
        async Task DownloadAsync() {
            List<ExplorerItem> targets = SelectedItems();
            if (targets.Count == 0) {
                return;
            }
            IFileSystem fs = Operations.FileSystem;
            try {
                if (targets.Count == 1 && !targets[0].IsDirectory) {
                    byte[] bytes = fs.ReadAllBytes(targets[0].Path);
                    await JS.InvokeVoidAsync("DomDownloadFile", targets[0].Name, bytes, "application/octet-stream");
                    return;
                }
                string zipName = (targets.Count == 1 ? targets[0].Name : ExplorerPaths.GetDisplayName(current).Replace(":", "")) + ".zip";
                byte[] zip;
                await using (IronWaitDialog wait = Iron.StartWaitDialog(Caption,
                    new IronWaitDialogProgress("Compressing files...", ProgressText: zipName))) {
                    using MemoryStream buffer = new();
                    using (ZipArchive archive = new(buffer, ZipArchiveMode.Create, leaveOpen: true)) {
                        foreach (ExplorerItem item in targets) {
                            AddToZip(archive, fs, item.Path, item.Name);
                            // Let the dialog paint between items.
                            await Task.Delay(1);
                        }
                    }
                    zip = buffer.ToArray();
                }
                await JS.InvokeVoidAsync("DomDownloadFile", zipName, zip, "application/zip");
            } catch (IOException e) {
                await ShowErrorAsync("The download failed: " + e.Message);
            }
        }

        static void AddToZip(ZipArchive archive, IFileSystem fs, UPath path, string entryName) {
            if (fs.DirectoryExists(path)) {
                List<UPath> children = fs.EnumeratePaths(path, "*", SearchOption.TopDirectoryOnly, SearchTarget.Both).ToList();
                if (children.Count == 0) {
                    archive.CreateEntry(entryName + "/");
                }
                foreach (UPath child in children) {
                    AddToZip(archive, fs, child, entryName + "/" + child.GetName());
                }
                return;
            }
            ZipArchiveEntry entry = archive.CreateEntry(entryName, CompressionLevel.Fastest);
            entry.LastWriteTime = fs.GetLastWriteTime(path);
            using Stream output = entry.Open();
            using Stream input = fs.OpenFile(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            input.CopyTo(output);
        }

        async Task CopyPathAsync(UPath path) {
            try {
                await JS.InvokeVoidAsync("navigator.clipboard.writeText", ExplorerPaths.ToDisplay(path));
            } catch (JSException) {
                await ShowErrorAsync("The browser did not allow copying to the clipboard.");
            }
        }

        // ---------------------------------------------------------------- Properties

        async Task ShowPropertiesAsync() {
            List<ExplorerItem> targets = SelectedItems();
            StringBuilder sb = new();
            string caption;
            try {
                if (targets.Count == 0) {
                    caption = ExplorerPaths.GetDisplayName(current) + " Properties";
                    AppendFolderProperties(sb, ExplorerItem.Read(Operations.FileSystem, current));
                    if (current == ExplorerPaths.DriveRoot) {
                        sb.Append('\n')
                          .Append("Used space:\t").Append(ExplorerPaths.FormatSizeWithBytes(Operations.UsedBytes)).Append('\n')
                          .Append("Free space:\t").Append(ExplorerPaths.FormatSizeWithBytes(Operations.FreeBytes)).Append('\n')
                          .Append("Capacity:\t").Append(ExplorerPaths.FormatSizeWithBytes(Operations.QuotaBytes));
                    }
                } else if (targets.Count == 1) {
                    caption = targets[0].Name + " Properties";
                    if (targets[0].IsDirectory) {
                        AppendFolderProperties(sb, targets[0]);
                    } else {
                        AppendFileProperties(sb, targets[0]);
                    }
                } else {
                    caption = "Properties";
                    ExplorerStats total = default;
                    foreach (ExplorerItem item in targets) {
                        ExplorerStats s = Operations.GetStats(item.Path);
                        total = new ExplorerStats(total.Bytes + s.Bytes, total.BytesOnDisk + s.BytesOnDisk, total.Files + s.Files, total.Folders + s.Folders + (item.IsDirectory ? 1 : 0));
                    }
                    sb.Append(Describe(total)).Append('\n')
                      .Append("Location:\t").Append(ExplorerPaths.ToDisplay(current)).Append('\n')
                      .Append("Size:\t\t").Append(ExplorerPaths.FormatSizeWithBytes(total.Bytes)).Append('\n')
                      .Append("Size on disk:\t").Append(ExplorerPaths.FormatSizeWithBytes(total.BytesOnDisk));
                }
            } catch (IOException e) {
                await ShowErrorAsync(e.Message);
                return;
            }
            await Iron.ShowMessageBoxAsync(sb.ToString(), caption, IronMessageBoxButtons.OK, IronMessageBoxIcon.Information);
        }

        void AppendFileProperties(StringBuilder sb, ExplorerItem item) {
            sb.Append("Name:\t\t").Append(item.Name).Append('\n')
              .Append("Type:\t\t").Append(item.TypeName).Append('\n')
              .Append("Location:\t").Append(ExplorerPaths.ToDisplay(item.Path.GetDirectory())).Append('\n')
              .Append("Size:\t\t").Append(ExplorerPaths.FormatSizeWithBytes(item.Size)).Append('\n')
              .Append("Size on disk:\t").Append(ExplorerPaths.FormatSizeWithBytes(RuntimeSpy.VirtualMachine.VMDisk.GetChargedBytes(item.Size))).Append('\n')
              .Append('\n');
            AppendDatesAndAttributes(sb, item);
        }

        void AppendFolderProperties(StringBuilder sb, ExplorerItem item) {
            ExplorerStats stats = Operations.GetStats(item.Path);
            sb.Append("Name:\t\t").Append(ExplorerPaths.GetDisplayName(item.Path)).Append('\n')
              .Append("Type:\t\t").Append(item.Path == ExplorerPaths.DriveRoot ? "Local Disk" : "File folder").Append('\n');
            if (item.Path != ExplorerPaths.DriveRoot) {
                sb.Append("Location:\t").Append(ExplorerPaths.ToDisplay(item.Path.GetDirectory())).Append('\n');
            }
            sb.Append("Size:\t\t").Append(ExplorerPaths.FormatSizeWithBytes(stats.Bytes)).Append('\n')
              .Append("Size on disk:\t").Append(ExplorerPaths.FormatSizeWithBytes(stats.BytesOnDisk)).Append('\n')
              .Append("Contains:\t").Append(Describe(stats)).Append('\n')
              .Append('\n');
            AppendDatesAndAttributes(sb, item);
        }

        static void AppendDatesAndAttributes(StringBuilder sb, ExplorerItem item) {
            sb.Append("Created:\t").Append(item.Created.ToString("F", CultureInfo.CurrentCulture)).Append('\n')
              .Append("Modified:\t").Append(item.Modified.ToString("F", CultureInfo.CurrentCulture)).Append('\n');
            List<string> attributes = new();
            if (item.Attributes.HasFlag(FileAttributes.ReadOnly)) {
                attributes.Add("Read-only");
            }
            if (item.Attributes.HasFlag(FileAttributes.Hidden)) {
                attributes.Add("Hidden");
            }
            if (item.Attributes.HasFlag(FileAttributes.System)) {
                attributes.Add("System");
            }
            if (item.Attributes.HasFlag(FileAttributes.Archive)) {
                attributes.Add("Archive");
            }
            sb.Append("Attributes:\t").Append(attributes.Count == 0 ? "None" : string.Join(", ", attributes));
        }

        static string Describe(ExplorerStats stats) {
            return $"{stats.Files.ToString("N0", CultureInfo.CurrentCulture)} {(stats.Files == 1 ? "file" : "files")}, "
                + $"{stats.Folders.ToString("N0", CultureInfo.CurrentCulture)} {(stats.Folders == 1 ? "folder" : "folders")}";
        }

        // ---------------------------------------------------------------- Menus

        async Task ShowMenuAsync(ElementReference anchor, List<IronMenuItem> menu) {
            await CommitRenameAsync();
            await Iron.ShowContextMenuAsync(anchor, menu);
        }

        async Task OnItemContextMenuAsync(MouseEventArgs e, int index) {
            await CommitRenameAsync();
            ExplorerItem item = visible[index];
            List<ExplorerItem> s = SelectedItems();
            bool single = s.Count == 1;
            List<IronMenuItem> menu = new();
            if (!item.IsDirectory && devenv.Programs.ProgramService.IsProgram(item.Name)) {
                // Not Item(...), which would take the focus back from the program's window.
                menu.Add(new IronMenuItem("Run", () => InvokeAsync(() => Programs.RunAsync(item.Path))) { Shortcut = "Enter" });
            }
            menu.Add(item.IsDirectory ? Item("Open", () => OpenAsync(item)) : Item("Preview", () => PreviewAsync(item)));
            if (!item.IsDirectory && single) {
                menu.Add(Item("Edit", () => EditAsync(item)));
            }
            if (item.IsDirectory && single) {
                menu.Add(Item("Open in new window", () => OpenInNewWindowAsync(item.Path)));
            }
            menu.Add(IronMenuItem.Separator);
            menu.Add(Item("Cut", () => CutOrCopy(cut: true), "Ctrl+X"));
            menu.Add(Item("Copy", () => CutOrCopy(cut: false), "Ctrl+C"));
            if (item.IsDirectory && single) {
                menu.Add(Item("Paste into folder", () => PasteAsync(item.Path), disabled: !ExplorerClipboard.HasItems));
            }
            menu.Add(IronMenuItem.Separator);
            menu.Add(Item(s.Count == 1 && !item.IsDirectory ? "Download" : "Download as .zip", DownloadAsync));
            menu.Add(Item("Copy path", () => CopyPathAsync(item.Path)));
            menu.Add(IronMenuItem.Separator);
            menu.Add(Item("Delete", DeleteSelectedAsync, "Del"));
            menu.Add(Item("Rename", BeginRenameSelected, "F2", disabled: !single));
            menu.Add(IronMenuItem.Separator);
            menu.Add(Item("Properties", ShowPropertiesAsync, "Alt+Enter"));
            await Iron.ShowContextMenuAsync(e.ClientX, e.ClientY, menu);
        }

        async Task OnBackgroundContextMenuAsync(MouseEventArgs e) {
            await CommitRenameAsync();
            List<IronMenuItem> menu = new() {
                BuildViewModeSubmenu(),
                BuildSortSubmenu(),
                Item("Refresh", RefreshAsync, "F5"),
                IronMenuItem.Separator,
                Item("Paste", () => PasteAsync(current), "Ctrl+V", disabled: !ExplorerClipboard.HasItems),
                IronMenuItem.Separator,
                new IronMenuItem("New") {
                    Items = {
                        Item("Folder", NewFolderAsync),
                        Item("Text Document", NewTextFileAsync)
                    }
                },
                Item("Upload files...", ChooseFilesToUploadAsync),
                IronMenuItem.Separator,
                Item("Open in new window", () => OpenInNewWindowAsync(current)),
                Item("Copy path", () => CopyPathAsync(current)),
                Item("Properties", ShowPropertiesAsync)
            };
            await Iron.ShowContextMenuAsync(e.ClientX, e.ClientY, menu);
        }

        List<IronMenuItem> BuildFileMenu() {
            List<IronMenuItem> menu = new() {
                new IronMenuItem("New") {
                    Items = {
                        Item("Folder", NewFolderAsync),
                        Item("Text Document", NewTextFileAsync)
                    }
                },
                Item("Open in new window", () => OpenInNewWindowAsync(current)),
                IronMenuItem.Separator,
                Item("Upload files...", ChooseFilesToUploadAsync),
                Item("Download", DownloadAsync, disabled: !HasSelection),
                IronMenuItem.Separator,
                Item("Properties", ShowPropertiesAsync, "Alt+Enter")
            };
            if (Host is IronWindow or IronDocumentTab) {
                menu.Add(IronMenuItem.Separator);
                menu.Add(Item("Close", CloseHostAsync));
            }
            return menu;
        }

        List<IronMenuItem> BuildEditMenu() {
            return new List<IronMenuItem> {
                Item("Cut", () => CutOrCopy(cut: true), "Ctrl+X", disabled: !HasSelection),
                Item("Copy", () => CutOrCopy(cut: false), "Ctrl+C", disabled: !HasSelection),
                Item("Paste", () => PasteAsync(current), "Ctrl+V", disabled: !ExplorerClipboard.HasItems),
                IronMenuItem.Separator,
                Item("Rename", BeginRenameSelected, "F2", disabled: selected.Count != 1),
                Item("Delete", DeleteSelectedAsync, "Del", disabled: !HasSelection),
                IronMenuItem.Separator,
                Item("Copy path", () => CopyPathAsync(current)),
                IronMenuItem.Separator,
                Item("Select all", SelectAll, "Ctrl+A"),
                Item("Select none", SelectNone),
                Item("Invert selection", InvertSelection)
            };
        }

        List<IronMenuItem> BuildViewMenu() {
            return new List<IronMenuItem> {
                BuildViewModeSubmenu(),
                BuildSortSubmenu(),
                IronMenuItem.Separator,
                Item("Navigation pane", () => showNavigationPane = !showNavigationPane, isChecked: showNavigationPane),
                Item("Ribbon", () => showRibbon = !showRibbon, isChecked: showRibbon),
                IronMenuItem.Separator,
                Item("Refresh", RefreshAsync, "F5")
            };
        }

        IronMenuItem BuildViewModeSubmenu() {
            return new IronMenuItem("View") {
                Items = {
                    Item("Large icons", () => viewMode = ExplorerViewMode.LargeIcons, isChecked: viewMode == ExplorerViewMode.LargeIcons),
                    Item("Details", () => viewMode = ExplorerViewMode.Details, isChecked: viewMode == ExplorerViewMode.Details)
                }
            };
        }

        IronMenuItem BuildSortSubmenu() {
            IronMenuItem SortItem(string label, ExplorerSortColumn column) {
                return Item(label, () => {
                    sortColumn = column;
                    UpdateVisible();
                }, isChecked: sortColumn == column);
            }
            return new IronMenuItem("Sort by") {
                Items = {
                    SortItem("Name", ExplorerSortColumn.Name),
                    SortItem("Date modified", ExplorerSortColumn.Modified),
                    SortItem("Type", ExplorerSortColumn.Type),
                    SortItem("Size", ExplorerSortColumn.Size),
                    IronMenuItem.Separator,
                    Item("Ascending", () => { sortAscending = true; UpdateVisible(); }, isChecked: sortAscending),
                    Item("Descending", () => { sortAscending = false; UpdateVisible(); }, isChecked: !sortAscending)
                }
            };
        }

        async Task CloseHostAsync() {
            if (Host is IronWindow window) {
                await window.CloseAsync();
            } else if (Host is IronDocumentTab tab) {
                await tab.CloseAsync();
            }
        }

        /// <summary>
        /// A menu item whose action runs on the renderer and re-renders the explorer afterwards.
        /// Iron menu clicks come from JS, outside Blazor's event handling, so this is needed for
        /// the change to show.
        /// </summary>
        IronMenuItem Item(string label, Func<Task> action, string? shortcut = null, bool disabled = false, bool isChecked = false) {
            return new IronMenuItem(label, () => InvokeAsync(async () => {
                await action();
                StateHasChanged();
                if (renaming == null) {
                    await list.FocusAsync(preventScroll: true);
                }
            })) {
                Shortcut = shortcut,
                IsDisabled = disabled,
                IsChecked = isChecked
            };
        }

        IronMenuItem Item(string label, Action action, string? shortcut = null, bool disabled = false, bool isChecked = false) {
            return Item(label, () => {
                action();
                return Task.CompletedTask;
            }, shortcut, disabled, isChecked);
        }

        // ---------------------------------------------------------------- Errors

        /// <summary>
        /// Runs a disk operation, reporting user-facing failures in a message box.
        /// </summary>
        async Task RunAsync(Action operation) {
            try {
                operation();
            } catch (Exception e) when (e is ExplorerException or IOException or UnauthorizedAccessException) {
                Load();
                await ShowErrorAsync(e.Message);
            }
        }

        async Task ShowErrorAsync(string message) {
            await Iron.ShowMessageBoxAsync(message, Caption, IronMessageBoxButtons.OK, IronMessageBoxIcon.Error);
        }
    }
}
