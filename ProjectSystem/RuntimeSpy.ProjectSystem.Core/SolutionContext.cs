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
using Microsoft;
using RuntimeSpy.ProjectSystem.Core.Utils;
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// Solution context used by the configuration manager.
    /// </summary>
    public class SolutionContext : DTEParent,
                                   EnvDTE.SolutionContext,
                                   INotifyPropertyChanged,
                                   INotifyPropertyChanging,
                                   ICloneable {
        string configurationName;
        bool shouldBuild;
        bool shouldDeploy;

        public SolutionContext(DTE dte, EnvDTE.SolutionContexts collection, string projectName, string configurationName, string platformName, bool shouldBuild, bool shouldDeploy)
            : base(dte) {
            this.configurationName = configurationName;
            this.shouldBuild = shouldBuild;
            this.shouldDeploy = shouldDeploy;
            Collection = collection;
            ProjectName = projectName;
            PlatformName = platformName;
        }

        public EnvDTE.SolutionContexts Collection { get; }
        public string ProjectName { get; }

        [Bindable(true)]
        public string ConfigurationName {
            get => configurationName;
            set {
                Requires.NotNull(value, nameof(value));
                if (configurationName != value) {
                    PropertyChanging?.Invoke(this, new PropertyChangingEventArgs(nameof(ConfigurationName)));
                    configurationName = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ConfigurationName)));
                }
            }
        }

        public string PlatformName { get; }

        [Bindable(true)]
        public bool ShouldBuild {
            get => shouldBuild;
            set {
                if (shouldBuild != value) {
                    PropertyChanging?.Invoke(this, new PropertyChangingEventArgs(nameof(ShouldBuild)));
                    shouldBuild = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShouldBuild)));
                }
            }
        }

        [Bindable(true)]
        public bool ShouldDeploy {
            get => shouldDeploy;
            set {
                if (shouldDeploy != value) {
                    PropertyChanging?.Invoke(this, new PropertyChangingEventArgs(nameof(ShouldDeploy)));
                    shouldDeploy = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShouldDeploy)));
                }
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        public event PropertyChangingEventHandler? PropertyChanging;

        public object Clone() {
            return new SolutionContext(DTE, Collection, ProjectName, ConfigurationName, PlatformName, ShouldBuild, ShouldDeploy);
        }
    }

    /// <summary>
    /// Enumerates over multiple solution contexts.
    /// </summary>
    public class SolutionContexts : EnvDTE.SolutionContexts {
        readonly IReadOnlyList<EnvDTE.SolutionContext> children;

        /// <summary>
        /// Initializes a new <see cref="SolutionContexts"/> instance.
        /// </summary>
        /// <param name="children">The child contexts.</param>
        /// <param name="parent">Parent sln configuration.</param>
        public SolutionContexts(IReadOnlyList<EnvDTE.SolutionContext> children, EnvDTE.SolutionConfiguration parent) {
            this.children = children;
            Parent = parent;
        }

        public IEnumerable<EnvDTE.SolutionContext> ChildrenEnumerable => children;

        /// <summary>
        /// Creates a new enumerator.
        /// </summary>
        /// <returns>Enumerator.</returns>
        public IEnumerator GetEnumerator() => children.GetEnumerator();

        /// <summary>
        /// Returns item at specified index.
        /// </summary>
        /// <param name="index">Index of sln context.</param>
        /// <returns>The sln context at such index</returns>
        public EnvDTE.SolutionContext Item(object index) => children[(int)index];

        /// <summary>
        /// The dte. It just returns the dte of the parent.
        /// </summary>
        public DTE DTE => Parent.DTE;

        /// <summary>
        /// Parent solution config.
        /// </summary>
        public EnvDTE.SolutionConfiguration Parent { get; }

        /// <summary>
        /// Total number of contexts.
        /// </summary>
        public int Count => children.Count;
    }
}
