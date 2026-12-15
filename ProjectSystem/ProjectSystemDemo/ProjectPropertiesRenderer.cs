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

using Spectre.Console;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using VSLangProj;

namespace ProjectSystemDemo {
    static class ProjectPropertiesRenderer {
        sealed class Property {
            public Property(DisplayAttribute description, PropertyInfo propertyInfo) {
                Display = description;
                PropertyInfo = propertyInfo;
            }

            public DisplayAttribute Display { get; }
            public PropertyInfo PropertyInfo { get; }
        }

        public static void Render(ProjectProperties projectProperties) {
            Table table = new();
            table.AddColumn("Key")
                .AddColumn("Name")
                .AddColumn("Type");
            table.AddRow([string.Empty, string.Empty, string.Empty]);

            // First, let's discover all properties that have a [DisplayAttribute] (from System.ComponentModel).
            List<Property> props = [];
            Type type = projectProperties.GetType();
            foreach (PropertyInfo property in type.GetProperties().Where(x => x.CustomAttributes.Any(y => y.AttributeType == typeof(CategoryAttribute)))) {
                DisplayAttribute? display = property.GetCustomAttribute<DisplayAttribute>();
                if (display is not null) {
                    props.Add(new Property(display, property));
                }
            }

            // Now let's render them. The key is basically an index map.
            for (int i = 0; i < props.Count; i++) {
                Property prop = props[i];
                table.AddRow([  i.ToString(),
                                prop.Display.GetName()!,
                                prop.PropertyInfo.PropertyType.ToString()
                             ]);
            }

            while (true) {
                AnsiConsole.Write(table);
                Console.Write("Enter the key to view more about such setting.  To exit, type something that's not a number and press Enter:  ");
                string? s = Console.ReadLine();
                if (s is null)
                    break;
                if (!int.TryParse(s, out int parsedKey))
                    break;
                if (parsedKey < 0 || parsedKey >= props.Count)
                    break;
                Property prop = props[parsedKey];
                DisplayProp(prop);
                Console.Clear();
            }
        }

        static void DisplayProp(Property prop) {
            Console.Clear();
            Panel panel = new(
                $"""
                Name: {prop.Display.GetName()}
                Description


                {prop.Display.GetDescription()}
                """) {
                Border = BoxBorder.Rounded
            };
            AnsiConsole.Write(panel);
            Console.WriteLine("Press enter to get back.");
            Console.ReadLine();
        }
    }
}
