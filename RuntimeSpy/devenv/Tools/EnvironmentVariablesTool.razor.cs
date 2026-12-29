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

using ClassicUI;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using RuntimeSpy;
using RuntimeSpy.VirtualMachine;

namespace devenv.Tools {
    /// <summary>
    /// Edits the environment variables of the programs in the VM. As on Windows, nothing
    /// applies until OK, and programs that already run keep the variables they have.
    /// </summary>
    public partial class EnvironmentVariablesTool {
        /// <summary>
        /// Components added to ClassicUI stay, so the one window is opened again.
        /// </summary>
        static EnvironmentVariablesTool? instance;

        ClassicWindow window = default!;
        bool isOpen;

        /// <summary>
        /// The variables as edited so far.
        /// </summary>
        VMEnvironment draft = new();
        KeyValuePair<string, string>[] rows = [];
        string? selected;
        string? saveError;

        // The New/Edit Variable window.
        bool isEditing;
        bool focusEditor;
        ElementReference nameInput;
        ElementReference valueInput;

        /// <summary>
        /// The variable that's edited, or null for a new one.
        /// </summary>
        string? editedName;
        string name = string.Empty;
        string value = string.Empty;
        string? editError;

        protected override void OnInitialized() {
            instance = this;
            Open();
        }

        void Open() {
            if (isOpen) {
                window.Activate();
                return;
            }

            SetDraft(new VMEnvironment(VM.Instance.Environment.GetVariables()));
            selected = null;
            isOpen = true;
            StateHasChanged();
        }

        void SetDraft(VMEnvironment environment) {
            draft = environment;
            rows = environment.GetVariables().OrderBy(v => v.Key, StringComparer.OrdinalIgnoreCase).ToArray();
            saveError = null;
        }

        void New() => ShowEditor(null, string.Empty);

        void Edit(string? variable) {
            if (variable != null && draft.TryGetVariable(variable, out string? current)) {
                selected = variable;
                ShowEditor(variable, current!);
            }
        }

        void ShowEditor(string? variable, string current) {
            editedName = variable;
            name = variable ?? string.Empty;
            value = current;
            editError = null;
            focusEditor = !isEditing;
            isEditing = true;
        }

        /// <summary>
        /// The window can only take the focus once it's shown, which it is when it's been centered.
        /// </summary>
        async Task OnEditorPlacedAsync() {
            if (focusEditor) {
                focusEditor = false;
                await (editedName == null ? nameInput : valueInput).FocusAsync();
            }
        }

        void OnEditorKey(KeyboardEventArgs e) {
            if (e.Key == "Escape") {
                isEditing = false;
            }
        }

        void AcceptEdit() {
            string newName = name.Trim();
            editError = null;

            if (newName.Length == 0) {
                editError = "Enter a name for the variable.";
            } else if (newName.Contains('=')) {
                editError = "A variable's name can't contain an equals sign (=).";
            } else if (!string.Equals(newName, editedName, StringComparison.OrdinalIgnoreCase) && draft.TryGetVariable(newName, out _)) {
                editError = $"There is a variable named {newName} already. Upper and lower case make no difference.";
            }

            if (editError != null) {
                return;
            }

            // On a copy, so that a refused value doesn't lose the variable.
            VMEnvironment changed = new(draft.GetVariables());

            if (editedName != null) {
                changed.TrySetVariable(editedName, null);
            }

            if (!changed.TrySetVariable(newName, value)) {
                editError = $"The variable is too long. A value can have up to {VMEnvironment.MaxValueChars:N0} characters, and all variables together {VMEnvironment.MaxTotalChars:N0}.";
                return;
            }

            SetDraft(changed);
            selected = newName;
            isEditing = false;
        }

        void Delete() {
            if (selected == null) {
                return;
            }

            // The next one gets selected, so that Delete can be pressed again.
            int index = Array.FindIndex(rows, v => v.Key == selected);
            VMEnvironment changed = new(draft.GetVariables());
            changed.TrySetVariable(selected, null);
            SetDraft(changed);
            selected = rows.Length == 0 ? null : rows[Math.Clamp(index, 0, rows.Length - 1)].Key;
            isEditing = false;
        }

        void RestoreDefaults() {
            SetDraft(new VMEnvironment());
            selected = null;
            isEditing = false;
        }

        void OnListKey(KeyboardEventArgs e) {
            int index = Array.FindIndex(rows, v => v.Key == selected);

            switch (e.Key) {
                case "ArrowDown" when index < rows.Length - 1:
                    selected = rows[index + 1].Key;
                    break;
                case "ArrowUp" when index > 0:
                    selected = rows[index - 1].Key;
                    break;
                case "Enter":
                    Edit(selected);
                    break;
                case "Delete":
                    Delete();
                    break;
            }
        }

        async Task AcceptAsync() {
            if (await Store.ApplyAsync(draft)) {
                await window.CloseAsync();
            } else {
                saveError = "New programs get these variables, but the browser couldn't save them, so they're lost when you close RuntimeSpy.";
            }
        }

        Task CancelAsync() => window.CloseAsync();
    }
}
