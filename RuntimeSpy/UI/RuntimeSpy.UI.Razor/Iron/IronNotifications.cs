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
using System.Threading;
using System.Threading.Tasks;

namespace RuntimeSpy.UI.Razor.Iron {
    /// <summary>
    /// Messages in the bottom left corner of the IDE that go away by themselves. <see cref="IronNotificationArea"/> draws them.
    /// </summary>
    public sealed class IronNotifications {
        /// <summary>
        /// How long a message stays, unless the mouse is on it.
        /// </summary>
        public static readonly TimeSpan Duration = TimeSpan.FromSeconds(5);

        private readonly List<IronNotification> items = new();

        internal IReadOnlyList<IronNotification> Items => items;

        internal event Action? Changed;

        /// <summary>
        /// Shows a warning. If the same one is shown already, it just stays longer.
        /// </summary>
        /// <param name="text">The message.</param>
        public void ShowWarning(string text) {
            IronNotification? item = items.Find(x => x.Text == text);
            if (item is null) {
                item = new IronNotification(text);
                items.Add(item);
            }
            StartTimer(item);
            Changed?.Invoke();
        }

        internal void Close(IronNotification item) {
            StopTimer(item);
            if (items.Remove(item)) {
                Changed?.Invoke();
            }
        }

        internal void StopTimer(IronNotification item) {
            item.Timer?.Cancel();
            item.Timer = null;
        }

        internal void StartTimer(IronNotification item) {
            StopTimer(item);
            item.Timer = new CancellationTokenSource();
            _ = CloseLaterAsync(item, item.Timer.Token);
        }

        private async Task CloseLaterAsync(IronNotification item, CancellationToken cancellationToken) {
            try {
                await Task.Delay(Duration, cancellationToken);
            } catch (OperationCanceledException) {
                return;
            }
            Close(item);
        }
    }

    internal sealed class IronNotification {
        public IronNotification(string text) {
            Text = text;
        }

        public string Text { get; }
        public CancellationTokenSource? Timer { get; set; }
    }
}
