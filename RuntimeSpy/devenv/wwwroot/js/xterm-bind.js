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

function XTattach(e, name) {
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
    terminal.open(e);
    const term = new TerminalBinding(terminal, name);
    XTermBind_counter++;
    XTbindTerminal(term);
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
