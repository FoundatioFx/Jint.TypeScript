import { defineConfig } from '@playwright/test';

// The default suite runs the ASP.NET sample. PLAYGROUND_SITE=1 runs it against the documentation site instead, built
// by `npm run playground:build` and `npm run build` in docs/, where scripts run in WebAssembly in the browser.
const site = !!process.env.PLAYGROUND_SITE;

export default defineConfig({
    testDir: './tests', testMatch: '**/*.spec.ts', fullyParallel: false, timeout: 30_000,
    use: { baseURL: site ? 'http://localhost:4174/playground-app/' : 'http://localhost:5178', viewport: { width: 1440, height: 950 }, trace: 'retain-on-failure' },
    webServer: site
        ? { command: 'npm run preview --prefix ../../../docs -- --port 4174 --strictPort', url: 'http://localhost:4174/playground-app/runtime/worker.js', reuseExistingServer: !process.env.CI, timeout: 60_000 }
        : { command: 'dotnet run --project .. -c Release -f net10.0 --no-build --no-restore', url: 'http://localhost:5178/api/health', reuseExistingServer: !process.env.CI, timeout: 60_000 }
});
