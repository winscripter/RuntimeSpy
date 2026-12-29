var FepShellEl = null;
var FepZ = 1000;
var FepOpen = null;
var FepKeyMap = {};
var FeGlobalShell;
var FeGlobalApp;

function Fepel(tag, cls, text) {
    var e = document.createElement(tag);
    if (cls) {
        e.className = cls;
    }
    if (text != null) {
        e.textContent = text;
    }
    return e;
}

// The title bar icons, with the shapes of Visual Studio 2012-2019, on a grid of 12 x 12 pixels.
var FepWndIcons = {
    minimize: "M1 7H10V10H1Z",
    maximize: "M1 1H10V10H1ZM2 4V9H9V4Z",
    restore: "M3 1H10V7H8V6H9V3H4V4H3ZM1 4H8V10H1ZM2 6V9H7V6Z",
    close: "M1 2H3L6 5L9 2H11L7 6L11 10H9L6 7L3 10H1L5 6Z"
};

function Fepsetwndicon(el, name) {
    el.innerHTML = '<svg class="fe-wicon ' + name + '" viewBox="0 0 12 12" width="12" height="12" aria-hidden="true">'
        + '<path fill="currentColor" fill-rule="evenodd" d="' + FepWndIcons[name] + '"/></svg>';
}

// Marks the active part of the IDE: a tool window, a floating window, or the document well (.fe-center).
function Fepsetfocus(el) {
    var a = document.querySelectorAll(".fe-panel.act, .fe-win.act, .fe-center.act");
    for (var i = 0; i < a.length; i++) {
        a[i].classList.remove("act");
    }
    if (el) {
        el.classList.add("act");
    }
}

function Fepbegin(ctx, move, end) {
    var done = false;
    function stop() {
        if (done) {
            return;
        }
        done = true;
        document.removeEventListener("mousemove", mv);
        document.removeEventListener("mouseup", up);
        document.body.classList.remove("fe-drag");
    }
    function mv(ev) {
        move(ev, ctx, stop);
    }
    function up(ev) {
        var was = !done;
        stop();
        if (was && end) {
            end(ev, ctx);
        }
    }
    document.body.classList.add("fe-drag");
    document.addEventListener("mousemove", mv);
    document.addEventListener("mouseup", up);
}

function Fepdrag(handle, start, move, end) {
    handle.addEventListener("mousedown", function (e) {
        if (e.button !== 0) {
            return;
        }
        var ctx = start(e);
        if (!ctx) {
            return;
        }
        e.preventDefault();
        Fepbegin(ctx, move, end);
    });
}

// The rest of the IDE, such as the menus, does not take the focus from the active part.
function Fepfollowfocus(e) {
    var el = e.target.closest && e.target.closest(".fe-panel, .fe-win, .fe-center");
    if (el) {
        Fepsetfocus(el);
    }
}

document.addEventListener("focusin", Fepfollowfocus);
document.addEventListener("mousedown", Fepfollowfocus);

document.addEventListener("keydown", function (e) {
    // Components with their own keyboard handling (such as the file explorer) opt out of
    // the menu bar shortcuts, so that e.g. F5 refreshes them instead of starting debugging.
    if (e.target.closest && e.target.closest("[data-fe-local-keys]")) {
        return;
    }
    var k =(e.ctrlKey ? "Ctrl+" : "") + (e.altKey ? "Alt+" : "") + (e.shiftKey ? "Shift+" : "") + (e.key.length === 1 ? e.key.toUpperCase() : e.key);
    // Text boxes undo and select their own text, not that of the active document.
    if (/^Ctrl\+(Z|Y|A)$/.test(k) && e.target.matches && e.target.matches("input, textarea") && !e.target.closest(".CodeMirror")) {
        return;
    }
    var f = FepKeyMap[k];
    if (f) {
        e.preventDefault();
        f();
    }
});

document.addEventListener("click", function (e) {
    if (!e.target.closest(".fe-menu")) {
        FeCloseMenus();
    }
});

function FeToggleFullscreen() {
    if (document.fullscreenElement) {
        document.exitFullscreen();
    } else {
        document.documentElement.requestFullscreen();
    }
}

function FeCloseMenus() {
    if (FepOpen) {
        FepOpen.menu.remove();
        FepOpen.btn.classList.remove("on");
        FepOpen = null;
    }
    var c = document.querySelector(".fe-ctx");
    if (c) {
        c.remove();
    }
}

function FepBuildMenu(items, reg) {
    var m = Fepel("div", "fe-menu");
    items.forEach(function (it) {
        if (it.separator) {
            m.appendChild(Fepel("div", "fe-sep"));
            return;
        }
        var r = Fepel("div", "fe-mi" + (it.disabled ? " dis" : ""));
        r.appendChild(Fepel("span", "fe-mi-chk", it.checked ? "✓" : (it.icon || "")));
        r.appendChild(Fepel("span", "fe-mi-l", it.label));
        r.appendChild(Fepel("span", "fe-mi-k", it.shortcut || ""));
        r.appendChild(Fepel("span", "fe-mi-a", it.items ? "▶" : ""));
        if (it.items) {
            var sub = FepBuildMenu(it.items, reg);
            sub.classList.add("fe-sub");
            r.appendChild(sub);
        } else if (!it.disabled) {
            if (reg && it.shortcut && it.action) {
                FepKeyMap[it.shortcut] = it.action;
            }
            r.addEventListener("click", function (e) {
                e.stopPropagation();
                FeCloseMenus();
                if (it.action) {
                    it.action();
                }
            });
        }
        m.appendChild(r);
    });
    return m;
}

