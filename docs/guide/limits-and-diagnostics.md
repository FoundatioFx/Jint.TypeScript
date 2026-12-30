# Limits and diagnostics

## Source locations

AST ranges and diagnostics refer to the original UTF-16 source. Lines are one-based and columns zero-based. Type erasure does not alter line endings or offsets.

Binding identifiers retain the span of their runtime name; parent nodes span the surrounding original syntax, including erased annotations between runtime children.

Parse failures throw `TypeScriptParseException`, whose `Code`, `Description`, `Index` and `Position` identify the failure in the original source. See [Unsupported syntax](./unsupported-syntax.md#diagnostics) for codes that have specific guidance.

## Parser limits

`TypeScriptOptions` bounds every parse:

| Option | Default | `Code` when exceeded |
| --- | --- | --- |
| `MaxSourceLength` | 1,000,000 UTF-16 code units | `SourceLimit` |
| `MaxNodeCount` | 100,000 constructed AST nodes | `NodeLimit` |
| `MaxTokenCount` | 500,000 token steps | `TokenLimit` |
| `MaxTypeDepth` | 64 | `TypeDepthLimit` |
| `MaxSyntaxDepth` | 256 | `SyntaxDepthLimit` |
| `MaxAstDepth` | 256 (see [Preparation depth](#preparation-depth)) | `AstDepthLimit` |

Exceeding a limit throws `TypeScriptParseException` with the code shown.

```csharp
var compiler = new TypeScriptCompiler(new TypeScriptOptions
{
    MaxSourceLength = 100_000,
    MaxAstDepth = 128
});
```

## Preparation depth

`PrepareScript` and `PrepareModule` additionally check AST depth iteratively before entering Jint's recursive visitors. `MaxAstDepth` defaults to 256.

::: warning
A long, flat member/operator chain can parse successfully but fail preparation with `AstDepthLimit`.
:::

Raise `MaxAstDepth` for generated scripts with long operator chains, such as a concatenation of several hundred parts. Above 256, Jint decides what it can prepare on the current thread's stack and refuses the rest, which is also reported as `AstDepthLimit`. Jint itself caps member and call chains at 256 levels. A script prepared on a large stack can still be refused with Jint's `ScriptPreparationException` when it later runs on a thread with a smaller one.

Module loading has its own file-count and total-source limits; see [Loader limits](./modules.md#loader-limits).

## Cancellation

Cancellation is checked on entry, periodically during token processing and depth validation, and before Jint preparation. Cancellation throws `OperationCanceledException`.

Cancellation is cooperative, not a hard time limit within a single token or Jint's preparation pass. Apply Jint execution constraints separately.

## Script semantics

Scripts follow Jint's usual script mode, with top-level return enabled and no implicit strict directive. Set `Strict = true`, use `"use strict"`, or parse a module for strict semantics.

`StaticAnalysis`, `FoldConstants` and `RegexTimeout` are configurable on `TypeScriptOptions`.

::: warning
Jint checks its statement, memory and time constraints between statements, so a single regular expression that backtracks heavily can run past them, up to Jint's default regex timeout. When scripts are untrusted, set a short `RegexTimeout` here and `Constraints.RegexTimeout` on the engine options.
:::

No function source text or referenced-global collection is supplied through the AST preparation path; function `toString()` follows Jint's placeholder behavior.
