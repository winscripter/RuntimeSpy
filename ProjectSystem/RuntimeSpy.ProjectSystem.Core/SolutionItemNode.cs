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

using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.SolutionPersistence.Model;
using System;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// What a <see cref="SolutionItemNode"/> stands for.
    /// </summary>
    public enum SolutionItemKind {
        /// <summary>
        /// A project. Its project hierarchy is the node's <see cref="VSHierarchyNode.NestedHierarchy"/>.
        /// </summary>
        Project,

        /// <summary>
        /// A solution folder.
        /// </summary>
        Folder,

        /// <summary>
        /// A file listed in a solution folder (a solution item).
        /// </summary>
        File
    }

    /// <summary>
    /// <para>
    ///   A child of the solution node in the solution's <see cref="VSHierarchy"/>: a project, a solution
    ///   folder or a solution item. It links the hierarchy to the entry of the solution file it came from,
    ///   so changes made through the hierarchy reach the .sln or .slnx file when the solution is saved.
    /// </para>
    /// </summary>
    public class SolutionItemNode : VSHierarchyNode {
        readonly Solution owner;

        internal SolutionItemNode(Solution owner, SolutionItemKind kind, string name) : base(name) {
            this.owner = owner;
            Kind = kind;
        }

        /// <summary>
        /// The solution this node belongs to.
        /// </summary>
        public Solution Solution => owner;

        public SolutionItemKind Kind { get; }

        public bool IsProject => Kind == SolutionItemKind.Project;
        public bool IsFolder => Kind == SolutionItemKind.Folder;
        public bool IsFile => Kind == SolutionItemKind.File;

        /// <summary>
        /// The project or folder entry of the solution file. Null for solution items, and for virtual
        /// projects, which are never written to the solution file.
        /// </summary>
        public SolutionItemModel? Model { get; internal set; }

        /// <summary>
        /// For a project, the full path of the project file. For a solution item, the full path of the file.
        /// Null for folders and virtual projects.
        /// </summary>
        public string? FilePath { get; internal set; }

        /// <summary>
        /// For a solution item, the path as written in the solution file (relative to the solution folder).
        /// </summary>
        internal string? ModelFilePath { get; set; }

        /// <summary>
        /// The __VSADDVPFLAGS a virtual project was added with, or null if this is not a virtual project.
        /// </summary>
        public uint? VirtualProjectFlags { get; internal set; }

        public bool IsVirtualProject => VirtualProjectFlags is not null;

        /// <summary>
        /// The GUID that identifies this project or folder in the solution (VSHPROPID_ProjectIDGuid).
        /// </summary>
        public Guid ProjectID {
            get => GetPropertyOrDefault((int)__VSHPROPID.VSHPROPID_ProjectIDGuid, Guid.Empty);
            set => SetProperty((int)__VSHPROPID.VSHPROPID_ProjectIDGuid, value);
        }

        /// <summary>
        /// The EnvDTE.ProjectItem that stands for this node inside the ProjectItems of its parent folder.
        /// Created on first use.
        /// </summary>
        internal SolutionFolderItem? ParentProjectItem { get; set; }

        /// <summary>
        /// Projects and folders may only be removed from the solution; solution items may also be deleted
        /// from storage.
        /// </summary>
        /// <param name="deleteOperation">A __VSDELETEITEMOPERATION value.</param>
        /// <returns>True if the operation is allowed.</returns>
        public override bool CanDelete(uint deleteOperation) {
            if (Parent is null) {
                return false;
            }
            return deleteOperation == (uint)__VSDELETEITEMOPERATION.DELITEMOP_RemoveFromProject
                || (deleteOperation == (uint)__VSDELETEITEMOPERATION.DELITEMOP_DeleteFromStorage && IsFile);
        }

        protected internal override bool OnDeleting(uint deleteOperation) {
            return owner.BeforeRemoveNode(this, deleteOperation);
        }
    }
}
