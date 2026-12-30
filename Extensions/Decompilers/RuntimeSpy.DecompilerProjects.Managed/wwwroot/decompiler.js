// Copyright (C) 2023-2026, RuntimeSpy
//
//  This file is part of RuntimeSpy, licensed under the GNU GPL v3 or later.
//
// The IDE's side of the decompiler worker. WorkerDecompilerEngine.cs loads it as a JS module.

defineModes();

// Starts a worker. It loads .NET when it gets its first message.
export function createWorker() {
    // The import map, which knows the real name of dotnet.js, does not exist in workers, so look it up here.
    const dotnetUrl = import.meta.resolve(new URL("_framework/dotnet.js", document.baseURI).href);
    const worker = new Worker(new URL("./decompiler.worker.js", import.meta.url), { type: "module" });
    const pending = new Map();
    let lastId = 0;
    let failure = null;

    function fail(message) {
        failure = new Error(message);
        for (const p of pending.values()) {
            p.reject(failure);
        }
        pending.clear();
    }

    function call(name, args) {
        return new Promise(function (resolve, reject) {
            if (failure) {
                reject(failure);
                return;
            }
            const id = ++lastId;
            pending.set(id, { resolve: resolve, reject: reject });
            worker.postMessage({ id: id, name: name, args: args, dotnetUrl: dotnetUrl });
        });
    }

    worker.onmessage = function (e) {
        const p = pending.get(e.data.id);
        if (!p) {
            return;
        }
        pending.delete(e.data.id);
        if (e.data.fatal) {
            p.reject(new Error(e.data.fatal));
        } else {
            p.resolve(e.data.reply);
        }
    };
    worker.onerror = function (e) {
        fail(e.message || "The decompiler worker could not be started.");
    };

    return {
        load: function () {
            return call("Load", []);
        },
        addFile: async function (path, content) {
            const reply = await call("AddFile", [path, content]);
            if (reply.error) {
                throw new Error(reply.error);
            }
        },
        decompile: function (path, token, language, settings) {
            return call("Decompile", [path, token, language, settings]);
        },
        analyze: function (path, token, kind, scope) {
            return call("Analyze", [path, token, kind, scope]);
        },
        terminate: function () {
            worker.terminate();
            fail("The decompiler worker was stopped.");
        }
    };
}

// Colors the types and members in an editor like those in the assembly tree, and makes them links.
// Each line of data is "line column length class isLink"; the class is an index into classes.
export function attachCode(element, data, classes, dotnet) {
    const wrapper = element.querySelector(".CodeMirror");
    const cm = wrapper.CodeMirror;
    const lines = new Map();
    data.split("\n").forEach(function (row, index) {
        if (row) {
            const n = row.split(" ").map(Number);
            const reference = { index: index, start: n[1], end: n[1] + n[2], style: classes[n[3]] + " asm-ref" + (n[4] ? " asm-link" : "") };
            const line = lines.get(n[0]);
            if (line) {
                line.push(reference);
            } else {
                lines.set(n[0], [reference]);
            }
        }
    });

    // CodeMirror asks for the lines it draws only, so large code is no problem.
    const overlay = {
        token: function (stream) {
            const next = (lines.get(stream.lineOracle.line) || []).find(function (r) { return r.end > stream.pos; });
            if (!next) {
                stream.skipToEnd();
                return null;
            }
            if (next.start > stream.pos) {
                stream.pos = next.start;
                return null;
            }
            stream.pos = next.end;
            return next.style;
        }
    };
    cm.addOverlay(overlay, { opaque: true });

    function referenceAt(span) {
        const rect = span.getBoundingClientRect();
        const p = cm.coordsChar({ left: rect.left + 1, top: (rect.top + rect.bottom) / 2 }, "window");
        return (lines.get(p.line) || []).find(function (r) { return r.start <= p.ch && p.ch < r.end; });
    }

    const tooltip = createTooltip();
    function onMouseOver(e) {
        const span = e.target.closest(".cm-asm-ref");
        if (span && e.buttons === 0) {
            tooltip.showSoon(span, function () {
                const reference = referenceAt(span);
                return reference ? dotnet.invokeMethodAsync("GetTooltip", reference.index) : null;
            });
        }
    }
    function onMouseOut(e) {
        if (e.target.closest(".cm-asm-ref")) {
            tooltip.hideSoon();
        }
    }

    let down = null;
    function onMouseDown(e) {
        tooltip.hide();
        down = e.button === 0 ? { x: e.clientX, y: e.clientY } : null;
    }
    function onClick(e) {
        const link = e.target.closest(".cm-asm-link");
        // Dragging selects text, and so does a double-click.
        if (!link || !down || Math.abs(e.clientX - down.x) + Math.abs(e.clientY - down.y) > 4 || e.shiftKey || e.altKey || e.detail > 1) {
            return;
        }
        const reference = referenceAt(link);
        if (reference) {
            dotnet.invokeMethodAsync("OnLinkAsync", reference.index, e.ctrlKey || e.metaKey);
        }
    }
    function onContextMenu(e) {
        const span = e.target.closest(".cm-asm-ref");
        const reference = span && referenceAt(span);
        if (reference) {
            e.preventDefault();
            e.stopPropagation();
            tooltip.hide();
            dotnet.invokeMethodAsync("OnContextMenuAsync", reference.index, e.clientX, e.clientY);
        }
    }
    let scrollTimer = 0;
    function onScroll() {
        tooltip.hide();
        clearTimeout(scrollTimer);
        scrollTimer = setTimeout(function () {
            const info = cm.getScrollInfo();
            dotnet.invokeMethodAsync("OnScrolled", cm.lineAtHeight(info.top + info.clientHeight / 2, "local"));
        }, 150);
    }
    wrapper.addEventListener("mousedown", onMouseDown, true);
    wrapper.addEventListener("click", onClick);
    wrapper.addEventListener("contextmenu", onContextMenu, true);
    wrapper.addEventListener("mouseover", onMouseOver);
    wrapper.addEventListener("mouseout", onMouseOut);
    wrapper.addEventListener("keydown", tooltip.hide, true);
    cm.on("scroll", onScroll);

    const current = highlightCurrentWord(cm, function (position) {
        return (lines.get(position.line) || []).find(function (r) { return r.start <= position.ch && position.ch <= r.end; });
    });

    let disposed = false;
    return {
        // Scrolls a line to the middle, and lights it up for a moment.
        reveal: function (line) {
            // After the editor has measured itself.
            setTimeout(function () {
                if (disposed) {
                    return;
                }
                cm.setCursor({ line: line, ch: 0 }, null, { scroll: false });
                cm.scrollTo(0, cm.heightAtLine(line, "local") - cm.getScrollInfo().clientHeight / 2);
                const handle = cm.addLineClass(line, "background", "asm-revealed");
                setTimeout(function () { cm.removeLineClass(handle, "background", "asm-revealed"); }, 1500);
            }, 20);
        },
        dispose: function () {
            disposed = true;
            clearTimeout(scrollTimer);
            wrapper.removeEventListener("mousedown", onMouseDown, true);
            wrapper.removeEventListener("click", onClick);
            wrapper.removeEventListener("contextmenu", onContextMenu, true);
            wrapper.removeEventListener("mouseover", onMouseOver);
            wrapper.removeEventListener("mouseout", onMouseOut);
            wrapper.removeEventListener("keydown", tooltip.hide, true);
            tooltip.hide();
            cm.off("scroll", onScroll);
            current.dispose();
        }
    };
}

