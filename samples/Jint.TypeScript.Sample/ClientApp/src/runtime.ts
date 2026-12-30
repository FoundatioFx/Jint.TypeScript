// Where the playground's scripts run. The ASP.NET sample executes them on its server (`/api/run`); the documentation
// site has no server, so `npm run build:site` selects Jint.TypeScript compiled to WebAssembly in a Web Worker
// (samples/Jint.TypeScript.Playground.Wasm). Both use the same C# PlaygroundRunner and return the same JSON.

export type Example = { id: string; name: string; description: string; entryFile: string; files: Record<string, string>; input: unknown };
export type Diagnostic = { code: string; message: string; file?: string; line?: number; column?: number; stack?: string };
export type RunResponse = { success: boolean; result: unknown; logs: string[]; diagnostic?: Diagnostic; elapsedMilliseconds: number };
export type RunRequest = { files: Record<string, string>; entryFile: string; input: unknown };
export type RuntimeStatus = { state: 'loading' | 'ready' | 'failed'; message: string };

export interface PlaygroundRuntime {
    /** Shown while the runtime starts and after it fails. */
    onStatus: (status: RuntimeStatus) => void;
    examples(): Promise<Example[]>;
    /** Resolves with the response, or rejects with an AbortError when the signal stops the run. */
    run(request: RunRequest, signal: AbortSignal): Promise<RunResponse>;
}

class ServerRuntime implements PlaygroundRuntime {
    onStatus: (status: RuntimeStatus) => void = () => {};

    async examples() {
        const response = await fetch('/api/examples');
        if (!response.ok) throw new Error('Could not load the examples. Restart the sample and try again.');
        return await response.json() as Example[];
    }

    async run(request: RunRequest, signal: AbortSignal) {
        const response = await fetch('/api/run', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Playground': '1' },
            body: JSON.stringify(request), signal }).catch(error => {
            // A stopped run rejects with an AbortError; anything else means the request never reached the server.
            throw error instanceof TypeError ? new Error('Could not reach the sample server. Is it still running?') : error;
        });
        if (!response.ok) throw new Error(`Execution request failed (${response.status}).`);
        return await response.json() as RunResponse;
    }
}

type Versions = { typeScript: string; jint: string; runtime: string };
type Pending = { resolve: (value: unknown) => void; reject: (error: Error) => void; backstop?: ReturnType<typeof setTimeout>;
    /** A run reports the runtime's own failure as its result; anything else has no result to show it in. */
    isRun: boolean };

// The runner stops a script after two seconds of execution and three seconds overall. A script stuck between two
// constraint checks, such as a long synchronous host call, would block the worker forever; terminating the worker is
// the only way to end it, so the page allows a few more seconds and then starts a new worker.
const BACKSTOP_MS = 8000;

class WasmRuntime implements PlaygroundRuntime {
    onStatus: (status: RuntimeStatus) => void = () => {};
    private worker: Worker | undefined;
    private ready: Promise<Versions> | undefined;
    private pending = new Map<number, Pending>();
    private nextId = 1;

    private readonly workerUrl: URL;

    constructor(workerUrl: URL) { this.workerUrl = workerUrl; }

    private start() {
        if (this.ready) return this.ready;
        const worker = new Worker(this.workerUrl, { type: 'module' });
        this.worker = worker;
        this.onStatus({ state: 'loading', message: 'Starting .NET…' });
        this.ready = new Promise<Versions>((resolve, reject) => {
            worker.onmessage = ({ data }) => {
                if (data.type === 'ready') {
                    const versions = data.version as Versions;
                    this.onStatus({ state: 'ready', message: `Jint.TypeScript ${versions.typeScript} · Jint ${versions.jint} · .NET ${versions.runtime} (WebAssembly)` });
                    resolve(versions);
                } else if (data.type === 'fatal') {
                    this.fail(new Error(`.NET could not start: ${data.message}`), reject);
                } else if (data.type === 'done') {
                    const request = this.pending.get(data.id);
                    if (!request) return;
                    this.pending.delete(data.id);
                    clearTimeout(request.backstop);
                    if (data.fatal && !request.isRun) request.reject(new Error(data.result?.diagnostic?.message ?? 'The playground failed.'));
                    else request.resolve(data.result);
                    if (data.fatal) this.restart();
                }
            };
            worker.onerror = event => {
                event.preventDefault();
                this.fail(new Error(event.message || 'The playground worker could not be loaded.'), reject);
            };
        });
        // run() and examples() report a failure; this only keeps an unused rejection from being unhandled.
        this.ready.catch(() => {});
        return this.ready;
    }

    private fail(error: Error, reject: (error: Error) => void) {
        this.onStatus({ state: 'failed', message: error.message });
        reject(error);
        for (const request of this.pending.values()) { clearTimeout(request.backstop); request.reject(error); }
        this.pending.clear();
        this.worker?.terminate();
        this.worker = undefined; this.ready = undefined;
    }

    private restart() {
        this.worker?.terminate();
        this.worker = undefined; this.ready = undefined;
        for (const request of this.pending.values()) { clearTimeout(request.backstop); request.reject(new DOMException('The run was stopped.', 'AbortError')); }
        this.pending.clear();
        void this.start();
    }

    private async send<T>(message: Record<string, unknown>, signal?: AbortSignal, backstopMs?: number): Promise<T> {
        await this.start();
        if (signal?.aborted) throw new DOMException('The run was stopped.', 'AbortError');
        const id = this.nextId++;
        return new Promise<T>((resolve, reject) => {
            const request: Pending = { resolve: value => resolve(value as T), reject, isRun: message.type === 'run' };
            if (backstopMs) request.backstop = setTimeout(() => {
                this.pending.delete(id);
                resolve({ success: false, result: null, logs: [], elapsedMilliseconds: backstopMs,
                    diagnostic: { code: 'Timeout', message: `The script did not stop within ${backstopMs / 1000} seconds, so its worker was restarted.` } } as T);
                this.restart();
            }, backstopMs);
            this.pending.set(id, request);
            // Only termination stops a script that is running in the worker; the next run starts a fresh worker.
            signal?.addEventListener('abort', () => { if (this.pending.has(id)) this.restart(); }, { once: true });
            this.worker!.postMessage({ ...message, id });
        });
    }

    examples() { return this.send<Example[]>({ type: 'examples' }); }

    run(request: RunRequest, signal: AbortSignal) { return this.send<RunResponse>({ type: 'run', request }, signal, BACKSTOP_MS); }
}

export const runtimeKind = import.meta.env.MODE === 'site' ? 'wasm' : 'server';

export function createRuntime(): PlaygroundRuntime {
    if (runtimeKind === 'server') return new ServerRuntime();
    // The site build copies the WebAssembly publish output to runtime/ beside index.html. The build id keeps a new
    // deployment from loading a cached worker against new framework files.
    const url = new URL('runtime/worker.js', document.baseURI);
    url.searchParams.set('v', import.meta.env.VITE_PLAYGROUND_BUILD ?? 'dev');
    return new WasmRuntime(url);
}
