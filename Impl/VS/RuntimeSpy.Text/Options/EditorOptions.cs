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
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RuntimeSpy.Text.Options {
    /// <summary>
    /// The option values of one scope. A value not set in a scope is inherited from its parent, and in
    /// the end from the option's default.
    /// </summary>
    /// <remarks>
    /// Setting an option that does not apply to the scope (see <see cref="EditorOptionDefinition.IsApplicableToScope"/>)
    /// sets it globally. <see cref="OptionChanged"/> is raised in every scope whose value of the option changed,
    /// including the scopes below that inherit it.
    /// </remarks>
    sealed class EditorOptions : IEditorOptions {
        readonly EditorOptionsFactoryService factory;
        readonly IPropertyOwner? scope;
        readonly Dictionary<string, object?> values = new(StringComparer.Ordinal);
        readonly List<WeakReference<EditorOptions>> children = new();
        EditorOptions? parent;

        public EditorOptions(EditorOptionsFactoryService factory, IPropertyOwner? scope, EditorOptions? parent) {
            this.factory = factory;
            this.scope = scope;
            this.parent = parent;
            parent?.AddChild(this);
        }

        public event EventHandler<EditorOptionChangedEventArgs>? OptionChanged;

        public IEditorOptions GlobalOptions => factory.GlobalOptions;

        public IEditorOptions? Parent {
            get => parent;
            set {
                if (parent == null) {
                    throw new InvalidOperationException("The global options have no parent.");
                }
                if (value is not EditorOptions next) {
                    throw new ArgumentException("The parent must be options of the same factory.", nameof(value));
                }
                if (ReferenceEquals(next, parent)) {
                    return;
                }
                for (EditorOptions? o = next; o != null; o = o.parent) {
                    if (ReferenceEquals(o, this)) {
                        throw new ArgumentException("The options would be their own ancestor.", nameof(value));
                    }
                }
                Dictionary<string, object?> before = factory.Definitions.ToDictionary(d => d.Name, d => GetEffective(d.Name, d));
                parent.RemoveChild(this);
                parent = next;
                next.AddChild(this);
                foreach (EditorOptionDefinition definition in factory.Definitions) {
                    if (!Equals(before[definition.Name], GetEffective(definition.Name, definition))) {
                        RaiseChanged(definition.Name);
                    }
                }
            }
        }

        public IEnumerable<EditorOptionDefinition> SupportedOptions => factory.Definitions.Where(d => scope == null || d.IsApplicableToScope(scope)).ToList();

        public object? GetOptionValue(string optionId) {
            Requires.NotNull(optionId, nameof(optionId));
            return GetEffective(optionId, Definition(optionId));
        }

        public T GetOptionValue<T>(string optionId) => (T)GetOptionValue(optionId)!;

        public T GetOptionValue<T>(EditorOptionKey<T> key) => GetOptionValue<T>(key.Name);

        public void SetOptionValue(string optionId, object? value) {
            Requires.NotNull(optionId, nameof(optionId));
            EditorOptionDefinition definition = Definition(optionId);
            if (scope != null && !definition.IsApplicableToScope(scope)) {
                GlobalOptions.SetOptionValue(optionId, value);
                return;
            }
            object? checkedValue = value;
            if ((checkedValue != null && !definition.ValueType.IsInstanceOfType(checkedValue)) || !definition.IsValid(ref checkedValue)) {
                throw new ArgumentException("The value is not valid for the option '" + optionId + "'.", nameof(value));
            }
            object? before = GetEffective(optionId, definition);
            values[optionId] = checkedValue;
            if (!Equals(before, checkedValue)) {
                RaiseChanged(optionId);
            }
        }

        public void SetOptionValue<T>(EditorOptionKey<T> key, T value) => SetOptionValue(key.Name, value);

        public bool IsOptionDefined(string optionId, bool localScopeOnly) {
            Requires.NotNull(optionId, nameof(optionId));
            if (localScopeOnly && parent != null) {
                return values.ContainsKey(optionId);
            }
            return factory.GetDefinition(optionId) != null;
        }

        public bool IsOptionDefined<T>(EditorOptionKey<T> key, bool localScopeOnly) => IsOptionDefined(key.Name, localScopeOnly);

        public bool ClearOptionValue(string optionId) {
            Requires.NotNull(optionId, nameof(optionId));
            if (parent == null || !values.ContainsKey(optionId)) {
                return false;
            }
            EditorOptionDefinition definition = Definition(optionId);
            object? before = GetEffective(optionId, definition);
            values.Remove(optionId);
            if (!Equals(before, GetEffective(optionId, definition))) {
                RaiseChanged(optionId);
            }
            return true;
        }

        public bool ClearOptionValue<T>(EditorOptionKey<T> key) => ClearOptionValue(key.Name);

        public override string ToString() => scope == null ? (parent == null ? "Global options" : "Options") : "Options of " + scope;

        EditorOptionDefinition Definition(string optionId) {
            return factory.GetDefinition(optionId) ?? throw new ArgumentException("There is no option '" + optionId + "'.", nameof(optionId));
        }

        object? GetEffective(string optionId, EditorOptionDefinition definition) {
            for (EditorOptions? o = this; o != null; o = o.parent) {
                if (o.values.TryGetValue(optionId, out object? value)) {
                    return value;
                }
            }
            return definition.DefaultValue;
        }

        void RaiseChanged(string optionId) {
            EventHandler<EditorOptionChangedEventArgs>? handler = OptionChanged;
            handler?.Invoke(this, new EditorOptionChangedEventArgs(optionId));
            foreach (EditorOptions child in LiveChildren()) {
                if (!child.values.ContainsKey(optionId)) {
                    child.RaiseChanged(optionId);
                }
            }
        }

        void AddChild(EditorOptions child) {
            lock (children) {
                children.RemoveAll(w => !w.TryGetTarget(out _));
                children.Add(new WeakReference<EditorOptions>(child));
            }
        }

        void RemoveChild(EditorOptions child) {
            lock (children) {
                children.RemoveAll(w => !w.TryGetTarget(out EditorOptions? c) || ReferenceEquals(c, child));
            }
        }

        List<EditorOptions> LiveChildren() {
            List<EditorOptions> live = new();
            lock (children) {
                foreach (WeakReference<EditorOptions> reference in children) {
                    if (reference.TryGetTarget(out EditorOptions? child)) {
                        live.Add(child);
                    }
                }
            }
            return live;
        }
    }
}