function FeCreateMenuBar(items) {
    var bar = Fepel("div", "fe-menubar");
    items.forEach(function (it) {
        var btn = Fepel("div", "fe-mbtn", it.label);
        var menu = FepBuildMenu(it.items || [], true);
        menu.classList.add("fe-popup");
        function open() {
            FeCloseMenus();
            btn.classList.add("on");
            menu.style.left = btn.offsetLeft + "px";
            menu.style.top = (btn.offsetTop + btn.offsetHeight) + "px";
            bar.appendChild(menu);
            FepOpen = { menu: menu, btn: btn };
        }
        btn.addEventListener("click", function (e) {
            e.stopPropagation();
            if (FepOpen && FepOpen.btn === btn) {
                FeCloseMenus();
            } else {
                open();
            }
        });
        btn.addEventListener("mouseenter", function () {
            if (FepOpen && FepOpen.btn !== btn) {
                open();
            }
        });
        bar.appendChild(btn);
    });
    return bar;
}

function FeShowContextMenu(x, y, items) {
    FeCloseMenus();
    var m = FepBuildMenu(items, false);
    m.classList.add("fe-ctx");
    m.style.left = x + "px";
    m.style.top = y + "px";
    document.body.appendChild(m);
    var r = m.getBoundingClientRect();
    if (r.right > innerWidth) {
        m.style.left = Math.max(0, innerWidth - r.width) + "px";
    }
    if (r.bottom > innerHeight) {
        m.style.top = Math.max(0, innerHeight - r.height) + "px";
    }
}

function FeCreateToolbar(items) {
    var el = Fepel("div", "fe-toolbar");
    items.forEach(function (it) {
        if (it.separator) {
            el.appendChild(Fepel("span", "fe-tsep"));
            return;
        }
        var b = Fepel("span", "fe-tbtn", it.icon + (it.label ? " " + it.label : ""));
        b.title = it.title || it.label || "";
        b.addEventListener("click", function () {
            if (it.action) {
                it.action();
            }
        });
        el.appendChild(b);
    });
    return el;
}

function FeCreateStatusBar() {
    var el = Fepel("div", "fe-status");
    var txt = Fepel("span", "fe-st-l", "Ready");
    var right = Fepel("span", "fe-st-r");
    var panels = {};
    el.appendChild(txt);
    el.appendChild(right);
    return {
        el: el,
        FeSetText: function (t) {
            txt.textContent = t;
        },
        FeSetPanel: function (id, t) {
            if (!panels[id]) {
                panels[id] = Fepel("span", "fe-st-p");
                right.appendChild(panels[id]);
            }
            panels[id].textContent = t;
        },
        FeSetState: function (s) {
            el.style.background = s === "debug" ? "#ca5100" : s === "idle" ? "#68217a" : "#007acc";
        }
    };
}

function FeCreateShell(o) {
    var parent = o.parent || document.body;
    var root = Fepel("div", "fe-shell");
    var tb = Fepel("div", "fe-titlebar");
    var title = Fepel("span", "fe-title", o.title || "Iron");
    var btns = Fepel("div", "fe-wbtns");
    var chip = Fepel("div", "fe-chip", o.title || "Iron");
    var gone = Fepel("div", "fe-gone");
    var shell = {
        el: root,
        menuHost: Fepel("div", "fe-menuhost"),
        toolbarHost: Fepel("div", "fe-toolbarhost"),
        main: Fepel("div", "fe-main"),
        statusHost: Fepel("div", "fe-statushost")
    };
    shell.FeSetCursor = function (c) {
        root.style.cursor = c;
    };
    shell.FeResetCursor = function () {
        shell.FeSetCursor("default");
    };
    shell.FeSetTitle = function (t) {
        title.textContent = t;
        chip.textContent = t;
        document.title = t;
    };
    shell.FeMinimize = function () {
        root.style.display = "none";
        chip.style.display = "block";
    };
    shell.FeRestore = function () {
        root.style.display = "";
        chip.style.display = "none";
        gone.style.display = "none";
    };
    shell.FeMaximize = FeToggleFullscreen;
    shell.FeClose = function () {
        root.style.display = "none";
        gone.style.display = "flex";
        if (o.onClose) {
            o.onClose();
        }
    };
    function btn(icon, cls, fn, title) {
        var b = Fepel("div", "fe-wbtn " + cls);
        Fepsetwndicon(b, icon);
        b.title = title;
        b.addEventListener("click", fn);
        btns.appendChild(b);
        return b;
    }
    btn("minimize", "", shell.FeMinimize, "Minimize");
    var mx = btn("maximize", "", shell.FeMaximize, "Maximize");
    btn("close", "x", shell.FeClose, "Close");
    document.addEventListener("fullscreenchange", function () {
        Fepsetwndicon(mx, document.fullscreenElement ? "restore" : "maximize");
        mx.title = document.fullscreenElement ? "Restore Down" : "Maximize";
    });
    tb.appendChild(Fepel("span", "fe-icon"));
    tb.appendChild(title);
    tb.appendChild(btns);
    tb.addEventListener("dblclick", function (e) {
        if (!e.target.closest(".fe-wbtn")) {
            FeToggleFullscreen();
        }
    });
    chip.addEventListener("click", shell.FeRestore);
    gone.appendChild(Fepel("div", "", "The shell has been closed."));
    var re = Fepel("div", "fe-ok", "Reopen");
    re.style.position = "static";
    re.addEventListener("click", shell.FeRestore);
    gone.appendChild(re);
    [tb, shell.menuHost, shell.toolbarHost, shell.main, shell.statusHost].forEach(function (e) {
        root.appendChild(e);
    });
    parent.appendChild(root);
    parent.appendChild(chip);
    parent.appendChild(gone);
    document.title = o.title || "Iron";
    FepShellEl = root;
    return shell;
}

