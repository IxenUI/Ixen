let canvas = null;
let context = null;
let editor = null;
let exports = null;
let image = null;
let bytes = null;
let stale = true;
let pending = false;
let presented = false;
let touches = 0;
let apple = false;
let textActive = false;
let composing = false;
let mirror = { text: '', start: 0, end: 0, backward: false };
let overlay = null;
let rootId = -1;
let focusedId = -1;
let focusing = false;
const nodes = new Map();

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
    overlay = createOverlay();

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
    area.dataset.ixenEditor = '';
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

function createOverlay() {
    const root = document.createElement('div');

    Object.assign(root.style, {
        position: 'fixed',
        left: '0px',
        top: '0px',
        width: '0px',
        height: '0px',
        overflow: 'hidden',
        opacity: '0',
        pointerEvents: 'none',
        whiteSpace: 'nowrap',
        fontSize: '1px'
    });

    canvas.insertAdjacentElement('afterend', root);

    return root;
}

function placeOverlay() {
    const rect = canvas.getBoundingClientRect();

    overlay.style.left = `${rect.left}px`;
    overlay.style.top = `${rect.top}px`;
    overlay.style.width = `${rect.width}px`;
    overlay.style.height = `${rect.height}px`;
}

function inOverlay(element) {
    return element !== null && overlay !== null && overlay.contains(element) && element !== overlay;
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

function focusQuietly(element) {
    if (document.activeElement === element) {
        return;
    }

    focusing = true;

    try {
        element.focus({ preventScroll: true });
    } finally {
        focusing = false;
    }
}

function syncFocus() {
    textActive = exports.IsTextActive();

    if (textActive) {
        focusQuietly(editor);
        return;
    }

    if (document.activeElement === editor || !inOverlay(document.activeElement)) {
        focusQuietly(canvas);
    }
}

function ours(element) {
    return element === canvas || element === editor || element === document.body || inOverlay(element);
}

function keydown(e) {
    if (e.isComposing || e.keyCode === 229 || composing) {
        return;
    }

    if (isPaste(e)) {
        return;
    }

    let handled = exports.OnKeyDown(e.code || '', e.key || '', modifiers(e), e.repeat);

    if (!handled && e.target !== editor && typed(e)) {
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

    window.addEventListener('dragover', e => {
        if (!carriesFiles(e)) {
            return;
        }

        e.preventDefault();
        e.dataTransfer.dropEffect = e.target === canvas && exports.AcceptsFiles() ? 'copy' : 'none';
    });

    window.addEventListener('drop', e => {
        if (!carriesFiles(e)) {
            return;
        }

        e.preventDefault();

        if (e.target === canvas && exports.AcceptsFiles()) {
            dropFiles(e);
        }
    });

    for (const target of [canvas, editor, overlay]) {
        target.addEventListener('keydown', keydown);
        target.addEventListener('keyup', keyup);
    }

    overlay.addEventListener('click', e => {
        const element = e.target.closest('[data-ixen]');

        if (element !== null) {
            e.preventDefault();
            exports.OnAccessibleAction(Number(element.dataset.ixen), 0);
        }
    });

    overlay.addEventListener('focusin', e => {
        const element = e.target.closest('[data-ixen]');

        if (!focusing && element !== null && Number(element.dataset.ixen) !== focusedId) {
            exports.OnAccessibleAction(Number(element.dataset.ixen), 1);
        }
    });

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
        writeMirror();
        syncFocus();
    });

    editor.addEventListener('beforeinput', e => {
        if (composing || e.isComposing || e.inputType.startsWith('insertComposition')) {
            return;
        }

        e.preventDefault();

        switch (e.inputType) {
            case 'insertText':
            case 'insertReplacementText':
                if (e.data) {
                    exports.OnText(e.data);
                }

                break;
            case 'deleteContentBackward':
                exports.OnKeyDown('Backspace', 'Backspace', 0, false);
                break;
            case 'deleteContentForward':
                exports.OnKeyDown('Delete', 'Delete', 0, false);
                break;
        }

        syncFocus();
    });

    editor.addEventListener('input', () => {
        if (!composing) {
            writeMirror();
        }
    });

    document.addEventListener('paste', e => {
        if (!ours(document.activeElement) || document.activeElement === document.body) {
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
        stale = true;
    }

    exports.OnFrame(time, width, height, ratio);
}

export function presentRows(view, width, height, left, top, right, bottom) {
    if (stale || image === null || image.width !== width || image.height !== height) {
        return false;
    }

    const stride = width * 4;

    view.copyTo(bytes.subarray(top * stride, bottom * stride));
    context.putImageData(image, 0, 0, left, top, right - left, bottom - top);

    return true;
}

export function present(view, width, height) {
    if (image === null || image.width !== width || image.height !== height) {
        image = context.createImageData(width, height);
        bytes = new Uint8Array(image.data.buffer);
    }

    stale = false;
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

function writeMirror() {
    if (editor.value !== mirror.text) {
        editor.value = mirror.text;
    }

    if (document.activeElement === editor) {
        editor.setSelectionRange(mirror.start, mirror.end, mirror.backward ? 'backward' : 'forward');
    }
}

export function setTextInput(active, x, y, height, masked, multiline, label, text, start, end, backward) {
    if (editor === null) {
        return;
    }

    mirror = { text: active ? text : '', start, end, backward };

    if (active) {
        editor.removeAttribute('aria-hidden');
        setAttribute(editor, 'aria-label', label || null);
        setAttribute(editor, 'aria-multiline', multiline ? 'true' : null);
    } else {
        editor.setAttribute('aria-hidden', 'true');
    }

    if (!composing) {
        writeMirror();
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

        if (ours(document.activeElement)) {
            if (active) {
                focusQuietly(editor);
                writeMirror();
            } else if (document.activeElement === editor) {
                focusMirror();
            }
        }
    }
}

const STATE_FOCUSABLE = 1;
const STATE_MULTILINE = 8;
const STATE_DISABLED = 64;
const STATE_CHECKED = 128;
const STATE_SELECTED = 256;
const STATE_EXPANDED = 512;
const STATE_INVALID = 1024;
const STATE_EXPANDABLE = 2048;
const STATE_MULTISELECTABLE = 4096;
const STATE_CHECKABLE = 8192;

const ACTIONS_SELECTING = 64 | 256 | 512;

const CHECKED_ROLES = new Set(['checkbox', 'radio', 'switch', 'menuitem']);
const SELECTED_ROLES = new Set(['tab', 'option', 'treeitem', 'row', 'gridcell', 'columnheader']);
const VALUE_ROLES = new Set(['textbox']);

function setAttribute(element, name, value) {
    if (value === null || value === undefined) {
        if (element.hasAttribute(name)) {
            element.removeAttribute(name);
        }
    } else if (element.getAttribute(name) !== String(value)) {
        element.setAttribute(name, String(value));
    }
}

function setText(element, text) {
    let span = element.firstChild;

    if (!text) {
        if (span !== null && span.nodeType === Node.ELEMENT_NODE && span.dataset.ixenText !== undefined) {
            span.remove();
        }

        return;
    }

    if (span === null || span.nodeType !== Node.ELEMENT_NODE || span.dataset.ixenText === undefined) {
        span = document.createElement('span');
        span.dataset.ixenText = '';
        element.insertBefore(span, element.firstChild);
    }

    if (span.textContent !== text) {
        span.textContent = text;
    }
}

function apply(element, n) {
    const [, , role, name, description, value, shortcut, states, actions, live, x, y, w, h,
        hasRange, minimum, maximum, now, rows, columns, rowIndex, columnIndex] = n;
    const plain = role === '#text' || role === '';
    const has = flag => (states & flag) !== 0;

    setAttribute(element, 'role', plain ? null : role);
    setAttribute(element, 'aria-label', plain || !name ? null : name);
    setText(element, role === '#text' ? name : VALUE_ROLES.has(role) ? value : null);
    setAttribute(element, 'aria-level', role === 'heading' ? 2 : null);
    setAttribute(element, 'aria-description', description || null);
    setAttribute(element, 'aria-keyshortcuts', shortcut || null);
    setAttribute(element, 'aria-disabled', has(STATE_DISABLED) ? 'true' : null);
    setAttribute(element, 'aria-checked', CHECKED_ROLES.has(role) && (role !== 'menuitem' || has(STATE_CHECKABLE))
        ? (has(STATE_CHECKED) ? 'true' : 'false') : null);
    setAttribute(element, 'aria-pressed', role === 'button' && has(STATE_CHECKABLE) ? (has(STATE_CHECKED) ? 'true' : 'false') : null);
    setAttribute(element, 'aria-selected', SELECTED_ROLES.has(role) && (has(STATE_SELECTED) || (actions & ACTIONS_SELECTING) !== 0)
        ? (has(STATE_SELECTED) ? 'true' : 'false') : null);
    setAttribute(element, 'aria-expanded', has(STATE_EXPANDABLE) ? (has(STATE_EXPANDED) ? 'true' : 'false') : null);
    setAttribute(element, 'aria-invalid', has(STATE_INVALID) ? 'true' : null);
    setAttribute(element, 'aria-multiselectable', has(STATE_MULTISELECTABLE) ? 'true' : null);
    setAttribute(element, 'aria-multiline', role === 'textbox' && has(STATE_MULTILINE) ? 'true' : null);
    setAttribute(element, 'aria-valuemin', hasRange ? minimum : null);
    setAttribute(element, 'aria-valuemax', hasRange ? maximum : null);
    setAttribute(element, 'aria-valuenow', hasRange ? now : null);
    setAttribute(element, 'aria-rowcount', rows > 0 ? rows : null);
    setAttribute(element, 'aria-colcount', rows > 0 ? columns : null);
    setAttribute(element, 'aria-rowindex', rowIndex >= 0 ? rowIndex + 1 : null);
    setAttribute(element, 'aria-colindex', columnIndex >= 0 ? columnIndex + 1 : null);
    setAttribute(element, 'aria-live', live === 2 ? 'assertive' : live === 1 ? 'polite' : null);
    setAttribute(element, 'tabindex', has(STATE_FOCUSABLE) ? -1 : null);

    const style = element.style;

    style.left = `${x}px`;
    style.top = `${y}px`;
    style.width = `${w}px`;
    style.height = `${h}px`;
}

function create(id) {
    const element = document.createElement('div');

    element.dataset.ixen = String(id);
    Object.assign(element.style, { position: 'absolute', margin: '0', padding: '0', boxSizing: 'border-box', outline: 'none' });
    nodes.set(id, element);

    return element;
}

function reorder(pairs) {
    const last = new Map();

    for (let i = 0; i < pairs.length; i += 2) {
        const id = pairs[i];
        const parentId = pairs[i + 1];
        const element = nodes.get(id) || create(id);
        const parent = parentId < 0 ? overlay : nodes.get(parentId);

        if (parent === undefined) {
            continue;
        }

        const previous = last.has(parentId) ? last.get(parentId) : null;
        const first = parent.firstChild !== null && parent.firstChild.dataset && parent.firstChild.dataset.ixenText !== undefined
            ? parent.firstChild.nextSibling : parent.firstChild;
        const wanted = previous === null ? first : previous.nextSibling;

        if (element.parentNode !== parent || (previous === null ? element !== first : element.previousSibling !== previous)) {
            parent.insertBefore(element, wanted === element ? element.nextSibling : wanted);
        }

        last.set(parentId, element);
    }
}

function focusMirror() {
    const element = nodes.get(focusedId);

    if (element !== undefined && element.hasAttribute('tabindex')) {
        focusQuietly(element);
    } else if (inOverlay(document.activeElement) || document.activeElement === editor) {
        focusQuietly(canvas);
    }
}

export function syncAccessibility(updates, removed, order, root, focused) {
    placeOverlay();

    for (const id of JSON.parse(removed)) {
        const element = nodes.get(id);

        if (element !== undefined) {
            element.remove();
            nodes.delete(id);
        }
    }

    const changed = JSON.parse(updates);

    for (const n of changed) {
        apply(nodes.get(n[0]) || create(n[0]), n);
    }

    if (order !== null) {
        reorder(JSON.parse(order));
    }

    rootId = root;

    const moved = focused !== focusedId;

    focusedId = focused;

    if (moved && ours(document.activeElement) && !exports.IsTextActive()) {
        focusMirror();
    }
}

const PREFERENCE_QUERIES = ['(prefers-reduced-motion: reduce)', '(prefers-contrast: more)', '(forced-colors: active)'];
const SYSTEM_COLORS = ['Canvas', 'CanvasText', 'ButtonFace', 'ButtonText', 'Highlight', 'HighlightText', 'GrayText'];
let watchingPreferences = false;

function hexOf(css) {
    const parts = css.match(/\d+(\.\d+)?/g);

    if (parts === null || parts.length < 3) {
        return '';
    }

    return '#' + parts.slice(0, 3).map(p => Math.round(Number(p)).toString(16).padStart(2, '0')).join('').toUpperCase();
}

function systemColors() {
    const probe = document.createElement('div');

    probe.style.display = 'none';
    document.body.appendChild(probe);

    const colors = SYSTEM_COLORS.map(name => {
        probe.style.color = name;
        return hexOf(getComputedStyle(probe).color);
    });

    probe.remove();

    return colors;
}

export function preferences() {
    if (!watchingPreferences) {
        watchingPreferences = true;

        for (const query of PREFERENCE_QUERIES) {
            matchMedia(query).addEventListener('change', () => exports.OnPreferences());
        }
    }

    const flags = PREFERENCE_QUERIES.map(query => matchMedia(query).matches ? '1' : '0');
    const colors = flags[2] === '1' ? systemColors() : [];

    return flags.concat(colors).join('|');
}

export function isOnline() {
    return navigator.onLine !== false;
}

export function watchNetwork() {
    window.addEventListener('online', () => exports.OnNetwork());
    window.addEventListener('offline', () => exports.OnNetwork());}

function routeOfHash() {
    const hash = location.hash;

    if (!hash.startsWith('#/')) {
        return '';
    }

    try {
        return decodeURI(hash.slice(1));
    } catch {
        return hash.slice(1);
    }
}

export function historyStart() {
    window.addEventListener('popstate', e => {
        const position = e.state && typeof e.state.ixen === 'number' ? e.state.ixen : -1;

        exports.OnHistory(position, routeOfHash());
    });

    return routeOfHash();
}

export function historyWrite(url, position, push) {
    const state = { ixen: position };

    if (push) {
        history.pushState(state, '', url);
    } else {
        history.replaceState(state, '', url);
    }
}

export function historyGo(delta) {
    history.go(delta);
}

const files = new Map();
let nextFile = 1;

function carriesFiles(e) {
    return e.dataTransfer !== null && Array.from(e.dataTransfer.types || []).includes('Files');
}

async function dropFiles(e) {
    const [x, y] = point(e);
    const list = Array.from(e.dataTransfer.files || []);
    const dropped = [];

    for (const file of list) {
        const id = nextFile++;

        files.set(id, { name: file.name, bytes: new Uint8Array(await file.arrayBuffer()) });
        dropped.push([id, file.name, file.size]);
    }

    if (dropped.length > 0) {
        exports.OnDropFiles(x, y, JSON.stringify(dropped));
    }
}

export function pickFiles(accept, multiple) {
    return new Promise(resolve => {
        const input = document.createElement('input');

        input.type = 'file';
        input.multiple = multiple;
        input.style.display = 'none';

        if (accept) {
            input.accept = accept;
        }

        let settled = false;
        const settle = async list => {
            if (settled) {
                return;
            }

            settled = true;
            input.remove();

            const picked = [];

            for (const file of list) {
                const id = nextFile++;

                files.set(id, { name: file.name, bytes: new Uint8Array(await file.arrayBuffer()) });
                picked.push([id, file.name, file.size]);
            }

            resolve(JSON.stringify(picked));
        };

        input.addEventListener('change', () => settle(Array.from(input.files || [])));
        input.addEventListener('cancel', () => settle([]));
        document.body.appendChild(input);
        input.click();
    });
}

export async function pickSave(name, accept) {
    const id = nextFile++;

    if (typeof window.showSaveFilePicker === 'function') {
        try {
            const options = { suggestedName: name };

            if (accept) {
                options.types = [{ description: name, accept: { 'application/octet-stream': accept.split(',') } }];
            }

            const handle = await window.showSaveFilePicker(options);

            files.set(id, { name: handle.name, handle });

            return JSON.stringify([id, handle.name]);
        } catch (error) {
            if (error && error.name === 'AbortError') {
                return '';
            }
        }
    }

    files.set(id, { name, download: true });

    return JSON.stringify([id, name]);
}

export function fileSize(id) {
    const file = files.get(id);

    return file && file.bytes ? file.bytes.length : -1;
}

export function fileRead(id, view) {
    view.set(files.get(id).bytes);
}

export function fileWrite(id, view) {
    const file = files.get(id);

    if (file === undefined) {
        return;
    }

    const bytes = view.slice();

    file.bytes = bytes;

    if (file.handle) {
        file.handle.createWritable()
            .then(async writable => {
                await writable.write(bytes);
                await writable.close();
            })
            .catch(error => console.error('ixen: saving failed', error));
        return;
    }

    const url = URL.createObjectURL(new Blob([bytes]));
    const anchor = document.createElement('a');

    anchor.href = url;
    anchor.download = file.name;
    anchor.style.display = 'none';
    document.body.appendChild(anchor);
    anchor.click();
    anchor.remove();
    setTimeout(() => URL.revokeObjectURL(url), 60000);
}

export function writeClipboard(text) {
    if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(text).catch(() => { });
    }
}
