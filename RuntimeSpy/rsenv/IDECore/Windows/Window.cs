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

using EnvDTE;
using EnvDTE80;
using System;
using System.ComponentModel;
using System.Drawing;
using PSCore = RuntimeSpy.ProjectSystem.Core;

namespace RuntimeSpy.IDECore.Windows {
    public class WindowRectChangedEventArgs : EventArgs {
        public WindowRectChangedEventArgs(Rectangle old, Rectangle @new) {
            Old = old;
            New = @new;
        }

        public Rectangle Old { get; }
        public Rectangle New { get; }
    }

    /// <summary>
    /// <para>
    ///   Base class implementing a window.  In RuntimeSpy, this implements the EnvDTE Windowing API
    ///   that binds to the windows displayed using the Iron framework.  ClassicUI windows do not
    ///   implement this class.
    /// </para>
    /// </summary>
    public abstract class Window : PSCore.NotifyPropertyChanges, EnvDTE.Window, Window2 {
        bool visible;
        Rectangle rect;
        readonly nint hwnd;
        readonly string? kind;
        readonly object? obj;
        readonly string? objKind;
        vsWindowType eKind = vsWindowType.vsWindowTypeToolWindow;
        string caption = "New Window";
        bool floating = true;
        bool autoHide = false;
        vsWindowState state = vsWindowState.vsWindowStateNormal;

        protected Window(nint hwnd, string? kind, object? obj, string? objKind, DTE dte, Project? project, Document? document, ProjectItem? projectItem) {
            this.hwnd = hwnd;
            this.kind = kind;
            this.obj = obj;
            this.objKind = objKind;

            Project = project!;
            Document = document!;
            ProjectItem = projectItem!;
            DTE = dte;
        }

        /// <inheritdoc cref="SetKind(vsWindowType)" />
        protected abstract void SetKindCore(vsWindowType eKind);

        /// <summary>
        /// Fired when the <see cref="WindowRect"/> changes.
        /// </summary>
        public event EventHandler<WindowRectChangedEventArgs>? RectChanged;

        /// <summary>
        /// Makes this window focused.  As a result, keyboard inputs go to this window.
        /// </summary>
        public abstract void SetFocus();

        /// <summary>
        ///
        /// <para>Changes this window to one of built-in Visual Studio windows. </para>
        ///
        /// <para>Changing this window will update its name and its UI:</para>
        /// <list type="bullet">
        ///     <item><see cref="vsWindowType.vsWindowTypeCodeWindow"/> - becomes a code editor</item>
        ///     <item><see cref="vsWindowType.vsWindowTypeDesigner"/> - becomes a designer</item>
        ///     <item><see cref="vsWindowType.vsWindowTypeBrowser"/> - becomes an integrated browser (Deprecated since VS 2022)</item>
        ///     <item><see cref="vsWindowType.vsWindowTypeWatch"/> - Debug -&gt; Windows -&gt; Watch</item>
        ///     <item><see cref="vsWindowType.vsWindowTypeLocals"/> - Debug -&gt;Windows -&gt;  Locals</item>
        ///     <item><see cref="vsWindowType.vsWindowTypeImmediate"/> - Debug -&gt;Windows -&gt;  Immediate</item>
        ///     <item><see cref="vsWindowType.vsWindowTypeSolutionExplorer"/> - View -&gt; Solution Explorer</item>
        ///     <item><see cref="vsWindowType.vsWindowTypeProperties"/> - View -&gt; Properties</item>
        ///     <item><see cref="vsWindowType.vsWindowTypeFind"/> - Edit -&gt; Find and Replace -&gt; Quick Find</item>
        ///     <item><see cref="vsWindowType.vsWindowTypeFindReplace"/> - Edit -&gt; Find and Replace -&gt; Quick Replace</item>
        ///     <item><see cref="vsWindowType.vsWindowTypeToolbox"/> - View -&gt; Toolbox</item>
        ///     <item><see cref="vsWindowType.vsWindowTypeLinkedWindowFrame"/> - Not Supported</item>
        ///     <item><see cref="vsWindowType.vsWindowTypeMainWindow"/> - Not Supported</item>
        ///     <item><see cref="vsWindowType.vsWindowTypePreview"/> - Not Supported</item>
        ///     <item><see cref="vsWindowType.vsWindowTypeColorPalette"/> - Not Supported</item>
        ///     <item><see cref="vsWindowType.vsWindowTypeToolWindow"/> - a custom tool window</item>
        ///     <item><see cref="vsWindowType.vsWindowTypeDocument"/> - text/code editor without language services</item>
        ///     <item><see cref="vsWindowType.vsWindowTypeOutput"/> - View -&gt; Output</item>
        ///     <item><see cref="vsWindowType.vsWindowTypeTaskList"/> - View -&gt; Task List</item>
        ///     <item><see cref="vsWindowType.vsWindowTypeAutos"/> - Debug -&gt; Windows -&gt; Autos</item>
        ///     <item><see cref="vsWindowType.vsWindowTypeCallStack"/> - Debug -&gt; Windows -&gt; Call Stack</item>
        ///     <item><see cref="vsWindowType.vsWindowTypeThreads"/> - Debug -&gt; Windows -&gt; Threads</item>
        /// </list>
        /// </summary>
        /// <param name="eKind">The aforementioned kind of window.</param>
        public void SetKind(vsWindowType eKind) {
            this.eKind = eKind;
            SetKindCore(eKind);
        }

