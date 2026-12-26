// Copyright (C) 2023-2026, RuntimeSpy
//
//  This file is part of RuntimeSpy, licensed under the GNU GPL v3 or later.
//
// Glue between iron.js (devenv/wwwroot/js/iron.js) and the C# bindings in
// RuntimeSpy.UI.Razor.Iron. Loaded by IronRuntime as a JS module:
//   ./_content/RuntimeSpy.UI.Razor/iron.interop.js
//
// Razor content is shown through Blazor JS root components: every window, tool
// window or document tab gets a host <div>, and an IronComponentHost is mounted
// in it through Blazor.rootComponents.add. The host looks up the RenderFragment
// that C# registered under the same host id.

const HostComponent = "iron-component-host";

const toolMounts = new Map();
const documentMounts = new Map();
let wellHooked = false;

function report(e) {
    console.error("[iron.interop]", e);
}

function app() {
    if (!globalThis.FeGlobalApp) {
        throw new Error("iron.js has not been started yet. Call IronRuntime.StartAsync first.");
    }
    return globalThis.FeGlobalApp;
}

function hostElement() {
    const el = document.createElement("div");
    el.className = "fe-bz-host";
    el.style.height = "100%";
    el.style.boxSizing = "border-box";
    return el;
}

// Mounts IronComponentHost into an element. Call it after the element is
// attached to the document, so that components which measure the DOM (xterm,
// CodeMirror, ...) see a real layout on their first render.
function mount(el, hostId) {
    const pending = Blazor.rootComponents.add(el, HostComponent, { hostId: hostId });
    let gone = false;
    return {
        ready: pending,
        unmount() {
            if (gone) {
                return;
            }
            gone = true;
            pending.then(function (c) { return c.dispose(); }).catch(report);
        }
    };
}

function notifyClosed(handle) {
    // The .NET side may already have released the reference if it initiated
    // the close itself, so a failure here is expected and harmless.
    handle.invokeMethodAsync("OnClosed").catch(function () { });
}

function invokeAction(dispatcher, id) {
    dispatcher.invokeMethodAsync("Invoke", id).catch(report);
}

function toMenu(items, dispatcher) {
    return (items || []).map(function (it) {
        if (it.separator) {
            return { separator: true };
        }
        const r = { label: it.label, shortcut: it.shortcut, icon: it.icon, checked: !!it.checked, disabled: !!it.disabled };
        if (it.items) {
            r.items = toMenu(it.items, dispatcher);
        }
        if (it.actionId != null) {
            r.action = function () { invokeAction(dispatcher, it.actionId); };
        }
        return r;
    });
}

function toToolbar(items, dispatcher) {
    return (items || []).map(function (it) {
        if (it.separator) {
            return { separator: true };
        }
        const r = { icon: it.icon || "", label: it.label, title: it.title };
        if (it.actionId != null) {
            r.action = function () { invokeAction(dispatcher, it.actionId); };
        }
        return r;
    });
}

// ---- Startup ----

export function start() {
    if (!globalThis.FeGlobalApp) {
        FeMain();
    }
}

// ---- Floating windows ----

export async function createWindow(hostId, options, handle) {
    const el = hostElement();
    let m = null;
    let closed = false;
    const o = Object.assign({}, options, {
        content: el,
        onClose: function () {
            if (closed) {
                return;
            }
            closed = true;
            if (m) {
                m.unmount();
            }
            notifyClosed(handle);
        }
    });
    const win = FeCreateWindow(o);
    if (options.closable === false) {
        // FeCreateWindow always adds an X button. Hiding it keeps win.FeClose usable from code.
        const x = win.el.querySelector(".fe-win-h > .fe-wbtn.x");
        if (x) {
            x.style.display = "none";
        }
    }
    m = mount(el, hostId);
    try {
        await m.ready;
    } catch (e) {
        win.FeClose();
        throw e;
    }
    if (options.sizeToContent) {
        sizeToContent(win.el, options);
    }
    return win;
}

