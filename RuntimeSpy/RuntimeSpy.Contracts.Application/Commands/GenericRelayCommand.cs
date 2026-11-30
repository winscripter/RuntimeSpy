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
using System;
using System.Windows.Input;

namespace RuntimeSpy.Contracts.Application.Commands {
    public sealed class GenericRelayCommand<T> : ICommand
        where T : notnull {
        readonly Action<T> executor;

        public GenericRelayCommand(Action<T> executor) {
            if (Nullable.GetUnderlyingType(typeof(T)) != null)
                throw new InvalidOperationException("The type for the generic relay command must be a non-nullable type");
            this.executor = executor;
        }

        public event EventHandler? CanExecuteChanged;

        public bool CanExecute(object? parameter) => parameter is T;

        public void Execute(object? parameter) {
            Assumes.NotNull(parameter);
            if (parameter is not T value)
                throw new Exception("Cannot execute command: the relay command must be of type " + typeof(T).FullName + " but got " + (parameter?.GetType().FullName ?? "null"));
            executor(value);
        }
    }
}
