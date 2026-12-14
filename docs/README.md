# Jint.TypeScript Documentation

VitePress source for the Jint.TypeScript documentation site.

## Run locally

```powershell
cd docs
npm install
npm run playground:build
npm run dev
```

Available at `http://localhost:5173/`. `playground:build` builds the sample's Monaco frontend in its site mode and publishes Jint.TypeScript compiled to WebAssembly into `public/playground-app/` (ignored by Git). It needs the .NET SDK from `global.json` and Node 22.12+; no WebAssembly workload is required. Rerun it after changing the library, the sample's runner or examples, or the frontend.

## Build

```powershell
npm run playground:build
npm run build
```

Output: `docs/.vitepress/dist`.

## Structure

- `index.md` — home hero
- `guide/*.md` — guide pages
- `playground.md` — the playground page, which frames `public/playground-app/`
- `.vitepress/config.ts` — navigation, theme, search
- `.vitepress/theme/` — the playground frame component
- `scripts/build-playground.mjs` — builds the in-browser playground

The other Markdown files in `docs/` are engineering notes read on GitHub; `config.ts` excludes them from the site.

Deployed via `.github/workflows/docs.yml` on pushes to `main` and version tags.