// Lights up the keyword or name the text cursor is in, once it has stayed there for a moment.
// findReference returns the start and end of the type or member at a position, if there is one.
function highlightCurrentWord(cm, findReference) {
    let timer = 0;
    let mark = null;
    let shown = null;

    function find() {
        if (cm.somethingSelected()) {
            return null;
        }
        const position = cm.getCursor();
        const reference = findReference(position);
        if (reference) {
            return { line: position.line, start: reference.start, end: reference.end };
        }
        // Keywords, and the names of locals and parameters. Between two tokens, either one counts.
        for (const ch of [position.ch + 1, position.ch]) {
            const token = cm.getTokenAt({ line: position.line, ch: ch });
            if (token.start <= position.ch && position.ch <= token.end && /\b(keyword|atom|def|variable|property)\b/.test(token.type)) {
                return { line: position.line, start: token.start, end: token.end };
            }
        }
        return null;
    }

    function clear() {
        if (mark) {
            mark.clear();
        }
        mark = null;
        shown = null;
    }

    function onCursorActivity() {
        clearTimeout(timer);
        const word = find();
        if (word && shown && word.line === shown.line && word.start === shown.start) {
            return;     // still in the same one
        }
        clear();
        if (word) {
            timer = setTimeout(function () {
                shown = word;
                mark = cm.markText({ line: word.line, ch: word.start }, { line: word.line, ch: word.end }, { className: "asm-current" });
            }, 500);
        }
    }

    cm.on("cursorActivity", onCursorActivity);
    return {
        dispose: function () {
            clearTimeout(timer);
            cm.off("cursorActivity", onCursorActivity);
        }
    };
}

