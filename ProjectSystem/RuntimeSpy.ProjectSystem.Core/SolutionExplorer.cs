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

using RuntimeSpy.ImageCatalog;
using RuntimeSpy.ProjectSystem.Core.Resources;
using RuntimeSpy.ProjectSystem.Core.Utils;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.Composition;
using System.Linq;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// Specifies what to do when nothing was found with the specified query in the solution view.
    /// </summary>
    public interface ISolutionExplorerSearchEmpty {
        HierarchyItem? EmptyResults();
    }

    public interface ISolutionExplorerButton {
        string Icon { get; }
        string ToolTip { get; }
        string? Text { get; }
        void OnClick();
    }

    public enum SolutionExplorerViewMode {
        Empty,
        SolutionView,
        FileSystemView
    }

    sealed class SolutionExplorerPropertiesButton : ISolutionExplorerButton {
        readonly SolutionView solutionView;

        public SolutionExplorerPropertiesButton(SolutionView solutionView) {
            this.solutionView = solutionView;
        }

        public string Icon { get; } = KnownImages.OpenFile.GetWebDataUri();  // Couldn't find the 🔧 icon...
        public string ToolTip => Strings.SolutionExplorer_Properties;
        public string? Text => Strings.SolutionExplorer_Properties;
        public void OnClick() => solutionView.Properties();
    }

    /// <summary>
    /// Implements the Solution Explorer behavior.
    /// </summary>
    [Export(typeof(SolutionExplorer))]
    public class SolutionExplorer : INotifyPropertyChanged, INotifyPropertyChanging {
        readonly HierarchyItem fileExplorerView;        // Hierarchy item for the file-explorer view
        readonly SolutionView defaultSolutionView;      // For solution files
        readonly ISolutionViewFactoryService svFactory; // To create solution view
        readonly ISolutionExplorerButton[] buttons;     // The buttons
        SolutionExplorerViewMode viewMode = SolutionExplorerViewMode.Empty;
        string solutionView = "/C/";

        [ImportingConstructor]
        public SolutionExplorer(ISolutionViewFactoryService solutionViewFactoryService) {
            svFactory = solutionViewFactoryService;
            fileExplorerView = new HierarchyItem("File Explorer") {
                Icon = KnownImages.Folder.GetWebDataUri()
            };
            defaultSolutionView = solutionViewFactoryService.CreateSolutionView(this);
            buttons = CreateEmptyButtons();
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        public event PropertyChangingEventHandler? PropertyChanging;

        public SolutionView SolutionView => defaultSolutionView;

        public void UpdateFolderView(DirectoryEntry directoryEntry) {
            FolderViewPath = directoryEntry.Name;
            fileExplorerView.Children.Clear();
            HierarchyItem root = new(string.Format(Strings.SolutionExplorer_FolderViewRootNode, directoryEntry.Name)) {
                Icon = KnownImages.Folder.GetWebDataUri()
            };
            fileExplorerView.Children.Add(root);
            TraverseHierarchy(root, directoryEntry.EnumerateEntries());
            
            static void TraverseHierarchy(HierarchyItem placeOnto, IEnumerable<FileSystemEntry> entries) {
                IEnumerable<DirectoryEntry> dirs = entries.OfType<DirectoryEntry>();
                IEnumerable<FileEntry> files = entries.OfType<FileEntry>();

                // Dirs first
                foreach (DirectoryEntry childDir in dirs) {
                    HierarchyItem matchingItem = new(childDir.Name) {
                        Icon = KnownImages.Folder.GetWebDataUri()
                    };
                    TraverseHierarchy(matchingItem, childDir.EnumerateEntries());
                    placeOnto.Children.Add(matchingItem);
                }

                // Files
                foreach (FileEntry childFiles in files) {
                    HierarchyItem matchingItem = new(childFiles.Name) {
                        Icon = KnownImages.CurrentFile.GetWebDataUri()
                    };
                    placeOnto.Children.Add(matchingItem);
                }
            }
        }

        public string FolderViewPath {
            get {
                return solutionView;
            }
            set {
                solutionView = value;
            }
        }

        public SolutionExplorerViewMode ViewMode {
            get {
                return viewMode;
            }
            set {
                if (viewMode != value) {
                    PropertyModifying(nameof(ViewMode), () => {
                        viewMode = value;
                    });
                }
            }
        }

        ISolutionExplorerButton[] CreateEmptyButtons() {
            // Just properties
            return new ISolutionExplorerButton[] {
                new SolutionExplorerPropertiesButton(defaultSolutionView)
            };
        }

        void PropertyModifying(string name, Action body) {
            PropertyChanging?.Invoke(this, new PropertyChangingEventArgs(name));
            body();
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        public static IEnumerable<HierarchyItem> Search(HierarchyItem root, string query, ISolutionExplorerSearchEmpty whenNothingIsFound, StringComparison comparison = StringComparison.OrdinalIgnoreCase) {
            HierarchyItem? Filter(HierarchyItem item) {
                List<HierarchyItem> children = new();

                foreach (HierarchyItem child in item.Children) {
                    HierarchyItem? filtered = Filter(child);
                    if (filtered is not null) {
                        children.Add(filtered);
                    }
                }

                bool matches = item.Name.Contains(query, comparison);
                return matches || children.Count > 0
                    ? item.RecreateWithChildren(children)
                    : null;
            }

            HierarchyItem? result = Filter(root);
            if (result is null || result.Children.Count == 0) {
                // empty
                HierarchyItem? newChildren = whenNothingIsFound.EmptyResults();
                return newChildren is not null
                    ? new[] { newChildren }
                    : Enumerable.Empty<HierarchyItem>();
            }

            return result.Children;
        }

        public IEnumerable<HierarchyItem> SearchInsideSolutionView(string query, ISolutionExplorerSearchEmpty whenNothingIsFound, StringComparison comparison = StringComparison.OrdinalIgnoreCase) {
            return Search(defaultSolutionView.GetHierarchy(), query, whenNothingIsFound, comparison);
        }

        public IEnumerable<HierarchyItem> SearchInsideFileView(string query, ISolutionExplorerSearchEmpty whenNothingIsFound, StringComparison comparison = StringComparison.OrdinalIgnoreCase) {
            return Search(fileExplorerView, query, whenNothingIsFound, comparison);
        }

        public IEnumerable<HierarchyItem> Search(string query, ISolutionExplorerSearchEmpty whenNothingIsFound, StringComparison comparison = StringComparison.OrdinalIgnoreCase) {
            switch (viewMode) {
                case SolutionExplorerViewMode.SolutionView:
                    return SearchInsideSolutionView(query, whenNothingIsFound, comparison);
                case SolutionExplorerViewMode.FileSystemView:
                    return SearchInsideFileView(query, whenNothingIsFound, comparison);
                default:
                    throw new InvalidOperationException("Incorrect view");
            }
        }

        public IEnumerable<HierarchyItem> Search(string query, StringComparison comparison = StringComparison.OrdinalIgnoreCase) {
            return Search(query, new DefaultSearchEmpty(), comparison);
        }
    }
}
