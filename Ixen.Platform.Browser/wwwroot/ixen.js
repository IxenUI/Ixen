let canvas = null;
let context = null;
let editor = null;
let exports = null;
let image = null;
let bytes = null;
let pending = false;
let presented = false;
let touches = 0;
let apple = false;
let textActive = false;
let composing = false;

const POINTER_MOVE = 0;
const POINTER_DOWN = 1;
const POINTER_UP = 2;
const POINTER_LEAVE = 3;
const POINTER_CANCEL = 4;

const KIND_MOUSE = 0;
const KIND_TOUCH = 1;

const BUTTON_FLAGS = [1, 4, 2];

export async function attach(id) {
    canvas = document.getElementById(id);
    context = canvas.getContext('2d');

    const runtime = globalThis.getDotnetRuntime(0);
    const assembly = await runtime.getAssemblyExports('Ixen.Platform.Browser');

    exports = assembly.Ixen.Platform.Browser.BrowserExports;

    const platform = (navigator.userAgentData && navigator.userAgentData.platform) || navigator.platform || '';
    apple = /mac|iphone|ipad|ipod/i.test(platform);

    editor = createEditor();

    new ResizeObserver(() => requestFrame()).observe(canvas);
    watchRatio();
    listen();
    requestFrame();

    return apple;
}

function createEditor() {
    const area = document.createElement('textarea');

    area.setAttribute('autocomplete', 'off');
    area.setAttribute('autocorrect', 'off');
    area.setAttribute('autocapitalize', 'off');
    area.setAttribute('spellcheck', 'false');
    area.setAttribute('aria-hidden', 'true');
    area.tabIndex = -1;

    Object.assign(area.style, {
        position: 'fixed',
        left: '0px',
        top: '0px',
        width: '1px',
        height: '1em',
        padding: '0',
        border: '0',
        margin: '0',
        opacity: '0',
        resize: 'none',
        overflow: 'hidden',
        whiteSpace: 'pre',
        color: 'transparent',
        background: 'transparent',
        caretColor: 'transparent',
        outline: 'none',
        pointerEvents: 'none'
    });

    document.body.appendChild(area);

    return area;
}

function watchRatio() {
    const query = matchMedia(`(resolution: ${window.devicePixelRatio}dppx)`);

    query.addEventListener('change', () => {
        watchRatio();
        requestFrame();
    }, { once: true });
}

function modifiers(e) {
    return (e.shiftKey ? 1 : 0) | (e.ctrlKey ? 2 : 0) | (e.altKey ? 4 : 0) | (e.metaKey ? 8 : 0);
}

function kindOf(e) {
    return e.pointerType === 'mouse' ? KIND_MOUSE : KIND_TOUCH;
}

function idOf(e) {
    return e.pointerType === 'mouse' ? 0 : e.pointerId;
}

function point(e) {
    const rect = canvas.getBoundingClientRect();
    const ratio = window.devicePixelRatio || 1;

    return [(e.clientX - rect.left) * ratio, (e.clientY - rect.top) * ratio];
}

function pointer(action, e, button) {
    const [x, y] = point(e);

    exports.OnPointer(action, x, y, button, kindOf(e), idOf(e), modifiers(e));
}

function syncFocus() {
    textActive = exports.IsTextActive();

    const target = textActive ? editor : canvas;

    if (document.activeElement !== target) {
        target.focus({ preventScroll: true });
    }
}

function keydown(e) {
    if (e.isComposing || e.keyCode === 229 || composing) {
        return;
    }

    if (isPaste(e)) {
        return;
    }

    let handled = exports.OnKeyDown(e.code || '', e.key || '', modifiers(e), e.repeat);

    if (!handled && e.target === canvas && typed(e)) {
        exports.OnText(e.key);
        handled = true;
    }

    if (handled || e.key === 'Tab') {
        e.preventDefault();
    }

    syncFocus();
}

function keyup(e) {
    if (e.isComposing || composing) {
        return;
    }

    exports.OnKeyUp(e.code || '', e.key || '', modifiers(e));
}

function isPaste(e) {
    const accel = apple ? e.metaKey && !e.ctrlKey : e.ctrlKey && !e.metaKey;

    return (accel && !e.altKey && (e.key === 'v' || e.key === 'V' || e.code === 'KeyV'))
        || (e.shiftKey && !e.ctrlKey && !e.metaKey && e.key === 'Insert');
}

