// ClassicUI interop: window move/resize and popup placement.
// Dragging runs entirely in the browser; .NET is told the final bounds when the pointer is released.

const bound = new WeakMap();

export function initWindow(el, dotnet, options) {
    if (!el) return;
    disposeWindow(el);

    const state = { options: options || {} };

    const onPointerDown = (e) => {
        if (e.button !== 0) return;
        if (!el.classList.contains('cui-floating') || el.classList.contains('cui-maximized')) return;

        let dir = null;
        const handle = e.target.closest('[data-cui-resize]');
        if (handle && handle.parentElement === el) {
            if (!state.options.resizable) return;
            dir = handle.dataset.cuiResize;
        } else {
            const title = e.target.closest('.cui-titlebar');
            if (!title || title.parentElement !== el || !state.options.movable) return;
            if (e.target.closest('button, input, select, textarea, a, [data-cui-nodrag]')) return;
        }

        e.preventDefault();
        const capture = e.target;
        capture.setPointerCapture?.(e.pointerId);

        const parent = el.offsetParent;
        const startX = e.clientX;
        const startY = e.clientY;
        const start = { left: el.offsetLeft, top: el.offsetTop, width: el.offsetWidth, height: el.offsetHeight };
        const rect = { ...start };
        const minW = state.options.minWidth || 120;
        const minH = state.options.minHeight || 60;
        let moved = false;

        const onMove = (ev) => {
            const dx = ev.clientX - startX;
            const dy = ev.clientY - startY;
            if (!moved && Math.abs(dx) < 2 && Math.abs(dy) < 2) return;
            moved = true;

            if (!dir) {
                rect.left = start.left + dx;
                rect.top = Math.max(0, start.top + dy);
                if (parent) {
                    // Keep part of the title bar reachable.
                    rect.left = Math.min(Math.max(rect.left, 48 - start.width), parent.clientWidth - 48);
                    rect.top = Math.min(rect.top, Math.max(0, parent.clientHeight - 24));
                }
            } else {
                if (dir.includes('e')) rect.width = Math.max(minW, start.width + dx);
                if (dir.includes('s')) rect.height = Math.max(minH, start.height + dy);
                if (dir.includes('w')) {
                    const w = Math.max(minW, start.width - dx);
                    rect.left = start.left + start.width - w;
                    rect.width = w;
                }
                if (dir.includes('n')) {
                    let h = Math.max(minH, start.height - dy);
                    let top = start.top + start.height - h;
                    if (top < 0) {
                        h += top;
                        top = 0;
                    }
                    rect.top = top;
                    rect.height = h;
                }
                el.style.width = rect.width + 'px';
                el.style.height = rect.height + 'px';
            }
            el.style.left = rect.left + 'px';
            el.style.top = rect.top + 'px';
        };

        const onUp = (ev) => {
            capture.releasePointerCapture?.(ev.pointerId);
            capture.removeEventListener('pointermove', onMove);
            capture.removeEventListener('pointerup', onUp);
            capture.removeEventListener('pointercancel', onUp);
            if (!moved) return;
            dotnet.invokeMethodAsync('OnBoundsChanged',
                rect.left, rect.top,
                dir ? rect.width : null,
                dir ? rect.height : null).catch(() => { });
        };

        capture.addEventListener('pointermove', onMove);
        capture.addEventListener('pointerup', onUp);
        capture.addEventListener('pointercancel', onUp);
    };

    el.addEventListener('pointerdown', onPointerDown);
    bound.set(el, {
        state,
        dispose: () => el.removeEventListener('pointerdown', onPointerDown),
    });
}

export function updateWindow(el, options) {
    const entry = el && bound.get(el);
    if (entry) entry.state.options = options || {};
}

export function disposeWindow(el) {
    const entry = el && bound.get(el);
    if (!entry) return;
    entry.dispose();
    bound.delete(el);
}

// Centers a floating window in the visible part of its containing block and returns [left, top],
// or null when the window cannot be measured yet (not connected or display:none).
export function centerWindow(el) {
    if (!el || !el.isConnected) return null;
    const w = el.offsetWidth;
    const h = el.offsetHeight;
    if (!w && !h) return null;

    const parent = el.offsetParent;
    let areaW, areaH, scrollX, scrollY;
    if (!parent || parent === document.body || parent === document.documentElement) {
        const root = document.documentElement;
        areaW = root.clientWidth;
        areaH = root.clientHeight;
        scrollX = window.scrollX;
        scrollY = window.scrollY;
    } else {
        areaW = parent.clientWidth;
        areaH = parent.clientHeight;
        scrollX = parent.scrollLeft;
        scrollY = parent.scrollTop;
    }

    // Never push the title bar above or left of the area, even when the window is larger than it.
    const left = Math.round(scrollX + Math.max(0, (areaW - w) / 2));
    const top = Math.round(scrollY + Math.max(0, (areaH - h) / 2));
    el.style.left = left + 'px';
    el.style.top = top + 'px';
    return [left, top];
}

// Plays the window's close animation (.cui-closing) and resolves when it ends.
// Resolves at once when the theme has no close animation or motion is reduced.
export function playCloseAnimation(el) {
    return new Promise((resolve) => {
        if (!el || !el.isConnected) return resolve();
        el.classList.add('cui-closing');
        const style = getComputedStyle(el);
        const seconds = Math.max(...style.animationDuration.split(',').map(parseFloat).filter(n => !isNaN(n)), 0);
        if (style.animationName === 'none' || seconds <= 0) return resolve();

        let timer;
        const done = () => {
            clearTimeout(timer);
            el.removeEventListener('animationend', onEnd);
            resolve();
        };
        const onEnd = (e) => { if (e.target === el) done(); };
        el.addEventListener('animationend', onEnd);
        timer = setTimeout(done, seconds * 1000 + 100); // safety net if animationend never fires
    });
}

// Moves a fixed-position popup back inside the viewport.
export function fitToViewport(el) {
    if (!el || !el.getBoundingClientRect) return;
    const r = el.getBoundingClientRect();
    const vw = document.documentElement.clientWidth;
    const vh = document.documentElement.clientHeight;
    let dx = 0;
    let dy = 0;
    if (r.right > vw) dx = Math.max(-r.left, vw - r.right - 2);
    if (r.bottom > vh) dy = Math.max(-r.top, vh - r.bottom - 2);
    if (dx) el.style.left = (parseFloat(el.style.left) || 0) + dx + 'px';
    if (dy) el.style.top = (parseFloat(el.style.top) || 0) + dy + 'px';
}
