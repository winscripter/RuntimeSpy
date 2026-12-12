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

using System.Collections.Generic;
using Snippets = RuntimeSpy.ProjectSystem.Core.Schemas.Snippet;

namespace RuntimeSpy.ProjectSystem.Core {
    public class CodeSnippet {
        readonly Snippets.CodeSnippet inner;

        internal CodeSnippet(Snippets.CodeSnippet inner) => this.inner = inner;

        public string? Author {
            get {
                if (inner.Header.AuthorSpecified)
                    return inner.Header.Author[0];
                return null;
            }
        }

        public string? Description {
            get {
                if (inner.Header.DescriptionSpecified)
                    return inner.Header.Description[0];
                return null;
            }
        }

        public string? HelpUrl {
            get {
                if (inner.Header.HelpUrlSpecified)
                    return inner.Header.HelpUrl[0];
                return null;
            }
        }

        public IEnumerable<string>? Keywords {
            get {
                if (inner.Header.KeywordsSpecified)
                    return inner.Header.Keywords[0].Keyword;
                return null;
            }
        }

        public string? Shortcut {
            get {
                if (inner.Header.ShortcutSpecified)
                    return inner.Header.Shortcut[0];
                return null;
            }
        }

        public IEnumerable<string>? SnippetTypes {
            get {
                if (inner.Header.SnippetTypesSpecified)
                    return inner.Header.SnippetTypes[0].SnippetType;
                return null;
            }
        }

        public string? Title {
            get {
                if (inner.Header.TitleSpecified)
                    return inner.Header.Title[0];
                return null;
            }
        }
    }
}
