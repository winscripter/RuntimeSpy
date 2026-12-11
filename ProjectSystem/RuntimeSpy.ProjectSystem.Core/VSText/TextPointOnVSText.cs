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
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;

namespace RuntimeSpy.ProjectSystem.Core.VSText {
    public class TextPointOnVSText : TextPoint {
        protected SnapshotPoint snapshotPoint;
        protected readonly ITextView textView;
        readonly TextDocument parent;

        public TextPointOnVSText(SnapshotPoint sp, TextDocument parent, ITextView textView) {
            snapshotPoint = sp;
            this.textView = textView;
            this.parent = parent;
        }

        public bool EqualTo(TextPoint Point) => Point.AbsoluteCharOffset == AbsoluteCharOffset;

        public bool LessThan(TextPoint Point) => Point.AbsoluteCharOffset < AbsoluteCharOffset;

        public bool GreaterThan(TextPoint Point) => Point.AbsoluteCharOffset > AbsoluteCharOffset;

        public bool TryToShow(vsPaneShowHow How = vsPaneShowHow.vsPaneShowCentered, object PointOrCount = null) => false;

        public virtual EditPoint CreateEditPoint() => new EditPointOnVSText(snapshotPoint, parent, textView);

        public CodeElement get_CodeElement(vsCMElement Scope) => throw new System.NotImplementedException();

        public DTE DTE => parent.DTE;

        public TextDocument Parent => parent;

        public int Line => snapshotPoint.GetContainingLineNumber();

        public int LineCharOffset => throw new System.NotImplementedException();

        public int AbsoluteCharOffset => snapshotPoint.Position;

        public int DisplayColumn => snapshotPoint.Position - snapshotPoint.GetContainingLine().Start.Position + 1;

        public bool AtEndOfDocument => snapshotPoint.Position == snapshotPoint.Snapshot.Length;

        public bool AtStartOfDocument => snapshotPoint.Position == 0;

        public bool AtEndOfLine => snapshotPoint.Position == snapshotPoint.GetContainingLine().End.Position;

        public bool AtStartOfLine => snapshotPoint.Position == snapshotPoint.GetContainingLine().Start.Position;

        public int LineLength => snapshotPoint.GetContainingLine().Length;
    }
}