// Lets the window shrink-wrap its content, then centers it the way FeCreateWindow
// does, unless C# gave an explicit position.
function sizeToContent(w, options) {
    const host = globalThis.FepShellEl || document.body;
    w.style.width = "auto";
    w.style.height = "auto";
    if (options.x == null) {
        w.style.left = Math.max(0, (host.clientWidth - w.offsetWidth) / 2) + "px";
    }
    if (options.y == null) {
        w.style.top = Math.max(0, (host.clientHeight - w.offsetHeight) / 3) + "px";
    }
}

// ---- Tool windows (dock) ----

export async function addToolWindow(id, title, hostId, side, visible) {
    removeToolWindow(id);
    const el = hostElement();
    const dock = app().dock;
    dock.FeAddToolWindow(id, title, el, side, visible);
    const m = mount(el, hostId);
    toolMounts.set(id, m);
    await m.ready;
}

export function removeToolWindow(id) {
    const dock = app().dock;
    if (dock.defs[id]) {
        dock.FeHideToolWindow(id);
        delete dock.defs[id];
    }
    const m = toolMounts.get(id);
    if (m) {
        toolMounts.delete(id);
        m.unmount();
    }
}

export function showToolWindow(id) { app().dock.FeShowToolWindow(id); }
export function hideToolWindow(id) { app().dock.FeHideToolWindow(id); }
export function toggleToolWindow(id) { app().dock.FeToggleToolWindow(id); }
export function isToolWindowVisible(id) { return app().dock.FeIsVisible(id); }
export function pinToolWindow(id) { app().dock.FePin(id); }
export function unpinToolWindow(id) { app().dock.FeUnpin(id); }
export function dockToolWindow(id, side) { app().dock.FeDockToolWindow(id, side); }
export function floatToolWindow(id) { app().dock.FeFloatToolWindow(id); }

// ---- Document well ----

function hookWell() {
    if (wellHooked) {
        return;
    }
    wellHooked = true;
    // FeCreateTabs reads o.onClose at call time and exposes o as tabs.options,
    // so wrapping it here sees every close: the tab's X, middle click,
    // "Close All Documents", and closing a document that was dragged out.
    const opts = app().well.tabs.options;
    const previous = opts.onClose;
    opts.onClose = function (t) {
        if (previous) {
            previous(t);
        }
        const d = documentMounts.get(t.id);
        if (d) {
            documentMounts.delete(t.id);
            d.mount.unmount();
            notifyClosed(d.handle);
        }
    };
    // iron.js asks this before the user closes a document, wherever it is; false keeps it open.
    opts.onClosing = function (t) {
        const d = documentMounts.get(t.id);
        if (d && d.guarded) {
            d.handle.invokeMethodAsync("OnCloseRequested").catch(report);
            return false;
        }
        return true;
    };
}

// A document dragged out of the well becomes a dock definition marked doc (see
// FeCreateDock in iron.js): it may float, sit in a side panel or be back in the well.
function undockedDocument(id) {
    const d = app().dock.defs[id];
    return d && d.doc ? d : null;
}

export async function openDocument(id, title, hostId, handle) {
    hookWell();
    const tabs = app().well.tabs;
    if (documentMounts.has(id)) {
        selectDocument(id);
        return;
    }
    if (tabs.tabs[id]) {
        throw new Error("A document tab with the id '" + id + "' is already open and is not owned by Blazor.");
    }
    const el = hostElement();
    tabs.FeAddTab(id, title, el);
    const m = mount(el, hostId);
    documentMounts.set(id, { mount: m, handle: handle });
    await m.ready;
}

export function selectDocument(id) {
    if (undockedDocument(id)) {
        // Focuses the floating window, or selects the tab in whichever panel holds it.
        app().dock.FeShowToolWindow(id);
    } else {
        app().well.tabs.FeSelectTab(id);
    }
}