        /// <summary>
        /// Closes this window.
        /// </summary>
        public abstract void Detach();

        /// <summary>
        /// Shows this window.
        /// </summary>
        /// <param name="lWindowHandle">The HWND.</param>
        public abstract void Attach(nint lWindowHandle);

        /// <summary>
        /// Makes this window currently active.  If it's a tab, it makes it the current tab.
        /// </summary>
        public abstract void Activate();

        /// <summary>
        /// Tries to close it.
        /// </summary>
        /// <param name="SaveChanges">
        /// If this is a document or a code editor and it happens to contain unsaved changes, this specifies what to do
        /// if it's such a case.
        /// </param>
        public abstract void Close(vsSaveChanges SaveChanges = vsSaveChanges.vsSaveChangesNo);

        public void SetSelectionContainer(ref object[] Objects) => throw new System.NotImplementedException();
        public void SetTabPicture(object Picture) => throw new System.NotImplementedException();


        public object get_DocumentData(string bstrWhichData = "") => throw new System.NotImplementedException();

        public EnvDTE.Windows Collection => throw new System.NotImplementedException();

        /// <summary>
        /// When false, the tool window is technically there, but invisible.
        /// </summary>
        [Bindable(true)]
        public bool Visible {
            get => visible;
            set {
                if (value != visible) {
                    RaisePropertyChanging(nameof(Visible));
                    visible = value;
                    RaisePropertyChanged(nameof(Visible));
                }
            }
        }

        /// <summary>
        /// Gets the X coordinate of the window.  This applies only when the window is floating.
        /// </summary>
        [Bindable(true)]
        public int Left {
            get => rect.X;
            set {
                if (rect.X != value) {
                    Rectangle oldRect = WindowRect;
                    RaisePropertyChanging(nameof(Left));
                    rect.X = value;
                    RaisePropertyChanged(nameof(Left));
                    RectChanged?.Invoke(this, new WindowRectChangedEventArgs(oldRect, WindowRect));
                }
            }
        }

        /// <summary>
        /// Gets the Y coordinate of the window.  This applies only when the window is floating.
        /// </summary>
        [Bindable(true)]
        public int Top {
            get => rect.Y;
            set {
                if (rect.Y != value) {
                    Rectangle oldRect = WindowRect;
                    RaisePropertyChanging(nameof(Top));
                    rect.Y = value;
                    RaisePropertyChanged(nameof(Top));
                    RectChanged?.Invoke(this, new WindowRectChangedEventArgs(oldRect, WindowRect));
                }
            }
        }

        /// <summary>
        /// Gets the width of the window.  This applies only when the window is floating.
        /// </summary>
        [Bindable(true)]
        public int Width {
            get => rect.Width;
            set {
                if (rect.Width != value) {
                    Rectangle oldRect = WindowRect;
                    RaisePropertyChanging(nameof(Width));
                    rect.Width = value;
                    RaisePropertyChanged(nameof(Width));
                    RectChanged?.Invoke(this, new WindowRectChangedEventArgs(oldRect, WindowRect));
                }
            }
        }

