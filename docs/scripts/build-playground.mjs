// Builds the playground into public/playground-app/, which VitePress copies into the site as is:
//   1. the sample's Monaco frontend in its "site" mode (samples/Jint.TypeScript.Sample/ClientApp, `npm run build:site`)
//   2. Jint.TypeScript compiled to WebAssembly (samples/Jint.TypeScript.Playground.Wasm) into its runtime/ folder.
// Run it before `npm run dev` or `npm run build`. Extra arguments are passed to `dotnet publish`.
import { spawnSync } from 'node:child_process'
import { cpSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'

const docs = resolve(fileURLToPath(new URL('..', import.meta.url)))
const repository = resolve(docs, '..')
const clientApp = join(repository, 'samples/Jint.TypeScript.Sample/ClientApp')
const project = join(repository, 'samples/Jint.TypeScript.Playground.Wasm/Jint.TypeScript.Playground.Wasm.csproj')
const target = join(docs, 'public/playground-app')
const npm = process.platform === 'win32' ? 'npm.cmd' : 'npm'
const build = process.env.GITHUB_SHA?.slice(0, 12) ?? String(Date.now())

function run(command, args, options = {}) {
  const result = spawnSync(command, args, { stdio: 'inherit', shell: process.platform === 'win32', ...options })
  if (result.status !== 0) process.exit(result.status ?? 1)
}

run(npm, ['ci', '--ignore-scripts'], { cwd: clientApp })
run(npm, ['run', 'build:site'], { cwd: clientApp, env: { ...process.env, PLAYGROUND_SITE_OUT_DIR: target, VITE_PLAYGROUND_BUILD: build } })

const output = mkdtempSync(join(tmpdir(), 'jint-typescript-playground-'))
try {
  run('dotnet', ['publish', project, '-c', 'Release', '-o', output, ...process.argv.slice(2)])
  cpSync(join(output, 'wwwroot'), join(target, 'runtime'), { recursive: true })
} finally {
  rmSync(output, { recursive: true, force: true })
}
writeFileSync(join(target, '.gitignore'), '*\n')
console.log(`Built the playground into ${target}`)
