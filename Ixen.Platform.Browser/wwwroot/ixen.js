let canvas = null;
let context = null;
let exports = null;
let image = null;
let bytes = null;
let pending = false;
let presented = false;

export async function attach(id) {
    canvas = document.getElementById(id);
    context = canvas.getContext('2d');

    const runtime = globalThis.getDotnetRuntime(0);
    const assembly = await runtime.getAssemblyExports('Ixen.Platform.Browser');

    exports = assembly.Ixen.Platform.Browser.BrowserExports;

    new ResizeObserver(() => requestFrame()).observe(canvas);
    watchRatio();
    requestFrame();
}

function watchRatio() {
    const query = matchMedia(`(resolution: ${window.devicePixelRatio}dppx)`);

    query.addEventListener('change', () => {
        watchRatio();
        requestFrame();
    }, { once: true });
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