        /// <summary>
        /// Gets the height of the window.  This applies only when the window is floating.
        /// </summary>
        [Bindable(true)]
        public int Height {
            get => rect.Height;
            set {
                if (rect.Height != value) {
                    Rectangle oldRect = WindowRect;
                    RaisePropertyChanging(nameof(Height));
                    rect.Height = value;
                    RaisePropertyChanged(nameof(Height));
                    RectChanged?.Invoke(this, new WindowRectChangedEventArgs(oldRect, WindowRect));
                }
            }
        }

        /// <summary>
        /// The window state, applies only when the window is flaoting.
        /// <list type="bullet">
        ///   <item>Normal - the window has its own size, can be resized and moved</item>
        ///   <item>Maximized - the window covers all of browser space</item>
        ///   <item>Minimized - the window shrinks and only pops up when activated</item>
        /// </list>
        /// </summary>
        [Bindable(true)]
        public vsWindowState WindowState {
            get => state;
            set {
                if (state != value) {
                    RaisePropertyChanging(nameof(WindowState));
                    state = value;
                    RaisePropertyChanged(nameof(WindowState));
                }
            }
        }

        /// <summary>
        /// Gets the kind of the window.  See also <seealso cref="SetKind(vsWindowType)"/>.
        /// </summary>
        public vsWindowType Type => eKind;

        public LinkedWindows LinkedWindows => null!;

        public EnvDTE.Window LinkedWindowFrame => null!;

        /// <summary>
        /// Gets the associated handle to the window (HWND).
        /// </summary>
        /// <remarks>
        /// In the Blazor WASM environment, the HWND is simulated using a simple counter. Functions
        /// such as user32.dll!GetWindow will fail.
        /// </remarks>
        public nint HWnd => hwnd;

        /// <summary>
        /// Gets a unique string identifying this window.
        /// </summary>
        public string Kind => kind!;

        /// <summary>
        /// Gets a unique string identifying the custom object.
        /// </summary>
        public string ObjectKind => objKind!;

        /// <summary>
        /// Gets a custom object or data associated with this window.
        /// </summary>
        public object Object => obj!;

        /// <summary>
        /// Gets the associated project item with this window. e.g. a designer window could be related to a Solution
        /// Explorer item.
        /// </summary>
        public ProjectItem ProjectItem { get; } = null!;

        /// <summary>
        /// Gets the associated project with this window. e.g. a code window could be part of a project.
        /// </summary>
        public Project Project { get; } = null!;

        /// <summary>
        /// Gets the DTE.
        /// </summary>
        public DTE DTE { get; }

        /// <summary>
        /// Gets the associated document with this window. e.g. a designer could be related to a text file.
        /// </summary>
        public Document Document { get; } = null!;

        public object Selection => throw new System.NotImplementedException();

        public bool Linkable {
            get => false;
            set { }
        }

        /// <summary>
        /// Gets or sets the name of the window.
        /// </summary>
        [Bindable(true)]
        public string Caption {
            get => caption;
            set {
                if (caption != value) {
                    RaisePropertyChanging(nameof(Caption));
                    caption = value;
                    RaisePropertyChanged(nameof(Caption));
                }
            }
        }

        /// <summary>
        /// Whether the window is a movable window instead of a docked node or a tab.
        /// </summary>
        [Bindable(true)]
        public bool IsFloating {
            get => floating;
            set {
                if (floating != value) {
                    RaisePropertyChanging(nameof(IsFloating));
                    floating = value;
                    RaisePropertyChanged(nameof(IsFloating));
                }
            }
        }

        /// <summary>
        /// When the window is docked, Auto Hide minimizes it and the window will only pop up when hovered.
        /// </summary>
        [Bindable(true)]
        public bool AutoHides {
            get => autoHide;
            set {
                if (autoHide != value) {
                    RaisePropertyChanging(nameof(AutoHides));
                    autoHide = value;
                    RaisePropertyChanged(nameof(AutoHides));
                }
            }
        }

        public ContextAttributes ContextAttributes => null!;

        public object CommandBars => null!;

        /// <summary>
        /// Gets the window bounds.  This applies when the window is floating.
        /// </summary>
        public Rectangle WindowRect => rect;
    }
}
