import { defineConfig } from 'vite';

// `npm run build` builds the ASP.NET sample's frontend into ../wwwroot; it calls the sample's /api endpoints.
// `npm run build:site` (mode "site") builds a static copy for the documentation site that runs scripts with
// Jint.TypeScript compiled to WebAssembly instead. Relative asset URLs let the site serve it from any folder.
export default defineConfig(({ mode }) => mode === 'site'
    ? {
        base: './',
        build: { outDir: process.env.PLAYGROUND_SITE_OUT_DIR ?? 'dist-site', emptyOutDir: true }
    }
    : {
        build: { outDir: '../wwwroot', emptyOutDir: true },
        server: { proxy: { '/api': 'http://127.0.0.1:5178' } }
    });
