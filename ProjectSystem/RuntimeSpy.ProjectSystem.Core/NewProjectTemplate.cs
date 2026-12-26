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

using RuntimeSpy.ImageCatalog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// An entry of the "Create a new project" list.
    /// </summary>
    public abstract class NewProjectTemplate {
        public abstract string Name { get; }
        public abstract string Description { get; }

        /// <summary>
        /// The icon, as a data URI.
        /// </summary>
        public abstract string Icon { get; }

        /// <summary>
        /// The name suggested to the user, without a number (for example, ConsoleApp).
        /// </summary>
        public abstract string DefaultName { get; }

        /// <summary>
        /// The words shown under the description. They can be searched for.
        /// </summary>
        public virtual IReadOnlyList<string> Tags => Array.Empty<string>();

        /// <summary>
        /// Creates what the template stands for. The open solution, if any, is saved or closed before this is called.
        /// </summary>
        /// <param name="workspace">The workspace to create it in.</param>
        /// <param name="location">The folder the user chose. It may not exist yet.</param>
        /// <param name="name">The name the user chose.</param>
        /// <returns>A task that completes when it is created and open.</returns>
        public abstract Task CreateAsync(SolutionWorkspace workspace, UPath location, string name);
    }

    /// <summary>
    /// An empty solution.
    /// </summary>
    public sealed class BlankSolutionTemplate : NewProjectTemplate {
        public override string Name => "Blank Solution";
        public override string Description => "Create an empty solution containing no projects";
        public override string Icon { get; } = KnownImages.Application.GetWebDataUri();
        public override string DefaultName => "Solution";
        public override IReadOnlyList<string> Tags { get; } = new[] { "Other" };

        public override Task CreateAsync(SolutionWorkspace workspace, UPath location, string name) {
            workspace.CreateBlankSolution(location, name);
            return Task.CompletedTask;
        }
    }

    /// <summary>
    /// The entries of the "Create a new project" list. Extensions can add their own.
    /// </summary>
    public sealed class NewProjectTemplateCatalog {
        readonly List<NewProjectTemplate> templates = new() { new BlankSolutionTemplate() };

        public IReadOnlyList<NewProjectTemplate> Templates => templates;

        public void Register(NewProjectTemplate template) => templates.Add(template);

        /// <summary>
        /// Finds the templates that contain every word of a query in their name, description or tags.
        /// </summary>
        /// <param name="query">The words. An empty query finds everything.</param>
        /// <returns>The matching templates.</returns>
        public IEnumerable<NewProjectTemplate> Search(string? query) {
            string[] words = (query ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return templates.Where(template => words.All(word =>
                Contains(template.Name, word) || Contains(template.Description, word) || template.Tags.Any(tag => Contains(tag, word))));

            static bool Contains(string text, string word) => text.Contains(word, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Suggests a name that is not taken in a folder: Solution1, Solution2...
        /// </summary>
        /// <param name="template">The template.</param>
        /// <param name="fileSystem">The file system.</param>
        /// <param name="location">The folder. It does not have to exist.</param>
        /// <returns>The name.</returns>
        public static string SuggestName(NewProjectTemplate template, IFileSystem fileSystem, UPath location) {
            int number = 1;
            while (StoragePaths.FindChild(fileSystem, location, template.DefaultName + number) is not null) {
                number++;
            }
            return template.DefaultName + number;
        }
    }
}
