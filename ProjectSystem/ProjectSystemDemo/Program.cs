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

using ProjectSystemDemo;
using RuntimeSpy.ProjectSystem.Core;
using Spectre.Console;

const string Properties = "Project properties";
const string OpenSolution = "Open a solution";
const string Exit = "Exit";

// "dotnet run -- solution" runs the solution example straight away, without the menu.
if (args.Length > 0 && string.Equals(args[0], "solution", StringComparison.OrdinalIgnoreCase)) {
    await SolutionDemo.RunAsync();
    return;
}

while (true) {
    string choice = AnsiConsole.Prompt(new SelectionPrompt<string>()
        .Title("[yellow]RuntimeSpy project system demo[/]")
        .AddChoices(OpenSolution, Properties, Exit));
    Console.Clear();
    switch (choice) {
        case Properties:
            ProjectPropertiesRenderer.Render(new ProjectProperties());
            break;
        case OpenSolution:
            await SolutionDemo.RunAsync();
            break;
        default:
            return;
    }
    Console.Clear();
}
