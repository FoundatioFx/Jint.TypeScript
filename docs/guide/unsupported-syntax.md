# Unsupported syntax

Jint.TypeScript supports erasable TypeScript syntax only. Features requiring generated runtime code, such as enums, namespaces and constructor parameter properties, are unsupported. The full list of excluded forms is in [Supported syntax](./supported-syntax.md#out-of-scope).

## Diagnostics

Recognized unsupported declaration forms produce actionable `TypeScriptParseException` diagnostics:

- `Code` identifies the failure.
- `Description` contains the message without a location.
- `Index` and `Position` refer to the original TypeScript source.

The [Playground](./playground.md) displays the same diagnostics, including failures in imported files.

| Code | Guidance |
| --- | --- |
| `UnsupportedEnum` | Regular, `const`, and ambient enum declarations are unsupported. Use an `as const` object and a union type. |
| `UnsupportedNamespace` | Replace namespaces or ambient module blocks with separate files and ES module imports/exports. |
| `UnsupportedParameterProperty` | Declare the field separately and assign it explicitly in the constructor. |
| `UnsupportedAmbientClass` | Describe a host value using an interface and `declare const`, or keep the ambient class in an editor-only `.d.ts` file. |
| `UnsupportedComputedTypeKey` | Use a named symbol, qualified name or literal key instead of an expression in a type member. |
| `ModuleSyntaxInScript` | Pass import/export declarations to `ParseModule` or `PrepareModule`. |

These diagnostics recognize specific grammar contexts rather than scanning for keywords. Malformed or ambiguous neighboring syntax may still produce an ordinary syntax error. Unsupported declarations must be in a supported declaration position; an enum in an invalid single-statement `if` body, for example, can retain its ordinary syntax error.

::: tip
Monaco's `erasableSyntaxOnly` checks complement these messages but do not guarantee compatibility with every supported parser form.
:::

## Enum alternative

For a set of named constants, this supported pattern provides TypeScript completion and a value type:

```ts
const Status = { Ready: "ready", Done: "done" } as const;
type Status = typeof Status[keyof typeof Status];

function isDone(status: Status): boolean {
    return status === Status.Done;
}

isDone(Status.Done); // true
```

The object exists at runtime; its type declaration and assertions erase. This pattern is also described in the [TypeScript enum handbook](https://www.typescriptlang.org/docs/handbook/enums.html#objects-vs-enums).

::: warning
This pattern does not provide numeric enums' automatic numbering or reverse mappings; assign numeric values explicitly if needed. `as const` supplies editor checks; it does not freeze the object at runtime.
:::

The playground's webhook normalization example uses this pattern for a `Severity` object.

## Parameter properties

Instead of a constructor parameter property, declare the field and assign it in the constructor:

```ts
class Customer {
    readonly name: string;

    constructor(name: string) {
        this.name = name;
    }
}
```
