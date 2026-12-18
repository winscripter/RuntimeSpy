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
using RuntimeSpy.ProjectSystem.Core.Utils;
using Spectre.Console;

namespace ProjectSystemDemo.Dialogs {
    static class ConfigurationManager {
        public static void Render(Solution solution) {
            while (true) {
                // This grid is purely decorative. It just gives the panel
                // a window-like look. :)
                Grid windowLikeButtons = GetWindowLikeGrid("Configuration Manager");

                // Now the table, which has all configurations
                // We can also check whether a configuration is active. If it
                // is, we just make such configuration blue.
                Table table = new();
                table.AddColumn("Key");
                table.AddColumn("Configuration");
                table.AddColumn("Platform");

                // Configurations are stored in SolutionBuild
                SolutionBuild build = solution.SolutionBuild;
                SolutionConfigurations configurations = build.SolutionConfigurations;

                int keyCounter = 0;

                // We can use DTEEnumHelpers to iterate with a concrete enumerator type
                foreach (SolutionConfiguration configuration in DTEEnumHelpers.Enumerate(configurations)) {
                    // Some configurations can use SolutionConfiguration2.  It was first introduced
                    // in Visual Studio 2005, and provides a PlatformName property.
                    if (configuration is SolutionConfiguration2 sc2) {
                        table.AddRow(keyCounter++.ToString(), sc2.Name, sc2.PlatformName);
                    } else {
                        // Otherwise, we're using an older interface.  Generally, Visual Studio
                        // supports it too, but getting the platform (e.g. Any CPU) is not supported
                        // by the other API.
                        table.AddRow(keyCounter++.ToString(), configuration.Name, "?");
                    }
                }

                int totalSlnConfigurations = keyCounter;

                Rows rows = new(
                    windowLikeButtons,
                    table
                    );
                AnsiConsole.Write(rows);

                Console.WriteLine("Enter key to view project configurations, or type something that's not a number to exit: ");
                string? s = Console.ReadLine();
                if (s is null)
                    break;
                if (!int.TryParse(s, out int keyNum))
                    break;
                if (keyNum < 0 || keyNum >= totalSlnConfigurations)
                    break;
                SolutionConfiguration theConfiguration = DTEEnumHelpers.Enumerate(configurations).ElementAt(keyNum);
                DisplayProjectConfigs(theConfiguration);
            }
        }

        static void DisplayProjectConfigs(SolutionConfiguration cfg) {
            Grid window = GetWindowLikeGrid("Configuration Manager: Solution Contexts");
            Table table = new();
            table.AddColumns("Configuration", "Platform", "Project", "Build", "Deploy");

            // Project-based solution configurations are called "Solution Contexts", and they're
            // exposed as a SolutionContexts property.  Each solution configuration has its own
            // set of solution contexts.
            SolutionContexts contexts = cfg.SolutionContexts;
            foreach (SolutionContext context in DTEEnumHelpers.Enumerate(contexts)) {
                table.AddRow(
                    context.ConfigurationName,
                    context.PlatformName,
                    context.ProjectName,
                    context.ShouldBuild.ToString(),
                    context.ShouldDeploy.ToString());
            }

            Rows rows = new(
                    window,
                    table
                    );
            AnsiConsole.Write(rows);

            Console.WriteLine("Press enter to get back.");
            Console.ReadLine();
        }

        static Grid GetWindowLikeGrid(string title) {
            Grid windowLikeButtons = new();
            windowLikeButtons.AddColumn(new GridColumn().NoWrap());
            windowLikeButtons.AddColumn(new GridColumn().NoWrap());
            windowLikeButtons.AddRow(
                new Text(title),
                new Align(new Text("_  □  ×"), HorizontalAlignment.Right)
            );
            return windowLikeButtons;
        }
    }
}