function FeCreateWindow(o) {
    var host = FepShellEl || document.body;
    var w = Fepel("div", "fe-win" + (o.tool ? " tool" : ""));
    var h = Fepel("div", "fe-win-h");
    var body = Fepel("div", "fe-win-b");
    var t = Fepel("span", "fe-win-t", o.title || "");
    var api = { el: w, body: body };
    var back = null;
    var min = false;
    var max = false;
    var moved = false;
    var mx = null;
    var ww = o.width || 400;
    var wh = o.height || 260;
    if (o.modal) {
        back = Fepel("div", "fe-modal");
        back.style.zIndex = ++FepZ;
        host.appendChild(back);
    }
    w.style.width = ww + "px";
    w.style.height = wh + "px";
    w.style.left = (o.x != null ? o.x : Math.max(0, (host.clientWidth - ww) / 2)) + "px";
    w.style.top = (o.y != null ? o.y : Math.max(0, (host.clientHeight - wh) / 3)) + "px";
    api.FeFocus = function () {
        w.style.zIndex = ++FepZ;
    };
    api.FeMinimize = function () {
        min = !min;
        max = false;
        w.classList.remove("max");
        w.classList.toggle("min", min);
        updmx();
    };
    api.FeMaximize = function () {
        max = !max;
        min = false;
        w.classList.remove("min");
        w.classList.toggle("max", max);
        updmx();
    };
    function updmx() {
        if (mx) {
            Fepsetwndicon(mx, max ? "restore" : "maximize");
            mx.title = max ? "Restore Down" : "Maximize";
        }
    }
    api.FeClose = function () {
        if (o.onClose && o.onClose() === false) {
            return;
        }
        w.remove();
        if (back) {
            back.remove();
        }
    };
    api.FeSetTitle = function (s) {
        t.textContent = s;
    };
    function wbtn(glyph, cls, fn, title) {
        var b = Fepel("div", "fe-wbtn " + cls, glyph);
        b.style.width = "34px";
        if (title) {
            b.title = title;
        }
        b.addEventListener("click", fn);
        h.appendChild(b);
        return b;
    }
    function dctx(e) {
        moved = false;
        return { x: w.offsetLeft, y: w.offsetTop, sx: e.clientX, sy: e.clientY };
    }
    function dmove(ev, c) {
        moved = true;
        w.style.left = (c.x + ev.clientX - c.sx) + "px";
        w.style.top = Math.max(0, c.y + ev.clientY - c.sy) + "px";
        if (o.onMove) {
            o.onMove(ev);
        }
    }
    function dend(ev) {
        if (moved && o.onDrop) {
            o.onDrop(ev);
        }
    }
    api.FeStartDrag = function (e) {
        Fepbegin(dctx(e), dmove, dend);
    };
    h.appendChild(t);
    if (o.tool) {
        h.appendChild(Fepel("span", "fe-grip"));
    }
    (o.buttons || []).forEach(function (b) {
        var el = wbtn(b.glyph, "", function (e) {
            e.stopPropagation();
            b.action(e, el);
        }, b.title);
    });
    if (!o.modal && o.minimizable !== false) {
        Fepsetwndicon(wbtn("", "", api.FeMinimize, "Minimize"), "minimize");
    }
    if (!o.modal && o.maximizable !== false) {
        mx = wbtn("", "", api.FeMaximize);
        updmx();
        h.addEventListener("dblclick", api.FeMaximize);
    }
    Fepsetwndicon(wbtn("", "x", api.FeClose, "Close"), "close");
    if (o.content) {
        body.appendChild(o.content);
    }
    w.appendChild(h);
    w.appendChild(body);
    if (!o.modal) {
        ["n", "s", "e", "w", "ne", "nw", "se", "sw"].forEach(function (d) {
            var rz = Fepel("div", "fe-rz " + d);
            Fepdrag(rz, function (e) {
                if (min || max) {
                    return null;
                }
                return { x: w.offsetLeft, y: w.offsetTop, w: w.offsetWidth, h: w.offsetHeight, sx: e.clientX, sy: e.clientY };
            }, function (e, c) {
                var dx = e.clientX - c.sx;
                var dy = e.clientY - c.sy;
                var x = c.x;
                var y = c.y;
                var nw = c.w;
                var nh = c.h;
                if (d.indexOf("e") >= 0) {
                    nw = Math.max(160, c.w + dx);
                }
                if (d.indexOf("s") >= 0) {
                    nh = Math.max(80, c.h + dy);
                }
                if (d.indexOf("w") >= 0) {
                    nw = Math.max(160, c.w - dx);
                    x = c.x + c.w - nw;
                }
                if (d.indexOf("n") >= 0) {
                    nh = Math.max(80, c.h - dy);
                    y = c.y + c.h - nh;
                }
                w.style.left = x + "px";
                w.style.top = y + "px";
                w.style.width = nw + "px";
                w.style.height = nh + "px";
            });
            w.appendChild(rz);
        });
    }
    w.addEventListener("mousedown", api.FeFocus);
    Fepdrag(h, function (e) {
        return max || e.target.closest(".fe-wbtn") ? null : dctx(e);
    }, dmove, dend);
    host.appendChild(w);
    api.FeFocus();
    if (o.tool) {
        Fepsetfocus(w);
    }
    return api;
}

