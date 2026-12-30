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

namespace ClassicUI {
    public sealed class ClassicWindowManager {
        readonly List<ClassicWindowHandle> _windows = new();
        int _topZ = 10;

        public event Action? Changed;

        public IReadOnlyList<ClassicWindowHandle> Windows => _windows;
        public ClassicWindowHandle? ActiveWindow { get; private set; }

        public void Activate(ClassicWindowHandle window) {
            if (!_windows.Contains(window))
                return;
            if (ActiveWindow == window && window.ZIndex == _topZ)
                return;

            ActiveWindow = window;
            window.ZIndex = ++_topZ;
            Changed?.Invoke();
        }

        public void NotifyChanged() => Changed?.Invoke();

        internal void Register(ClassicWindowHandle window) {
            if (_windows.Contains(window))
                return;

            _windows.Add(window);
            window.ZIndex = ++_topZ;
            if (!window.IsMinimized)
                ActiveWindow = window;
            Changed?.Invoke();
        }

        internal void Unregister(ClassicWindowHandle window) {
            if (!_windows.Remove(window))
                return;
            if (ActiveWindow == window)
                ActiveWindow = TopMostVisible();
            Changed?.Invoke();
        }

        internal void Deactivate(ClassicWindowHandle window) {
            if (ActiveWindow != window)
                return;
            ActiveWindow = TopMostVisible(except: window);
            Changed?.Invoke();
        }

        ClassicWindowHandle? TopMostVisible(ClassicWindowHandle? except = null) =>
            _windows.Where(w => w != except && !w.IsMinimized).MaxBy(w => w.ZIndex);
    }

    public sealed class ClassicWindowHandle {
        internal Func<Task>? RestoreCallback { get; set; }
        internal Func<Task>? MinimizeCallback { get; set; }

        public string Id { get; } = "cui-w-" + Guid.NewGuid().ToString("N")[..10];
        public string? Title { get; internal set; }
        public string? Icon { get; internal set; }
        public bool ShowInTaskbar { get; internal set; } = true;
        public bool IsMinimized { get; internal set; }
        public int ZIndex { get; internal set; }

        public Task RestoreAsync() => RestoreCallback?.Invoke() ?? Task.CompletedTask;
        public Task MinimizeAsync() => MinimizeCallback?.Invoke() ?? Task.CompletedTask;
    }
}
