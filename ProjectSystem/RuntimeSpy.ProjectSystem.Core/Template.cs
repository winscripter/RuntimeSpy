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

using Microsoft;
using RuntimeSpy.ProjectSystem.Core.Schemas.VSTemplate;
using System.Collections.Generic;
using System.Linq;

namespace RuntimeSpy.ProjectSystem.Core {
    public class TemplateCustomParameter {
        readonly VsTemplateTemplateContentCustomParametersCustomParameter customParameter;

        internal TemplateCustomParameter(VsTemplateTemplateContentCustomParametersCustomParameter customParameter) => this.customParameter = customParameter;

        public string Name => customParameter.Name;
        public string Value => customParameter.Value;
    }

    public class TemplateFiles {
        readonly VsTemplateTemplateContent templateData;

        internal TemplateFiles(VsTemplateTemplateContent templateData) => this.templateData = templateData;

        public bool BuildOnLoad => templateData.BuildOnLoad;
        public IEnumerable<TemplateCustomParameter> CustomParameters => templateData.CustomParameters.Select(x => new TemplateCustomParameter(x));
        public string PreferredSolutionConfiguration => templateData.PreferedSolutionConfiguration; // e.g. Debug|x86
    }

    public enum TemplateLocationField {
        Enabled,
        Disabled,
        Hidden
    }

    public enum TemplateFrameworkVersion {
        NetFramework2_0,
        NetFramework3_0,
        NetFramework3_5,
        NetFramework4_0,
        NetFramework4_5,
        NetFramework4_5_1,
        NetFramework4_5_2,
        NetFramework4_6,
        NetFramework4_6_1,
        NetFramework4_6_2,
        NetFramework4_7,
        NetFramework4_7_1,
        NetFramework4_7_2
    }

    public sealed class TemplateWizardExtension {
        public TemplateWizardExtension(string assembly, string fullClassName) {
            Assembly = Requires.NotNull(assembly, nameof(assembly));
            FullClassName = Requires.NotNull(fullClassName, nameof(fullClassName));
        }

        public string Assembly { get; }
        public string FullClassName { get; }

        internal static TemplateWizardExtension FromSchema(VsTemplateWizardExtension vstWizardExt) {
            return new(vstWizardExt.Assembly[0].ToString()!, vstWizardExt.FullClassName[0].ToString()!);
        }
    }

    /// <summary>
    /// A VSTemplate
    /// </summary>
    public class Template {
        readonly VsTemplate root;
        readonly TemplateData vsTemplateData;

        internal Template(VsTemplate root, TemplateData vsTemplateData) {
            this.root = root;
            this.vsTemplateData = vsTemplateData;
        }

        public string? Name {
            get {
                NameDescriptionIcon? name = vsTemplateData.Name.FirstOrDefault();
                if (name is null)
                    return null;
                if (name.Id is not null || name.Package is not null)
                    return null;
                return name.Value;
            }
        }

        public string? Description {
            get {
                NameDescriptionIcon? description = vsTemplateData.Description.FirstOrDefault();
                if (description is null)
                    return null;
                if (description.Id is not null || description.Package is not null)
                    return null;
                return description.Value;
            }
        }

        public string? Icon {
            get {
                // TODO: VSTemplate icons
                return null;
            }
        }

        public string? ProjectType {
            get {
                string? projectType = vsTemplateData.ProjectType.FirstOrDefault();
                return projectType;
            }
        }

        public string? ProjectSubType {
            get {
                string? projectSubType = vsTemplateData.ProjectSubType.FirstOrDefault();
                return projectSubType;
            }
        }

        public string? TemplateID {
            get {
                string? templateID = vsTemplateData.TemplateId.FirstOrDefault();
                return templateID;
            }
        }

        public string? TemplateGroupID {
            get {
                string? templateGroupID = vsTemplateData.TemplateGroupId.FirstOrDefault();
                return templateGroupID;
            }
        }