function FeCreateTabs(o) {
    o = o || {};
    var el = Fepel("div", "fe-tabs" + (o.bottom ? " bottom" : ""));
    var strip = Fepel("div", "fe-tabstrip");
    var body = Fepel("div", "fe-tabbody");
    var api = { el: el, tabs: {}, active: null, options: o };
    el.appendChild(o.bottom ? body : strip);
    el.appendChild(o.bottom ? strip : body);
    api.FeAddTab = function (id, title, content) {
        if (api.tabs[id]) {
            api.FeSelectTab(id);
            return api.tabs[id];
        }
        var head = Fepel("div", "fe-tab");
        var t = { id: id, title: title, head: head, content: content };
        head.appendChild(Fepel("span", "fe-tab-t", title));
        if (o.closable) {
            var x = Fepel("span", "fe-tab-x", "✕");
            x.addEventListener("mousedown", function (e) {
                e.stopPropagation();
            });
            x.addEventListener("click", function (e) {
                e.stopPropagation();
                api.FeCloseTab(id);
            });
            head.appendChild(x);
        }
        head.addEventListener("mousedown", function (e) {
            if (e.button === 0) {
                api.FeSelectTab(id);
                if (o.onDragOut) {
                    Fepbegin({ sx: e.clientX, sy: e.clientY }, function (ev, c, stop) {
                        if (Math.abs(ev.clientX - c.sx) + Math.abs(ev.clientY - c.sy) > 16) {
                            stop();
                            o.onDragOut(t, ev);
                        }
                    });
                }
            } else if (e.button === 1 && o.closable) {
                e.preventDefault();
                api.FeCloseTab(id);
            }
        });
        head.addEventListener("contextmenu", function (e) {
            if (o.onContext) {
                e.preventDefault();
                o.onContext(t, e);
            }
        });
        content.classList.add("fe-tabpage");
        body.appendChild(content);
        strip.appendChild(head);
        api.tabs[id] = t;
        api.FeSelectTab(id);
        return t;
    };
    api.FeSelectTab = function (id) {
        if (!api.tabs[id]) {
            return;
        }
        api.active = id;
        Object.keys(api.tabs).forEach(function (k) {
            var on = k === id;
            api.tabs[k].head.classList.toggle("on", on);
            api.tabs[k].content.classList.toggle("on", on);
        });
        if (o.onSelect) {
            o.onSelect(api.tabs[id]);
        }
    };
    api.FeCloseTab = function (id, silent) {
        var t = api.tabs[id];
        if (!t) {
            return;
        }
        // Not asked for silent closes, which only move the tab elsewhere.
        if (!silent && o.onClosing && o.onClosing(t) === false) {
            return;
        }
        t.head.remove();
        t.content.remove();
        delete api.tabs[id];
        if (api.active === id) {
            api.active = null;
            var ks = Object.keys(api.tabs);
            if (ks.length) {
                api.FeSelectTab(ks[ks.length - 1]);
            }
        }
        if (o.onClose && !silent) {
            o.onClose(t);
        }
    };
    api.FeNotifyClose = function (t) {
        if (o.onClose) {
            o.onClose(t);
        }
    };
    api.FeGetActive = function () {
        return api.tabs[api.active] || null;
    };
    return api;
}

function FeCreateTree(items, onOpen) {
    var el = Fepel("div", "fe-tree");
    function add(list, host, depth) {
        list.forEach(function (it) {
            var row = Fepel("div", "fe-trow");
            var tw = Fepel("span", "fe-twist", it.children ? "▾" : "");
            var kids = null;
            row.style.paddingLeft = (6 + depth * 14) + "px";
            row.appendChild(tw);
            row.appendChild(Fepel("span", "fe-ticon", it.icon || ""));
            row.appendChild(Fepel("span", "", it.label));
            host.appendChild(row);
            if (it.children) {
                kids = Fepel("div");
                host.appendChild(kids);
                add(it.children, kids, depth + 1);
            }
            row.addEventListener("mousedown", function () {
                var s = el.querySelector(".sel");
                if (s) {
                    s.classList.remove("sel");
                }
                row.classList.add("sel");
            });
            row.addEventListener("dblclick", function () {
                if (kids) {
                    var hidden = kids.style.display === "none";
                    kids.style.display = hidden ? "" : "none";
                    tw.textContent = hidden ? "▾" : "▸";
                } else if (onOpen) {
                    onOpen(it);
                }
            });
            row.addEventListener("contextmenu", function (e) {
                if (it.menu) {
                    e.preventDefault();
                    FeShowContextMenu(e.clientX, e.clientY, it.menu);
                }
            });
        });
    }
    add(items, el, 0);
    return el;
}

function Fepwhere(dock, id) {
    var list = [dock.panels.left, dock.panels.right, dock.panels.top, dock.panels.bottom, dock.flies.left, dock.flies.right];
    if (dock.docTabs) {
        list.push({ tabs: dock.docTabs });
    }
    for (var i = 0; i < list.length; i++) {
        if (list[i].tabs.tabs[id]) {
            return list[i];
        }
    }
    return null;
}

function Fepremove(dock, id) {
    var p = Fepwhere(dock, id);
    if (p) {
        p.tabs.FeCloseTab(id, true);
        if (p.FeUpdate) {
            p.FeUpdate();
        }
    }
    return p;
}

