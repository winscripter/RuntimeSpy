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

// Shows a CodeMirrorTextView with CodeMirror 5. The .NET view is the source of truth: CodeMirror does
// not edit, move the caret or undo by itself. Keys and typing are sent to .NET with synchronous calls
// (Blazor WebAssembly), and each call returns the operations that bring CodeMirror up to date. The mouse
// is the exception: CodeMirror selects with it, and tells .NET the selections it made.

const SHIFT = 1, CONTROL = 2, ALT = 4;
const MODIFIER_KEYS = ["Shift", "Control", "Alt", "Meta", "AltGraph", "CapsLock"];
let installed = false;

function install() {
    if (installed) {
        return;
    }
    installed = true;
    const link = document.createElement("link");
    link.rel = "stylesheet";
    link.href = new URL("./textview.css", import.meta.url).href;
    document.head.appendChild(link);
    // The lines of the .NET buffer end at every Unicode line break, as in Visual Studio; CodeMirror's must too.
    const lineBreak = new RegExp("\\r\\n|[\\n\\r\\u2028\\u2029\\u0085]");
    CodeMirror.Doc.prototype.splitLines = function (text) {
        return text.split(lineBreak);
    };
    // No key does anything in CodeMirror itself: .NET runs the commands.
    CodeMirror.keyMap.rsTextView = {};
}

function pos(pair) {
    return { line: pair[0], ch: pair[1] };
}

