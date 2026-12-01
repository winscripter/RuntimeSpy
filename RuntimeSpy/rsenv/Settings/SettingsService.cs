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
using System.Linq;

namespace RuntimeSpy.Settings {
    /// <summary>
    /// Specifies how to write a setting.
    /// </summary>
    [Flags]
    public enum WriteSettingsOptions {
        /// <summary>
        /// If the setting with such name already exists, just change its existing value.
        /// </summary>
        Update = 1,

        /// <summary>
        /// If the setting with such name doesn't exist, create a new one.
        /// </summary>
        CreateNew = 2
    }

    /// <summary>
    /// Reads and writes settings.
    /// </summary>
    public class SettingsService {
        delegate ISettingsValue CoreSettingsValueCreator();

        readonly List<SettingsItem> topLevel = new();

        /// <summary>
        /// For fast duplication check
        /// </summary>
        readonly HashSet<string> names = new();

        /// <summary>
        /// Returns top-level settings items written so far.
        /// </summary>
        /// <returns>The root settings.</returns>
        public IReadOnlyList<SettingsItem> GetTopLevelSettings() => topLevel;

        /// <summary>
        /// Checks if the setting with such name already exists.
        /// </summary>
        /// <param name="name">The name of the setting.</param>
        /// <returns>Whether such a setting exists.</returns>
        public bool IsPresent(string name) => names.Contains(name);

        /// <summary>
        /// Writes a 32-bit signed integer value setting. Writes &amp; returns true
        /// if the setting with such name does not exist. If it already exists,
        /// nothing gets changed and false is returned. This is useful to setup
        /// default settings for the environment.
        /// </summary>
        /// <param name="name">Name of the setting</param>
        /// <param name="value">Value of the setting</param>
        /// <returns>True if the setting didn't exist; false if the setting did exist.</returns>
        public bool TryWriteInt32IfMissing(string name, int value) {
            if (IsPresent(name)) {
                return false;
            }
            topLevel.Add(new SettingsItem(name, new SettingsIntegerValue(value)));
            names.Add(name);
            return true;
        }

        /// <inheritdoc cref="TryWriteInt32IfMissing(string, int)"/>
        public bool TryWriteInt32IfMissing(Guid name, int value) {
            return TryWriteInt32IfMissing(name.ToString(), value);
        }

        /// <summary>
        /// Writes a 64-bit signed integer value setting. Writes &amp; returns true
        /// if the setting with such name does not exist. If it already exists,
        /// nothing gets changed and false is returned. This is useful to setup
        /// default settings for the environment.
        /// </summary>
        /// <param name="name">Name of the setting</param>
        /// <param name="value">Value of the setting</param>
        /// <returns>True if the setting didn't exist; false if the setting did exist.</returns>
        public bool TryWriteInt64IfMissing(string name, long value) {
            if (IsPresent(name)) {
                return false;
            }
            topLevel.Add(new SettingsItem(name, new SettingsLongValue(value)));
            names.Add(name);
            return true;
        }

        /// <inheritdoc cref="TryWriteInt64IfMissing(string, long)"/>
        public bool TryWriteInt64IfMissing(Guid name, long value) {
            return TryWriteInt64IfMissing(name.ToString(), value);
        }

        /// <summary>
        /// Writes a 64-bit unsigned integer value setting. Writes &amp; returns true
        /// if the setting with such name does not exist. If it already exists,
        /// nothing gets changed and false is returned. This is useful to setup
        /// default settings for the environment.
        /// </summary>
        /// <param name="name">Name of the setting</param>
        /// <param name="value">Value of the setting</param>
        /// <returns>True if the setting didn't exist; false if the setting did exist.</returns>
        public bool TryWriteUInt64IfMissing(string name, ulong value) {
            if (IsPresent(name)) {
                return false;
            }
            topLevel.Add(new SettingsItem(name, new SettingsULongValue(value)));
            names.Add(name);
            return true;
        }

        /// <inheritdoc cref="TryWriteUInt64IfMissing(string, ulong)"/>
        public bool TryWriteUInt64IfMissing(Guid name, ulong value) {
            return TryWriteUInt64IfMissing(name.ToString(), value);
        }

        /// <summary>
        /// Writes a string value setting. Writes &amp; returns true
        /// if the setting with such name does not exist. If it already exists,
        /// nothing gets changed and false is returned. This is useful to setup
        /// default settings for the environment.
        /// </summary>
        /// <param name="name">Name of the setting</param>
        /// <param name="value">Value of the setting</param>
        /// <returns>True if the setting didn't exist; false if the setting did exist.</returns>
        public bool TryWriteStringIfMissing(string name, string value) {
            if (IsPresent(name)) {
                return false;
            }
            topLevel.Add(new SettingsItem(name, new SettingsStringValue(value)));
            names.Add(name);
            return true;
        }

        /// <inheritdoc cref="TryWriteStringIfMissing(string, string)"/>
        public bool TryWriteStringIfMissing(Guid name, string value) {
            return TryWriteStringIfMissing(name.ToString(), value);
        }

        /// <summary>
        /// Writes a tree value setting. Writes &amp; returns true
        /// if the setting with such name does not exist. If it already exists,
        /// nothing gets changed and false is returned. This is useful to setup
        /// default settings for the environment.
        /// </summary>
        /// <param name="name">Name of the setting</param>
        /// <param name="value">Value of the setting</param>
        /// <returns>True if the setting didn't exist; false if the setting did exist.</returns>
        public bool TryWriteTreeIfMissing(string name, IEnumerable<SettingsItem> Items) {
            if (IsPresent(name)) {
                return false;
            }
            topLevel.Add(new SettingsItem(name, new SettingsTreeValue(
                Items is List<SettingsItem> aList
                    ? aList
                    : new List<SettingsItem>(Items))));
            names.Add(name);
            return true;
        }

