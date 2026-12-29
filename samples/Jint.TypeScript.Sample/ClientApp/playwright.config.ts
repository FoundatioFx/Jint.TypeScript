import { defineConfig } from '@playwright/test';

// The default suite runs the ASP.NET sample. PLAYGROUND_SITE=1 runs it against the documentation site instead, built
// by `npm run playground:build` and `npm run build` in docs/, where scripts run in WebAssembly in the browser.
const site = !!process.env.PLAYGROUND_SITE;
// Another checkout or a stale build may already be listening on the default port, and a health check cannot tell
// them apart. Set PLAYGROUND_PORT to use another port, and PLAYGROUND_REUSE_SERVER=1 to test a server you started.
const port = Number(process.env.PLAYGROUND_PORT) || (site ? 4174 : 5178);
const reuseExistingServer = !!process.env.PLAYGROUND_REUSE_SERVER;

export default defineConfig({
    testDir: './tests', testMatch: '**/*.spec.ts', fullyParallel: false, timeout: 30_000,
    use: { baseURL: site ? `http://localhost:${port}/playground-app/` : `http://localhost:${port}`, viewport: { width: 1440, height: 950 }, trace: 'retain-on-failure' },
    webServer: site
        ? { command: `npm run preview --prefix ../../../docs -- --port ${port} --strictPort`, url: `http://localhost:${port}/playground-app/runtime/worker.js`, reuseExistingServer, timeout: 60_000 }
        : { command: `dotnet run --project .. -c Release -f net10.0 --no-build --no-restore -- --urls http://localhost:${port}`, url: `http://localhost:${port}/api/health`, reuseExistingServer, timeout: 60_000 }
});
