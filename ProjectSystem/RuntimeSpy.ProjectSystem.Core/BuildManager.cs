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
using System.IO;
using System.Xml.Serialization;
using VSLangProj;

namespace RuntimeSpy.ProjectSystem.Core {
    public class BuildManagerAssemblyInfo {
        public BuildManagerAssemblyInfo(string codebase, string name, string version, string snapshotId, string replaceable) {
            Codebase = codebase;
            Name = name;
            Version = version;
            SnapshotId = snapshotId;
            Replaceable = replaceable;
        }

        [XmlAttribute("codebase")]
        public string Codebase { get; set; }

        [XmlAttribute("name")]
        public string Name { get; set; }

        [XmlAttribute("version")]
        public string Version { get; set; } = "0.0.0.0"; // always 0.0.0.0

        [XmlAttribute("snapshot_id")]
        public string SnapshotId { get; set; }

        [XmlAttribute("replaceable")]
        public string Replaceable { get; set; }
    }

    [XmlRoot(ElementName = "root")]
    public class BuildManagerXML {
        static readonly XmlSerializer xmlSerializer = new(typeof(BuildManagerXML));

        public BuildManagerXML() {
        }

        public BuildManagerXML(BuildManagerAssemblyInfo? assemblyInfo) => this.AssemblyInfo = assemblyInfo;

        [XmlElement("Application")]
        internal Application Application2 { get; set; } = new();

        public string PrivateBinpath {
            get {
                return Application2.PrivateBinpath;
            }
            set {
                Application2.PrivateBinpath = value;
            }
        }

        [XmlElement("Assembly")]
        public BuildManagerAssemblyInfo? AssemblyInfo { get; set; }

        public static BuildManagerXML Parse(string xml) {
            using StringReader sr = new(xml);
            object? obj = xmlSerializer.Deserialize(sr) ?? throw new InvalidOperationException("Invalid build-manager xml result");
            return (BuildManagerXML)obj;
        }

        public string ToXmlString() {
            using StringWriter sw = new();
            xmlSerializer.Serialize(sw, this);
            sw.Flush();
            return sw.ToString();
        }

        internal class Application {
            [XmlAttribute("private_binpath")]
            public string PrivateBinpath { get; set; } = "";
        }
    }

    public class BuildManagerEventsImpl : BuildManagerEvents {
        public event _dispBuildManagerEvents_DesignTimeOutputDirtyEventHandler? DesignTimeOutputDirty;
        public event _dispBuildManagerEvents_DesignTimeOutputDeletedEventHandler? DesignTimeOutputDeleted;

        public void FireOutputDirty(string moniker) {
            DesignTimeOutputDirty?.Invoke(moniker);
        }

        public void FireOutputDeleted(string moniker) {
            DesignTimeOutputDeleted?.Invoke(moniker);
        }
    }

    public abstract class BuildManagerBase : BuildManager {
        readonly EnvDTE.Project owner;
        readonly string[] monikers;

        protected BuildManagerBase(EnvDTE.Project owner, string[] monikers) {
            this.owner = owner;
            this.monikers = monikers;
        }

        public abstract string BuildDesignTimeOutput(string bstrOutputMoniker);

        public object DesignTimeOutputMonikers => monikers;

        public DTE DTE => owner.DTE;
        public object Parent => owner;
        public EnvDTE.Project ContainingProject => owner;
    }

    public class BuildManagerCustom : BuildManagerBase {
        readonly string privateBinPath;
        readonly string areReplaceable;

        public BuildManagerCustom(EnvDTE.Project owner, string[] monikers, string target, bool replaceable)
            : base(owner, monikers) {
            privateBinPath = target;
            areReplaceable = replaceable.ToString();
        }

        public long SnapshotId { get; set; } = 0;

        public override string BuildDesignTimeOutput(string bstrOutputMoniker) {
            BuildManagerXML bxml = new() {
                PrivateBinpath = privateBinPath,
                AssemblyInfo = new(
                    bstrOutputMoniker + ".dll",
                    bstrOutputMoniker,
                    "0.0.0.0",
                    SnapshotId++.ToString(),
                    areReplaceable)
            };
            return bxml.ToXmlString();
        }
    }

    public sealed class BuildManagerObjFolder : BuildManagerCustom {
        public BuildManagerObjFolder(EnvDTE.Project owner, string[] monikers, string projectFolder, bool replaceable)
            : base(owner, monikers, Path.Combine(projectFolder, "obj"), replaceable) {
        }
    }
}
