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
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace RuntimeSpy.ProjectSystem.Core {
    public class SolutionConfiguration : IEquatable<SolutionConfiguration?> {
        public SolutionConfiguration(string buildConfiguration, string platformTarget) {
            BuildConfiguration = buildConfiguration;
            PlatformTarget = platformTarget;
        }

        public string BuildConfiguration { get; }       // e.g. Debug
        public string PlatformTarget { get; }           // e.g. x86

        public static SolutionConfiguration Parse(string? input) {
            if (!TryParse(input, out SolutionConfiguration? configuration))
                throw new FormatException();
            return configuration;
        }

        public static bool TryParse(string? input, [NotNullWhen(true)] out SolutionConfiguration? configuration) {
            configuration = null;
            if (input is null) {
                return false;
            }
            int pipe = input.IndexOf('|');
            if (pipe == -1) {
                return false;
            }
            if (input.LastIndexOf('|') != pipe) {
                return false;       // Double pipe
            }
            string beforePipe = input[..pipe];
            string afterPipe = input[(pipe + 1)..];
            if (string.IsNullOrWhiteSpace(beforePipe) || string.IsNullOrWhiteSpace(afterPipe)) {
                return false;
            }
            configuration = new(beforePipe, afterPipe);
            return true;
        }

        public override bool Equals(object? obj) => Equals(obj as SolutionConfiguration);
        public bool Equals(SolutionConfiguration? other) => other is not null && BuildConfiguration == other.BuildConfiguration && PlatformTarget == other.PlatformTarget;
        public override int GetHashCode() => HashCode.Combine(BuildConfiguration, PlatformTarget);
        public override string ToString() => $"{BuildConfiguration}|{PlatformTarget}";

        public static bool operator ==(SolutionConfiguration? left, SolutionConfiguration? right) => EqualityComparer<SolutionConfiguration>.Default.Equals(left, right);
        public static bool operator !=(SolutionConfiguration? left, SolutionConfiguration? right) => !(left == right);
    }

    public class SolutionConfigurationDTE : EnvDTE.SolutionConfiguration,
                                            SolutionConfiguration2 {
        readonly SolutionConfigurations parent;
        readonly SolutionContexts contexts;
        readonly SolutionContext context;
        bool deleted;

        public SolutionConfigurationDTE(SolutionConfigurations parent, SolutionContexts contexts, SolutionContext context) {
            this.parent = parent;
            this.contexts = contexts;
            this.context = context;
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
        public string Name => context.ConfigurationName;
        public EnvDTE.SolutionContexts SolutionContexts => contexts;
        public string PlatformName => context.PlatformName;
    }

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
    /// Enumerates over multiple solution configs.
    /// </summary>
    public class SolutionConfigurations : EnvDTE.SolutionConfigurations {
        readonly List<SolutionConfigurationDTE> solutionConfigurations = new();
        readonly SolutionBuild parent;
        readonly SolutionContexts contexts;

        public SolutionConfigurations(SolutionBuild parent, SolutionContexts contexts) {
            this.parent = parent;
            this.contexts = contexts;
        }

        public event EventHandler? OnNewConfiguration;
        public event EventHandler<SolutionConfigurationDeletionEventArgs>? ConfigurationDeleted;
        public event EventHandler<SolutionConfigurationActivationEventArgs>? ActiveConfigurationChanged;

        public IEnumerator GetEnumerator() => solutionConfigurations.GetEnumerator();
        public EnvDTE.SolutionConfiguration Item(object index) => solutionConfigurations[(int)index];
        public EnvDTE.SolutionConfiguration Add(string NewName, string ExistingName, bool Propagate) {
            SolutionContext context = ExistingName is not null
                ? (SolutionContext)((SolutionContext)contexts.ChildrenEnumerable.FirstOrDefault(x => x.ConfigurationName == ExistingName)!).Clone()
                :   // Creates a configuration using settings from the active solution configuration
                    (SolutionContext)((SolutionContext)parent.ActiveConfiguration).Clone();

            SolutionConfigurationDTE config = new(this, contexts, context);
            solutionConfigurations.Add(config);
            OnNewConfiguration?.Invoke(this, EventArgs.Empty);
            return config;
        }

        public DTE DTE => Parent.DTE;
        public EnvDTE.SolutionBuild Parent => parent;
        public int Count => solutionConfigurations.Count;

        public void Add(SolutionConfigurationDTE cfg) {
            solutionConfigurations.Add(cfg);
            OnNewConfiguration?.Invoke(this, EventArgs.Empty);
        }

        public bool Delete(SolutionConfigurationDTE dTE) {
            return solutionConfigurations.Remove(dTE);
        }

        internal void RaiseConfigurationDeleted(SolutionConfigurationDeletionEventArgs e) => ConfigurationDeleted?.Invoke(this, e);
        internal void RaiseActiveConfigurationChanged(SolutionConfigurationActivationEventArgs e) => ActiveConfigurationChanged?.Invoke(this, e);
    }
}
