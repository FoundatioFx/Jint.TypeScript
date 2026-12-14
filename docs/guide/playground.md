# Playground

The [Playground](/playground) lets you write TypeScript and run it with Jint.TypeScript without installing anything.

## In your browser

The playground runs entirely in your browser. Jint.TypeScript and Jint are compiled to WebAssembly and execute in a Web Worker, so your scripts are not sent to a server.

- **Monaco editor with TypeScript IntelliSense:** completion, signatures, hover information and type errors across open files.
- **Multiple files with imports:** add `.ts` or `.js` files and import them with explicit relative filenames, such as `import { helper } from './lib/helper.ts'`.
- **JSON input:** edit the input passed to the entry file's exported `run(input)` function and view the returned data.
- **Host logging:** `host.Log` messages appear alongside the result.
- **Diagnostics:** parse errors point to the original file and position, including failures in imported files.
- **JSDoc conversion:** the **JSDoc → TypeScript** example converts supported JSDoc annotations to TypeScript in one action. See [JSDoc migration](./jsdoc-migration.md).

::: tip Editor checks are not execution
Monaco's bundled TypeScript service performs editor checks, including `erasableSyntaxOnly` and `verbatimModuleSyntax`. Its emitted JavaScript is never executed; user TypeScript is parsed by Jint.TypeScript. Editor checks do not guarantee every construct is supported by the bounded native parser; see [Supported syntax](./supported-syntax.md).
:::

## Run the local ASP.NET sample

The repository also contains the full playground as a local ASP.NET web app, where a .NET host parses and runs the submitted files with `TypeScriptModuleLoader`. Install the .NET 10 SDK and Node 22.12+, then run from the repository root:

```powershell
dotnet run --project samples/Jint.TypeScript.Sample -f net10.0
```

Open `http://localhost:5178`. The first build installs pinned frontend dependencies and bundles Monaco and its workers locally; no CDN is required. Use `-f net8.0` with the ASP.NET Core 8 runtime installed to run on .NET 8. The library itself does not require Node.

The sample bounds each run: 32 files, 100,000 UTF-16 units per file and 200,000 per snapshot, with statement, memory, recursion and time limits. Each run has fresh globals and module instances.

::: warning
The sample is a local developer playground, not a deployment template for executing arbitrary public submissions.
:::

See the [sample README](https://github.com/FoundatioFx/Jint.TypeScript/blob/main/samples/Jint.TypeScript.Sample/README.md) for host integration, publishing and frontend development, and [PlaygroundRunner.cs](https://github.com/FoundatioFx/Jint.TypeScript/blob/main/samples/Jint.TypeScript.Sample/PlaygroundRunner.cs) for the host code.
