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

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using System.Globalization;
using System.Text;

namespace ClassicUI {
    public partial class ClassicWindow {
        static readonly string[] RESIZE_EDGES = new[] { "n", "s", "e", "w", "ne", "nw", "se", "sw" };

        readonly ClassicWindowHandle handle = new();
        ElementReference element;
        ClassicWindowManager? manager;
        bool registerd;
        string? notifiedSignature;
        ClassicWindowState? lastStateParameter;
        ClassicWindowState restoreState = ClassicWindowState.Normal;
        double? left, top, width, height;
        double? lastLeft, lastTop, lastWidth, lastHeight;
        bool boundsInitialized;
        IJSObjectReference? module;
        DotNetObjectReference<ClassicWindow>? dotNetRef;
        bool jsBound;
        string? jsOptionsSignature;

        // _shown stays true while the close animation plays after Visible turns false.
        bool shown;
        bool closing;
        bool closeAnimationPending;
        bool rendered;

        // Set when a centered window is (re)shown; the window stays hidden until JS has measured and placed it.
        bool centerPending;
        bool lastIsCentered;

        [CascadingParameter] public ClassicUIContext? Context { get; set; }
        [Parameter] public bool IsCentered { get; set; } = false;
        [Parameter] public string? Title { get; set; }
        [Parameter] public string? Icon { get; set; }
        [Parameter] public RenderFragment? ChildContent { get; set; }
        [Parameter] public RenderFragment? MenuBar { get; set; }
        [Parameter] public RenderFragment? Toolbar { get; set; }
        [Parameter] public RenderFragment? StatusBar { get; set; }
        [Parameter] public bool Visible { get; set; } = true;
        [Parameter] public EventCallback<bool> VisibleChanged { get; set; }
        [Parameter] public EventCallback OnClose { get; set; }
        [Parameter] public EventCallback OnHelp { get; set; }
        [Parameter] public ClassicWindowState State { get; set; }
        [Parameter] public EventCallback<ClassicWindowState> StateChanged { get; set; }
        [Parameter] public bool Floating { get; set; }
        [Parameter] public double? Left { get; set; }
        [Parameter] public double? Top { get; set; }
        [Parameter] public double? Width { get; set; }
        [Parameter] public double? Height { get; set; }
        [Parameter] public double MinWidth { get; set; } = 160;
        [Parameter] public double MinHeight { get; set; } = 80;
        [Parameter] public EventCallback<ClassicWindowBounds> BoundsChanged { get; set; }
        [Parameter] public bool Movable { get; set; } = true;
        [Parameter] public bool Resizable { get; set; } = true;
        [Parameter] public bool ShowMinimize { get; set; } = true;
        [Parameter] public bool ShowMaximize { get; set; } = true;
        [Parameter] public bool ShowClose { get; set; } = true;
        [Parameter] public bool ShowHelp { get; set; }
        [Parameter] public bool ShowTitleBar { get; set; } = true;
        [Parameter] public bool Dialog { get; set; }
        [Parameter] public bool ShowInTaskbar { get; set; } = true;
        [Parameter] public bool Animate { get; set; } = true;
        [Parameter] public bool? Active { get; set; }
        [Parameter] public ClassicTheme? Theme { get; set; }
        [Parameter] public bool? DarkMode { get; set; }
        [Parameter] public string? Accent { get; set; }
        [Parameter] public string? AccentForeground { get; set; }
        [Parameter] public bool? AccentTitleBar { get; set; }
        [Parameter] public bool? AccentBorder { get; set; }
        [Parameter] public string? Class { get; set; }
        [Parameter] public string? Style { get; set; }
        [Parameter] public string? BodyClass { get; set; }
        [Parameter] public string? BodyStyle { get; set; }

        [Parameter(CaptureUnmatchedValues = true)]
        public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

        public ClassicWindowHandle Handle { get; } = new();
        public ClassicWindowState CurrentState { get; private set; }

        public bool IsMaximized => CurrentState == ClassicWindowState.Maximized;
        public bool IsMinimized => CurrentState == ClassicWindowState.Minimized;
        public bool IsActive => Active ?? (manager is null || manager.ActiveWindow == Handle);
        bool CanMinimize => ShowMinimize && !Dialog;
        bool CanMaximize => ShowMaximize && !Dialog;
        bool CanResize => Resizable && !Dialog && Floating && !IsMaximized;

        protected override void OnInitialized() {
            Handle.RestoreCallback = () => InvokeAsync(RestoreAsync);
            Handle.MinimizeCallback = () => InvokeAsync(MinimizeAsync);
        }

