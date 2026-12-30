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

using Microsoft;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Editor.Commanding;
using Microsoft.VisualStudio.Text.Editor.Commanding.Commands;
using Microsoft.VisualStudio.Text.Operations;
using System;
using System.Collections.Generic;

namespace RuntimeSpy.Text.Commanding {
    /// <summary>
    /// The modifier keys held with a key.
    /// </summary>
    [Flags]
    public enum EditorModifiers {
        /// <summary>
        /// No modifier.
        /// </summary>
        None = 0,

        /// <summary>
        /// Shift.
        /// </summary>
        Shift = 1,

        /// <summary>
        /// Control, or Command on a Mac.
        /// </summary>
        Control = 2,

        /// <summary>
        /// Alt, or Option on a Mac.
        /// </summary>
        Alt = 4,
    }

    /// <summary>
    /// A key pressed in a text view.
    /// </summary>
    /// <param name="Key">The key, named as the <c>key</c> of a DOM keyboard event: <c>ArrowLeft</c>, <c>Enter</c>, <c>a</c>, and so on.</param>
    /// <param name="Modifiers">The modifier keys held.</param>
    public readonly record struct EditorKey(string Key, EditorModifiers Modifiers) {
        /// <summary>
        /// Gets whether Shift is held.
        /// </summary>
        public bool Shift => (Modifiers & EditorModifiers.Shift) != 0;

        /// <summary>
        /// Gets whether Control is held.
        /// </summary>
        public bool Control => (Modifiers & EditorModifiers.Control) != 0;

        /// <summary>
        /// Gets whether Alt is held.
        /// </summary>
        public bool Alt => (Modifiers & EditorModifiers.Alt) != 0;
    }

    /// <summary>
    /// Turns the keys and typing of a text view into commands, and does what each command does by default when
    /// no command handler handles it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Keys that have command arguments in Visual Studio, such as Enter or Ctrl+C, go through the command handler
    /// service, and fall back on the editor operations. Keys that have none, such as Shift+Left, run the
    /// operations directly, as the Visual Studio shell does.
    /// </para>
    /// <para>
    /// Alt+Shift with the arrows makes or extends a box selection, Alt+Up and Alt+Down move the selected lines,
    /// Alt+Shift+. adds a caret at the next match of the selection, and Insert toggles overwrite mode.
    /// </para>
    /// </remarks>
    public sealed class EditorCommandRouter {
        readonly ITextView view;
        readonly IEditorCommandHandlerService commands;
        readonly IEditorOperations operations;
        readonly ITextUndoHistory? history;

        /// <summary>
        /// Creates a router.
        /// </summary>
        /// <param name="view">The view.</param>
        /// <param name="commands">The command handler service of the view.</param>
        /// <param name="operations">The editor operations of the view.</param>
        /// <param name="history">The undo history of the view's edit buffer, for Undo and Redo; with none, they do nothing.</param>
        public EditorCommandRouter(ITextView view, IEditorCommandHandlerService commands, IEditorOperations operations, ITextUndoHistory? history) {
            this.view = view ?? throw new ArgumentNullException(nameof(view));
            this.commands = commands ?? throw new ArgumentNullException(nameof(commands));
            this.operations = operations ?? throw new ArgumentNullException(nameof(operations));
            this.history = history;
        }

        /// <summary>
        /// Types a character.
        /// </summary>
        /// <param name="typedChar">The character.</param>
        public void TypeChar(char typedChar) {
            commands.Execute((v, b) => new TypeCharCommandArgs(v, b, typedChar), () => operations.InsertText(typedChar.ToString()));
        }

        /// <summary>
        /// Types text, a character at a time, as from an input method or a dropped piece of text.
        /// </summary>
        /// <param name="text">The text. A line break in it is typed as Enter.</param>
        public void TypeText(string text) {
            Requires.NotNull(text, nameof(text));
            for (int i = 0; i < text.Length; i++) {
                char c = text[i];
                if (c == '\r' || c == '\n') {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') {
                        i++;
                    }
                    Execute((v, b) => new ReturnKeyCommandArgs(v, b), () => operations.InsertNewLine());
                } else if (char.IsHighSurrogate(c) && i + 1 < text.Length) {
                    // A surrogate pair is one character to the user, and has no command of its own.
                    operations.InsertText(text.Substring(i, 2));
                    i++;
                } else {
                    TypeChar(c);
                }
            }
        }