// The box with the prototype and documentation of what the mouse is on. All of its text comes from the assembly
// and its XML file, which can say anything, so it is only ever added as text, never as HTML.
function createTooltip() {
    let timer = 0;
    let box = null;
    let current = 0;

    function add(parent, tag, className, text) {
        const e = document.createElement(tag);
        e.className = className;
        if (text) {
            e.textContent = text;
        }
        parent.appendChild(e);
        return e;
    }

    // Adds a StyledText: spans for the parts with a look of their own, and plain text between them.
    function addText(parent, styled) {
        let position = 0;
        styled.styles.forEach(function (s) {
            parent.append(styled.text.slice(position, s.start));
            position = s.start + s.length;
            add(parent, "span", s.classes, styled.text.slice(s.start, position));
        });
        parent.append(styled.text.slice(position));
    }

    function hide() {
        clearTimeout(timer);
        current++;
        if (box) {
            box.remove();
            box = null;
        }
    }

    function hideSoon() {
        clearTimeout(timer);
        // Leaves time to move the mouse into the box, to scroll or select its text.
        timer = setTimeout(hide, 200);
    }

    function show(span, info) {
        box = document.createElement("div");
        box.className = "asm-tooltip";
        const prototype = add(box, "div", "asm-tooltip-prototype");
        const icon = add(prototype, "img", "asm-tooltip-icon");
        icon.alt = "";
        icon.src = info.icon;
        addText(prototype, info.prototype);
        addText(add(box, "div", "asm-tooltip-location"), info.location);
        info.documentation.forEach(function (section) {
            const e = add(box, "div", "asm-tooltip-section");
            if (section.title.text) {
                const title = add(e, "span", "asm-tooltip-title");
                addText(title, section.title);
                title.append(": ");
            }
            addText(e, section.text);
        });
        box.addEventListener("mouseenter", function () { clearTimeout(timer); });
        box.addEventListener("mouseleave", hideSoon);
        document.body.appendChild(box);

        const at = span.getBoundingClientRect();
        const size = box.getBoundingClientRect();
        const below = at.bottom + 2;
        box.style.left = Math.max(4, Math.min(at.left, innerWidth - size.width - 4)) + "px";
        box.style.top = (below + size.height <= innerHeight ? below : Math.max(4, at.top - size.height - 2)) + "px";
    }

    return {
        hide: hide,
        hideSoon: hideSoon,
        showSoon: function (span, getInfo) {
            clearTimeout(timer);
            timer = setTimeout(async function () {
                hide();
                const id = current;
                const info = await getInfo();
                // The mouse may have moved on, or the code scrolled away.
                if (info && id === current && span.isConnected) {
                    show(span, info);
                }
            }, 400);
        }
    };
}

// Keeps the arrow keys from scrolling a list, as they move its selection. revealRow scrolls instead.
export function attachList(element) {
    element.addEventListener("keydown", function (e) {
        if (e.key.startsWith("Arrow") && !e.altKey) {
            e.preventDefault();
        }
    });
}

export function revealRow(element, top, height) {
    if (top < element.scrollTop) {
        element.scrollTop = top;
    } else if (top + height > element.scrollTop + element.clientHeight) {
        element.scrollTop = top + height - element.clientHeight;
    }
}

// Alt+Left, Alt+Right and the back and forward buttons of the mouse. Without this, the browser would leave the IDE.
export function attachHistory(element, dotnet) {
    element.addEventListener("keydown", function (e) {
        if (e.altKey && !e.ctrlKey && !e.shiftKey && (e.key === "ArrowLeft" || e.key === "ArrowRight")) {
            e.preventDefault();
            e.stopPropagation();
            dotnet.invokeMethodAsync(e.key === "ArrowLeft" ? "GoBack" : "GoForward");
        }
    }, true);
    ["mousedown", "mouseup"].forEach(function (type) {
        element.addEventListener(type, function (e) {
            if (e.button === 3 || e.button === 4) {
                e.preventDefault();
                e.stopPropagation();
                if (type === "mouseup") {
                    dotnet.invokeMethodAsync(e.button === 3 ? "GoBack" : "GoForward");
                }
            }
        }, true);
    });
}

// Colors for decompiled C# and IL.
function defineModes() {
    const cm = globalThis.CodeMirror;
    if (!cm || !cm.modes.clike) {
        return;
    }
    function words(text) {
        const r = {};
        text.split(" ").forEach(function (w) { r[w] = true; });
        return r;
    }
    // CodeMirror's C#, except that primitive types are keywords. They do not need the assembly they are in for that.
    const csharp = Object.assign({}, cm.resolveMode("text/x-csharp"));
    csharp.keywords = Object.assign({}, csharp.keywords,
        words("bool byte sbyte char decimal double float int uint nint nuint long ulong short ushort object string void"));
    cm.defineMIME("text/x-csharp-decompiled", csharp);

    // It has no mode for IL, but its C-like one is close.
    cm.defineMIME("text/x-msil", {
        name: "clike",
        keywords: words("abstract ansi assembly auto beforefieldinit catch cil class custom entrypoint enum event explicit extends extern "
            + "family famandassem famorassem field filter finally fault final fire get hash hidebysig implements init initonly instance interface "
            + "internalcall line literal locals managed maxstack method module mresource native nested newslot override pack param permissionset "
            + "pinvokeimpl private privatescope property public publickey publickeytoken removeon addon rtspecialname runtime sealed sequential "
            + "serializable set size specialname static strict synchronized try unicode unmanaged valuetype ver vararg virtual aggressiveinlining noinlining "
            + "bool char string object void int8 int16 int32 int64 uint8 uint16 uint32 uint64 float32 float64 typedref unsigned"),
        types: {},
        atoms: words("true false null nullref"),
        blockKeywords: {},
        indentStatements: false
    });
}
