let canvas = null;
let context = null;
let exports = null;
let image = null;
let bytes = null;
let pending = false;
let presented = false;
let touches = 0;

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

    new ResizeObserver(() => requestFrame()).observe(canvas);
    watchRatio();
    listen();
    requestFrame();

    const platform = (navigator.userAgentData && navigator.userAgentData.platform) || navigator.platform || '';

    return /mac|iphone|ipad|ipod/i.test(platform);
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

function listen() {
    canvas.addEventListener('pointerdown', e => {
        canvas.focus({ preventScroll: true });
        canvas.setPointerCapture(e.pointerId);

        if (e.pointerType !== 'mouse') {
            touches++;
        }

        pointer(POINTER_DOWN, e, e.button);
        e.preventDefault();
    });

    canvas.addEventListener('pointermove', e => {
        if (e.pointerType === 'mouse' && e.button >= 0 && e.button <= 2) {
            const held = (e.buttons & BUTTON_FLAGS[e.button]) !== 0;

            pointer(held ? POINTER_DOWN : POINTER_UP, e, e.button);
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

    canvas.addEventListener('keydown', e => {
        if (e.isComposing) {
            return;
        }

        let handled = exports.OnKeyDown(e.code || '', e.key || '', modifiers(e), e.repeat);

        if (!handled && typed(e)) {
            exports.OnText(e.key);
            handled = true;
        }

        if (handled || e.key === 'Tab') {
            e.preventDefault();
        }
    });

    canvas.addEventListener('keyup', e => {
        if (exports.OnKeyUp(e.code || '', e.key || '', modifiers(e))) {
            e.preventDefault();
        }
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
