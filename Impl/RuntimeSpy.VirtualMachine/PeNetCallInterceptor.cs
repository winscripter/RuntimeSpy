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

using RuntimeSpy.VirtualMachine.X86;

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// Intercepts execution of thunks (see <see cref="ThunkTable"/>) and runs the managed
    /// function each one stands for.
    /// </summary>
    internal sealed class X86ImportThunkInterceptor : IX86CallInterceptor {
        private readonly ThunkTable thunks;
        private readonly IWindowsNamedFunctionExecutor windowsNamedFunctionExecutor;
        private readonly Cpu vm;

        /// <summary>
        /// Creates the interceptor.
        /// </summary>
        /// <param name="thunks">The process's thunks.</param>
        /// <param name="fnx">Runs the managed functions.</param>
        /// <param name="cpu">The CPU running the program.</param>
        public X86ImportThunkInterceptor(ThunkTable thunks, IWindowsNamedFunctionExecutor fnx, Cpu cpu) {
            this.thunks = thunks;
            windowsNamedFunctionExecutor = fnx;
            vm = cpu;
        }

        /// <inheritdoc/>
        public bool InterceptsCall(ulong target) {
            return thunks.TryGet(target, out _);
        }

        /// <inheritdoc/>
        public void InterceptCall(ulong target) {
            if (thunks.TryGet(target, out ImportedSymbol? symbol))
                windowsNamedFunctionExecutor.DLLExecute(symbol.Dll, symbol.Name, vm);
        }
    }
}