function listen() {
    canvas.addEventListener('pointerdown', e => {
        canvas.setPointerCapture(e.pointerId);

        if (e.pointerType !== 'mouse') {
            touches++;
        }

        pointer(POINTER_DOWN, e, e.button);
        e.preventDefault();
        syncFocus();
    });

    canvas.addEventListener('pointermove', e => {
        if (e.pointerType === 'mouse' && e.button >= 0 && e.button <= 2) {
            const held = (e.buttons & BUTTON_FLAGS[e.button]) !== 0;

            pointer(held ? POINTER_DOWN : POINTER_UP, e, e.button);
            syncFocus();
            return;
        }

        const events = e.getCoalescedEvents ? e.getCoalescedEvents() : null;

        if (events && events.length > 1) {
            for (const each of events) {
                pointer(POINTER_MOVE, each, -1);
            }
        } else {
            pointer(POINTER_MOVE, e, -1);
        }
    });

    canvas.addEventListener('pointerup', e => {
        pointer(POINTER_UP, e, e.button);

        if (e.pointerType !== 'mouse') {
            touches = Math.max(0, touches - 1);

            if (touches === 0) {
                exports.OnPointer(POINTER_LEAVE, 0, 0, -1, KIND_TOUCH, idOf(e), 0);
            }
        }

        syncFocus();
    });

    canvas.addEventListener('pointercancel', e => {
        if (e.pointerType !== 'mouse') {
            touches = Math.max(0, touches - 1);
        }

        exports.OnPointer(POINTER_CANCEL, 0, 0, -1, kindOf(e), idOf(e), 0);
    });

    canvas.addEventListener('pointerleave', e => {
        if (e.pointerType === 'mouse') {
            exports.OnPointer(POINTER_LEAVE, 0, 0, -1, KIND_MOUSE, 0, 0);
        }
    });

    canvas.addEventListener('lostpointercapture', e => {
        if (e.pointerType === 'mouse' && e.buttons !== 0) {
            exports.OnPointer(POINTER_CANCEL, 0, 0, -1, KIND_MOUSE, 0, 0);
        }
    });

    canvas.addEventListener('wheel', e => {
        const [x, y] = point(e);
        const unit = e.deltaMode === 1 ? 1 / 3 : e.deltaMode === 2 ? 1 : 1 / 100;

        exports.OnWheel(x, y, e.deltaX * unit, -e.deltaY * unit, modifiers(e));
        e.preventDefault();
    }, { passive: false });

    canvas.addEventListener('contextmenu', e => e.preventDefault());

    for (const target of [canvas, editor]) {
        target.addEventListener('keydown', keydown);
        target.addEventListener('keyup', keyup);
    }

    editor.addEventListener('compositionstart', () => {
        composing = true;
    });

    editor.addEventListener('compositionupdate', e => {
        const text = e.data || '';
        const caret = Math.min(text.length, editor.selectionStart);

        exports.OnComposition(text, caret);
    });

    editor.addEventListener('compositionend', e => {
        composing = false;
        exports.OnCommit(e.data || '');
        editor.value = '';
        syncFocus();
    });

    editor.addEventListener('input', e => {
        if (composing || e.isComposing) {
            return;
        }

        if (e.inputType === 'insertText' && e.data) {
            exports.OnText(e.data);
        }

        editor.value = '';
    });

    document.addEventListener('paste', e => {
        if (document.activeElement !== editor && document.activeElement !== canvas) {
            return;
        }

        const text = e.clipboardData ? e.clipboardData.getData('text/plain') : '';

        e.preventDefault();
        exports.OnPaste(text, 'KeyV', 'v', apple ? 8 : 2);
        syncFocus();
    });
}

function typed(e) {
    if (!e.key || [...e.key].length !== 1) {
        return false;
    }

    const altGraph = e.getModifierState && e.getModifierState('AltGraph');

    return altGraph || !(e.ctrlKey || e.metaKey);
}

export function requestFrame() {
    if (pending || canvas === null) {
        return;
    }

    pending = true;
    requestAnimationFrame(frame);
}

function frame(time) {
    pending = false;

    const ratio = window.devicePixelRatio || 1;
    const rect = canvas.getBoundingClientRect();
    const width = Math.max(1, Math.round(rect.width * ratio));
    const height = Math.max(1, Math.round(rect.height * ratio));

    if (canvas.width !== width || canvas.height !== height) {
        canvas.width = width;
        canvas.height = height;
    }

    exports.OnFrame(time, width, height, ratio);
}

export function present(view, width, height) {
    if (image === null || image.width !== width || image.height !== height) {
        image = context.createImageData(width, height);
        bytes = new Uint8Array(image.data.buffer);
    }

    view.copyTo(bytes);
    context.putImageData(image, 0, 0);

    if (!presented) {
        presented = true;
        performance.mark('ixen-first-frame');
    }
}

export function setTitle(title) {
    document.title = title;
}

export function setCursor(css) {
    if (canvas !== null) {
        canvas.style.cursor = css;
    }
}

export function setTextInput(active, x, y, height, masked, multiline) {
    if (editor === null) {
        return;
    }

    const rect = canvas.getBoundingClientRect();

    editor.style.left = `${rect.left + x}px`;
    editor.style.top = `${rect.top + y}px`;
    editor.style.height = `${Math.max(1, height)}px`;
    editor.style.fontSize = `${Math.max(1, height * 0.8)}px`;
    editor.setAttribute('autocomplete', masked ? 'new-password' : 'off');
    editor.setAttribute('enterkeyhint', multiline ? 'enter' : 'done');

    if (active !== textActive) {
        textActive = active;

        if (composing && !active) {
            editor.blur();
        }

        const target = active ? editor : canvas;

        if (document.activeElement === editor || document.activeElement === canvas || document.activeElement === document.body) {
            if (document.activeElement !== target) {
                target.focus({ preventScroll: true });
            }
        }
    }
}

export function writeClipboard(text) {
    if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(text).catch(() => { });
    }
}
