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
using RuntimeSpy.ProjectSystem.Core.Resources;
using RuntimeSpy.ProjectSystem.Core.Utils;
using System;
using System.Collections;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using VSLangProj;
using VSLangProj2;
using VSLangProj80;

namespace RuntimeSpy.ProjectSystem.Core {
    public class ProjectProperties :
        ExtenderSupportingAPI,
        VSLangProj.ProjectProperties,
        ProjectProperties2,
        ProjectProperties3 /* Visual Studio 2005 */,
        EnvDTE.Properties {
        const prjOutputType DefaultOutputType = prjOutputType.prjOutputTypeLibrary;

        string assemblyName = string.Empty;
        string rootNamespace = string.Empty;
        string pathToSnk = string.Empty;
        prjOutputType outputType = DefaultOutputType;
        string title = string.Empty;
        string description = string.Empty;
        string company = string.Empty;
        string product = string.Empty;
        string copyright = string.Empty;
        string trademark = string.Empty;
        prjAssemblyType assemblyType = default;
        string win32ResourceFile = string.Empty;
        string assemblyVersion = "0.0.0.0";
        string assemblyFileVersion = "0.0.0.0";
        string applicationIcon = string.Empty;

        /// <summary>
        /// Microsoft Internal Use only.  Public implementations of the Visual Studio project properties interfaces do not need to implement this property.
        /// </summary>
        public string __id => throw new InvalidOperationException("__id: This member is used internally by Visual Studio, but public implementations do not need to interact with or implement it, because it's undocumented.");

        /// <summary>
        /// Microsoft Internal Use only.  Public implementations of the Visual Studio project properties interfaces do not need to implement this property.
        /// </summary>
        public object __project => throw new InvalidOperationException("__project: This member is used internally by Visual Studio, but public implementations do not need to interact with or implement it, because it's undocumented.");

        public string StartupObject { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }

        //
        //
        //  ---------------------------------------
        //
        //            B  U  I  L  D
        //
        //  ---------------------------------------
        //
        //

        [Category("Build")]
        [DisplayName("Win32 Resource File")]
        [Display(
            Name = nameof(Strings.ProjectProperties_Category_Win32ResourceFile),
            Description = nameof(Strings.ProjectProperties_Description_Win32ResourceFile),
            ResourceType = typeof(Strings))]
        [Description("Specifies a custom file containing resources for the assembly.")]
        [DefaultValue(DefaultOutputType)]
        [Browsable(true)]
        [DesignOnly(false)]
        [Localizable(true)]
        [MergableProperty(true)]      // Can merge with Build
        [RefreshProperties(RefreshProperties.Repaint)]
        [SettingsBindable(true)]
        [Bindable(true)]
        public string Win32ResourceFile {
            get {
                return win32ResourceFile;
            }
            set {
                value = Requires.NotNull(value, nameof(value)).Trim();
                Assumes.True(value.Length <= 256, "The Win32ResourceFile is too long");
                if (win32ResourceFile != value) {
                    RaisePropertyChanging(nameof(Win32ResourceFile));
                    win32ResourceFile = value;
                    RaisePropertyChanged(nameof(Win32ResourceFile));
                }
            }
        }

        [Category("Build")]
        [DisplayName("App icon")]
        [Display(
            Name = nameof(Strings.ProjectProperties_Category_AppIcon),
            Description = nameof(Strings.ProjectProperties_Description_AppIcon),
            ResourceType = typeof(Strings))]
        [Description("Specifies a path to an ico file for a custom program icon.")]
        [DefaultValue(DefaultOutputType)]
        [Browsable(true)]
        [DesignOnly(false)]
        [Localizable(true)]
        [MergableProperty(true)]      // Can merge with Build
        [RefreshProperties(RefreshProperties.Repaint)]
        [SettingsBindable(true)]
        [Bindable(true)]
        public string ApplicationIcon {
            get {
                return applicationIcon;
            }
            set {
                value = Requires.NotNull(value, nameof(value)).Trim();
                Assumes.True(value.Length <= 256, "The App icon is too long");
                if (applicationIcon != value) {
                    RaisePropertyChanging(nameof(ApplicationIcon));
                    applicationIcon = value;
                    RaisePropertyChanged(nameof(ApplicationIcon));
                }
            }
        }

        [Category("Build")]
        [DisplayName("Output type")]
        [Display(
            Name = nameof(Strings.ProjectProperties_Category_OutputType),
            Description = nameof(Strings.ProjectProperties_Description_OutputType),
            ResourceType = typeof(Strings))]
        [Description("Specifies the kind of the resulting binaries.")]
        [DefaultValue(DefaultOutputType)]
        [Browsable(true)]
        [DesignOnly(false)]
        [Localizable(true)]
        [MergableProperty(true)]      // Can merge with Build
        [RefreshProperties(RefreshProperties.Repaint)]
        [SettingsBindable(true)]
        [Bindable(true)]
        public prjOutputType OutputType {
            get {
                return outputType;
            }
            set {
                Requires.Defined(value, nameof(value));
                if (outputType != value) {
                    RaisePropertyChanging(nameof(OutputType));
                    outputType = value;
                    RaisePropertyChanged(nameof(OutputType));
                }
            }
        }

        [Category("Build")]
        [DisplayName("Assembly name")]
        [Display(
           Name = nameof(Strings.ProjectProperties_Category_AsmName),
           Description = nameof(Strings.ProjectProperties_Description_AsmName),
           ResourceType = typeof(Strings))]
        [Description("Specifies the name of the resulting assembly.")]
        [DefaultValue("")]
        [Browsable(true)]
        [DesignOnly(false)]
        [Localizable(true)]
        [MergableProperty(true)]      // Can merge with Build
        [RefreshProperties(RefreshProperties.Repaint)]
        [SettingsBindable(true)]
        [Bindable(true)]
        public string AssemblyName {
            get {
                return assemblyName;
            }
            set {
                value = Requires.NotNull(value, nameof(value)).Trim();
                Assumes.True(value.Length <= 256, "The assembly name is too long");
                if (assemblyName != value) {
                    RaisePropertyChanging(nameof(AssemblyName));
                    assemblyName = value;
                    RaisePropertyChanged(nameof(AssemblyName));
                }
            }
        }

        [Category("Code")]
        [DisplayName("Root namespace")]
        [Display(
            Name = nameof(Strings.ProjectProperties_Category_RootNamespace),
            Description = nameof(Strings.ProjectProperties_Description_RootNamespace),
            ResourceType = typeof(Strings))]
        [Description("Specifies the default namespace for code files created in the top-level folder relative to the project.")]
        [DefaultValue("")]
        [Browsable(true)]
        [DesignOnly(false)]
        [Localizable(true)]
        [MergableProperty(true)]      // Can merge with Code
        [RefreshProperties(RefreshProperties.Repaint)]
        [SettingsBindable(true)]
        [Bindable(true)]
        public string RootNamespace {
            get {
                return rootNamespace;
            }
            set {
                value = Requires.NotNull(value, nameof(value)).Trim();
                Assumes.True(value.Length <= 256, "The root namespace is too long");
                if (rootNamespace != value) {
                    RaisePropertyChanging(nameof(RootNamespace));
                    rootNamespace = value;
                    RaisePropertyChanged(nameof(RootNamespace));
                }
            }
        }

        //
        //
        //  ---------------------------------------
        //
        //  A S S E M B L Y   I N F O R M A T I O N
        //
        //  ---------------------------------------
        //
        //

        [Category("Assembly information")]
        [DisplayName("Assembly title")]
        [Display(
           Name = nameof(Strings.ProjectProperties_Category_Title),
           Description = nameof(Strings.ProjectProperties_Description_Title),
           ResourceType = typeof(Strings))]
        [Description("Specifies the title of the assembly.")]
        [DefaultValue("")]
        [Browsable(true)]
        [DesignOnly(false)]
        [Localizable(true)]
        [MergableProperty(true)]      // Can merge with Strong Name
        [RefreshProperties(RefreshProperties.Repaint)]
        [SettingsBindable(true)]
        [Bindable(true)]
        public string Title {
            get {
                return title;
            }
            set {
                value = Requires.NotNull(value, nameof(value)).Trim();
                Assumes.True(value.Length <= 256, "The title is too long");
                if (title != value) {
                    RaisePropertyChanging(nameof(Title));
                    title = value;
                    RaisePropertyChanged(nameof(Title));
                }
            }
        }

        [Category("Assembly information")]
        [DisplayName("Assembly description")]
        [Display(
           Name = nameof(Strings.ProjectProperties_Category_Description),
           Description = nameof(Strings.ProjectProperties_Description_Description),
           ResourceType = typeof(Strings))]
        [Description("Specifies the description of the assembly.")]
        [DefaultValue("")]
        [Browsable(true)]
        [DesignOnly(false)]
        [Localizable(true)]
        [MergableProperty(true)]      // Can merge with Strong Name
        [RefreshProperties(RefreshProperties.Repaint)]
        [SettingsBindable(true)]
        [Bindable(true)]
        public string Description {
            get {
                return description;
            }
            set {
                value = Requires.NotNull(value, nameof(value)).Trim();
                Assumes.True(value.Length <= 256, "The description is too long");
                if (description != value) {
                    RaisePropertyChanging(nameof(Description));
                    description = value;
                    RaisePropertyChanged(nameof(Description));
                }
            }
        }

        [Category("Assembly information")]
        [DisplayName("Assembly company")]
        [Display(
           Name = nameof(Strings.ProjectProperties_Category_Company),
           Description = nameof(Strings.ProjectProperties_Description_Company),
           ResourceType = typeof(Strings))]
        [Description("Specifies the company, organization, or developer who wrote the assembly.")]
        [DefaultValue("")]
        [Browsable(true)]
        [DesignOnly(false)]
        [Localizable(true)]
        [MergableProperty(true)]      // Can merge with Strong Name
        [RefreshProperties(RefreshProperties.Repaint)]
        [SettingsBindable(true)]
        [Bindable(true)]
        public string Company {
            get {
                return company;
            }
            set {
                value = Requires.NotNull(value, nameof(value)).Trim();
                Assumes.True(value.Length <= 256, "The company is too long");
                if (company != value) {
                    RaisePropertyChanging(nameof(Company));
                    company = value;
                    RaisePropertyChanged(nameof(Company));
                }
            }
        }

        [Category("Assembly information")]
        [DisplayName("Assembly product")]
        [Display(
           Name = nameof(Strings.ProjectProperties_Category_Product),
           Description = nameof(Strings.ProjectProperties_Description_Product),
           ResourceType = typeof(Strings))]
        [Description("Specifies the product of the company or team that this assembly belongs to.")]
        [DefaultValue("")]
        [Browsable(true)]
        [DesignOnly(false)]
        [Localizable(true)]
        [MergableProperty(true)]      // Can merge with Strong Name
        [RefreshProperties(RefreshProperties.Repaint)]
        [SettingsBindable(true)]
        [Bindable(true)]
        public string Product {
            get {
                return product;
            }
            set {
                value = Requires.NotNull(value, nameof(value)).Trim();
                Assumes.True(value.Length <= 256, "The product is too long");
                if (product != value) {
                    RaisePropertyChanging(nameof(Product));
                    product = value;
                    RaisePropertyChanged(nameof(Product));
                }
            }
        }

        [Category("Assembly information")]
        [DisplayName("Assembly copyright")]
        [Display(
           Name = nameof(Strings.ProjectProperties_Category_Copyright),
           Description = nameof(Strings.ProjectProperties_Description_Copyright),
           ResourceType = typeof(Strings))]
        [Description("Specifies the copyright of the product, company, or organization that this assembly is part of.")]
        [DefaultValue("")]
        [Browsable(true)]
        [DesignOnly(false)]
        [Localizable(true)]
        [MergableProperty(true)]      // Can merge with Strong Name
        [RefreshProperties(RefreshProperties.Repaint)]
        [SettingsBindable(true)]
        [Bindable(true)]
        public string Copyright {
            get {
                return copyright;
            }
            set {
                value = Requires.NotNull(value, nameof(value)).Trim();
                Assumes.True(value.Length <= 256, "The copyright is too long");
                if (copyright != value) {
                    RaisePropertyChanging(nameof(Copyright));
                    copyright = value;
                    RaisePropertyChanged(nameof(Copyright));
                }
            }
        }

        [Category("Assembly information")]
        [DisplayName("Assembly trademark")]
        [Display(
           Name = nameof(Strings.ProjectProperties_Category_Trademark),
           Description = nameof(Strings.ProjectProperties_Description_Trademark),
           ResourceType = typeof(Strings))]
        [Description("Specifies the trademark of the software that this assembly is part of.")]
        [DefaultValue("")]
        [Browsable(true)]
        [DesignOnly(false)]
        [Localizable(true)]
        [MergableProperty(true)]      // Can merge with Strong Name
        [RefreshProperties(RefreshProperties.Repaint)]
        [SettingsBindable(true)]
        [Bindable(true)]
        public string Trademark {
            get {
                return trademark;
            }
            set {
                value = Requires.NotNull(value, nameof(value)).Trim();
                Assumes.True(value.Length <= 256, "The trademark is too long");
                if (trademark != value) {
                    RaisePropertyChanging(nameof(Trademark));
                    trademark = value;
                    RaisePropertyChanged(nameof(Trademark));
                }
            }
        }

        /// <summary>
        /// The meaning of this enumeration is not well documented.  As such, it will not appear in the
        /// project properties UI and will not have its ComponentModel attributes.  It was introduced
        /// in Visual Studio 2005.
        /// </summary>
        public prjAssemblyType AssemblyType {
            get {
                return assemblyType;
            }
            set {
                if (assemblyType != value) {
                    RaisePropertyChanging(nameof(AssemblyType));
                    assemblyType = value;
                    RaisePropertyChanged(nameof(AssemblyType));
                }
            }
        }

        [Category("Assembly information")]
        [DisplayName("Assembly version")]
        [Display(
           Name = nameof(Strings.ProjectProperties_Category_AssemblyVersion),
           Description = nameof(Strings.ProjectProperties_Description_AssemblyVersion),
           ResourceType = typeof(Strings))]
        [Description("Specifies the version of the assembly.")]
        [DefaultValue("")]
        [Browsable(true)]
        [DesignOnly(false)]
        [Localizable(true)]
        [MergableProperty(true)]      // Can merge with Strong Name
        [RefreshProperties(RefreshProperties.Repaint)]
        [SettingsBindable(true)]
        [Bindable(true)]
        public string AssemblyVersion {
            get {
                return assemblyVersion;
            }
            set {
                value = Requires.NotNull(value, nameof(value)).Trim();
                Assumes.True(value.Length <= 256, "The assembly version is too long");
                if (assemblyVersion != value) {
                    RaisePropertyChanging(nameof(AssemblyVersion));
                    assemblyVersion = value;
                    RaisePropertyChanged(nameof(AssemblyVersion));
                }
            }
        }

        [Category("Assembly information")]
        [DisplayName("Assembly file version")]
        [Display(
           Name = nameof(Strings.ProjectProperties_Category_AssemblyFileVersion),
           Description = nameof(Strings.ProjectProperties_Description_AssemblyFileVersion),
           ResourceType = typeof(Strings))]
        [Description("Specifies the version of the assembly file (e.g. a *.dll or *.exe file).")]
        [DefaultValue("")]
        [Browsable(true)]
        [DesignOnly(false)]
        [Localizable(true)]
        [MergableProperty(true)]      // Can merge with Strong Name
        [RefreshProperties(RefreshProperties.Repaint)]
        [SettingsBindable(true)]
        [Bindable(true)]
        public string AssemblyFileVersion {
            get {
                return assemblyFileVersion;
            }
            set {
                value = Requires.NotNull(value, nameof(value)).Trim();
                Assumes.True(value.Length <= 256, "The assembly file version is too long");
                if (assemblyFileVersion != value) {
                    RaisePropertyChanging(nameof(AssemblyFileVersion));
                    assemblyFileVersion = value;
                    RaisePropertyChanged(nameof(AssemblyFileVersion));
                }
            }
        }

        public bool TypeComplianceDiagnostics { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public string AssemblyKeyProviderName { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public uint AssemblyOriginatorKeyFileType { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public bool GenerateManifests { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public bool EnableSecurityDebugging { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public string DebugSecurityZoneURL { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }

        //
        //
        //  ---------------------------------------
        //
        //        S T R O N G   N A M E
        //
        //  ---------------------------------------
        //
        //

        [Category("Strong Name")]
        [DisplayName("Assembly originator key file")]
        [Display(
           Name = nameof(Strings.ProjectProperties_Category_SnkFile),
           Description = nameof(Strings.ProjectProperties_Description_SnkFile),
           ResourceType = typeof(Strings))]
        [Description("Specifies the path to the *.snk file used to sign this assembly.")]
        [DefaultValue("")]
        [Browsable(true)]
        [DesignOnly(false)]
        [Localizable(true)]
        [MergableProperty(true)]      // Can merge with Strong Name
        [RefreshProperties(RefreshProperties.Repaint)]
        [SettingsBindable(true)]
        [Bindable(true)]
        public string AssemblyOriginatorKeyFile {
            get {
                return pathToSnk;
            }
            set {
                value = Requires.NotNull(value, nameof(value)).Trim();
                Assumes.True(value.Length <= 256, "The assembly originator key file is too long");
                if (pathToSnk != value) {
                    RaisePropertyChanging(nameof(AssemblyOriginatorKeyFile));
                    pathToSnk = value;
                    RaisePropertyChanged(nameof(AssemblyOriginatorKeyFile));
                }
            }
        }

        public string AssemblyKeyContainerName { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public prjOriginatorKeyMode AssemblyOriginatorKeyMode { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public bool DelaySign { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }

        public string WebServer => throw new System.NotImplementedException();

        public string WebServerVersion => throw new System.NotImplementedException();

        public string ServerExtensionsVersion => throw new System.NotImplementedException();

        public bool LinkRepair { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }

        public string OfflineURL => throw new System.NotImplementedException();

        public string FileSharePath { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }

        public string ActiveFileSharePath => throw new System.NotImplementedException();

        public prjWebAccessMethod WebAccessMethod { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }

        public prjWebAccessMethod ActiveWebAccessMethod => throw new System.NotImplementedException();

        public prjScriptLanguage DefaultClientScript { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public prjTargetSchema DefaultTargetSchema { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public prjHTMLPageLayout DefaultHTMLPageLayout { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public string FileName { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }

        public string FullPath => throw new System.NotImplementedException();

        public string LocalPath => throw new System.NotImplementedException();

        public string URL => throw new System.NotImplementedException();

        public ProjectConfigurationProperties ActiveConfigurationSettings => throw new System.NotImplementedException();

        public object Extender => throw new System.NotImplementedException();

        public override object ExtenderNames => throw new System.NotImplementedException();

        public override string ExtenderCATID => throw new System.NotImplementedException();

        public prjOptionStrict OptionStrict { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public string ReferencePath { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }

        public string OutputFileName => throw new System.NotImplementedException();

        public string AbsoluteProjectDirectory => throw new System.NotImplementedException();

        public prjOptionExplicit OptionExplicit { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public prjCompare OptionCompare { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }

        public prjProjectType ProjectType => throw new System.NotImplementedException();

        public string DefaultNamespace { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public string PreBuildEvent { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public string PostBuildEvent { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public prjRunPostBuildEvent RunPostBuildEvent { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }

        public string AspnetVersion => throw new System.NotImplementedException();

        public object Publish => throw new System.NotImplementedException();

        public bool ComVisible { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public string AssemblyGuid { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public string NeutralResourcesLanguage { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public bool SignAssembly { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public bool SignManifests { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public string TargetZone { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public string ExcludedPermissions { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public string ManifestCertificateThumbprint { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public string ManifestKeyFile { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }
        public string ManifestTimestampUrl { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }

        public EnvDTE.Property Item(object index) => throw new System.NotImplementedException();
        public IEnumerator GetEnumerator() => throw new System.NotImplementedException();
        public override object get_Extender(string ExtenderName) => throw new System.NotImplementedException();

        public object Application => throw new System.NotImplementedException();

        public object Parent => throw new System.NotImplementedException();

        public int Count => throw new System.NotImplementedException();

        public DTE DTE => throw new System.NotImplementedException();
    }
}