        public string? AppliesTo {
            get {
                string? appliesTo = vsTemplateData.AppliesTo.FirstOrDefault();
                return appliesTo;
            }
        }

        public string? SortOrder {
            get {
                return vsTemplateData.SortOrder.FirstOrDefault();
            }
        }

        public bool CreateNewFolder {
            get {
                return vsTemplateData.CreateNewFolder.FirstOrDefault();
            }
        }

        public string? DefaultName {
            get {
                return vsTemplateData.DefaultName.FirstOrDefault();
            }
        }

        public bool ProvideDefaultName {
            get {
                return vsTemplateData.ProvideDefaultName.FirstOrDefault();
            }
        }

        public bool EnableLocationBrowseButton {
            get {
                if (!vsTemplateData.EnableLocationBrowseButtonSpecified)
                    return true;
                return vsTemplateData.EnableLocationBrowseButton.FirstOrDefault();
            }
        }

        public bool EnableEditOfLocationField {
            get {
                if (!vsTemplateData.EnableEditOfLocationFieldSpecified)
                    return true;
                return vsTemplateData.EnableEditOfLocationField.FirstOrDefault();
            }
        }

        public bool Hidden {
            get {
                if (!vsTemplateData.HiddenSpecified)
                    return false;
                return vsTemplateData.Hidden.FirstOrDefault();
            }
        }

        public TemplateLocationField LocationField {
            get {
                return (TemplateLocationField)vsTemplateData.LocationField.FirstOrDefault();
            }
        }

        public bool AppendDefaultFileExtension {
            get {
                if (!vsTemplateData.AppendDefaultFileExtensionSpecified)
                    return true;
                return vsTemplateData.AppendDefaultFileExtension.FirstOrDefault();
            }
        }

        public TemplateFrameworkVersion RequiredFrameworkVersion {
            get {
                return (TemplateFrameworkVersion)vsTemplateData.RequiredFrameworkVersion.FirstOrDefault();
            }
        }

        public string? FrameworkVersion {
            get {
                return vsTemplateData.FrameworkVersion.FirstOrDefault();
            }
        }

        public TemplateFrameworkVersion MaxFrameworkVersion {
            get {
                return (TemplateFrameworkVersion)vsTemplateData.MaxFrameworkVersion.FirstOrDefault();
            }
        }

        public string? TargetPlatformName {
            get {
                return vsTemplateData.TargetPlatformName.FirstOrDefault();
            }
        }

        public string? RequiredPlatformVersion {
            get {
                return vsTemplateData.RequiredPlatformVersion.FirstOrDefault();
            }
        }

        public string? MaxOSVersion {
            get {
                return vsTemplateData.MaxOsVersion.FirstOrDefault();
            }
        }

        public string? CustomDataSignature {
            get {
                return vsTemplateData.CustomDataSignature.FirstOrDefault();
            }
        }

        public string? AppIdFilter {
            get {
                return vsTemplateData.AppIdFilter.FirstOrDefault();
            }
        }

        public string[] Languages {
            get {
                return vsTemplateData.LanguageTag
                    .Where(x => x.Id is null && x.Package is null && x.Value is not null)
                    .Select(x => x.Value)
                    .ToArray();
            }
        }

        public string[] Platforms {
            get {
                return vsTemplateData.PlatformTag
                    .Where(x => x.Id is null && x.Package is null && x.Value is not null)
                    .Select(x => x.Value)
                    .ToArray();
            }
        }

        public string[] ProjectTypes {
            get {
                return vsTemplateData.ProjectTypeTag
                    .Where(x => x.Id is null && x.Package is null && x.Value is not null)
                    .Select(x => x.Value)
                    .ToArray();
            }
        }

        public string[] WizardData {
            get {
                return root.WizardData.Select(x => x.Name).ToArray();
            }
        }

        public TemplateWizardExtension[] WizardExtensions {
            get {
                return root.WizardExtension.Select(static x => TemplateWizardExtension.FromSchema(x)).ToArray();
            }
        }
    }
}