        /// <summary>
        /// Runs the command of a key.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <returns>Whether the key has a command; if not, the user interface should handle it.</returns>
        public bool HandleKey(EditorKey key) {
            bool shift = key.Shift;
            bool ctrl = key.Control;
            bool alt = key.Alt;
            switch (key.Key) {
                case "Enter":
                    if (ctrl) {
                        if (shift) {
                            Execute((v, b) => new OpenLineBelowCommandArgs(v, b), () => operations.OpenLineBelow());
                        } else {
                            Execute((v, b) => new OpenLineAboveCommandArgs(v, b), () => operations.OpenLineAbove());
                        }
                    } else {
                        Execute((v, b) => new ReturnKeyCommandArgs(v, b), () => operations.InsertNewLine());
                    }
                    return true;
                case "Backspace":
                    if (ctrl) {
                        Execute((v, b) => new WordDeleteToStartCommandArgs(v, b), () => operations.DeleteWordToLeft());
                    } else {
                        Execute((v, b) => new BackspaceKeyCommandArgs(v, b), () => operations.Backspace());
                    }
                    return true;
                case "Delete":
                    if (ctrl) {
                        Execute((v, b) => new WordDeleteToEndCommandArgs(v, b), () => operations.DeleteWordToRight());
                    } else if (shift) {
                        Execute((v, b) => new CutCommandArgs(v, b), () => operations.CutSelection());
                    } else {
                        Execute((v, b) => new DeleteKeyCommandArgs(v, b), () => operations.Delete());
                    }
                    return true;
                case "Tab":
                    if (ctrl || alt) {
                        return false;
                    }
                    if (shift) {
                        Execute((v, b) => new BackTabKeyCommandArgs(v, b), () => operations.Unindent());
                    } else {
                        Execute((v, b) => new TabKeyCommandArgs(v, b), () => operations.Indent());
                    }
                    return true;
                case "Escape":
                    Execute((v, b) => new EscapeKeyCommandArgs(v, b), Escape);
                    return true;
                case "Insert":
                    if (shift) {
                        Execute((v, b) => new PasteCommandArgs(v, b), () => operations.Paste());
                    } else if (ctrl) {
                        Execute((v, b) => new CopyCommandArgs(v, b), () => operations.CopySelection());
                    } else {
                        Execute((v, b) => new ToggleOverwriteModeCommandArgs(v, b), ToggleOverwrite);
                    }
                    return true;
                case "ArrowLeft":
                    return Horizontal(key, back: true);
                case "ArrowRight":
                    return Horizontal(key, back: false);
                case "ArrowUp":
                    return Vertical(key, up: true);
                case "ArrowDown":
                    return Vertical(key, up: false);
                case "Home":
                    if (ctrl) {
                        if (shift) {
                            operations.MoveToStartOfDocument(true);
                        } else {
                            Execute((v, b) => new DocumentStartCommandArgs(v, b), () => operations.MoveToStartOfDocument(false));
                        }
                    } else if (shift) {
                        Execute((v, b) => new LineStartExtendCommandArgs(v, b), () => operations.MoveToHome(true));
                    } else {
                        Execute((v, b) => new LineStartCommandArgs(v, b), () => operations.MoveToHome(false));
                    }
                    return true;
                case "End":
                    if (ctrl) {
                        if (shift) {
                            operations.MoveToEndOfDocument(true);
                        } else {
                            Execute((v, b) => new DocumentEndCommandArgs(v, b), () => operations.MoveToEndOfDocument(false));
                        }
                    } else if (shift) {
                        Execute((v, b) => new LineEndExtendCommandArgs(v, b), () => operations.MoveToEndOfLine(true));
                    } else {
                        Execute((v, b) => new LineEndCommandArgs(v, b), () => operations.MoveToEndOfLine(false));
                    }
                    return true;
                case "PageUp":
                    if (shift) {
                        operations.PageUp(true);
                    } else {
                        Execute((v, b) => new PageUpKeyCommandArgs(v, b), () => operations.PageUp(false));
                    }
                    return true;
                case "PageDown":
                    if (shift) {
                        operations.PageDown(true);
                    } else {
                        Execute((v, b) => new PageDownKeyCommandArgs(v, b), () => operations.PageDown(false));
                    }
                    return true;
            }
            if (alt && shift && key.Key == ".") {
                Execute((v, b) => new InsertNextMatchingCaretCommandArgs(v, b), InsertNextMatchingCaret);
                return true;
            }
            if (alt && shift && key.Key == ";") {
                Execute((v, b) => new InsertAllMatchingCaretsCommandArgs(v, b), InsertAllMatchingCarets);
                return true;
            }
            if (!ctrl || alt || key.Key.Length != 1) {
                return false;
            }
            switch (char.ToLowerInvariant(key.Key[0])) {
                case 'a':
                    Execute((v, b) => new SelectAllCommandArgs(v, b), () => operations.SelectAll());
                    return true;
                case 'c':
                    Execute((v, b) => new CopyCommandArgs(v, b), () => operations.CopySelection());
                    return true;
                case 'x':
                    Execute((v, b) => new CutCommandArgs(v, b), () => operations.CutSelection());
                    return true;
                case 'v':
                    Execute((v, b) => new PasteCommandArgs(v, b), () => operations.Paste());
                    return true;
                case 'z':
                    if (shift) {
                        Execute((v, b) => new RedoCommandArgs(v, b), Redo);
                    } else {
                        Execute((v, b) => new UndoCommandArgs(v, b), Undo);
                    }
                    return true;
                case 'y':
                    Execute((v, b) => new RedoCommandArgs(v, b), Redo);
                    return true;
                case 'd':
                    Execute((v, b) => new DuplicateSelectionCommandArgs(v, b), () => ((IEditorOperations3)operations).DuplicateSelection());
                    return true;
                case 'l':
                    if (shift) {
                        operations.DeleteFullLine();
                    } else {
                        operations.CutFullLine();
                    }
                    return true;
                case 'u':
                    if (shift) {
                        operations.MakeUppercase();
                    } else {
                        operations.MakeLowercase();
                    }
                    return true;
                case 't':
                    operations.TransposeCharacter();
                    return true;
                case 'w':
                    if (!shift) {
                        operations.SelectCurrentWord();
                        return true;
                    }
                    return false;
                case '=':
                case '+':
                    Execute((v, b) => new ZoomInCommandArgs(v, b), () => operations.ZoomIn());
                    return true;
                case '-':
                    Execute((v, b) => new ZoomOutCommandArgs(v, b), () => operations.ZoomOut());
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Runs a command through the command handlers, ending in a default.
        /// </summary>
        /// <typeparam name="T">The command arguments.</typeparam>
        /// <param name="argsFactory">Makes the arguments for a buffer.</param>
        /// <param name="defaultHandler">What to do when no handler handles the command.</param>
        public void Execute<T>(Func<ITextView, ITextBuffer, T> argsFactory, Action defaultHandler) where T : EditorCommandArgs {
            commands.Execute(argsFactory, defaultHandler);
        }

        bool Horizontal(EditorKey key, bool back) {
            if (key.Alt && key.Shift) {
                Box(back ? PredefinedSelectionTransformations.SelectToPreviousCaretPosition : PredefinedSelectionTransformations.SelectToNextCaretPosition);
                return true;
            }
            if (key.Alt) {
                return false;
            }
            if (key.Control) {
                if (key.Shift) {
                    if (back) {
                        operations.MoveToPreviousWord(true);
                    } else {
                        operations.MoveToNextWord(true);
                    }
                } else if (back) {
                    Execute((v, b) => new WordPreviousCommandArgs(v, b), () => operations.MoveToPreviousWord(false));
                } else {
                    Execute((v, b) => new WordNextCommandArgs(v, b), () => operations.MoveToNextWord(false));
                }
                return true;
            }
            if (key.Shift) {
                if (back) {
                    operations.MoveToPreviousCharacter(true);
                } else {
                    operations.MoveToNextCharacter(true);
                }
                return true;
            }
            if (back) {
                Execute((v, b) => new LeftKeyCommandArgs(v, b), () => operations.MoveToPreviousCharacter(false));
            } else {
                Execute((v, b) => new RightKeyCommandArgs(v, b), () => operations.MoveToNextCharacter(false));
            }
            return true;
        }

        bool Vertical(EditorKey key, bool up) {
            if (key.Alt && key.Shift) {
                Box(up ? PredefinedSelectionTransformations.SelectToPreviousLine : PredefinedSelectionTransformations.SelectToNextLine);
                return true;
            }
            if (key.Alt) {
                if (up) {
                    Execute((v, b) => new MoveSelectedLinesUpCommandArgs(v, b), () => ((IEditorOperations2)operations).MoveSelectedLinesUp());
                } else {
                    Execute((v, b) => new MoveSelectedLinesDownCommandArgs(v, b), () => ((IEditorOperations2)operations).MoveSelectedLinesDown());
                }
                return true;
            }
            if (key.Control) {
                if (up) {
                    Execute((v, b) => new ScrollLineUpCommandArgs(v, b), () => operations.ScrollUpAndMoveCaretIfNecessary());
                } else {
                    Execute((v, b) => new ScrollLineDownCommandArgs(v, b), () => operations.ScrollDownAndMoveCaretIfNecessary());
                }
                return true;
            }
            if (key.Shift) {
                if (up) {
                    operations.MoveLineUp(true);
                } else {
                    operations.MoveLineDown(true);
                }
                return true;
            }
            if (up) {
                Execute((v, b) => new UpKeyCommandArgs(v, b), () => operations.MoveLineUp(false));
            } else {
                Execute((v, b) => new DownKeyCommandArgs(v, b), () => operations.MoveLineDown(false));
            }
            return true;
        }

        void Box(PredefinedSelectionTransformations transformation) {
            IMultiSelectionBroker broker = view.GetMultiSelectionBroker();
            if (!broker.IsBoxSelection) {
                broker.SetBoxSelection(broker.PrimarySelection);
            }
            broker.PerformActionOnAllSelections(transformation);
            view.Caret.EnsureVisible();
        }

        void Escape() {
            IMultiSelectionBroker broker = view.GetMultiSelectionBroker();
            if (broker.IsBoxSelection) {
                broker.BreakBoxSelection();
            } else if (broker.HasMultipleSelections) {
                broker.ClearSecondarySelections();
            }
        }

        void ToggleOverwrite() {
            bool current = view.Options.GetOptionValue(DefaultTextViewOptions.OverwriteModeId);
            view.Options.SetOptionValue(DefaultTextViewOptions.OverwriteModeId, !current);
        }

        void Undo() {
            if (history != null && history.CanUndo) {
                history.Undo(1);
            }
        }

        void Redo() {
            if (history != null && history.CanRedo) {
                history.Redo(1);
            }
        }

        void InsertNextMatchingCaret() {
            IMultiSelectionBroker broker = view.GetMultiSelectionBroker();
            Selection primary = broker.PrimarySelection;
            if (primary.IsEmpty) {
                broker.PerformActionOnAllSelections(PredefinedSelectionTransformations.SelectCurrentWord);
                return;
            }
            string text = primary.Extent.SnapshotSpan.GetText();
            ITextSnapshot snapshot = view.TextSnapshot;
            SnapshotSpan? next = Find(snapshot, text, primary.End.Position.Position, broker);
            if (next.HasValue) {
                Selection added = new(next.Value, primary.IsReversed);
                broker.AddSelection(added);
                broker.TrySetAsPrimarySelection(added);
                view.Caret.EnsureVisible();
            }
        }

        void InsertAllMatchingCarets() {
            IMultiSelectionBroker broker = view.GetMultiSelectionBroker();
            Selection primary = broker.PrimarySelection;
            if (primary.IsEmpty) {
                broker.PerformActionOnAllSelections(PredefinedSelectionTransformations.SelectCurrentWord);
                primary = broker.PrimarySelection;
                if (primary.IsEmpty) {
                    return;
                }
            }
            string text = primary.Extent.SnapshotSpan.GetText();
            string all = view.TextSnapshot.GetText();
            List<Selection> found = new();
            for (int at = all.IndexOf(text, StringComparison.Ordinal); at >= 0; at = all.IndexOf(text, at + Math.Max(1, text.Length), StringComparison.Ordinal)) {
                found.Add(new Selection(new SnapshotSpan(view.TextSnapshot, at, text.Length), primary.IsReversed));
            }
            broker.SetSelectionRange(found, primary);
        }

        static SnapshotSpan? Find(ITextSnapshot snapshot, string text, int from, IMultiSelectionBroker broker) {
            string all = snapshot.GetText();
            int start = from;
            for (int pass = 0; pass < 2; pass++) {
                for (int at = all.IndexOf(text, start, StringComparison.Ordinal); at >= 0; at = all.IndexOf(text, at + 1, StringComparison.Ordinal)) {
                    SnapshotSpan span = new(snapshot, at, text.Length);
                    if (broker.GetSelectionsIntersectingSpan(span).Count == 0) {
                        return span;
                    }
                }
                start = 0;
            }
            return null;
        }
    }
}
