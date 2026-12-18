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
using EnvDTE80;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// <para>
    ///   The automation object of a solution folder. Like in Visual Studio, a solution folder is an
    ///   <see cref="EnvDTE.Project"/> of kind <see cref="ProjectGuids.SolutionFolder"/> whose
    ///   <see cref="Object"/> is a <see cref="SolutionFolder"/>. Its <see cref="ProjectItems"/> hold one
    ///   item per child: nested projects and folders (through <see cref="ProjectItem.SubProject"/>) and
    ///   solution items (files).
    /// </para>
    /// </summary>
    public sealed class SolutionFolderProject : EnvDTE.Project, SolutionFolder {
        readonly Solution solution;
        readonly SolutionItemNode node;
        SolutionFolderProjectItems? projectItems;
        DTEPropertyCollection? properties;
        EmptyGlobals? globals;

        internal SolutionFolderProject(Solution solution, SolutionItemNode node) {
            this.solution = solution;
            this.node = node;
        }

        /// <summary>
        /// The node of this folder in the solution hierarchy.
        /// </summary>
        public SolutionItemNode Node => node;

        public string Name {
            get => node.Name;
            set => solution.RenameFolder(node, value);
        }

        /// <summary>
        /// Solution folders have no file; this is always empty.
        /// </summary>
        public string FileName => string.Empty;

        /// <summary>
        /// Solution folders have no file; this is always empty.
        /// </summary>
        public string FullName => string.Empty;

        /// <summary>
        /// The ID of the folder in the solution, in braces.
        /// </summary>
        public string UniqueName => node.ProjectID.ToString("B").ToUpperInvariant();

        /// <summary>
        /// A folder is stored in the solution file, so it is dirty when the solution is.
        /// </summary>
        public bool IsDirty {
            get => solution.IsDirty;
            set => solution.IsDirty = value;
        }

        public bool Saved {
            get => !IsDirty;
            set => IsDirty = !value;
        }

        public Projects Collection => solution.Projects;
        public DTE DTE => solution.DTE;
        public string Kind => ProjectGuids.SolutionFolder;
        public ProjectItems ProjectItems => projectItems ??= new SolutionFolderProjectItems(solution, this);

        public EnvDTE.Properties Properties => properties ??= new DTEPropertyCollection(solution.DTE, this)
            .Add("Name", () => Name, value => Name = Convert.ToString(value) ?? string.Empty);

        public object Object => this;
        public object get_Extender(string ExtenderName) => null!;
        public object ExtenderNames => Array.Empty<object>();
        public string ExtenderCATID => string.Empty;

        /// <summary>
        /// Solution folders are not built, so they have no configurations; this is null, as in Visual Studio.
        /// </summary>
        public ConfigurationManager ConfigurationManager => null!;

        public Globals Globals => globals ??= new EmptyGlobals(solution.DTE, this);

        /// <summary>
        /// The item that stands for this folder in its parent folder, or null for a top-level folder.
        /// </summary>
        public EnvDTE.ProjectItem ParentProjectItem => node.Parent is SolutionItemNode ? solution.GetParentProjectItem(node) : null!;

        public CodeModel CodeModel => null!;

        /// <summary>
        /// Saves the solution, which holds the folder.
        /// </summary>
        /// <param name="FileName">Ignored.</param>
        public void Save(string FileName = "") => solution.SaveSolutionFile();

        /// <summary>
        /// Not supported: a solution folder has no file of its own.
        /// </summary>
        /// <param name="NewFileName">Ignored.</param>
        /// <exception cref="NotSupportedException">Always.</exception>
        public void SaveAs(string NewFileName) => throw new NotSupportedException("A solution folder has no file of its own");

        /// <summary>
        /// Removes the folder and everything in it from the solution.
        /// </summary>
        public void Delete() => solution.RemoveNode(node);

        #region SolutionFolder

        public EnvDTE.Project AddSolutionFolder(string Name) => solution.AddSolutionFolder(node, Name);
        public EnvDTE.Project AddFromFile(string FileName) => solution.AddFromFile(FileName, false, node);
        public EnvDTE.Project AddFromTemplate(string FileName, string Destination, string ProjectName) => solution.AddFromTemplate(FileName, Destination, ProjectName, false, node);

        EnvDTE.Project SolutionFolder.Parent => this;

        public bool Hidden {
            get => node.IsHidden;
            set => node.IsHidden = value;
        }

        #endregion

        public override string ToString() => Name;
    }

    /// <summary>
    /// The <see cref="ProjectItems"/> of a <see cref="SolutionFolderProject"/>.
    /// </summary>
    sealed class SolutionFolderProjectItems : ProjectItems {
        readonly Solution solution;
        readonly SolutionFolderProject folder;

        public SolutionFolderProjectItems(Solution solution, SolutionFolderProject folder) {
            this.solution = solution;
            this.folder = folder;
        }

        IEnumerable<ProjectItem> Items => folder.Node.Children
            .OfType<SolutionItemNode>()
            .Select(solution.GetParentProjectItem);

        /// <summary>
        /// Gets an item by its 1-based index or by its name.
        /// </summary>
        /// <param name="index">An int, or a string compared without case.</param>
        /// <returns>The item.</returns>
        /// <exception cref="ArgumentException">No item matches <paramref name="index"/>.</exception>
        public EnvDTE.ProjectItem Item(object index) {
            switch (index) {
                case int i: {
                    EnvDTE.ProjectItem[] items = Items.ToArray();
                    if (i >= 1 && i <= items.Length) {
                        return items[i - 1];
                    }
                    break;
                }
                case string name: {
                    EnvDTE.ProjectItem? found = Items.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
                    if (found is not null) {
                        return found;
                    }
                    break;
                }
            }
            throw new ArgumentException($"The solution folder has no item '{index}'", nameof(index));
        }

        public IEnumerator GetEnumerator() => Items.ToList().GetEnumerator();

        /// <summary>
        /// Adds an existing file to the folder as a solution item, without copying it.
        /// </summary>
        /// <param name="FileName">The full path of the file.</param>
        /// <returns>The new item.</returns>
        public EnvDTE.ProjectItem AddFromFile(string FileName) => solution.AddSolutionItem(folder.Node, FileName, copy: false);

        /// <summary>
        /// Copies a file next to the solution file and adds the copy to the folder as a solution item.
        /// </summary>
        /// <param name="FilePath">The full path of the file to copy.</param>
        /// <returns>The new item.</returns>
        public EnvDTE.ProjectItem AddFromFileCopy(string FilePath) => solution.AddSolutionItem(folder.Node, FilePath, copy: true);

        /// <summary>
        /// Not supported by solution folders, as in Visual Studio.
        /// </summary>
        /// <exception cref="NotSupportedException">Always.</exception>
        public EnvDTE.ProjectItem AddFromTemplate(string FileName, string Name) => throw new NotSupportedException("Solution folders cannot add items from templates");

        /// <summary>
        /// Not supported by solution folders, as in Visual Studio.
        /// </summary>
        /// <exception cref="NotSupportedException">Always.</exception>
        public EnvDTE.ProjectItem AddFromDirectory(string Directory) => throw new NotSupportedException("Solution folders cannot add directories");

        /// <summary>
        /// Not supported: use <see cref="SolutionFolder.AddSolutionFolder(string)"/> instead.
        /// </summary>
        /// <exception cref="NotSupportedException">Always.</exception>
        public EnvDTE.ProjectItem AddFolder(string Name, string Kind = "{6BB5F8EF-4483-11D3-8BCF-00C04F8EC28C}") => throw new NotSupportedException("Use SolutionFolder.AddSolutionFolder to add a folder to a solution folder");

        public object Parent => folder;
        public int Count => Items.Count();
        public DTE DTE => solution.DTE;
        public string Kind => Constants.vsProjectItemsKindSolutionItems;
        public EnvDTE.Project ContainingProject => folder;
    }
}
