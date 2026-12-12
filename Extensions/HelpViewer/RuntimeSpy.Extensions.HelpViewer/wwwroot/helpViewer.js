// Copyright (C) 2023-2026, RuntimeSpy. Licensed under the GNU GPL v3 or later; see LICENSE.txt.
//
// Glue between HelpViewerComponent and the page iframe. The iframe is sandboxed without
// allow-scripts, so the help page itself never runs script; these listeners belong to the
// IDE page and only intercept link clicks so that C# can resolve them inside the help file.

const attachedFrames = new WeakSet();

export function attach(frame, dotnet) {
    if (!frame || attachedFrames.has(frame)) {
        return;
    }
    attachedFrames.add(frame);
    frame.addEventListener('load', () => {
        hookDocument(frame, dotnet);
        scrollToFragment(frame, frame.dataset.fragment);
    });
    hookDocument(frame, dotnet);
}

function hookDocument(frame, dotnet) {
    const doc = frame.contentDocument;
    if (!doc || doc.__runtimeSpyHelpHooked) {
        return;
    }
    doc.__runtimeSpyHelpHooked = true;
    doc.addEventListener('click', event => {
        const target = event.target;
        const anchor = target && target.closest ? target.closest('a') : null;
        if (!anchor) {
            return;
        }
        event.preventDefault();
        const href = anchor.getAttribute('href');
        if (!href) {
            return;
        }
        if (href.startsWith('#')) {
            scrollToFragment(frame, href.substring(1));
            return;
        }
        dotnet.invokeMethodAsync('OnLinkClicked', href);
    });
}

export function scrollToFragment(frame, fragment) {
    const doc = frame && frame.contentDocument;
    if (!doc || !doc.documentElement) {
        return;
    }
    if (!fragment) {
        doc.documentElement.scrollTop = 0;
        if (doc.body) {
            doc.body.scrollTop = 0;
        }
        return;
    }
    const element = doc.getElementById(fragment) || doc.getElementsByName(fragment)[0];
    if (element) {
        element.scrollIntoView();
    }
}
