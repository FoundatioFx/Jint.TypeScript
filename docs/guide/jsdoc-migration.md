# JSDoc migration

## Run existing JavaScript

The native parser accepts ordinary JavaScript, including JSDoc comments, without requiring type annotations. Existing scripts can use it before types are added.

::: warning Validate when switching parsers
TypeScript's interpretation of ambiguous expressions can differ from JavaScript. For example, `f<number>(42)` is a generic call in TypeScript. See [explicit type arguments](./supported-syntax.md#type-arguments).
:::

## Editor typing is separate from execution

In Monaco's TypeScript mode, JSDoc type tags such as `@param`, `@type` and `@typedef` do not supply types. Allowing implicit `any` only suppresses missing-annotation errors; it does not preserve JSDoc IntelliSense. See the [TypeScript JSDoc reference](https://www.typescriptlang.org/docs/handbook/jsdoc-supported-types.html).

Applications that depend on JSDoc typings should keep existing scripts in JavaScript editor mode and offer TypeScript mode when users are ready to replace those typings with annotations. Both can execute through the native parser.

## Convert scripts in the playground

The [Playground](./playground.md)'s **JSDoc → TypeScript** example demonstrates a single action that converts supported annotations and imports, then switches a file to TypeScript mode:

- The example's JavaScript files start unchanged in JavaScript editor mode, where JSDoc annotations provide real IntelliSense and type checking.
- **Convert to TypeScript** adds annotations, converts supported typedefs, renames the file to `.ts`, updates imports (including JSDoc import types), and switches the editor mode. JavaScript and TypeScript files work together at each step, and **Run** produces the same result throughout.
- **Undo conversion** restores the last conversion's files, imports, entry point and JavaScript mode.

Conversion uses the TypeScript library already bundled with Monaco. It checks the converted workspace and compares the emitted JavaScript AST with the original before applying any edits. Existing type errors must be fixed first; missing annotations are not replaced with `any`.

The converter supports common parameters, optional/default/rest parameters, returns, variables, generics and typedefs. It refuses unsupported JSDoc forms such as callbacks, casts, inheritance annotations and some adjacent typedef/type comment blocks. Unsupported or incomplete conversions leave the original source unchanged.

::: info
This is a migration sample with a bounded set of supported forms, not a complete JavaScript-to-TypeScript migration tool. See the [sample README](https://github.com/FoundatioFx/Jint.TypeScript/blob/main/samples/Jint.TypeScript.Sample/README.md#convert-existing-jsdoc-scripts) for details.
:::
