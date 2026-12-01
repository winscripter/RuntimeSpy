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

namespace RuntimeSpy.Settings {
    public sealed record SettingsItem(string Name, ISettingsValue Value);

    /// <summary>
    /// Do not implement this interface. Use classes such as <see cref="SettingsService"/>.
    /// </summary>
    public interface ISettingsValue {
        /// <summary>
        /// Updates the value of the setting.
        /// </summary>
        /// <param name="value">New setting value.</param>
        /// <returns>True if the types are compatible; otherwise false.</returns>
        bool TryUpdate(object? value);

        /// <summary>
        /// Returns the boxed value of the setting.
        /// </summary>
        /// <returns>The boxed value.</returns>
        object? GetBoxedValue();
    }

    sealed class SettingsIntegerValue : ISettingsValue {
        public int Value { get; set; }

        public SettingsIntegerValue(int value) {
            Value = value;
        }

        public bool TryUpdate(object? value) {
            if (value is int actualValue) {
                Value = actualValue;
                return true;
            }
            return false;
        }

        public object? GetBoxedValue() {
            return Value;
        }
    }

    sealed class SettingsDoubleValue : ISettingsValue {
        public double Value { get; set; }

        public SettingsDoubleValue(double value) {
            Value = value;
        }

        public bool TryUpdate(object? value) {
            if (value is double actualValue) {
                Value = actualValue;
                return true;
            }
            return false;
        }

        public object? GetBoxedValue() {
            return Value;
        }
    }

    sealed class SettingsLongValue : ISettingsValue {
        public long Value { get; set; }

        public SettingsLongValue(long value) {
            Value = value;
        }

        public bool TryUpdate(object? value) {
            if (value is long actualValue) {
                Value = actualValue;
                return true;
            }
            return false;
        }

        public object? GetBoxedValue() {
            return Value;
        }
    }

    sealed class SettingsULongValue : ISettingsValue {
        public ulong Value { get; set; }

        public SettingsULongValue(ulong value) {
            Value = value;
        }

        public bool TryUpdate(object? value) {
            if (value is ulong actualValue) {
                Value = actualValue;
                return true;
            }
            return false;
        }

        public object? GetBoxedValue() {
            return Value;
        }
    }

    sealed class SettingsStringValue : ISettingsValue {
        public string Value { get; set; }

        public SettingsStringValue(string value) {
            Value = value;
        }

        public bool TryUpdate(object? value) {
            if (value is string actualValue) {
                Value = actualValue;
                return true;
            }
            return false;
        }

        public object? GetBoxedValue() {
            return Value;
        }
    }

    sealed class SettingsTreeValue : ISettingsValue {
        public IList<SettingsItem> Children { get; set; }

        public SettingsTreeValue(IList<SettingsItem> children) {
            Children = children;
        }

        public bool TryUpdate(object? value) {
            if (value is IList<SettingsItem> actualValue) {
                Children = actualValue;
                return true;
            } else if (value is IEnumerable<SettingsItem> enumerable) {
                Children = new List<SettingsItem>(enumerable);
                return true;
            }
            return false;
        }

        public object? GetBoxedValue() {
            return Children;
        }
    }
}
