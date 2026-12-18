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

using System.Collections.Generic;

namespace RuntimeSpy.ProjectSystem.Core {
    public class TaskListItem {
        public TaskListItem(string description, string project, string file, string line) {
            Description = description;
            Project = project;
            File = file;
            Line = line;
        }

        public string Description { get; }
        public string Project { get; }
        public string File { get; }
        public string Line { get; }
    }

    public enum TaskListSearchFilter {
        EntireSolution,
        CurrentProject,
        CurrentFolder,
        CurrentDocument,
    }

    public interface ITaskListService {
        TaskListSearchFilter SearchFilter { get; }
        void Refresh();
        void SetEntries(IEnumerable<TaskListItem> taskListItems);
    }
}