        /// <inheritdoc cref="TryWriteTreeIfMissing(string, IReadOnlyList{SettingsItem})"/>
        public bool TryWriteTreeIfMissing(Guid name, IReadOnlyList<SettingsItem> value) {
            return TryWriteTreeIfMissing(name.ToString(), value);
        }

        /// <summary>
        /// Writes a setting according to the write settings options.
        /// </summary>
        /// <param name="name">The name of the setting.</param>
        /// <param name="value">The value of the setting.</param>
        /// <param name="options">Options for writing this setting.</param>
        /// <returns>True if the setting could be written, otherwise false.</returns>
        public bool Write(string name, int value, WriteSettingsOptions options = WriteSettingsOptions.Update | WriteSettingsOptions.CreateNew) {
            return WriteCore(name, () => new SettingsIntegerValue(value), options);
        }

        /// <inheritdoc cref="Write(string, int, WriteSettingsOptions)" />
        public bool Write(string name, string value, WriteSettingsOptions options = WriteSettingsOptions.Update | WriteSettingsOptions.CreateNew) {
            return WriteCore(name, () => new SettingsStringValue(value), options);
        }

        /// <inheritdoc cref="Write(string, int, WriteSettingsOptions)" />
        public bool Write(string name, double value, WriteSettingsOptions options = WriteSettingsOptions.Update | WriteSettingsOptions.CreateNew) {
            return WriteCore(name, () => new SettingsDoubleValue(value), options);
        }

        /// <inheritdoc cref="Write(string, int, WriteSettingsOptions)" />
        public bool Write(string name, long value, WriteSettingsOptions options = WriteSettingsOptions.Update | WriteSettingsOptions.CreateNew) {
            return WriteCore(name, () => new SettingsLongValue(value), options);
        }

        /// <inheritdoc cref="Write(string, int, WriteSettingsOptions)" />
        public bool Write(string name, ulong value, WriteSettingsOptions options = WriteSettingsOptions.Update | WriteSettingsOptions.CreateNew) {
            return WriteCore(name, () => new SettingsULongValue(value), options);
        }

        /// <inheritdoc cref="Write(string, int, WriteSettingsOptions)" />
        public bool Write(string name, IEnumerable<SettingsItem> value, WriteSettingsOptions options = WriteSettingsOptions.Update | WriteSettingsOptions.CreateNew) {
            return WriteCore(name, () => new SettingsTreeValue(value is List<SettingsItem> aList ? aList : new List<SettingsItem>(value)), options);
        }

        /// <summary>
        /// Reads a setting with such name or returns null if it's missing.
        /// </summary>
        /// <param name="name">The name of the setting.</param>
        /// <returns>Its value, or null if it doesn't exist.</returns>
        public object? Read(string name) {
            return this.names.Contains(name)
                ? this.topLevel.First(x => x.Name == name).Value.GetBoxedValue()
                : null;
        }

        /// <inheritdoc cref="Read(string)" />
        public int ReadInt32(string name) {
            return (int)Read(name)!;
        }

        /// <inheritdoc cref="Read(string)" />
        public long ReadInt64(string name) {
            return (long)Read(name)!;
        }

        /// <inheritdoc cref="Read(string)" />
        public ulong ReadUInt64(string name) {
            return (ulong)Read(name)!;
        }

        /// <inheritdoc cref="Read(string)" />
        public string ReadString(string name) {
            return (string)Read(name)!;
        }

        /// <inheritdoc cref="Read(string)" />
        public double ReadDouble(string name) {
            return (double)Read(name)!;
        }

        /// <inheritdoc cref="Read(string)" />
        public IList<SettingsItem> ReadTree(string name) {
            return (IList<SettingsItem>)Read(name)!;
        }

        /// <summary>
        /// Reads a setting of the specified type.
        /// </summary>
        /// <typeparam name="T">Type of the setting.</typeparam>
        /// <param name="name">Setting name</param>
        /// <param name="value">Setting value</param>
        /// <returns>Whether the setting exists and its types are compatible.</returns>
        public bool TryRead<T>(string name, out T? value)
            where T : class {
            object? boxedValue = Read(name);
            if (boxedValue is T realValue) {
                value = realValue;
                return true;
            }
            value = null;
            return false;
        }

        /// <summary>
        /// Reads a setting of the specified type.
        /// </summary>
        /// <typeparam name="T">Type of the setting.</typeparam>
        /// <param name="name">Setting name</param>
        /// <param name="value">Setting value</param>
        /// <returns>Whether the setting exists and its types are compatible.</returns>
        public bool TryRead<T>(string name, out T? value)
            where T : struct {
            object? boxedValue = Read(name);
            if (boxedValue is T realValue) {
                value = realValue;
                return true;
            }
            value = null;
            return false;
        }

        bool WriteCore(string name, CoreSettingsValueCreator creator, WriteSettingsOptions wso) {
            if (wso == 0 || wso > (WriteSettingsOptions)3) {
                // Either no settings options, or out of range.
                return false;
            }

            ISettingsValue settingsValue = creator();
            bool exists = IsPresent(name);
            if (exists && !wso.HasFlag(WriteSettingsOptions.Update)) {
                return false;
            } else if (exists) {
                return settingsValue.TryUpdate(settingsValue.GetBoxedValue());
            } else {
                if (!wso.HasFlag(WriteSettingsOptions.CreateNew)) {
                    return false;
                }

                topLevel.Add(new SettingsItem(name, settingsValue));
                names.Add(name);
                return true;
            }
        }
    }
}
