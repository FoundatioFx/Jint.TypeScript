// The Jint.TypeScript worker of the documentation site's playground. The page
// (samples/Jint.TypeScript.Sample/ClientApp/src/runtime.ts) creates it as a module worker, keeps it for every run,
// and terminates it to stop a run that does not stop by itself.
//
// Page -> worker: { type: "examples", id } or { type: "run", id, request }
// Worker -> page: { type: "ready", version, bootMs } once, { type: "fatal", message } if .NET cannot start,
//                 { type: "done", id, result, fatal }. fatal is true when the .NET runtime itself failed, and the page
//                 then replaces the worker.
const started = performance.now();
// The page appends ?v=<build> to this script's URL; dotnet.js gets the same, so that a new deployment is not loaded
// half from the cache. The other assets are verified against the hashes dotnet.js carries.
const { dotnet } = await import("./_framework/dotnet.js" + new URL(import.meta.url).search);

const exportsPromise = (async () => {
  const runtime = await dotnet.create();
  const assemblyExports = await runtime.getAssemblyExports(runtime.getConfig().mainAssemblyName);
  return assemblyExports.Jint.TypeScript.Playground.PlaygroundExports;
})();

// When an assembly download fails, dotnet.create() never settles; the failure is only an unhandled rejection.
const reportStartFailure = event => postMessage({ type: "fatal", message: String(event.reason?.message ?? event.reason) });
self.addEventListener("unhandledrejection", reportStartFailure);
exportsPromise.then(() => self.removeEventListener("unhandledrejection", reportStartFailure), () => {});

exportsPromise.then(
  exports => postMessage({ type: "ready", version: JSON.parse(exports.Version()), bootMs: Math.round(performance.now() - started) }),
  error => postMessage({ type: "fatal", message: String(error?.message ?? error) }));

// Requests are serialized: the page sends one run at a time, and a queue keeps that true if it does not.
let queue = Promise.resolve();

self.onmessage = ({ data }) => {
  if (data?.type !== "run" && data?.type !== "examples") {
    return;
  }

  queue = queue.then(async () => {
    const exports = await exportsPromise;
    let result;
    let fatal = false;
    try {
      result = JSON.parse(data.type === "examples" ? exports.Examples() : await exports.Run(JSON.stringify(data.request)));
    } catch (error) {
      // Run reports every script failure as a result, so this is the .NET runtime itself failing.
      fatal = true;
      result = { success: false, result: null, logs: [], elapsedMilliseconds: 0,
        diagnostic: { code: "PlaygroundFailure", message: "The playground failed: " + String(error?.message ?? error) } };
    }
    postMessage({ type: "done", id: data.id, result, fatal });
  });
};
