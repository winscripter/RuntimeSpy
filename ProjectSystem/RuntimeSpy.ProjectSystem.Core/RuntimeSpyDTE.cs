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
using RSLicenseUI;
using System;
using System.Linq;

#pragma warning disable CS0618 // The DTE interface has members that Visual Studio made obsolete; they have to be implemented.
namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// <para>
    ///   The DTE of the IDE. For now it covers what the project system needs: which solution there is and
    ///   whether it is open.
    /// </para>
    /// <para>
    ///   The parts of the automation model RuntimeSpy does not have yet are null, and methods that would
    ///   need them throw <see cref="NotSupportedException"/>.
    /// </para>
    /// </summary>
    public sealed class RuntimeSpyDTE : IPsDTE {
        Solution? solution;

        /// <summary>
        /// Raised after a solution was opened or closed.
        /// </summary>
        public event EventHandler? SolutionOpenChanged;

        /// <summary>
        /// Links the solution object. The solution needs the DTE to be created, so this is done afterwards.
        /// </summary>
        /// <param name="solution">The solution object.</param>
        internal void Attach(Solution solution) => this.solution = solution;

        #region IPsDTE

        public bool IsSolutionOpen { get; set; }

        public void NotifySolutionOpen() {
            IsSolutionOpen = true;
            SolutionOpenChanged?.Invoke(this, EventArgs.Empty);
        }

        public void CloseSolution() {
            IsSolutionOpen = false;
            SolutionOpenChanged?.Invoke(this, EventArgs.Empty);
        }

        #endregion

        #region Supported members

        public string Name => "RuntimeSpy";
        public string Edition => string.Empty;
        public string Version => RSVersion.Current.ToString()!;
        public EnvDTE.Solution Solution => solution!;
        public DTE DTE => this;
        public DTE Application => this;
        public Globals Globals => solution?.Globals!;
        public int LocaleID => 1033;
        public string CommandLineArguments => string.Empty;
        public vsDisplay DisplayMode { get; set; } = vsDisplay.vsDisplayMDITabs;
        public vsIDEMode Mode => vsIDEMode.vsIDEModeDesign;
        public bool UserControl { get; set; } = true;
        public bool SuppressUI { get; set; }

        /// <summary>
        /// The loaded projects of the open solution, as an array of <see cref="EnvDTE.Project"/>.
        /// </summary>
        public object ActiveSolutionProjects => solution is null
            ? Array.Empty<object>()
            : solution.ProjectNodes.Select(x => x.ExternalObject).OfType<EnvDTE.Project>().ToArray<object>();

        #endregion

        #region Not available yet

        public string FileName => string.Empty;
        public string FullName => string.Empty;
        public string RegistryRoot => string.Empty;
        public object CommandBars => null!;
        public EnvDTE.Windows Windows => null!;
        public Events Events => null!;
        public AddIns AddIns => null!;
        public Window MainWindow => null!;
        public Window ActiveWindow => null!;
        public Commands Commands => null!;
        public SelectedItems SelectedItems => null!;
        public WindowConfigurations WindowConfigurations => null!;
        public Documents Documents => null!;
        public Document ActiveDocument => null!;
        public StatusBar StatusBar => null!;
        public ObjectExtenders ObjectExtenders => null!;
        public Find Find => null!;
        public ItemOperations ItemOperations => null!;
        public UndoContext UndoContext => null!;
        public Macros Macros => null!;
        public DTE MacrosIDE => null!;
        public ContextAttributes ContextAttributes => null!;
        public SourceControl SourceControl => null!;
        public EnvDTE.Debugger Debugger => null!;
        public ToolWindows ToolWindows => null!;
        public bool get_IsOpenFile(string ViewKind, string FileName) => false;

        /// <exception cref="NotSupportedException">Always.</exception>
        public EnvDTE.Properties get_Properties(string Category, string Page) => throw NotAvailable();

        /// <exception cref="NotSupportedException">Always.</exception>
        public object GetObject(string Name) => throw NotAvailable();

        /// <exception cref="NotSupportedException">Always.</exception>
        public Window OpenFile(string ViewKind, string FileName) => throw NotAvailable();

        /// <exception cref="NotSupportedException">Always.</exception>
        public void ExecuteCommand(string CommandName, string CommandArgs = "") => throw NotAvailable();

        /// <exception cref="NotSupportedException">Always.</exception>
        public wizardResult LaunchWizard(string VSZFile, ref object[] ContextParams) => throw NotAvailable();

        /// <exception cref="NotSupportedException">Always.</exception>
        public string SatelliteDllPath(string Path, string Name) => throw NotAvailable();

        /// <exception cref="NotSupportedException">Always.</exception>
        public uint GetThemeColor(vsThemeColors Element) => throw NotAvailable();

        /// <exception cref="NotSupportedException">Always.</exception>
        public void Quit() => throw NotAvailable();

        static NotSupportedException NotAvailable() => new("RuntimeSpy does not support this part of the automation model yet");

        #endregion
    }
}
