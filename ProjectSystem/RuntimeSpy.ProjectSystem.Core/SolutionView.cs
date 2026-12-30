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

using System.ComponentModel;

namespace RuntimeSpy.ProjectSystem.Core {
    public interface ISolutionViewFactoryService {
        SolutionView CreateSolutionView(SolutionExplorer? explorer);
    }

    /// <summary>
    /// Describes how the solution view inside the solution explorer looks like.
    /// </summary>
    public abstract class SolutionView : INotifyPropertyChanged, INotifyPropertyChanging {
        public event PropertyChangedEventHandler? PropertyChanged;
        public event PropertyChangingEventHandler? PropertyChanging;

        protected void RaisePropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        protected void RaisePropertyChanging(string name) => PropertyChanging?.Invoke(this, new PropertyChangingEventArgs(name));

        public abstract HierarchyItem GetHierarchy();
        public abstract void Refresh();
        public abstract void CollapseAll();
        public abstract void ScopeToThis(HierarchyItem target);
        public abstract bool IsScoped { get; }

        /// <summary>
        /// Restores to root view when scope to this is pressed.
        /// </summary>
        public abstract void Home();

        public abstract void ShowAllFiles();
        public abstract void Properties();
        public abstract void Properties(HierarchyItem target);

        public abstract void Search(string? query);
    }
}
