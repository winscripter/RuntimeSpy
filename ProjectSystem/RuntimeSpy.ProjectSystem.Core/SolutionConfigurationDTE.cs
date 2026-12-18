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
using Microsoft.VisualStudio.Shell.Interop;
using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace RuntimeSpy.ProjectSystem.Core {
    public class SolutionConfigurationDTE : NotifyPropertyChanges,
                                            EnvDTE.SolutionConfiguration,
                                            SolutionConfiguration2,
                                            IVsCfg {
        readonly SolutionConfigurations parent;
        readonly List<EnvDTE.SolutionContext> contextList = new();
        readonly SolutionContexts contexts;
        string configurationName;
        string platformName;
        bool deleted;

        public SolutionConfigurationDTE(SolutionConfigurations parent, string? configurationName, string? platformName) {
            this.parent = parent;
            contexts = new(contextList, this);
            this.configurationName = configurationName ?? string.Empty;
            this.platformName = platformName ?? string.Empty;
        }

        /// <summary>
        /// Replaces the per-project contexts. Used when the configurations are read from the solution file.
        /// </summary>
        /// <param name="newContexts">The contexts, one per project.</param>
        internal void SetContexts(IEnumerable<EnvDTE.SolutionContext> newContexts) {
            contextList.Clear();
            contextList.AddRange(newContexts);
        }

        /// <summary>
        /// The context of a project, or null if this configuration has none for it.
        /// </summary>
        /// <param name="projectName">The unique name of the project.</param>
        /// <returns>The context, or null.</returns>
        public SolutionContext? FindContext(string projectName) {
            foreach (EnvDTE.SolutionContext context in contextList) {
                if (context is SolutionContext ours && string.Equals(ours.ProjectName, projectName, StringComparison.OrdinalIgnoreCase)) {
                    return ours;
                }
            }
            return null;
        }

        void EnsureNotDeleted() {
            if (deleted)
                throw new InvalidOperationException("This configuration has been deleted and can no longer be used.");
        }

        /// <summary>
        /// Deletes this configuration from its parent <see cref="EnvDTE.SolutionConfigurations"/>.
        /// </summary>
        public void Delete() {
            EnsureNotDeleted();
            if (parent.Delete(this)) {
                deleted = true;
                parent.RaiseConfigurationDeleted(new SolutionConfigurationDeletionEventArgs(this));
            }
        }

        /// <summary>
        /// Activates this configuration.
        /// </summary>
        public void Activate() {
            EnsureNotDeleted();

            // Methods subscribed to the event will update the active configuration
            parent.RaiseActiveConfigurationChanged(new SolutionConfigurationActivationEventArgs((SolutionConfigurationDTE)parent.Parent.ActiveConfiguration, this));
        }

        public DTE DTE => Collection.DTE;
        public EnvDTE.SolutionConfigurations Collection => parent;

        [Bindable(true)]
        public string Name {
            get {
                EnsureNotDeleted();
                return configurationName;
            }
            set {
                EnsureNotDeleted();
                if (configurationName != value) {
                    RaisePropertyChanging(nameof(Name));
                    configurationName = value;
                    RaisePropertyChanged(nameof(Name));
                }
            }
        }

        public EnvDTE.SolutionContexts SolutionContexts => contexts;

        [Bindable(true)]
        public string PlatformName {
            get {
                EnsureNotDeleted();
                return platformName;
            }
            set {
                EnsureNotDeleted();
                if (PlatformName != value) {
                    RaisePropertyChanging(nameof(PlatformName));
                    platformName = value;
                    RaisePropertyChanged(nameof(PlatformName));
                }
            }
        }

        int IVsCfg.get_DisplayName(out string pbstrDisplayName) {
            pbstrDisplayName = Name;
            return 0;
        }
        int IVsCfg.get_IsDebugOnly(out int pfIsDebugOnly) {
            pfIsDebugOnly = "Debug".Equals(Name, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            return 0;
        }
        int IVsCfg.get_IsReleaseOnly(out int pfIsReleaseOnly) {
            pfIsReleaseOnly = "Release".Equals(Name, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            return 0;
        }
    }
}
