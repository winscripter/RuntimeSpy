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

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    /// <summary>
    /// A document tab that shows one decompilation at a time, and can go back to those before it.
    /// </summary>
    public sealed class DecompilationTab {
        // Each entry keeps its code, so going back takes no time, but some memory.
        const int MAX_HISTORY = 30;

        readonly List<Place> back = [];
        readonly List<Place> forward = [];

        public DecompilationTab(DecompilationDocument document) {
            Document = document;
            document.Changed += OnChanged;
        }

        public DecompilationDocument Document { get; private set; }

        /// <summary>
        /// The line the user is at, from 0. The view keeps it up to date.
        /// </summary>
        public int Line { get; set; }

        /// <summary>
        /// The line the view has to scroll to when it shows <see cref="Document"/>, or null to start where the document says.
        /// </summary>
        public int? RequestedLine { get; private set; }

        public bool CanGoBack => back.Count > 0;
        public bool CanGoForward => forward.Count > 0;

        /// <summary>
        /// Raised when <see cref="Document"/> is another one.
        /// </summary>
        public event Action? Replaced;

        /// <summary>
        /// Raised when the view has to scroll to <see cref="RequestedLine"/> of the document it shows.
        /// </summary>
        public event Action? LineRequested;

        /// <summary>
        /// Raised when the user cancelled <see cref="Document"/> and there is nothing to go back to.
        /// </summary>
        public event Action? Canceled;

        /// <summary>
        /// Shows another document. The one before it is cancelled if it is not done; otherwise it goes into the history.
        /// </summary>
        /// <param name="document">The document to show.</param>
        public void Show(DecompilationDocument document) {
            Remember(back);
            forward.Clear();
            Replace(document, null);
        }

        /// <summary>
        /// Goes to another line of the document. <see cref="GoBack"/> returns from there.
        /// </summary>
        /// <param name="line">The line, from 0.</param>
        public void JumpTo(int line) {
            Remember(back);
            forward.Clear();
            Scroll(line);
        }

        public void GoBack() => Go(back, forward);
        public void GoForward() => Go(forward, back);

        /// <summary>
        /// Stops everything, because the tab was closed.
        /// </summary>
        public void Close() {
            Document.Changed -= OnChanged;
            Document.Cancel();
            back.Clear();
            forward.Clear();
        }

        void Go(List<Place> from, List<Place> to) {
            if (from.Count == 0) {
                return;
            }
            Place place = from[^1];
            from.RemoveAt(from.Count - 1);
            Remember(to);
            if (place.Document == Document) {
                Scroll(place.Line);
            } else {
                Replace(place.Document, place.Line);
            }
        }

        void Remember(List<Place> places) {
            if (Document.State != DecompilationState.Completed) {
                return;     // there is nothing to see there
            }
            places.Add(new Place(Document, Line));
            if (places.Count > MAX_HISTORY) {
                places.RemoveAt(0);
            }
        }

        void Scroll(int line) {
            Line = line;
            RequestedLine = line;
            LineRequested?.Invoke();
        }

        void Replace(DecompilationDocument document, int? line) {
            DecompilationDocument previous = Document;
            previous.Changed -= OnChanged;
            Document = document;
            document.Changed += OnChanged;
            Line = line ?? 0;
            RequestedLine = line;
            previous.Cancel();
            Replaced?.Invoke();
        }

        void OnChanged() {
            if (Document.State != DecompilationState.Canceled) {
                return;
            }
            if (CanGoBack) {
                GoBack();
            } else {
                Canceled?.Invoke();
            }
        }

        readonly record struct Place(DecompilationDocument Document, int Line);
    }
}