function Fepmakepanel(dock, side, fly, strip) {
    var el = Fepel("div", "fe-panel " + side + (fly ? " fe-fly" : ""));
    var hd = Fepel("div", "fe-panel-h");
    var ttl = Fepel("span", "fe-panel-t");
    var chev = Fepel("span", "fe-btn-s", "▾");
    var pin = Fepel("span", "fe-btn-s fe-pin" + (fly ? " off" : ""), "📌");
    var x = Fepel("span", "fe-btn-s", "✕");
    var sp = Fepel("div", "fe-split");
    var lr = side === "left" || side === "right";
    var p = { el: el, side: side, fly: !!fly };
    p.tabs = FeCreateTabs({
        bottom: true,
        onSelect: function (t) {
            ttl.textContent = t.title;
        },
        onClose: function () {
            p.FeUpdate();
        },
        onDragOut: function (t, ev) {
            dock.FeFloatToolWindow(t.id, ev);
        }
    });
    p.FeUpdate = function () {
        var ids = Object.keys(p.tabs.tabs);
        if (!fly) {
            el.style.display = ids.length ? "" : "none";
            return;
        }
        strip.textContent = "";
        ids.forEach(function (id) {
            var b = Fepel("div", "fe-autotab", p.tabs.tabs[id].title);
            b.addEventListener("mouseenter", function () {
                clearTimeout(p.ht);
                clearTimeout(p.st);
                p.st = setTimeout(function () {
                    p.FeShowFly(id);
                }, 500);
            });
            b.addEventListener("mouseleave", function () {
                clearTimeout(p.st);
                p.FeSchedHide();
            });
            b.addEventListener("click", function () {
                p.FeShowFly(id);
            });
            strip.appendChild(b);
        });
        strip.style.display = ids.length ? "flex" : "none";
        if (!ids.length) {
            el.style.display = "none";
        }
    };
    p.FeShowFly = function (id) {
        clearTimeout(p.ht);
        p.tabs.FeSelectTab(id);
        el.style.display = "flex";
    };
    p.FeHideFly = function () {
        if (fly) {
            el.style.display = "none";
            el.classList.remove("act");     // or it would stay open the next time
        }
    };
    p.FeSchedHide = function () {
        clearTimeout(p.ht);
        p.ht = setTimeout(function () {
            if (!el.classList.contains("act")) {
                p.FeHideFly();
            }
        }, 600);
    };
    if (fly) {
        el.addEventListener("mouseenter", function () {
            clearTimeout(p.ht);
        });
        el.addEventListener("mouseleave", p.FeSchedHide);
    }
    chev.addEventListener("click", function (e) {
        e.stopPropagation();
        var a = p.tabs.FeGetActive();
        if (!a) {
            return;
        }
        var r = chev.getBoundingClientRect();
        FeShowContextMenu(r.left, r.bottom, [
            { label: "Auto Hide", disabled: fly || !lr, action: function () { dock.FeUnpin(a.id); } },
            { label: "Float", action: function () { dock.FeFloatToolWindow(a.id); } },
            { separator: true },
            { label: "Close", action: function () { dock.FeHideToolWindow(a.id); } }
        ]);
    });
    pin.addEventListener("click", function () {
        var a = p.tabs.FeGetActive();
        if (a) {
            if (fly) {
                dock.FePin(a.id);
            } else {
                dock.FeUnpin(a.id);
            }
        }
    });
    x.addEventListener("click", function () {
        var a = p.tabs.FeGetActive();
        if (a) {
            dock.FeHideToolWindow(a.id);
        }
    });
    if (!lr) {
        pin.style.display = "none";
    }
    hd.appendChild(ttl);
    hd.appendChild(Fepel("span", "fe-grip"));
    hd.appendChild(chev);
    hd.appendChild(pin);
    hd.appendChild(x);
    el.appendChild(hd);
    el.appendChild(p.tabs.el);
    el.appendChild(sp);
    Fepdrag(hd, function (e) {
        return e.target.closest(".fe-btn-s") ? null : { sx: e.clientX, sy: e.clientY };
    }, function (ev, c, stop) {
        if (Math.abs(ev.clientX - c.sx) + Math.abs(ev.clientY - c.sy) > 16) {
            var a = p.tabs.FeGetActive();
            stop();
            if (a) {
                dock.FeFloatToolWindow(a.id, ev);
            }
        }
    });
    Fepdrag(sp, function () {
        return el.getBoundingClientRect();
    }, function (e, r) {
        if (side === "left") {
            el.style.width = Math.max(120, e.clientX - r.left) + "px";
        } else if (side === "right") {
            el.style.width = Math.max(120, r.right - e.clientX) + "px";
        } else if (side === "top") {
            el.style.height = Math.max(60, e.clientY - r.top) + "px";
        } else {
            el.style.height = Math.max(60, r.bottom - e.clientY) + "px";
        }
    });
    el.style.display = "none";
    return p;
}

