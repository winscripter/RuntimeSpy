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

using Microsoft.CodeAnalysis;

namespace RuntimeSpy.ProjectSystem.Roslyn {
    public delegate void NotifyUpdateRoslynSyntaxTreeEventHandler(NotifyUpdateRoslynSyntaxTreeEventArgs e);

    public sealed class NotifyUpdateRoslynSyntaxTreeEventArgs : EventArgs {
        public NotifyUpdateRoslynSyntaxTreeEventArgs(Compilation oldCompilation, Compilation newCompilation) {
            OldCompilation = oldCompilation;
            NewCompilation = newCompilation;
        }

        public Compilation OldCompilation { get; }
        public Compilation NewCompilation { get; }
    }

    public interface INotifyUpdateRoslynSyntaxTree {
        event NotifyUpdateRoslynSyntaxTreeEventHandler? NewCompilation;
    }
}
