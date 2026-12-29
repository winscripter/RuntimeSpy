/*
 * Copyright (c) 2024, winscripter
 * XTerm Bindings, to make XTerm easier to use via ASP.NET Core JSInterop
 * 
 * Date: May 12, 2024
 */

/**
 * Represents an existing binding to the xterm instance.
 * 
 * Under the hood, contains the instance of the XTerm console.
 */
class TerminalBinding {
    /**
     * Instance of the XTerm console.
     */
    #instance_

    constructor(instance, name) {
        if (!(instance instanceof Terminal))
            throw 'Not a Terminal xterm.js instance';

        this.#instance_ = instance;
        this.name = name;
    }

    /**
     * Throws if the instance doesn't represent a terminal.
     */
    isReallyTerminal() {
        if (!(instance instanceof Terminal))
            throw 'Not a Terminal xterm.js instance';
    }

    get instance() {
        this.isReallyTerminal();
        return this.#instance_;
    }

    set instance(val) {
        if (!(val instanceof Terminal))
            throw 'Not a Terminal xterm.js instance';

        this.isReallyTerminal();
        this.#instance_ = val;
    }

    write(text) {
        this.#instance_.write(text);
    }

    getInstance() {
        return this.#instance_;
    }
}

let XTermBind_counter = 0;

const kNormal = "\x1B[0m";
const kRed = "\x1B[31m";
const kGreen = "\x1B[32m";
const kYellow = "\x1B[33m";
const kBlue = "\x1B[34m";
const kMagenta = "\x1B[35m";
const kCyan = "\x1B[36m";
const kWhite = "\x1B[37m";

// colored text example:
// `${kRed}textHere`

const commonTerminalList = [];

function XTbindTerminal(term) {
    if (!(term instanceof TerminalBinding))
        throw 'Illegal terminal type.';
    else
        commonTerminalList.push(term);
}

function XTnew(target, name) {
    const terminal = new Terminal({
        theme: {
            background: '#1e1e1e',
            foreground: '#ffffff',
            // The same as the scroll bars in iron.css.
            scrollbarSliderBackground: '#686868',
            scrollbarSliderHoverBackground: '#9e9e9e',
            scrollbarSliderActiveBackground: '#efebef'
        }
    });
    terminal.open(document.getElementById(target));

    const tb = new TerminalBinding(terminal, name);
    XTbindTerminal(tb);
}

function XTnewRandomName(target) {
    const name = "XT_" + XTermBind_counter;
    XTermBind_counter++;
    XTnew(target, name);
    return name;
}

/**
 * The xterm options of a terminal that programs run in.
 */
const XTprogramOptions = {
    // Programs may end lines with \n only, which starts a new line at the left on a Windows console too.
    convertEol: true,
    cursorBlink: true,
    fontFamily: 'Consolas, "Courier New", monospace',
    fontSize: 14,
    scrollback: 5000
};

/**
 * Creates a terminal in an element.
 *
 * Options (all optional):
 *   fit    whether it always has as many columns and rows as fit the element
 *   input  a .NET object whose OnTerminalInput gets what the user types or pastes
 */
function XTattach(e, name, options) {
    const fit = !!(options && options.fit);
    const input = options && options.input;
    const terminal = new Terminal({
        ...(input ? XTprogramOptions : {}),
        theme: {
            background: '#1e1e1e',
            foreground: '#ffffff',
            // The same as the scroll bars in iron.css.
            scrollbarSliderBackground: '#686868',
            scrollbarSliderHoverBackground: '#9e9e9e',
            scrollbarSliderActiveBackground: '#efebef'
        }
    });
    terminal.open(e);
    const term = new TerminalBinding(terminal, name);
    XTermBind_counter++;
    XTbindTerminal(term);

    if (input) {
        XTsendInput(terminal, input);
    }
    if (fit) {
        XTfit(terminal, e);
        term.resizeObserver = new ResizeObserver(function () { XTfit(terminal, e); });
        term.resizeObserver.observe(e);
    }
}

/**
 * Sends what the user types or pastes to a .NET object.
 */
function XTsendInput(terminal, input) {
    // Reverse wraparound: Backspace goes back over the edge of a line that wrapped.
    terminal.write("\x1B[?45h");
    terminal.onData(function (data) {
        input.invokeMethodAsync("OnTerminalInput", data).catch(function (error) {
            console.error("[xterm]", error);
        });
    });
    // Ctrl+C copies if something is selected, and Ctrl+V pastes: left to the browser, which
    // makes xterm copy or paste. Otherwise both would be typed as control characters.
    terminal.attachCustomKeyEventHandler(function (ev) {
        const ctrlOnly = ev.ctrlKey && !ev.altKey && !ev.metaKey;
        if (ctrlOnly && (ev.code === "KeyV" || (ev.code === "KeyC" && terminal.hasSelection()))) {
            return false;
        }
        return true;
    });
}

