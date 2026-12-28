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

using ICSharpCode.ILSpyX.Settings;
using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Xml;
using System.Xml.Linq;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    public enum OrderedMember {
        Ignored,
        ConstField,
        StaticReadonlyField,
        StaticField,
        StaticProperty,
        StaticMethod,
        Method,
        AnyMethod,
        Class,
        Struct,
        Interface,
        Enum
    }

    /// <summary>
    /// Specifies how to order members in a type. Members that no entry covers, such as constructors and instance
    /// fields, go where <see cref="OrderedMember.Ignored"/> is, or before the first kind of method if it is not there.
    /// </summary>
    public sealed class TypeOrdering {
        public static readonly OrderedMember[] Default = [
            OrderedMember.ConstField,
            OrderedMember.StaticReadonlyField,
            OrderedMember.StaticField,
            OrderedMember.StaticProperty,
            OrderedMember.StaticMethod,
            OrderedMember.Method,
            OrderedMember.Class,
            OrderedMember.Struct,
            OrderedMember.Interface,
            OrderedMember.Enum
            ];

        OrderedMember[] orderings = (OrderedMember[])Default.Clone();

        public OrderedMember[] Orderings {
            get => orderings;
        }

        public void Update(string str) {
            string[] split = str.Split('>', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (split.Length > 100) {
                throw new InvalidOperationException("Too many ordered members");
            }

            List<OrderedMember> members = [];
            foreach (string ordering in split) {
                if (Enum.TryParse(ordering, out OrderedMember member) && !members.Contains(member)) {
                    members.Add(member);
                }
            }

            orderings = [.. members];
        }

        public override string ToString() => string.Join(" > ", Orderings);
    }

    public sealed class DecompilerSettings2 : DecompilerSettings {
        static readonly PropertyInfo[] properties = [.. typeof(DecompilerSettings2).GetProperties().Where(p => p.PropertyType == typeof(bool) && p.GetCustomAttribute<BrowsableAttribute>()?.Browsable != false)];

        const string NAME = "DecompilerOptions";
        const int MIN_VERSION = 1;

        public static readonly XmlWriterSettings WriterSettings = new() {
            Indent = true,
            IndentChars = "    ",
            OmitXmlDeclaration = false
        };

        public TypeOrdering Ordering { get; set; } = new();

        public XElement SaveToXml2() {
            var section = new XElement(NAME);
            section.SetAttributeValue("MinimumVersion", MIN_VERSION);
            section.Add(new XElement("MemberOrderingInType", Ordering.ToString()));

            foreach (var p in properties) {
                XElement xe = new("Option", p.GetValue(this));
                xe.SetAttributeValue("Name", p.Name);
                section.Add(xe);
            }

            return section;
        }

        public void LoadFromXml2(XElement section) {
            var memberOrderingInType = section.Element("MemberOrderingInType");
            if (memberOrderingInType is not null) {
                Ordering.Update(memberOrderingInType.Value);
            }

            var options = section.Elements("Option");

            foreach (var p in properties) {
                var value = options.FirstOrDefault(x => x.Attribute("Name")?.Value == p.Name)?.Value;
                if (value is not null && bool.TryParse(value, out bool b))
                    p.SetValue(this, b);
                else
                    Debug.WriteLine("Setting " + p.Name + " could not be loaded.");
            }
        }
    }
}
