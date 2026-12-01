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

using EnvDTE;
using RuntimeSpy.Resources;

namespace RuntimeSpy.Automation {
    /// <summary>
    /// Base class implementing EnvDTE's StatusBar.
    /// </summary>
    public abstract class StatusBarBase : StatusBar {
        readonly DTE? dte;
        string text = Strings.StatusBar_Ready;
        protected bool showTextUpdates;

        protected StatusBarBase(DTE? dte = null) => this.dte = dte;

        /// <summary>
        /// Sets the text to Ready.
        /// </summary>
        public void Clear() {
            Text = Strings.StatusBar_Ready;
        }

        /// <summary>
        /// Notifies that the text was changed.
        /// </summary>
        protected virtual void AfterTextChanged() {
        }

        /// <summary>
        /// Not supported.
        /// </summary>
        /// <param name="On">Whether the animation is enabled (true) or disabled (false).</param>
        /// <param name="AnimationType">Type of animation.</param>
        public virtual void Animate(bool On, object AnimationType) {
        }

        // This is the UI framework's job.
        public abstract void Progress(bool InProgress, string Label = "", int AmountCompleted = 0, int Total = 0);

        /// <summary>
        /// Sets the x/y/width/height on the status bar, often used in a designer.
        /// </summary>
        /// <param name="X">X</param>
        /// <param name="Y">Y</param>
        /// <param name="Width">Width</param>
        /// <param name="Height">Height</param>
        public virtual void SetXYWidthHeight(int X, int Y, int Width, int Height) {
            Text = string.Format(
                Strings.StatusBar_XYWH,
                X,
                Y,
                Width,
                Height);
        }

        public virtual void SetLineColumnCharacter(int Line, int Column, int Character) {
        }

        /// <summary>
        /// Not implemented.
        /// </summary>
        /// <param name="Highlight">Whether to highlight.</param>
        public virtual void Highlight(bool Highlight) {
        }

        /// <summary>
        /// Whether to show text updates.
        /// </summary>
        /// <param name="TextUpdates">Show text updates?</param>
        /// <returns>Always true.</returns>
        public bool ShowTextUpdates(bool TextUpdates) {
            showTextUpdates = TextUpdates;
            return true;
        }

        /// <summary>
        /// DTE associated with the statusbar.
        /// </summary>
        public DTE DTE => dte!;

        /// <summary>
        /// Same as <see cref="DTE"/>.
        /// </summary>
        public DTE Parent => dte!;

        /// <summary>
        /// Text displayed on the statusbar.
        /// </summary>
        public string Text {
            get => text;
            set {
                text = value;
                AfterTextChanged();
            }
        }
    }
}