export function create(element, dotnet, initJson) {
    install();
    const init = JSON.parse(initJson);
    const cm = CodeMirror(element, {
        value: init.text,
        mode: init.mode || "text/plain",
        theme: "vs",
        lineNumbers: init.lineNumbers !== false,
        gutters: ["CodeMirror-linenumbers", "rs-fold-gutter"],
        keyMap: "rsTextView",
        tabSize: init.tabSize || 4,
        indentUnit: init.tabSize || 4,
        readOnly: init.readOnly ? true : false,
        dragDrop: false,
        undoDepth: 1,
        styleActiveLine: true,
        braceGuides: true,      // devenv/wwwroot/js/brace-guides.js; ignored without it
        matchBrackets: true,
        electricChars: false,
        smartIndent: false,
    });
    const view = {
        cm,
        dotnet,
        applying: 0,
        classMarks: [],
        foldMarks: [],
        lastSelection: "",
        hoverTimer: 0,
        disposed: false,
    };

    function call(method, ...args) {
        if (view.disposed) {
            return { handled: false, ops: [] };
        }
        const result = JSON.parse(dotnet.invokeMethod(method, ...args));
        apply(result.ops);
        return result;
    }

    function top0() {
        return cm.heightAtLine(0, "local");
    }

    function sendViewport() {
        if (view.disposed) {
            return;
        }
        const info = cm.getScrollInfo();
        call("Viewport", info.left, Math.max(0, info.top - top0()), info.clientWidth, info.clientHeight, cm.defaultTextHeight(), cm.defaultCharWidth());
    }

    function selectionKey(ranges) {
        return ranges.map(r => r.anchor.line + ":" + r.anchor.ch + ":" + r.head.line + ":" + r.head.ch).join(",");
    }

    function apply(ops) {
        if (!ops || ops.length === 0 || view.disposed) {
            return;
        }
        view.applying++;
        try {
            cm.operation(() => {
                for (const op of ops) {
                    applyOne(op);
                }
            });
        } finally {
            view.applying--;
        }
    }

    function applyOne(op) {
        switch (op.t) {
            case "replace":
                cm.replaceRange(op.text, pos(op.from), pos(op.to), "rs");
                break;
            case "sel": {
                const ranges = op.ranges.map(r => ({ anchor: { line: r[0], ch: r[1] }, head: { line: r[2], ch: r[3] } }));
                if (ranges.length > 0) {
                    view.lastSelection = selectionKey(ranges);
                    cm.setSelections(ranges, Math.min(op.primary, ranges.length - 1), { scroll: false, origin: "rs" });
                }
                break;
            }
            case "scroll":
                cm.scrollTo(op.left, op.top + top0());
                break;
            case "marks":
                for (const mark of view.classMarks) {
                    mark.clear();
                }
                view.classMarks = op.spans.map(s => cm.markText({ line: s[0], ch: s[1] }, { line: s[2], ch: s[3] }, { className: s[4] }));
                break;
            case "folds":
                for (const mark of view.foldMarks) {
                    mark.clear();
                }
                view.foldMarks = op.folds.map(f => {
                    const widget = document.createElement("span");
                    widget.className = "rs-fold-widget";
                    widget.textContent = f[4];
                    if (f[5]) {
                        widget.title = f[5];
                    }
                    widget.addEventListener("mousedown", e => {
                        e.preventDefault();
                        call("ExpandAt", f[0], f[1]);
                    });
                    return cm.markText({ line: f[0], ch: f[1] }, { line: f[2], ch: f[3] }, {
                        collapsed: true, replacedWith: widget, inclusiveLeft: false, inclusiveRight: false, clearWhenEmpty: false,
                    });
                });
                break;
            case "regions":
                cm.clearGutter("rs-fold-gutter");
                for (const r of op.regions) {
                    const marker = document.createElement("div");
                    marker.className = "rs-fold-marker" + (r[1] ? " rs-fold-collapsed" : "");
                    marker.textContent = r[1] ? "+" : "−";
                    cm.setGutterMarker(r[0], "rs-fold-gutter", marker);
                }
                break;
            case "options":
                if (op.tabSize) {
                    cm.setOption("tabSize", op.tabSize);
                    cm.setOption("indentUnit", op.tabSize);
                }
                break;
            case "zoom":
                cm.getWrapperElement().style.fontSize = (13 * op.level / 100) + "px";
                cm.refresh();
                setTimeout(sendViewport, 0);
                break;
            case "clipboard":
                if (navigator.clipboard && navigator.clipboard.writeText) {
                    navigator.clipboard.writeText(op.text).catch(() => { });
                }
                break;
            case "focus":
                cm.focus();
                break;
        }
    }

    cm.on("keydown", (c, e) => {
        if (e.isComposing || e.keyCode === 229 || MODIFIER_KEYS.includes(e.key)) {
            return;
        }
        const control = e.ctrlKey || e.metaKey;
        // Pasting needs the system clipboard, which only the browser's paste event gives.
        if (control && !e.altKey && (e.key === "v" || e.key === "V") && !e.shiftKey) {
            return;
        }
        if (!control && !e.altKey && e.key.length === 1) {
            return;
        }
        const modifiers = (e.shiftKey ? SHIFT : 0) | (control ? CONTROL : 0) | (e.altKey ? ALT : 0);
        if (call("Key", e.key, modifiers).handled) {
            e.preventDefault();
            e.codemirrorIgnore = true;
        }
    });

    cm.on("beforeChange", (c, change) => {
        if (view.applying || change.origin === "setValue") {
            return;
        }
        if (change.origin === "*compose") {
            // Let the input method compose in CodeMirror; the change event tells .NET.
            return;
        }
        const text = change.text.join("\n");
        change.cancel();
        if (change.origin === "paste") {
            call("Paste", text);
        } else if (change.origin && change.origin.startsWith("+input")) {
            call("Type", text);
        } else if (change.origin === "cut") {
            call("Key", "x", CONTROL);
        } else {
            call("Compose", change.from.line, change.from.ch, change.to.line, change.to.ch, text);
        }
    });

    cm.on("change", (c, change) => {
        if (!view.applying && change.origin === "*compose") {
            call("Compose", change.from.line, change.from.ch, change.to.line, change.to.ch, change.text.join("\n"));
        }
    });

    cm.on("cursorActivity", () => {
        if (view.applying) {
            return;
        }
        const ranges = cm.listSelections();
        const key = selectionKey(ranges);
        if (key === view.lastSelection) {
            return;
        }
        view.lastSelection = key;
        const flat = [];
        for (const r of ranges) {
            flat.push(r.anchor.line, r.anchor.ch, r.head.line, r.head.ch);
        }
        const primary = cm.getDoc().sel.primIndex || 0;
        call("Selections", flat, primary);
    });

    cm.on("scroll", sendViewport);
    cm.on("focus", () => call("Focus", true));
    cm.on("blur", () => call("Focus", false));
    cm.on("gutterClick", (c, line, gutter) => {
        if (gutter === "rs-fold-gutter") {
            call("ToggleRegion", line);
        }
    });

    const wrapper = cm.getWrapperElement();
    wrapper.addEventListener("mousemove", e => {
        clearTimeout(view.hoverTimer);
        view.hoverTimer = setTimeout(() => {
            const p = cm.coordsChar({ left: e.clientX, top: e.clientY }, "window");
            call("Hover", p.line, p.ch);
        }, 500);
    });
    wrapper.addEventListener("mouseleave", () => clearTimeout(view.hoverTimer));

    const resize = new ResizeObserver(() => {
        cm.refresh();
        sendViewport();
    });
    resize.observe(element);
    setTimeout(() => {
        cm.refresh();
        sendViewport();
    }, 0);

    return {
        apply(json) {
            apply(JSON.parse(json).ops);
        },
        dispose() {
            view.disposed = true;
            clearTimeout(view.hoverTimer);
            resize.disconnect();
            const w = cm.getWrapperElement();
            if (w.parentNode) {
                w.parentNode.removeChild(w);
            }
        },
    };
}
