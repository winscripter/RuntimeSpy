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
using System.Globalization;

namespace RuntimeSpy.Automation {
    public abstract class DTEBase : DTE {
        public DTE DTE => this;

        public virtual int LocaleID {
            get {
                return CultureInfo.CurrentUICulture.LCID;
            }
        }

        /// <summary>
        /// Applies only to the registry in the virtual machine.
        /// </summary>
        public string RegistryRoot => "HKEY_LOCAL_MACHINE\\Software\\RuntimeSpy";

        public abstract void Quit();

        public object GetObject(string Name) => throw new System.NotImplementedException();
        public Window OpenFile(string ViewKind, string FileName) => throw new System.NotImplementedException();
        public void ExecuteCommand(string CommandName, string CommandArgs = "") => throw new System.NotImplementedException();
        public wizardResult LaunchWizard(string VSZFile, ref object[] ContextParams) => throw new System.NotImplementedException();
        public string SatelliteDllPath(string Path, string Name) => throw new System.NotImplementedException();
        public Properties get_Properties(string Category, string Page) => throw new System.NotImplementedException();
        public bool get_IsOpenFile(string ViewKind, string FileName) => throw new System.NotImplementedException();

        public string Name => throw new System.NotImplementedException();

        public string FileName => throw new System.NotImplementedException();

        public string Version => throw new System.NotImplementedException();

        public object CommandBars => throw new System.NotImplementedException();

        public EnvDTE.Windows Windows => throw new System.NotImplementedException();

        public Events Events => throw new System.NotImplementedException();

        public Window MainWindow => throw new System.NotImplementedException();

        public Window ActiveWindow => throw new System.NotImplementedException();

        public Solution Solution => throw new System.NotImplementedException();

        public Commands Commands => throw new System.NotImplementedException();

        public SelectedItems SelectedItems => throw new System.NotImplementedException();

        public string CommandLineArguments => throw new System.NotImplementedException();

        public WindowConfigurations WindowConfigurations => throw new System.NotImplementedException();

        public Documents Documents => throw new System.NotImplementedException();

        public Document ActiveDocument => throw new System.NotImplementedException();

        public Globals Globals => throw new System.NotImplementedException();

        public StatusBar StatusBar => throw new System.NotImplementedException();

        public string FullName => throw new System.NotImplementedException();

        public bool UserControl { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }

        public ObjectExtenders ObjectExtenders => throw new System.NotImplementedException();

        public Find Find => throw new System.NotImplementedException();

        public vsIDEMode Mode => throw new System.NotImplementedException();

        public ItemOperations ItemOperations => throw new System.NotImplementedException();

        public UndoContext UndoContext => throw new System.NotImplementedException();

        public object ActiveSolutionProjects => throw new System.NotImplementedException();

        public DTE Application => throw new System.NotImplementedException();

        public ContextAttributes ContextAttributes => throw new System.NotImplementedException();

        public SourceControl SourceControl => throw new System.NotImplementedException();

        public bool SuppressUI { get => throw new System.NotImplementedException(); set => throw new System.NotImplementedException(); }

        public Debugger Debugger => throw new System.NotImplementedException();

        public string Edition => throw new System.NotImplementedException();

        #region Deprecated & Unsupported Members

        [Obsolete("Macros in Visual Studio are no longer supported, and VS doesn't implement them anymore.")]
        public DTE MacrosIDE => throw new Exception("Macros in Visual Studio are obsolete");

        [Obsolete("Macros in Visual Studio are no longer supported, and VS doesn't implement them anymore.")]
        public Macros Macros => throw new Exception("Macros in Visual Studio are obsolete");

        [Obsolete("Display Mode in VS is no longer supported")]
        public vsDisplay DisplayMode {
            get {
                throw new Exception("DisplayMode in Visual Studio is obsolete");
            }
            set {
                throw new Exception("DisplayMode in Visual Studio is obsolete");
            }
        }

        [Obsolete("These were the primary kinds of extensions in Visual Studio. They were deprecated in VS2013 and removed in VS2015.")]
        public AddIns AddIns => throw new Exception("AddIns in Visual Studio are obsolete");

        #endregion
    }
}