function FeCreateDock(center, docTabs) {
    var el = Fepel("div", "fe-dock");
    var row = Fepel("div", "fe-dock-row");
    var cw = Fepel("div", "fe-center");
    var drop = Fepel("div", "fe-dropzone");
    var strips = { left: Fepel("div", "fe-autostrip"), right: Fepel("div", "fe-autostrip") };
    var dock = { el: el, defs: {}, panels: {}, flies: {}, docTabs: docTabs || null };
    var Z = { left: [0, 0, 20, 100], right: [80, 0, 20, 100], top: [20, 0, 60, 20], bottom: [20, 80, 60, 20], tab: [20, 20, 60, 60] };
    cw.appendChild(center);
    ["left", "right", "top", "bottom"].forEach(function (s) {
        dock.panels[s] = Fepmakepanel(dock, s, false);
    });
    ["left", "right"].forEach(function (s) {
        dock.flies[s] = Fepmakepanel(dock, s, true, strips[s]);
    });
    [strips.left, dock.panels.left.el, cw, dock.panels.right.el, strips.right, dock.flies.left.el, dock.flies.right.el].forEach(function (e) {
        row.appendChild(e);
    });
    el.appendChild(dock.panels.top.el);
    el.appendChild(row);
    el.appendChild(dock.panels.bottom.el);
    el.appendChild(drop);
    document.addEventListener("mousedown", function (e) {
        if (!e.target.closest(".fe-fly") && !e.target.closest(".fe-autostrip")) {
            dock.flies.left.FeHideFly();
            dock.flies.right.FeHideFly();
        }
    });
    dock.FeHitTest = function (x, y) {
        var r = el.getBoundingClientRect();
        if (x < r.left || x > r.right || y < r.top || y > r.bottom) {
            return null;
        }
        var fx = (x - r.left) / r.width;
        var fy = (y - r.top) / r.height;
        return fx < 0.2 ? "left" : fx > 0.8 ? "right" : fy < 0.2 ? "top" : fy > 0.8 ? "bottom" : dock.docTabs ? "tab" : null;
    };
    dock.FeShowDrop = function (zone) {
        if (!zone) {
            drop.style.display = "none";
            return;
        }
        var z = Z[zone];
        drop.style.cssText = "display:block;left:" + z[0] + "%;top:" + z[1] + "%;width:" + z[2] + "%;height:" + z[3] + "%";
    };
    dock.FeHideDrop = function () {
        drop.style.display = "none";
    };
    dock.FeIsVisible = function (id) {
        var d = dock.defs[id];
        return !!(d && (d.win || Fepwhere(dock, id)));
    };
    dock.FeShowToolWindow = function (id) {
        var d = dock.defs[id];
        if (!d) {
            return;
        }
        if (d.win) {
            d.win.FeFocus();
            return;
        }
        if (d.side === "tab") {
            if (dock.docTabs) {
                dock.docTabs.FeAddTab(id, d.title, d.content);
            }
            return;
        }
        var f = d.pinned === false && (d.side === "left" || d.side === "right") ? dock.flies[d.side] : dock.panels[d.side];
        f.tabs.FeAddTab(id, d.title, d.content);
        f.FeUpdate();
    };
    // Takes a window out of wherever it is (floating, a panel, or the document well) without closing it.
    function Fepdetach(d) {
        if (d.win) {
            var w = d.win;
            d.win = null;
            w.FeClose();
            return;
        }
        var p = Fepremove(dock, d.id);
        if (p && p.FeHideFly) {
            p.FeHideFly();
        }
    }
    // Whether a document dragged out of the well refuses to close, as its tab could (see FeCloseTab).
    function Fepkeepopen(d) {
        var ask = d.doc && dock.docTabs && dock.docTabs.options.onClosing;
        return !!ask && ask(d) === false;
    }
    // A document dragged out of the well docks like a tool window, but closing it closes the
    // document: the well's onClose runs as if its tab had been closed.
    function Fepclosedoc(d) {
        delete dock.defs[d.id];
        if (dock.docTabs) {
            dock.docTabs.FeNotifyClose({ id: d.id, title: d.title, content: d.content });
        }
    }
    dock.FeHideToolWindow = function (id) {
        var d = dock.defs[id];
        if (!d || Fepkeepopen(d)) {
            return;
        }
        Fepdetach(d);
        if (d.doc) {
            Fepclosedoc(d);
        }
    };
    dock.FeCloseDocuments = function () {
        Object.keys(dock.defs).forEach(function (id) {
            if (dock.defs[id] && dock.defs[id].doc) {
                dock.FeHideToolWindow(id);
            }
        });
    };
    dock.FeToggleToolWindow = function (id) {
        if (dock.FeIsVisible(id)) {
            dock.FeHideToolWindow(id);
        } else {
            dock.FeShowToolWindow(id);
        }
    };
    dock.FeAddToolWindow = function (id, title, content, side, visible) {
        dock.defs[id] = { id: id, title: title, content: content, side: side, pinned: true, win: null };
        if (visible !== false) {
            dock.FeShowToolWindow(id);
        }
    };
    dock.FeUnpin = function (id) {
        var d = dock.defs[id];
        if (!d || d.pinned === false || (d.side !== "left" && d.side !== "right")) {
            return;
        }
        Fepremove(dock, id);
        d.pinned = false;
        var f = dock.flies[d.side];
        f.tabs.FeAddTab(id, d.title, d.content);
        f.FeUpdate();
    };
    dock.FePin = function (id) {
        var d = dock.defs[id];
        if (!d || d.pinned !== false) {
            return;
        }
        var f = Fepremove(dock, id);
        d.pinned = true;
        dock.FeShowToolWindow(id);
        if (f && f.FeHideFly) {
            f.FeHideFly();
        }
    };
    dock.FeDockToolWindow = function (id, zone) {
        var d = dock.defs[id];
        if (!d) {
            return;
        }
        Fepdetach(d);
        d.side = zone;
        d.pinned = true;
        dock.FeShowToolWindow(id);
    };
    dock.FeFloatToolWindow = function (id, ev) {
        var d = dock.defs[id];
        if (!d) {
            return null;
        }
        if (d.win) {
            d.win.FeFocus();
            return d.win;
        }
        var hr = (FepShellEl || document.body).getBoundingClientRect();
        var p = Fepwhere(dock, id);
        var pr = p && p.el ? p.el.getBoundingClientRect() : null;
        Fepremove(dock, id);
        if (p && p.FeHideFly) {
            p.FeHideFly();
        }
        d.content.classList.remove("fe-tabpage", "on");
        d.win = FeCreateWindow({
            title: d.title,
            content: d.content,
            tool: true,
            minimizable: false,
            maximizable: false,
            width: pr ? Math.min(Math.max(pr.width, 260), 520) : d.doc ? 520 : 300,
            height: pr ? Math.min(Math.max(pr.height, 200), 420) : d.doc ? 340 : 320,
            x: ev ? ev.clientX - hr.left - 100 : pr ? pr.left - hr.left + 30 : 60,
            y: ev ? ev.clientY - hr.top - 14 : pr ? pr.top - hr.top + 30 : 60,
            buttons: [{
                glyph: "▾", title: "Dock as", action: function (e, b) {
                    var r = b.getBoundingClientRect();
                    FeShowContextMenu(r.left, r.bottom, ["Tab", "Left", "Right", "Top", "Bottom"].map(function (n) {
                        return { label: n, action: function () { dock.FeDockToolWindow(id, n.toLowerCase()); } };
                    }));
                }
            }],
            onMove: function (e) {
                dock.FeShowDrop(dock.FeHitTest(e.clientX, e.clientY));
            },
            onDrop: function (e) {
                var z = dock.FeHitTest(e.clientX, e.clientY);
                dock.FeHideDrop();
                if (z) {
                    dock.FeDockToolWindow(id, z);
                }
            },
            onClose: function () {
                // d.win is still set only when the user closed the window; docking clears it first.
                var byUser = d.win !== null;
                if (byUser && Fepkeepopen(d)) {
                    return false;
                }
                d.win = null;
                if (byUser && d.doc) {
                    Fepclosedoc(d);
                }
            }
        });
        if (ev) {
            d.win.FeStartDrag(ev);
        }
        return d.win;
    };
    if (docTabs) {
        docTabs.options.onDragOut = function (t, ev) {
            if (!dock.defs[t.id]) {
                // A document tab: from now on it docks like a tool window, back into the
                // well ("tab") or onto any side, and closing it closes the document.
                dock.defs[t.id] = { id: t.id, title: t.title, content: t.content, side: "tab", pinned: true, win: null, doc: true };
            }
            dock.FeFloatToolWindow(t.id, ev);
        };
        // A document closed with its tab's X after being docked back into the well is gone for good.
        var closeDocTab = docTabs.options.onClose;
        docTabs.options.onClose = function (t) {
            var d = dock.defs[t.id];
            if (d && d.doc) {
                delete dock.defs[t.id];
            }
            if (closeDocTab) {
                closeDocTab(t);
            }
        };
    }
    return dock;
}