/**
 * Gives a terminal as many columns and rows as fit an element, as xterm's fit addon does.
 */
function XTfit(terminal, host) {
    const renderer = terminal._core && terminal._core._renderService;
    const cell = renderer && renderer.dimensions.css.cell;
    // Nothing to measure yet, or the window is minimized.
    if (!cell || !cell.width || !cell.height || !host.clientWidth || !host.clientHeight) {
        return;
    }
    const scrollbar = 14;
    const cols = Math.max(2, Math.floor((host.clientWidth - scrollbar) / cell.width));
    const rows = Math.max(1, Math.floor(host.clientHeight / cell.height));
    if (cols !== terminal.cols || rows !== terminal.rows) {
        terminal.resize(cols, rows);
    }
}

/**
 * Writes UTF-8 bytes. The promise resolves once the terminal has taken them in.
 */
function XTwriteBytes(name, bytes) {
    const term = XTfindTerminalByName(name);
    if (!term) {
        return Promise.resolve();
    }
    // A terminal that's disposed meanwhile may never call back, so XTdispose resolves these.
    const pending = term.pendingWrites ??= new Set();
    return new Promise(function (resolve) {
        pending.add(resolve);
        term.getInstance().write(bytes, function () {
            pending.delete(resolve);
            resolve();
        });
    });
}

function XTfocus(name) {
    XTfindTerminalByName(name)?.getInstance().focus();
}

/**
 * Removes a terminal and what it uses.
 */
function XTdispose(name) {
    const term = XTfindTerminalByName(name);
    if (!term) {
        return;
    }
    commonTerminalList.splice(commonTerminalList.indexOf(term), 1);
    term.resizeObserver?.disconnect();
    term.getInstance().dispose();
    term.pendingWrites?.forEach(function (resolve) { resolve(); });
}

function XTwriteText(name, text) {
    XTfindTerminalByName(name)?.write(text);
}

function XTwriteLine(name, text) {
    XTwriteText(name, text + "\n");
}

function XTfindTerminalByName(name) {
    for (let i = 0; i < commonTerminalList.length; i++) {
        if (commonTerminalList[i].name == name) {
            return commonTerminalList[i];
        }
    }
    return undefined;
}

function XTsetCursorBlink(name, value) {
    let terminalInstance = XTfindTerminalByName(name)?.getInstance();
    if (terminalInstance) {
        terminalInstance.options.cursorBlink = value;
    } else {
        console.error('Terminal not found');
    }
}

function XTformatForXTerm(str) {
    return str.replaceAll("!{white}", kWhite)
        .replaceAll("!{red}", kRed)
        .replaceAll("!{green}", kGreen)
        .replaceAll("!{yellow}", kYellow)
        .replaceAll("!{blue}", kBlue)
        .replaceAll("!{magenta}", kMagenta)
        .replaceAll("!{cyan}", kCyan)
        .replaceAll("!{black}", kNormal)
        .replaceAll("!{default}", kNormal)
        .replaceAll("!{normal}", kNormal);
}

function XTreadLine(name) {
    var term = XTfindTerminalByName(name);
    if (!term)
        throw 'Illegal terminal.';

    return new Promise((resolve, reject) => {
        let input = "";
        let disposable = term.getInstance().onKey(e => {
            const printable = !e.domEvent.altKey && !e.domEvent.altGraphKey && !e.domEvent.ctrlKey && !e.domEvent.metaKey;
            if (e.domEvent.keyCode === 13) {
                XTwriteText(name, '\r\n');
                resolve(input);
                disposable.dispose();
            } else if (e.domEvent.keyCode === 8) {
                if (input.length != 0) {
                    writeText(name, '\b \b');
                    input = input.slice(0, -1);
                }
            } else if (printable) {
                input += e.key;
                XTwriteText(name, e.key.toString());
            }
        });
    });
}

function XTreadKey(name) {
    var term = XTfindTerminalByName(name);
    if (!term)
        throw 'Illegal terminal.';

    return new Promise((resolve, reject) => {
        let disposable = term.getInstance().onKey(e => {
            XTwriteText(name, e.key.toString());
            resolve(e.key);
            disposable.dispose();
        });
    });
}
