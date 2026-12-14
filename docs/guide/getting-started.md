# Getting started

## Install

Jint.TypeScript is published as a preview package. The public Foundatio Feedz feed allows anonymous restore. Add it alongside Jint's preview feed and NuGet.org:

```powershell
dotnet nuget add source https://f.feedz.io/foundatio/foundatio/nuget/index.json --name Foundatio
dotnet nuget add source https://f.feedz.io/sebastienros/jint/nuget/index.json --name Jint-preview
dotnet add package Jint.TypeScript --prerelease
```

If these sources already exist, reuse them. Pin the selected preview version in your project and lockfile for reproducible builds.

::: tip Package source mapping
If your application uses package source mapping, map `Jint.TypeScript` to `Foundatio`, `Jint` to `Jint-preview`, and other dependencies to NuGet.org.
:::

Alternatively, download `nuget-packages` from a successful [Build workflow](https://github.com/FoundatioFx/Jint.TypeScript/actions/workflows/build.yml) run and extract the `.nupkg` into a local NuGet source. Jint's preview feed is still required. The GitHub Packages mirror is at `https://nuget.pkg.github.com/foundatiofx/index.json`; restoring from it requires GitHub authentication as described in [GitHub's NuGet registry documentation](https://docs.github.com/en/packages/working-with-a-github-packages-registry/working-with-the-nuget-registry).

The current Jint dependency is a preview, so consumers need Jint's preview feed while that dependency is unavailable from NuGet.org.

## Run your first script

Prepare a rule and pass in your application data:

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

The `interface` and `declare const` declarations exist only for your editor; they are erased and create no runtime bindings. `order` is supplied by the host through `SetValue`.

## Running on Jint

- `PrepareScript` and `PrepareModule` return Jint's `Prepared<T>`. Reuse `rule` for subsequent orders without parsing it again.
- `ParseScript` and `ParseModule` return actual `Acornima.Ast.Script` and `Acornima.Ast.Module` objects if you need the AST itself.
- `TypeScriptCompiler` is thread-safe; share one instance and cache prepared scripts. Jint engines retain their usual concurrency restrictions.
- Invalid or unsupported syntax throws `TypeScriptParseException` with a `Code` and a location in the original source. See [Unsupported syntax](./unsupported-syntax.md) and [Limits and diagnostics](./limits-and-diagnostics.md).
- Configure parser limits and preparation settings with `TypeScriptOptions`: `new TypeScriptCompiler(new TypeScriptOptions { Strict = true })`.

::: warning
Types are not checked at runtime. Type-check scripts with your editor or `tsc`, and configure Jint execution constraints (such as statement, memory and time limits) on the engine separately.
:::

## Next steps

- Try it without installing anything in the [Playground](/playground).
- Split scripts into files with `import`/`export`: see [Modules](./modules.md).
- Check which TypeScript forms are accepted: see [Supported syntax](./supported-syntax.md).