function FeModeFor(name) {
    var ext = (name.split(".").pop() || "").toLowerCase();
    var m = { js: "javascript", json: { name: "javascript", json: true }, html: "htmlmixed", htm: "htmlmixed", css: "css", xml: "xml" };
    return m[ext] || "text/plain";
}

function FeCreateEditor(o) {
    var el = Fepel("div", "fe-editor");
    var cm = CodeMirror(el, {
        value: o.value || "",
        mode: o.mode || "text/plain",
        theme: "vs",
        lineNumbers: true,
        matchBrackets: true,
        autoCloseBrackets: true,
        styleActiveLine: true,
        braceGuides: true,
        indentUnit: 2,
        tabSize: 2,
        extraKeys: {
            Tab: function (c) {
                if (c.somethingSelected()) {
                    c.indentSelection("add");
                } else {
                    c.replaceSelection("  ", "end");
                }
            }
        }
    });
    cm.on("cursorActivity", function () {
        if (o.onCursor) {
            o.onCursor(cm.getCursor());
        }
    });
    cm.on("contextmenu", function (c, e) {
        e.preventDefault();
        FeShowContextMenu(e.clientX, e.clientY, [
            { label: "Undo", shortcut: "Ctrl+Z", action: function () { cm.undo(); } },
            { label: "Redo", shortcut: "Ctrl+Y", action: function () { cm.redo(); } },
            { separator: true },
            { label: "Cut", shortcut: "Ctrl+X", action: function () { cm.focus(); document.execCommand("cut"); } },
            { label: "Copy", shortcut: "Ctrl+C", action: function () { cm.focus(); document.execCommand("copy"); } },
            { label: "Select All", shortcut: "Ctrl+A", action: function () { cm.execCommand("selectAll"); } }
        ]);
    });
    new ResizeObserver(function () {
        cm.refresh();
    }).observe(el);
    return {
        el: el,
        cm: cm,
        FeGetValue: function () { return cm.getValue(); },
        FeSetValue: function (v) { cm.setValue(v); },
        FeRefresh: function () { cm.refresh(); },
        FeFocus: function () { cm.focus(); }
    };
}

function FeCreateDocumentWell(o) {
    o = o || {};
    var well = { docs: {} };
    well.tabs = FeCreateTabs({
        closable: true,
        onSelect: function (t) {
            var d = well.docs[t.id];
            if (d) {
                d.FeRefresh();
                d.FeFocus();
                if (o.onCursor) {
                    o.onCursor(d.cm.getCursor());
                }
            }
        },
        onClose: function (t) {
            delete well.docs[t.id];
            if (o.onClose) {
                o.onClose(t);
            }
        },
        onContext: function (t, e) {
            FeShowContextMenu(e.clientX, e.clientY, [
                { label: "Close", action: function () { well.tabs.FeCloseTab(t.id); } },
                {
                    label: "Close All But This", action: function () {
                        Object.keys(well.tabs.tabs).forEach(function (k) {
                            if (k !== t.id) {
                                well.tabs.FeCloseTab(k);
                            }
                        });
                    }
                },
                { label: "Close All Documents", action: function () { well.FeCloseAll(); } }
            ]);
        }
    });
    well.el = well.tabs.el;
    well.FeOpenDocument = function (id, title, text) {
        if (!well.docs[id]) {
            var ed = FeCreateEditor({ value: text, mode: FeModeFor(title), onCursor: o.onCursor });
            well.docs[id] = ed;
            well.tabs.FeAddTab(id, title, ed.el);
        } else {
            well.tabs.FeSelectTab(id);
        }
        return well.docs[id];
    };
    well.FeGetActiveDocument = function () {
        var a = well.tabs.FeGetActive();
        return a ? { id: a.id, title: a.title, editor: well.docs[a.id] } : null;
    };
    well.FeCloseAll = function () {
        Object.keys(well.tabs.tabs).forEach(function (k) {
            well.tabs.FeCloseTab(k);
        });
    };
    return well;
}

var FeFiles = {
    "Program.js": ["function FeHello(name) {", "  console.log(\"Hello, \" + name + \"!\");", "}", "", "FeHello(\"Iron\");", "", "for (var i = 1; i <= 3; i++) {", "  console.log(\"Count: \" + i);", "}", ""].join("\n"),
    "index.html": ["<!DOCTYPE html>", "<html>", "<head>", "  <title>Iron Demo</title>", "  <link rel=\"stylesheet\" href=\"style.css\">", "</head>", "<body>", "  <h1>Hello, Iron</h1>", "  <script src=\"Program.js\"><\/script>", "</body>", "</html>", ""].join("\n"),
    "style.css": ["body {", "  margin: 0;", "  background: #1e1e1e;", "  color: #dcdcdc;", "}", ""].join("\n")
};

