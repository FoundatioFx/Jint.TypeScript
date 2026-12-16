# Jint.TypeScript

![Foundatio](https://raw.githubusercontent.com/FoundatioFx/Foundatio/master/media/foundatio-dark-bg.svg#gh-dark-mode-only "Foundatio")![Foundatio](https://raw.githubusercontent.com/FoundatioFx/Foundatio/master/media/foundatio.svg#gh-light-mode-only "Foundatio")

[![Build status](https://github.com/FoundatioFx/Jint.TypeScript/workflows/Build/badge.svg)](https://github.com/FoundatioFx/Jint.TypeScript/actions)
[![feedz.io](https://img.shields.io/endpoint?url=https%3A%2F%2Ff.feedz.io%2Ffoundatio%2Ffoundatio%2Fshield%2FJint.TypeScript%2Flatest)](https://f.feedz.io/foundatio/foundatio/packages/Jint.TypeScript/latest/download)
[![Discord](https://img.shields.io/discord/715744504891703319)](https://discord.gg/6HxgFCx)

**TypeScript scripting for .NET applications.** Let users customize business rules, validate data and automate workflows in TypeScript, then run their scripts inside your application with [Jint](https://github.com/sebastienros/jint). TypeScript is parsed natively in C#, with no Node.js runtime or JavaScript transpiler in the execution path.

**[▶ Try it in the playground](https://typescript.foundatio.dev/playground)** · **[Getting Started](https://typescript.foundatio.dev/guide/getting-started)** · **[Docs](https://typescript.foundatio.dev/)**

![TypeScript IntelliSense for the imported Quote interface, with execution results and host logs in the playground](https://raw.githubusercontent.com/FoundatioFx/Jint.TypeScript/main/docs/images/playground-intellisense.png)

## 🧾 A business rule in a few lines

Script authors get interfaces and type checking in their editor. Your application prepares the script once and runs it against its own data:

```csharp
using Jint;
using Jint.TypeScript;

var compiler = new TypeScriptCompiler();
var rule = compiler.PrepareScript("""
    interface Order { subtotal: number; preferredCustomer: boolean; }
    declare const order: Order;

    order.preferredCustomer || order.subtotal >= 100 ? 0 : 5;
    """, "shipping.ts");

var order = new { subtotal = 75, preferredCustomer = false };
var shippingCost = new Engine().SetValue("order", order).Evaluate(rule).AsNumber(); // 5
```

Reuse `rule` for later orders without parsing it again.

## ✨ Features

- ✍️ **A better editing experience**: interfaces, generics and type annotations give script authors IntelliSense, navigation and type checking. See [What is Jint.TypeScript?](https://typescript.foundatio.dev/guide/what-is-jint-typescript)
- ⚙️ **Native .NET execution**: types are erased as the C# parser reads the source, and Jint runs the resulting standard Acornima AST.
- ♻️ **Prepare once, run often**: prepare a script or module once and execute it in fresh engines without parsing it again.
- 📦 **Modules and imports**: load imports from a directory or from in-memory files, with bounded loaders and prepared-code caching. See [Modules](https://typescript.foundatio.dev/guide/modules).
- 🔁 **Incremental adoption**: existing JavaScript keeps running. Add annotations as you go, or convert supported JSDoc to TypeScript. See [JSDoc Migration](https://typescript.foundatio.dev/guide/jsdoc-migration).
- 📍 **Original locations**: parse errors and runtime stack locations point at the TypeScript source, with resource limits and cooperative cancellation. See [Limits and Diagnostics](https://typescript.foundatio.dev/guide/limits-and-diagnostics).
- 🧭 **Clear boundaries**: erasable syntax only. Enums, runtime namespaces and parameter properties are rejected with clear errors and documented alternatives. See [Supported](https://typescript.foundatio.dev/guide/supported-syntax) and [Unsupported Syntax](https://typescript.foundatio.dev/guide/unsupported-syntax).

## 🚀 Get Started

Jint.TypeScript is in preview and depends on a Jint 5 preview, so it isn't on NuGet.org yet. Add the Foundatio and Jint preview feeds, then install the package:

```bash
dotnet nuget add source https://f.feedz.io/foundatio/foundatio/nuget/index.json --name Foundatio
dotnet nuget add source https://f.feedz.io/sebastienros/jint/nuget/index.json --name Jint-preview
dotnet add package Jint.TypeScript --prerelease
```

If you use package source mapping, map `Jint.TypeScript` to `Foundatio`, `Jint` to `Jint-preview` and everything else to NuGet.org:

```xml
<configuration>
    <packageSources>
        <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
        <add key="Foundatio" value="https://f.feedz.io/foundatio/foundatio/nuget/index.json" />
        <add key="Jint-preview" value="https://f.feedz.io/sebastienros/jint/nuget/index.json" />
    </packageSources>
    <packageSourceMapping>
        <packageSource key="Foundatio"><package pattern="Jint.TypeScript" /></packageSource>
        <packageSource key="Jint-preview"><package pattern="Jint" /></packageSource>
        <packageSource key="nuget.org"><package pattern="*" /></packageSource>
    </packageSourceMapping>
</configuration>
```

Split scripts into files and import them:

```csharp
var compiler = new TypeScriptCompiler();
var loader = new TypeScriptModuleLoader(new Dictionary<string, string>
{
    ["main.ts"] = "import { n } from './value.ts'; export const answer: number = n + 2;",
    ["value.ts"] = "export const n: number = 40;"
}, compiler);
var engine = new Engine(options => options.UseModules(loader));
var answer = engine.Modules.Import("./main.ts").Get("answer"); // 42
```

**👉 [Getting Started Guide](https://typescript.foundatio.dev/guide/getting-started)**: install, run your first script and handle errors.

**📖 [Complete Documentation](https://typescript.foundatio.dev/)**

**Experimental:** targets .NET 8 and .NET 10. Types are checked by your editor or `tsc`, not at runtime. Features that need generated runtime code, such as enums and constructor parameter properties, are unsupported.

## 🧪 Playground

The [playground](https://typescript.foundatio.dev/playground) runs Jint.TypeScript compiled to WebAssembly in your browser, with nothing to install. Edit multiple files with TypeScript IntelliSense, import helpers and run pricing, validation, webhook and JSDoc migration examples against JSON input. The same playground runs locally as an [ASP.NET sample](https://github.com/FoundatioFx/Jint.TypeScript/blob/main/samples/Jint.TypeScript.Sample/README.md).

## 🧠 Using with AI assistants

[`llms.txt`](https://typescript.foundatio.dev/llms.txt) and [`llms-full.txt`](https://typescript.foundatio.dev/llms-full.txt) give coding assistants the docs in a form they can read. Every page also has a Markdown version.

## 🤝 Contributing

Contributions are welcome! [AGENTS.md](https://github.com/FoundatioFx/Jint.TypeScript/blob/main/AGENTS.md) covers setup, validation and the parser rules. The engineering notes cover [maintenance](https://github.com/FoundatioFx/Jint.TypeScript/blob/main/docs/maintenance.md), [upstream updates](https://github.com/FoundatioFx/Jint.TypeScript/blob/main/docs/upstream-updates.md), [performance](https://github.com/FoundatioFx/Jint.TypeScript/blob/main/docs/performance.md) and [how the parser differs from Acornima](https://github.com/FoundatioFx/Jint.TypeScript/blob/main/docs/acornima-comparison.md).

## 🔗 Related Projects

- **[Jint](https://github.com/sebastienros/jint)**: the JavaScript interpreter that runs the scripts
- **[Acornima](https://github.com/adams85/acornima)**: the JavaScript parser this project's TypeScript parser is forked from
- **[Jint.Workflows](https://workflow.foundatio.dev/)**: durable workflows and AI agents as JavaScript, on Jint
- **[Foundatio](https://github.com/FoundatioFx/Foundatio)**: pluggable building blocks for distributed .NET apps

## 📄 License

Apache-2.0 License, with imported components under their own licenses. See [LICENSE](https://github.com/FoundatioFx/Jint.TypeScript/blob/main/LICENSE.txt) and [third-party notices](https://github.com/FoundatioFx/Jint.TypeScript/blob/main/THIRD-PARTY-NOTICES.txt).
