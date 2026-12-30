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

using System;
using System.Collections.Generic;
using System.Text;

namespace RuntimeSpy.Contracts.VirtualMachine {
    /// <summary>
    /// Turns what the user types in a terminal into the lines a program reads, as a Windows
    /// console does in its default mode: characters are echoed, Backspace erases, Enter
    /// finishes a line, Ctrl+Z at a line's start ends the input, and Ctrl+C interrupts.
    /// </summary>
    /// <remarks>
    /// The user can type ahead of the program, up to <see cref="MaxPendingBytes"/>.
    /// </remarks>
    public sealed class VMConsoleInput {
        /// <summary>
        /// Most bytes kept for a program that doesn't read them. Characters after that are
        /// refused, with a beep.
        /// </summary>
        public const int MaxPendingBytes = 64 * 1024;

        private const char CtrlC = '\u0003';
        private const char Beep = '\u0007';
        private const char Backspace = '\u0008';
        private const char CtrlZ = '\u001A';
        private const char Escape = '\u001B';
        private const char Delete = '\u007F';

        private enum EscapeState {
            None,
            Started,
            Sequence
        }

        private readonly object gate = new();
        private readonly Action<string> echo;
        private readonly StringBuilder line = new();

        /// <summary>
        /// The finished lines. An empty one is the end of the input.
        /// </summary>
        private readonly Queue<byte[]> lines = new();

        private int headOffset;
        private int pendingBytes;
        private bool closed;
        private bool afterReturn;
        private EscapeState escape;

        /// <summary>
        /// Creates the input of a terminal.
        /// </summary>
        /// <param name="echo">Shows text in the terminal: what the user typed, and what erases it.</param>
        /// <exception cref="ArgumentNullException"><paramref name="echo"/> is null.</exception>
        public VMConsoleInput(Action<string> echo) {
            this.echo = echo ?? throw new ArgumentNullException(nameof(echo));
        }

        /// <summary>
        /// Raised when there's a new line to read, or the input ended.
        /// </summary>
        public event Action? InputAvailable;

        /// <summary>
        /// Raised when the user pressed Ctrl+C.
        /// </summary>
        public event Action? Interrupted;

        /// <inheritdoc cref="IVMInteractiveConsole.HasInput"/>
        public bool HasInput {
            get {
                lock (gate)
                    return closed || lines.Count > 0;
            }
        }

        /// <summary>
        /// Takes what the user typed or pasted.
        /// </summary>
        /// <param name="text">What the terminal sent: characters, control characters and escape sequences. Escape sequences, such as the arrow keys', are ignored.</param>
        public void Type(string text) {
            StringBuilder shown = new();
            bool available = false;
            bool interrupted = false;

            lock (gate) {
                if (closed)
                    return;

                foreach (char c in text) {
                    if (SkipEscapeSequence(c))
                        continue;

                    bool secondOfPair = c == '\n' && afterReturn;
                    afterReturn = c == '\r';

                    if (secondOfPair)
                        continue;

                    switch (c) {
                        case '\r':
                        case '\n':
                            FinishLine();
                            shown.Append("\r\n");
                            available = true;
                            break;
                        case Backspace:
                        case Delete:
                            EraseLast(shown);
                            break;
                        case CtrlC:
                            line.Clear();
                            shown.Append("^C\r\n");
                            interrupted = true;
                            break;
                        case CtrlZ:
                            Append(c, "^Z", shown);
                            break;
                        default:
                            if (!char.IsControl(c))
                                Append(c, c.ToString(), shown);

                            break;
                    }
                }
            }

            if (shown.Length > 0)
                echo(shown.ToString());

            if (available)
                InputAvailable?.Invoke();

            if (interrupted)
                Interrupted?.Invoke();
        }

        /// <inheritdoc cref="IVMInteractiveConsole.Read"/>
        public int Read(Span<byte> destination) {
            lock (gate) {
                if (lines.Count == 0 || destination.IsEmpty)
                    return 0;

                byte[] head = lines.Peek();
                int count = Math.Min(destination.Length, head.Length - headOffset);
                head.AsSpan(headOffset, count).CopyTo(destination);
                headOffset += count;
                pendingBytes -= count;

                if (headOffset == head.Length) {
                    lines.Dequeue();
                    headOffset = 0;
                }

                return count;
            }
        }

        /// <summary>
        /// Ends the input for good: once the finished lines are read, reads find its end.
        /// </summary>
        public void Close() {
            lock (gate)
                closed = true;

            InputAvailable?.Invoke();
        }

        /// <summary>
        /// Whether a character belongs to an escape sequence: ESC and a character, or ESC [
        /// (or ESC O) up to a letter or the like.
        /// </summary>
        private bool SkipEscapeSequence(char c) {
            switch (escape) {
                case EscapeState.Started:
                    escape = c is '[' or 'O' ? EscapeState.Sequence : EscapeState.None;
                    return true;
                case EscapeState.Sequence:
                    if (c is >= '@' and <= '~')
                        escape = EscapeState.None;

                    return true;
                default:
                    if (c != Escape)
                        return false;

                    escape = EscapeState.Started;
                    return true;
            }
        }

        private void Append(char c, string shownAs, StringBuilder shown) {
            // At most 3 bytes per character in UTF-8, and 2 for the line's end.
            if (pendingBytes + ((line.Length + 1) * 3) + 2 > MaxPendingBytes) {
                shown.Append(Beep);
                return;
            }

            line.Append(c);
            shown.Append(shownAs);
        }

        private void FinishLine() {
            byte[] bytes = line.Length > 0 && line[0] == CtrlZ ? Array.Empty<byte>() : Encoding.UTF8.GetBytes(line.Append("\r\n").ToString());
            line.Clear();
            lines.Enqueue(bytes);
            pendingBytes += bytes.Length;
        }

        private void EraseLast(StringBuilder shown) {
            if (line.Length == 0)
                return;

            int length = line.Length > 1 && char.IsSurrogatePair(line[line.Length - 2], line[line.Length - 1]) ? 2 : 1;
            int columns = length == 2 ? 2 : GetColumns(line[line.Length - 1]);
            line.Length -= length;

            for (int i = 0; i < columns; i++)
                shown.Append("\b \b");
        }

        /// <summary>
        /// How many columns a character takes in a terminal: two for East Asian wide
        /// characters, and for Ctrl+Z, which is shown as "^Z".
        /// </summary>
        private static int GetColumns(char c) {
            return c is CtrlZ or (>= '\u1100' and <= '\u115F') or (>= '\u2E80' and <= '\uA4CF') or (>= '\uAC00' and <= '\uD7A3')
                or (>= '\uF900' and <= '\uFAFF') or (>= '\uFE30' and <= '\uFE6F') or (>= '\uFF00' and <= '\uFF60') or (>= '\uFFE0' and <= '\uFFE6') ? 2 : 1;
        }
    }
}