function FeRebuildToolbar(tbData, clickHandler) {
    FeGlobalShell.toolbarHost.replaceChildren();
    var toolbarContainer = Fepel("div", "fe-toolbar");
    tbData.forEach((group) => {
        // Each group has spacing between other groups.
        const groupItems = document.createElement("span");
        groupItems.style.marginRight = "6px";

        group.forEach((it) => {
            // So this is the individual TB item
            const el = Fepel("span", "fe-tbtn", it.icon + (it.label ? " " + it.label : ""));
            el.title = it.toolTip;
            if (clickHandler) {
                el.addEventListener("click", function () {
                    clickHandler.invokeMethodAsync("OnItemClicked", it.group, it.index).catch(function (e) {
                        console.error(e);
                    });
                });
            }
            groupItems.appendChild(el);
        });

        toolbarContainer.appendChild(groupItems);
        toolbarContainer.appendChild(Fepel("span", "fe-tsep"));
    });
    FeGlobalShell.toolbarHost.appendChild(toolbarContainer);
}

let consoleIdCounter = 0;

function FeConsoleCreateWindow(props) {
    const id = "Fe_ConsoleWindowId_" + consoleIdCounter++;
}

function FeMain() {
    var shell = FeCreateShell({ title: "Welcome - RuntimeSpy" });
    FeGlobalShell = shell;
    var status = FeCreateStatusBar();
    var counter = 0;
    var well = FeCreateDocumentWell({});
    var out = Fepel("pre", "fe-out");
    var dock = FeCreateDock(well.el, well.tabs);
    FeGlobalApp = { shell: shell, status: status, well: well, dock: dock };
    // "Close All Documents" also closes documents that were dragged out of the well.
    var closeWellTabs = well.FeCloseAll;
    well.FeCloseAll = function () {
        closeWellTabs();
        dock.FeCloseDocuments();
    };

    function log(s) {
        out.textContent += s + "\n";
    }
    function newFile() {
        counter++;
        var n = "Untitled" + counter + ".js";
        well.FeOpenDocument(n, n, "");
    }
    function openLocal() {
        var inp = document.createElement("input");
        inp.type = "file";
        inp.addEventListener("change", function () {
            var f = inp.files[0];
            if (!f) {
                return;
            }
            var r = new FileReader();
            r.onload = function () {
                well.FeOpenDocument(f.name, f.name, r.result);
                status.FeSetText("Opened " + f.name);
            };
            r.readAsText(f);
        });
        inp.click();
    }
    // Tabs opened from C# have no editor here; C# handles these commands for them (see BuiltInMenus.Save).
    function save() {
        var d = well.FeGetActiveDocument();
        if (!d || !d.editor) {
            return;
        }
        var a = document.createElement("a");
        a.href = URL.createObjectURL(new Blob([d.editor.FeGetValue()], { type: "text/plain" }));
        a.download = d.title;
        a.click();
        status.FeSetText("Saved " + d.title);
    }
    function saveAll() {
        Object.keys(well.docs).forEach(function (k) {
            well.tabs.FeSelectTab(k);
            save();
        });
    }
    function run() {
        var d = well.FeGetActiveDocument();
        dock.FeShowToolWindow("output");
        if (!d || !d.editor || !/\.js$/.test(d.title)) {
            log("Active document is not a JavaScript file.");
            return;
        }
        status.FeSetState("debug");
        status.FeSetText("Running " + d.title);
        log("--- Started " + d.title + " ---");
        try {
            new Function("console", d.editor.FeGetValue())({ log: function () { log(Array.prototype.join.call(arguments, " ")); } });
        } catch (e) {
            log("Error: " + e.message);
        }
        log("--- Finished ---");
        status.FeSetState("ready");
        status.FeSetText("Ready");
    }
    function undo() {
        var d = well.FeGetActiveDocument();
        if (d && d.editor) {
            d.editor.cm.undo();
        }
    }
    function redo() {
        var d = well.FeGetActiveDocument();
        if (d && d.editor) {
            d.editor.cm.redo();
        }
    }
    function selectAll() {
        var d = well.FeGetActiveDocument();
        if (d && d.editor) {
            d.editor.cm.execCommand("selectAll");
        }
    }
    function openItem(it) {
        if (FeFiles[it.label] != null) {
            well.FeOpenDocument(it.label, it.label, FeFiles[it.label]);
        }
    }

    var toolbox = [{
        label: "General", icon: "▸", children: [
            { label: "Pointer", icon: "↖" }, { label: "Button", icon: "▭" }, { label: "Label", icon: "A" }, { label: "TextBox", icon: "▤" }, { label: "CheckBox", icon: "☑" }
        ]
    }];

    // Solution Explorer ("solution") is added from C#, by SolutionExplorerExtension.
    //dock.FeAddToolWindow("toolbox", "Toolbox", FeCreateTree(toolbox), "left");
    //dock.FeAddToolWindow("output", "Output", out, "bottom");
    //dock.FeAddToolWindow("errors", "Error List", Fepel("div", "fe-out", "0 Errors   0 Warnings   0 Messages"), "bottom");

    // The menu bar is built in C# (RuntimeSpy.UI.Razor.Menus.MenuService, IMenuService), so
    // extensions can add to it. Its built-in items call these commands through
    // IronRuntime.ExecuteCommandAsync.
    FeGlobalApp.commands = {
        newFile: newFile,
        openFile: openLocal,
        save: save,
        saveAll: saveAll,
        closeAllDocuments: well.FeCloseAll,
        exit: shell.FeClose,
        undo: undo,
        redo: redo,
        selectAll: selectAll,
        toggleToolWindow: function (id) { dock.FeToggleToolWindow(id); },
        toggleFullscreen: FeToggleFullscreen,
        startDebugging: run,
        newFloatingWindow: function () {
            var c = Fepel("div", "fe-out", "A floating tool window.");
            FeCreateWindow({ title: "Floating Window", content: c, width: 320, height: 160 });
        }
    };
    shell.main.appendChild(dock.el);
    shell.statusHost.appendChild(status.el);
    //openItem({label: "Program.js"});
    //openItem({label: "index.html"});
    //well.tabs.FeSelectTab("Program.js");
}