        protected override void OnParametersSet() {
            // Accept a parameter only when it changes, so unbound parameters don't undo what the user did.
            if (lastStateParameter != State) {
                lastStateParameter = State;
                CurrentState = State;
            }

            if (!boundsInitialized || lastLeft != Left)
                left = lastLeft = Left;
            if (!boundsInitialized || lastTop != Top)
                top = lastTop = Top;
            if (!boundsInitialized || lastWidth != Width)
                width = lastWidth = Width;
            if (!boundsInitialized || lastHeight != Height)
                height = lastHeight = Height;
            boundsInitialized = true;

            UpdateShown();

            if (IsCentered && !lastIsCentered && shown && !closing)
                centerPending = true;
            else if (!IsCentered)
                centerPending = false;
            lastIsCentered = IsCentered;

            Handle.Title = Title;
            Handle.Icon = Icon;
            Handle.ShowInTaskbar = ShowInTaskbar;
            Handle.IsMinimized = IsMinimized;

            var manager = Context?.Windows;
            if (!ReferenceEquals(manager, this.manager)) {
                DetachFromManager();
                this.manager = manager;
                if (this.manager is not null)
                    this.manager.Changed += OnManagerChanged;
            }

            if (this.manager is null)
                return;

            if (Visible && !registerd) {
                registerd = true;
                notifiedSignature = Signature;
                this.manager.Register(Handle);
            } else if (!Visible && registerd) {
                registerd = false;
                this.manager.Unregister(Handle);
            } else if (registerd && notifiedSignature != Signature) {
                notifiedSignature = Signature;
                this.manager.NotifyChanged();
            }
        }

        string Signature => $"{Title}\u0001{Icon}\u0001{ShowInTaskbar}\u0001{IsMinimized}";

        void UpdateShown() {
            if (Visible) {
                // Opening, or reopened while the close animation was still playing.
                if (!shown && IsCentered)
                    centerPending = true;
                shown = true;
                closing = false;
                closeAnimationPending = false;
            } else if (shown && !closing) {
                BeginHide();
            }
        }

        void BeginHide() {
            if (Animate && rendered) {
                closing = true;
                closeAnimationPending = true;
            } else {
                shown = false;
            }
        }

        protected override async Task OnAfterRenderAsync(bool firstRender) {
            rendered = true;

            if (closeAnimationPending) {
                closeAnimationPending = false;
                module ??= await ClassicJs.TryImportAsync(JS);
                await ClassicJs.TryInvokeVoidAsync(module, "playCloseAnimation", element);
                if (closing && !Visible) {
                    closing = false;
                    shown = false;
                    jsBound = false;
                    StateHasChanged();
                }
                return;
            }

            if (!shown) {
                jsBound = false;
                return;
            }

            if (closing)
                return;

            if (CanCenterNow)
                await CenterAsync();

            var wantJs = Floating && (Movable || Resizable);
            if (wantJs && !jsBound) {
                module ??= await ClassicJs.TryImportAsync(JS);
                if (module is null)
                    return;
                dotNetRef ??= DotNetObjectReference.Create(this);
                jsBound = true;
                jsOptionsSignature = JsOptionsSignature;
                await ClassicJs.TryInvokeVoidAsync(module, "initWindow", element, dotNetRef, JsOptions);
            } else if (!wantJs && jsBound) {
                jsBound = false;
                await ClassicJs.TryInvokeVoidAsync(module, "disposeWindow", element);
            } else if (jsBound && jsOptionsSignature != JsOptionsSignature) {
                jsOptionsSignature = JsOptionsSignature;
                await ClassicJs.TryInvokeVoidAsync(module, "updateWindow", element, JsOptions);
            }
        }

        object JsOptions => new {
            movable = Movable,
            resizable = CanResize,
            minWidth = MinWidth,
            minHeight = MinHeight
        };

        string JsOptionsSignature => $"{Movable}|{CanResize}|{MinWidth}|{MinHeight}";

        // A maximized or minimized window has no meaningful size to center by; wait until it is restored.
        bool CanCenterNow => centerPending && Floating && !IsMaximized && !IsMinimized;

        async Task CenterAsync() {
            module ??= await ClassicJs.TryImportAsync(JS);
            var position = await ClassicJs.TryInvokeAsync<double[]?>(module, "centerWindow", element);

            // Give up on failure too, so a window whose JS never loads is not left hidden forever.
            centerPending = false;
            if (position is null || position.Length != 2) {
                StateHasChanged();
                return;
            }

            double newLeft = position[0], newTop = position[1];
            left = newLeft;
            top = newTop;
            StateHasChanged();
            await BoundsChanged.InvokeAsync(new ClassicWindowBounds(newLeft, newTop, width, height));
        }

