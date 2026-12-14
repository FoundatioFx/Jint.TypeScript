# What is Jint.TypeScript?

Jint.TypeScript brings TypeScript scripting to .NET applications. Let users customize business rules, validate data, and automate workflows with TypeScript, then run their scripts inside your application with [Jint](https://github.com/sebastienros/jint).

It is a native C# TypeScript parser. It parses a supported subset of TypeScript, erases the types, and hands official [Acornima](https://github.com/adams85/acornima) JavaScript ASTs to Jint for execution.

## Why use it?

- **A better editing experience.** Use interfaces, generics, and type annotations for IntelliSense, navigation, and type checking in your editor.
- **Native .NET execution.** Parse TypeScript in C# with no Node.js runtime or JavaScript transpiler in the execution path.
- **Reusable scripts and modules.** Prepare scripts once for repeated execution and load imports from a directory or virtual files. See [Modules](./modules.md).
- **Incremental adoption.** Run existing JavaScript scripts and add TypeScript annotations as you go. See [JSDoc migration](./jsdoc-migration.md).

## How it works

1. `TypeScriptCompiler` parses TypeScript source with a parser built on Acornima, with a focused fork for TypeScript grammar.
2. Type syntax is erased as the grammar is consumed. There is no character-level stripping, no second TypeScript AST, and no JavaScript-hosted compiler.
3. The result is an actual `Acornima.Ast.Script` or `Acornima.Ast.Module`, or a Jint `Prepared<T>` ready for repeated execution.
4. Jint executes the prepared JavaScript AST. AST ranges and diagnostics refer to the original TypeScript source.

Read [how it differs from Acornima](https://github.com/FoundatioFx/Jint.TypeScript/blob/main/docs/acornima-comparison.md) and the [performance measurements](https://github.com/FoundatioFx/Jint.TypeScript/blob/main/docs/performance.md) for engineering details.

## Current status

::: warning Experimental
Jint.TypeScript targets .NET 8 and .NET 10 with Jint 5 previews. Packages are prereleases.
:::

- **Erasure only.** Supports erasable TypeScript syntax. Features requiring generated runtime code, such as enums, namespaces and constructor parameter properties, are unsupported. See [Unsupported syntax](./unsupported-syntax.md) for alternatives.
- **No type checking.** Types are checked by your editor or `tsc`, not at runtime. No symbol resolution, declaration-file loading, runtime validation, or downlevel JavaScript emission occurs.
- **A bounded subset.** This is a bounded syntax/erasure implementation, not a type checker or a full validator for every TypeScript production. See [Supported syntax](./supported-syntax.md).
- **Runtime strings stay JavaScript.** Source strings passed to `eval`, `Function`, or ordinary Jint source APIs are not intercepted.

## Next steps

- [Getting started](./getting-started.md): install the package and run a first script.
- [Playground](./playground.md): try it in your browser.
