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
using VM = RuntimeSpy.VirtualMachine.VirtualMachine;
using System;
using System.Collections;
using System.Collections.Generic;

// TODO: provide full AddIn support
// we can't do that yet because registry support isn't good

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// Data of the AddIn registration inside the registry.
    /// </summary>
    public class AddInRegistryData {
        public AddInRegistryData(string friendlyName, string description, string assemblyPath, string fullClassName, int loadBehavior, int commandPreload, int commandLineSafe) {
            FriendlyName = friendlyName;
            Description = description;
            AssemblyPath = assemblyPath;
            FullClassName = fullClassName;
            LoadBehavior = loadBehavior;
            CommandPreload = commandPreload;
            CommandLineSafe = commandLineSafe;
        }

        public string FriendlyName { get; }         // REG_SZ
        public string Description { get; }          // REG_SZ
        public string AssemblyPath { get; }         // REG_SZ
        public string FullClassName { get; }        // REG_SZ
        public int LoadBehavior { get; }            // REG_DWORD
        public int CommandPreload { get; }          // REG_DWORD
        public int CommandLineSafe { get; }         // REG_DWORD
    }

    public class AddInRegistryEntry {
        public AddInRegistryEntry(string name, AddInRegistryData data) {
            Name = name;
            Data = data;
        }

        public string Name { get; }
        public AddInRegistryData Data { get; }
    }

    public interface IAddInLoaderEvents {
        void NotifySucceeded(AddInRegistryEntry e);
        void NotifyFailed(string attemptedLoad);
    }

    public sealed class AddInSilentLoaderEvents : IAddInLoaderEvents {
        public static readonly AddInSilentLoaderEvents Instance = new();

        public void NotifyFailed(string attemptedLoad) {
        }

        public void NotifySucceeded(AddInRegistryEntry e) {
        }
    }

    public interface IAddInDiscoveryService {
        IEnumerable<AddInRegistryEntry> EnumerateAddInRegistryEntries(VM virtualMachine, IAddInLoaderEvents? loaderEvents);
    }

    public class AddIn : EnvDTE.AddIn {
        public AddIn(string progID, string description, string name, bool connected, AddInRegistryData d, EnvDTE.AddIns collection) {
            Requires.NotNullOrWhiteSpace(progID, nameof(progID));
            Requires.NotNullOrWhiteSpace(description, nameof(description));
            Requires.NotNullOrWhiteSpace(name, nameof(name));
            Requires.NotNull(collection, nameof(collection));
            Requires.NotNull(d, nameof(d));
            ProgID = progID;
            Description = description;
            Name = name;
            Collection = collection;
            Connected = connected;
        }

        public void Remove() => throw new NotImplementedException();

        public string Description { get; set; }
        public EnvDTE.AddIns Collection { get; }
        public string ProgID { get; }
        public string Name { get; }
        public bool Connected { get; set; }

        public string Guid => throw new NotImplementedException();
        public object Object { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
        public DTE DTE => throw new NotImplementedException();
        public string SatelliteDllPath => throw new NotImplementedException();
    }

    public class AddIns : EnvDTE.AddIns {
        public EnvDTE.AddIn Item(object index) => throw new NotImplementedException();
        public IEnumerator GetEnumerator() => throw new NotImplementedException();
        public void Update() => throw new NotImplementedException();
        public EnvDTE.AddIn Add(string ProgID, string Description, string Name, bool Connected) => throw new NotImplementedException();

        public object Parent => throw new NotImplementedException();

        public int Count => throw new NotImplementedException();

        public DTE DTE => throw new NotImplementedException();
    }
}
