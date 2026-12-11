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

using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;

namespace RuntimeSpy.ProjectSystem.Core {
    sealed class AllClass : IEquatable<AllClass> {
        public bool Equals(AllClass? other) => other is not null;

        public override bool Equals(object? obj) {
            return Equals(obj as AllClass);
        }

        public override int GetHashCode() {
            return 0;   // I mean, what's there to get the hash code of?
        }
    }

    sealed class EventsClass : IEquatable<EventsClass> {
        public bool Equals(EventsClass? other) => other is not null;

        public override bool Equals(object? obj) {
            return Equals(obj as EventsClass);
        }

        public override int GetHashCode() {
            return 0;   // I mean, what's there to get the hash code of?
        }
    }

    public abstract class Property {
        public Property(string name) {
            Name = name;
        }

        public string Name { get; }
    }

    public sealed class PropertyString : Property {
        public PropertyString(string name) : base(name) {
        }

        public string? PropertyValue { get; set; }
    }

    public sealed class PropertyInt32 : Property {
        public PropertyInt32(string name) : base(name) {
        }

        public int PropertyValue { get; set; }
    }

    public sealed class PropertyOneOf : Property {
        public PropertyOneOf(string name) : base(name) {
        }

        public string[]? PossibleValues { get; set; }
        public string? PropertyValue { get; set; }
    }

    public sealed class PropertyEnum : Property {
        public PropertyEnum(string name, Type type) : base(name) {
            EnumType = type;
        }

        public Type EnumType { get; set; }
        public object? PropertyValue { get; set; }
    }

    public sealed class PropertyBool : Property {
        public PropertyBool(string name) : base(name) {
        }

        public bool PropertyValue { get; set; }
    }

    public sealed class PropertyDotDotDot : Property {
        public PropertyDotDotDot(string name) : base(name) {
        }

        public Action OnClick { get; set; } = () => { };
        public string? PropertyValue { get; set; }
    }

    public class ClassifiedProperty {
        public ClassifiedProperty(Property property, int group, object? classification) {
            Property = property;
            Group = group;
            Classification = classification;
        }

        public Property Property { get; set; }
        public int Group { get; set; }
        public object? Classification { get; set; }
    }

    public static class PropertyClassifications {
        public static readonly object All = new AllClass();
        public static readonly object Events = new EventsClass();
    }

    public class PropertiesGroup {
        public List<ClassifiedProperty> AllProperties { get; set; } = new();
        public string? Name { get; set; }
    }

    public interface IPropertiesService {
        void ShowProperties(Properties pProperties);
    }

    public class Properties {
        public PropertiesGroup? CurrentGroup { get; set; }

        [Import]
        public IPropertiesService PropertiesService { get; set; } = null!;

        public void Show() {
            if (PropertiesService is null)
                throw new InvalidOperationException("The properties service is unavailable.");
            PropertiesService.ShowProperties(this);
        }
    }
}