        [JSInvokable]
        public async Task OnBoundsChanged(double left, double top, double? width, double? height) {
            this.left = left;
            this.top = top;
            if (width is not null)
                this.width = width;
            if (height is not null)
                this.height = height;
            StateHasChanged();
            await BoundsChanged.InvokeAsync(new ClassicWindowBounds(left, top, this.width, this.height));
        }

        public void Activate() {
            if (manager is not null && registerd && !IsMinimized)
                manager.Activate(Handle);
        }

        public async Task MinimizeAsync() {
            if (IsMinimized)
                return;
            restoreState = CurrentState;
            await SetStateAsync(ClassicWindowState.Minimized);
            manager?.Deactivate(Handle);
        }

        public async Task MaximizeAsync() => await SetStateAsync(ClassicWindowState.Maximized);

        public async Task RestoreAsync() {
            var target = IsMinimized ? restoreState : ClassicWindowState.Normal;
            await SetStateAsync(target);
            Activate();
        }

        public async Task ToggleMaximizeAsync() =>
            await SetStateAsync(IsMaximized ? ClassicWindowState.Normal : ClassicWindowState.Maximized);

        public async Task CloseAsync() {
            if (closing)
                return;
            await OnClose.InvokeAsync();
            Visible = false;
            if (registerd && manager is not null) {
                registerd = false;
                manager.Unregister(Handle);
            }
            BeginHide();
            StateHasChanged();
            await VisibleChanged.InvokeAsync(false);
        }

        async Task SetStateAsync(ClassicWindowState state) {
            if (CurrentState == state)
                return;
            CurrentState = state;
            Handle.IsMinimized = IsMinimized;
            notifiedSignature = Signature;
            StateHasChanged();
            manager?.NotifyChanged();
            await StateChanged.InvokeAsync(state);
        }

        async Task OnTitleBarDoubleClickAsync(MouseEventArgs e) {
            if (CanMaximize)
                await ToggleMaximizeAsync();
        }

        void OnManagerChanged() => _ = InvokeAsync(StateHasChanged);

        string? HostClass => Theme is { } theme
                    ? "cui-window-host classic " + theme.ToThemeRootClasses(DarkMode ?? Context?.DarkMode ?? false)
                    : Context is null
                    ? "cui-window-host classic " + ClassicTheme.Windows11.ToThemeRootClasses(DarkMode ?? false)
                    : "cui-window-host";

        string WindowClass {
            get {
                var sb = new StringBuilder("cui-window");
                if (Animate)
                    _ = sb.Append(" CUI-AnimateWindowDisplay");
                _ = sb.Append(IsActive ? " cui-active" : " cui-inactive");
                if (Floating)
                    _ = sb.Append(" cui-floating");
                if (IsMaximized)
                    _ = sb.Append(" cui-maximized");
                if (IsMinimized)
                    _ = sb.Append(" cui-minimized");
                if (closing)
                    _ = sb.Append(" cui-closing");
                if (Dialog)
                    _ = sb.Append(" cui-dialog");
                if (CanResize)
                    _ = sb.Append(" cui-resizable");
                if (AccentTitleBar ?? Context?.AccentTitleBars ?? false)
                    _ = sb.Append(" cui-accent-title");
                if (AccentBorder ?? Context?.AccentBorders ?? false)
                    _ = sb.Append(" cui-accent-border");
                if (!string.IsNullOrWhiteSpace(Class))
                    _ = sb.Append(' ').Append(Class);
                return sb.ToString();
            }
        }

        string? WindowStyle {
            get {
                var sb = new StringBuilder();
                if (Floating) {
                    Append(sb, "left", left ?? 40);
                    Append(sb, "top", top ?? 40);
                    if (CanCenterNow)
                        _ = sb.Append("visibility:hidden;");
                }
                if (Floating || IsMaximized)
                    _ = sb.Append("z-index:").Append(Handle.ZIndex.ToString(CultureInfo.InvariantCulture)).Append(';');
                if (width is { } w)
                    Append(sb, "width", w);
                if (height is { } h)
                    Append(sb, "height", h);
                _ = sb.Append(AccentCss.Build(Accent, AccentForeground));
                _ = sb.Append(Style);
                return sb.Length == 0 ? null : sb.ToString();
            }
        }

        static void Append(StringBuilder sb, string property, double px) =>
            sb.Append(property).Append(':').Append(px.ToString("0.##", CultureInfo.InvariantCulture)).Append("px;");

        void DetachFromManager() {
            if (manager is null)
                return;
            manager.Changed -= OnManagerChanged;
            if (registerd) {
                registerd = false;
                manager.Unregister(Handle);
            }
        }

        public async ValueTask DisposeAsync() {
            DetachFromManager();
            if (jsBound)
                await ClassicJs.TryInvokeVoidAsync(module, "disposeWindow", element);
            await ClassicJs.TryDisposeAsync(module);
            dotNetRef?.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