// The document that commands are meant for: one dragged out of the well if it had the focus last,
// otherwise the well's active tab.
export function getActiveDocumentId(lastFocusedId) {
    const tabs = app().well.tabs;
    if (lastFocusedId && documentMounts.has(lastFocusedId) && !tabs.tabs[lastFocusedId]) {
        return lastFocusedId;
    }
    const t = tabs.FeGetActive();
    return t ? t.id : null;
}

export function setDocumentCloseGuard(id, guarded) {
    const d = documentMounts.get(id);
    if (d) {
        d.guarded = guarded;
    }
}

export function closeDocument(id) {
    setDocumentCloseGuard(id, false);
    const tabs = app().well.tabs;
    if (tabs.tabs[id]) {
        tabs.FeCloseTab(id);
        return;
    }
    if (undockedDocument(id)) {
        // Floating or docked at a side; this ends in the well's onClose, which unmounts it.
        app().dock.FeHideToolWindow(id);
        return;
    }
    // Not anywhere: forget it.
    const d = documentMounts.get(id);
    if (d) {
        documentMounts.delete(id);
        d.mount.unmount();
        notifyClosed(d.handle);
    }
}

export function closeAllDocuments() { app().well.FeCloseAll(); }

export function setDocumentTitle(id, title) {
    const d = undockedDocument(id);
    if (d) {
        d.title = title;
        if (d.win) {
            d.win.FeSetTitle(title);
        }
    }
    // The tab may be in the well or, for a dragged-out document, in a side panel.
    const place = Fepwhere(app().dock, id);
    const t = place ? place.tabs.tabs[id] : null;
    if (!t) {
        return;
    }
    t.title = title;
    const label = t.head.querySelector(".fe-tab-t");
    if (label) {
        label.textContent = title;
    }
}

// ---- Shell ----

export function setShellTitle(title) { app().shell.FeSetTitle(title); }
export function setShellCursor(cursor) { app().shell.FeSetCursor(cursor); }
export function resetShellCursor() { app().shell.FeResetCursor(); }
export function minimizeShell() { app().shell.FeMinimize(); }
export function restoreShell() { app().shell.FeRestore(); }
export function closeShell() { app().shell.FeClose(); }
export function toggleFullscreen() { FeToggleFullscreen(); }

export function setMenuBar(items, dispatcher) {
    // Only menu bars register shortcuts, so the old ones can all go.
    const keys = globalThis.FepKeyMap;
    Object.keys(keys).forEach(function (k) { delete keys[k]; });
    FeCloseMenus();
    app().shell.menuHost.replaceChildren(FeCreateMenuBar(toMenu(items, dispatcher)));
}

export function setToolbar(items, dispatcher) {
    app().shell.toolbarHost.replaceChildren(FeCreateToolbar(toToolbar(items, dispatcher)));
}

// ---- Status bar ----

export function setStatusText(text) { app().status.FeSetText(text); }
export function setStatusPanel(id, text) { app().status.FeSetPanel(id, text); }
export function setStatusState(state) { app().status.FeSetState(state); }

// ---- Misc ----

export function showContextMenu(x, y, items, dispatcher) {
    FeShowContextMenu(x, y, toMenu(items, dispatcher));
}

// Shows a context menu right below an element, the way menu bar menus open.
export function showContextMenuBelow(anchor, items, dispatcher) {
    const r = anchor.getBoundingClientRect();
    FeShowContextMenu(r.left, r.bottom, toMenu(items, dispatcher));
}

export function closeMenus() { FeCloseMenus(); }

// Runs one of the commands FeMain exposes in FeGlobalApp.commands (save, undo, ...).
export function runCommand(name, args) {
    const command = app().commands[name];
    if (typeof command !== "function") {
        throw new Error("iron.js has no command named '" + name + "'.");
    }
    command.apply(null, args || []);
}

export function showAbout(name, version, text) {
    FeShowAbout({ name: name, version: version, text: text });
}
