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
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// Event args for the solution configuration deletion event.
    /// </summary>
    public sealed class SolutionConfigurationDeletionEventArgs : EventArgs {
        internal SolutionConfigurationDeletionEventArgs(SolutionConfigurationDTE deletedConfiguration) => DeletedConfiguration = deletedConfiguration;

        /// <summary>
        /// The configuration that was deleted.
        /// </summary>
        public SolutionConfigurationDTE DeletedConfiguration { get; }
    }

    /// <summary>
    /// Event args for the before solution configuration deletion event.
    /// </summary>
    public sealed class SolutionConfigurationActivationEventArgs : EventArgs {
        internal SolutionConfigurationActivationEventArgs(SolutionConfigurationDTE previousActiveConfiguration, SolutionConfigurationDTE currentActiveConfiguration) {
            PreviousActiveConfiguration = previousActiveConfiguration;
            CurrentActiveConfiguration = currentActiveConfiguration;
        }

        /// <summary>
        /// The solution configuration that was previously active.
        /// </summary>
        public SolutionConfigurationDTE PreviousActiveConfiguration { get; }

        /// <summary>
        /// The solution configuration that's currently active.
        /// </summary>
        public SolutionConfigurationDTE CurrentActiveConfiguration { get; }
    }

    /// <summary>
    /// <para>
    ///   Groups multiple solution configurations.
    /// </para>
    /// <para>
    ///   Solution configurations provide options on how should solutions and projects be built.
    ///   You can find these in Visual Studio. Either:
    ///   <list type="bullet">
    ///     <item>Right-click your solution in Solution Explorer and select Properties</item>
    ///     <item>Or, click Build -&gt; Configuration Manager.</item>
    ///   </list>
    /// </para>
    /// <para>
    ///   A single Solution Configuration has its own Name (usually Debug and Release, but custom
    ///   configurations may also be added by users) and Platform (examples include but are
    ///   not limited to, Any CPU, x86, x64, ARM32, ARM64). A configuration then has its own
    ///   set of project contexts (referred to as Solution Contexts). These are individual build
    ///   options provided for each project (e.g., the Config|Platform for each individual project,
    ///   whether they have to be built or deployed, etc).
    /// </para>
    /// <para>
    ///   Visual Studio's Configuration Manager really well demonstrates the purpose of this class.
    /// </para>
    /// </summary>
    public class SolutionConfigurations : EnvDTE.SolutionConfigurations {
        readonly List<SolutionConfigurationDTE> solutionConfigurations = new();
        readonly SolutionBuild parent;

        public SolutionConfigurations(SolutionBuild parent) {
            this.parent = parent;
        }

        public event EventHandler? OnNewConfiguration;
        public event EventHandler<SolutionConfigurationDeletionEventArgs>? ConfigurationDeleted;
        public event EventHandler<SolutionConfigurationActivationEventArgs>? ActiveConfigurationChanged;

        public IEnumerator GetEnumerator() => solutionConfigurations.GetEnumerator();
        public EnvDTE.SolutionConfiguration Item(object index) => solutionConfigurations[(int)index];

        public EnvDTE.SolutionConfiguration Add(string NewName, string ExistingName, bool Propagate) {
            Debug.Assert(ExistingName is null, "ExistingName is not (yet?) supported");
            Debug.Assert(Propagate, "Propagate is not (yet?) supported");

            SolutionConfigurationDTE scDTE = new(parent: this, configurationName: NewName, platformName: "Debug");
            solutionConfigurations.Add(scDTE);
            OnNewConfiguration?.Invoke(this, EventArgs.Empty);
            return scDTE;
        }

        public void Add(SolutionConfigurationDTE cfg) {
            solutionConfigurations.Add(cfg);
            OnNewConfiguration?.Invoke(this, EventArgs.Empty);
        }

        public bool Delete(SolutionConfigurationDTE dTE) {
            try {
                dTE.Delete();
            } catch {
            }
            return solutionConfigurations.Remove(dTE);
        }

        /// <summary>
        /// Removes every configuration, without the deletion events. Used when another solution is loaded.
        /// </summary>
        internal void Clear() => solutionConfigurations.Clear();

        internal void RaiseConfigurationDeleted(SolutionConfigurationDeletionEventArgs e) => ConfigurationDeleted?.Invoke(this, e);
        internal void RaiseActiveConfigurationChanged(SolutionConfigurationActivationEventArgs e) => ActiveConfigurationChanged?.Invoke(this, e);

        #region DTE properties

        /// <summary>
        /// The DTE associated with this instance. It just returns the DTE of <see cref="Parent"/>.
        /// </summary>
        public DTE DTE => Parent.DTE;

        /// <summary>
        /// The concrete parent instance. You'll find this exact instance within the parent.
        /// </summary>
        public EnvDTE.SolutionBuild Parent => parent;

        /// <summary>
        /// The total number of solution configurations.
        /// </summary>
        public int Count => solutionConfigurations.Count;

        #endregion

        #region Finding

        /// <summary>
        /// Finds a configuration with such configuration name and platform name, using the specified kind of string comparison,
        /// or returns null if it didn't exist.
        /// </summary>
        /// <param name="configurationName">Configuration name</param>
        /// <param name="platformName">Platform name</param>
        /// <param name="stringComparison">String comparison applies comparison rules such as case insensitive (by default).</param>
        /// <returns>The solution configuration that was found, or null if it doesn't exist.</returns>
        public SolutionConfigurationDTE? FindConfigurationOrDefault(string configurationName, string platformName, StringComparison stringComparison = StringComparison.OrdinalIgnoreCase) {
            return solutionConfigurations.FirstOrDefault(x =>
                configurationName.Equals(x.Name, stringComparison) &&
                platformName.Equals(x.PlatformName, stringComparison));
        }

        /// <summary>
        /// Finds a configuration with such configuration name and platform name, using the specified kind of string comparison,
        /// or throws an exception if it doesn't exist.
        /// </summary>
        /// <param name="configurationName">Configuration name</param>
        /// <param name="platformName">Platform name</param>
        /// <param name="stringComparison">String comparison applies comparison rules such as case insensitive (by default).</param>
        /// <returns>The solution configuration that was found.</returns>
        /// <exception cref="InvalidOperationException"></exception>
        public SolutionConfigurationDTE FindConfiguration(string configurationName, string platformName, StringComparison stringComparison = StringComparison.OrdinalIgnoreCase) {
            return FindConfigurationOrDefault(configurationName, platformName, stringComparison)
                ?? throw new InvalidOperationException("Can't find this configuration");
        }

        #endregion
    }
}
