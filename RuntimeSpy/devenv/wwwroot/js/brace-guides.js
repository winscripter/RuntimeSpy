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

// Dots between curly brackets, below the start of the block, like the structure lines of Visual Studio.
// This adds the option braceGuides to CodeMirror 5. The color is that of .fe-brace-guide in iron.css.

// Finds the blocks of more than two lines: [{ from, to, column }], with the lines of the brackets.
// Brackets in strings, character literals and comments do not count.
function FepFindBraces(text, language, tabSize) {
    var guides = [];
    var stack = [];
    var line = 0;
    var column = 0;         // of the current character
    var indent = -1;        // of the current line; -1 until its first character
    var end = text.length;
    var i = 0;

    // Moves over text that means nothing, which may span lines.
    function skipTo(target) {
        for (target = Math.min(target, end); i < target; i++) {
            if (text.charCodeAt(i) === 10) {
                line++;
                column = 0;
                indent = -1;
            } else {
                column++;
            }
        }
    }

    function after(what, start) {
        var found = text.indexOf(what, start);
        return found < 0 ? end : found + what.length;
    }

    // The end of a string with backslash escapes. Without multiline, it ends with the line at the latest.
    function afterString(quote, multiline) {
        for (var k = i + 1; k < end; k++) {
            var c = text[k];
            if (c === "\\") {
                k++;
            } else if (c === quote) {
                return k + 1;
            } else if (c === "\n" && !multiline) {
                return k;
            }
        }
        return end;
    }

    // The end of a C# string such as @"C:\", where "" stands for a quote.
    function afterVerbatim() {
        for (var k = i + 1; k < end; k++) {
            if (text[k] === '"') {
                if (text[k + 1] !== '"') {
                    return k + 1;
                }
                k++;
            }
        }
        return end;
    }

    while (i < end) {
        var ch = text[i];
        if (ch === "\n") {
            skipTo(i + 1);
            continue;
        }
        if (ch === "\t") {
            column += tabSize - column % tabSize;
            i++;
            continue;
        }
        if (ch === " " || ch === "\r") {
            column++;
            i++;
            continue;
        }
        var isFirst = indent < 0;
        if (isFirst) {
            indent = column;
        }
        if (ch === "/" && text[i + 1] === "*") {
            skipTo(after("*/", i + 2));
        } else if (ch === "/" && text[i + 1] === "/" && language !== "css") {
            var eol = text.indexOf("\n", i);
            skipTo(eol < 0 ? end : eol);
        } else if (ch === '"' && language === "clike" && text.startsWith('"""', i)) {
            var quotes = 3;
            while (text[i + quotes] === '"') {
                quotes++;
            }
            skipTo(after('"'.repeat(quotes), i + quotes));
        } else if (ch === '"' && language === "clike" && (text[i - 1] === "@" || (text[i - 1] === "$" && text[i - 2] === "@"))) {
            skipTo(afterVerbatim());
        } else if (ch === "'" && /[0-9a-fA-F]/.test(text[i - 1] || "") && /^[0-9a-fA-F]+\b(?!')/.test(text.substr(i + 1, 20))) {
            skipTo(i + 1);      // 1'000'000 in C++
        } else if (ch === '"' || ch === "'") {
            skipTo(afterString(ch, false));
        } else if (ch === "`" && language === "javascript") {
            skipTo(afterString(ch, true));
        } else {
            if (ch === "{") {
                var outer = stack[stack.length - 1];
                // Of several blocks that start on one line, one gets the dots.
                stack.push({ line: line, column: indent, repeated: !!outer && outer.line === line });
            } else if (ch === "}" && stack.length) {
                var open = stack.pop();
                if (line - open.line > 1 && !open.repeated) {
                    guides.push({ from: open.line, to: line, column: isFirst ? column : open.column });
                }
            }
            column++;
            i++;
        }
    }
    return guides;
}

(function () {
    var CodeMirror = globalThis.CodeMirror;
    if (!CodeMirror) {
        return;
    }

    CodeMirror.defineOption("braceGuides", false, function (cm, on) {
        var old = cm.state.braceGuides;
        if (old) {
            cm.off("change", old.invalidate);
            cm.off("swapDoc", old.invalidate);
            cm.off("optionChange", old.optionChange);
            cm.off("update", old.draw);
            old.layer.remove();
            cm.state.braceGuides = null;
        }
        if (!on) {
            return;
        }

        var guides = null;      // null: look for them again
        // Among the selection and the lines, so that it scrolls with them and stays below the text.
        var layer = document.createElement("div");
        layer.className = "fe-brace-guides";
        var space = cm.display.lineSpace;
        space.insertBefore(layer, space.firstChild);

        function draw() {
            var mode = cm.getMode().name;
            if (!guides) {
                guides = mode === "clike" || mode === "javascript" || mode === "css"
                    ? FepFindBraces(cm.getValue("\n"), mode, cm.getOption("tabSize")) : [];
            }
            layer.textContent = "";
            var view = cm.getViewport();
            var width = cm.defaultCharWidth();
            guides.forEach(function (g) {
                // Only the part that is on the page.
                var from = Math.max(g.from + 1, view.from);
                var to = Math.min(g.to, view.to);
                if (from >= to) {
                    return;
                }
                // The coordinates CodeMirror uses for the selection.
                var top = cm.heightAtLine(from, "div");
                var height = cm.heightAtLine(to, "div") - top;
                if (height > 0) {
                    var e = document.createElement("div");
                    e.className = "fe-brace-guide";
                    e.style.left = (4 + Math.round((g.column + 0.5) * width)) + "px";      // lines have a padding of 4px
                    e.style.top = top + "px";
                    e.style.height = height + "px";
                    layer.appendChild(e);
                }
            });
        }
        function invalidate() {
            guides = null;
        }
        function optionChange(c, option) {
            if (option === "mode" || option === "tabSize") {
                guides = null;
                draw();
            }
        }

        cm.state.braceGuides = { layer: layer, draw: draw, invalidate: invalidate, optionChange: optionChange };
        cm.on("change", invalidate);
        cm.on("swapDoc", invalidate);
        cm.on("optionChange", optionChange);
        cm.on("update", draw);      // after CodeMirror drew lines: scrolling, typing, folding, zooming
        draw();
    });
})();
