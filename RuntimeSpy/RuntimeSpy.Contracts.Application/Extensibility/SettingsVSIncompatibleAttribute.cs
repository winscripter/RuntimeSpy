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

namespace RuntimeSpy.Contracts.Application.Extensibility {
    /// <summary>
    /// Specifies that a class represents settings/options via ComponentModel, but it
    /// may not be compatible with Visual Studio. More specifically: sub-categories are delimited
    /// with the backslash symbol:
    /// <code>
    /// [SettingsVSIncompatible]
    /// public class Settings {
    ///   [Option("Environment\\General")]
    ///   [DisplayName("Foo")]
    ///   [Description("Bar")]
    ///   [DefaultValue(42)]
    ///   public int Baz { get; set; } = 42;
    /// }
    /// </code>
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
    public sealed class SettingsVSIncompatibleAttribute : Attribute {
    }
}
