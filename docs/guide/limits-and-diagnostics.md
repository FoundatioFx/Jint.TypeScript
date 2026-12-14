# Limits and diagnostics

## Source locations

AST ranges and diagnostics refer to the original UTF-16 source. Lines are one-based and columns zero-based. Type erasure does not alter line endings or offsets.

Binding identifiers retain the span of their runtime name; parent nodes span the surrounding original syntax, including erased annotations between runtime children.

Parse failures throw `TypeScriptParseException`, whose `Code`, `Description`, `Index` and `Position` identify the failure in the original source. See [Unsupported syntax](./unsupported-syntax.md#diagnostics) for codes that have specific guidance.

## Parser limits

`TypeScriptOptions` bounds every parse:

| Option | Default |
| --- | --- |
| `MaxSourceLength` | 1,000,000 UTF-16 code units |
| `MaxNodeCount` | 100,000 constructed AST nodes |
| `MaxTokenCount` | 500,000 token steps |
| `MaxTypeDepth` | 64 |
| `MaxSyntaxDepth` | 256 |

```csharp
var compiler = new TypeScriptCompiler(new TypeScriptOptions
{
    MaxSourceLength = 100_000,
    MaxAstDepth = 128
});
```

## Preparation depth

`PrepareScript` and `PrepareModule` additionally check AST depth iteratively before entering Jint's recursive visitors. `MaxAstDepth` defaults to 256 and can be lowered (valid range 1–256).

::: warning
A long, flat member/operator chain can parse successfully but fail preparation with `AstDepthLimit`.
:::

Module loading has its own file-count and total-source limits; see [Loader limits](./modules.md#loader-limits).

## Cancellation

Cancellation is checked on entry, periodically during token processing and depth validation, and before Jint preparation. Cancellation throws `OperationCanceledException`.

Cancellation is cooperative, not a hard time limit within a single token or Jint's preparation pass. Apply Jint execution constraints separately.

## Script semantics

Scripts follow Jint's usual script mode, with top-level return enabled and no implicit strict directive. Set `Strict = true`, use `"use strict"`, or parse a module for strict semantics.

`StaticAnalysis`, `FoldConstants`, `CompileRegex` and `RegexTimeout` are configurable on `TypeScriptOptions`.

No function source text or referenced-global collection is supplied through the AST preparation path; function `toString()` follows Jint's placeholder behavior.
