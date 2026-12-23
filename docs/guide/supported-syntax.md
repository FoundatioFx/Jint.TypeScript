# Supported syntax

Types are erased as grammar is consumed. No type checking, symbol resolution, declaration-file loading, runtime validation, or downlevel JavaScript emission occurs. A named type can come from an editor's external `.d.ts` file; this parser does not need that declaration to execute the script.

::: warning
This is a bounded syntax/erasure implementation, not a type checker or a full validator for every TypeScript production. Forms not listed here may be rejected; see [Unsupported syntax](./unsupported-syntax.md).
:::

## Overview

| Position/form | Examples |
| --- | --- |
| Variable and destructuring annotations | `let n: number = 1`, `const {x}: Result = value` |
| Definite variable declarations | `let value!: number` |
| Catch clause annotations | `catch (error: unknown)` |
| Function/method parameters and returns | `function f(x: number = 1): number { return x; }` |
| Explicit receiver parameters | `function f(this: Context, x: number) {}` |
| Return predicates and assertions | `x is Shape`, `asserts x`, `asserts this is Ready` |
| Readonly types and value queries | `readonly number[]`, `readonly [number, string]`, `unique symbol`, `typeof value`, `typeof f<T>` |
| Function, method and constructor overloads | `function f(x: number): number; function f(x) { return x; }` |
| Selected ambient declarations | `declare const host: Host`, `declare function run(x: number): void`, `export declare interface Shape {}` |
| Rest parameter annotations | `function f(...xs: number[]) {}` |
| Parenthesized arrows, including async | `(x: number): number => x`, `async (x): Promise<number> => x` |
| Named and qualified references | `Result`, `My.Domain.Result` |
| Primitive and literal types | `number`, `unknown`, `void`, `null`, `"ok"`, `42`, `true`, `42n` |
| Arrays, unions and grouping | `number[]`, `(string \| number)[]`, `\| A \| B` |
| Generic arrows, methods and classes | `<T>(x: T): T => x`, `async <T>(x: T) => x`, `class Box<T> { get<U>() {} }` |
| Explicit expression type arguments | `f<number>(42)`, `f?.<T>(value)`, `new Box<T>()`, `` tag<T>`text` ``, `const g = f<T>` |
| Typed class members and heritage | `public readonly value: T`, `value?: T`, `value!: T`, `extends Base<T> implements Shape<T>` |
| Abstract classes and members | `abstract class C { abstract value: number; abstract run(): void; abstract get result(): number; }` |
| Declaration-only class fields | `class C extends Base { declare value: string; }` |
| Abstract constructor types | `abstract new (...args: Args) => Instance` |
| Generic type references | `Promise<Result>`, `Map<string, Array<number>>`, `Result<T,>` |
| Object types and index signatures | `{ readonly value?: number; [key: string]: number }` |
| Accessor signatures in interfaces and object types | `{ get value(): number; set value(value: number); }` |
| Computed type members with named or literal keys | `{ [Symbol.iterator](): Iterator<number>; readonly [key]?: string }` |
| Function, method, call and construct types | `(x?: number) => string`, `{ f(x: number): string }`, `new () => Result` |
| Destructured parameters in type signatures | `({value}: Input) => number`, `([first, ...rest]: number[]) => number` |
| Tuples and intersections | `[first: number, second?: string]`, `[...number[]]`, `A & B` |
| Optional identifier parameters | `function f(x?: number) {}`, `(x?) => x` |
| Type aliases and interfaces | `type Id = number`, `interface Shape extends Base { value: Id }` |
| Generics within erased declarations/signatures | `type Box<T = number> = { value: T }`, `interface Box<T> { value: T }` |
| Generic function declarations/expressions | `function identity<T>(x: T): T { return x; }`, `function<T>(x: T) { return x; }` |
| Const and variance type parameters | `function f<const T>(x: T) {}`, `type Reader<out T> = () => T`, `interface Cell<in out T> { value: T }` |
| Conditional types and inference syntax | `T extends U ? X : Y`, `T extends Array<infer U> ? U : never`, `T extends infer U extends string ? U : never` |
| Import types and module value queries | `import("types").Shape<T>`, `typeof import("types")`, `typeof import("types").factory<T>` |
| Assertions | `value as number`, `value as const`, `value satisfies Shape`, `value!.member` |
| Mapped types, key remapping and indexed access | `{ readonly [P in keyof T as P]?: T[P] }`, `T["value"]` |
| Template literal types | `` `prefix-${number}-${string}` `` |
| Explicit type-only imports/exports | `import type { Shape } from './types'`, `export type { Shape }`, `import { type Shape, value } from './values'` |

## Declarations and overloads

Type aliases, interfaces, ambient declarations and bodyless function overloads disappear from statement lists without creating runtime bindings or placeholder statements. Runtime names are registered only for implementations. Class method and constructor signatures likewise disappear, including any computed key evaluation. They can occur inside ordinary blocks and functions.

Implementation matching, overload type consistency, type namespace consistency, redeclaration checks and interface merging are left to the editor or `tsc`.

In runtime function declarations and implementations, optional parameters are ordinary identifier bindings; optional rest/destructuring/setter parameters and optional parameters with defaults are rejected. Pure function-type signatures also allow optional object/array patterns.

## Ambient declarations

Ambient `var`, `let`, `const`, function, type-alias and interface declarations are supported, including named exports. An ambient function must have no body.

Only an unannotated ambient `const` can carry a supported literal initializer (string, boolean, numeric or bigint, including negative numbers); it is erased without evaluating anything. Template/enum-reference initializers and ambient classes/namespaces remain unsupported.

## Receiver parameters and predicates

An explicit `this` parameter must be first, typed, and free of optional/rest/default modifiers. It disappears from the runtime parameter list, preserving the receiver, function length, arguments and strict-mode parameter rules. It is supported on functions and ordinary methods; arrows, constructors and accessors remain excluded.

Predicates consume types only in return positions and do not check values at runtime. `asserts` and its parameter must stay on the same line.

## Object types and signatures

### Accessor signatures

Interface/object-type getters and setters describe properties without creating runtime accessors. Getters take no parameters; setters take exactly one, without optional/rest/`this` modifiers or a return annotation. Accessors cannot have type parameters, `readonly`, optional markers or bodies. Ordinary members named `get` or `set` remain valid.

### Computed type members

Computed type members support named symbols, qualified names (`Symbol.iterator`), literal keys, and element access such as `Keys["value"]`. They never look up or evaluate their keys.

General expressions such as `[makeKey()]`, `[a + b]` and optional chains remain unsupported; assign a key to a named value and reference that name. This applies to properties, methods, accessors and computed keys inside destructured type parameters. Index signatures retain their separate `[name: Type]` grammar.

### Destructured signature parameters

Function, method, call, construct and setter type signatures support nested object/array parameter patterns, renaming, array holes and rest bindings. These patterns declare no runtime names and create no binding AST nodes. Initializers inside type signatures or their binding patterns are rejected.

Runtime function implementations retain their existing destructuring/default-value behavior. Grouped object and tuple types remain distinct from destructured function types.

## Modules

Module erasure follows explicit `verbatimModuleSyntax` rules:

- A whole `import type` or `export type` declaration disappears, including its dependency.
- Inline type specifiers disappear while the containing import/export remains, preserving module side effects.
- Ordinary imports are retained even when used only in annotations; write `import type` explicitly.
- If all module declarations disappear, the AST includes an empty `export {}` at EOF to preserve module identity when serialized to JavaScript.

See [Modules](./modules.md) for loading files and resolution rules.

## Assertions

Assertions erase while preserving expression precedence, optional chaining, assignment targets, direct `eval` and method receivers. They do not check or convert values at runtime.

- A line break before `as`, `satisfies` or postfix `!` ends that assertion opportunity.
- Assertions are rejected in parameter bindings.
- Parenthesize composite expressions before asserting and exponentiating, for example `(a + b) as number ** 2`.

## Generics

Generic functions, arrows, methods and classes support constraints/defaults, including async and generator forms where JavaScript permits them. Mapped types support readonly/optional modifiers, key remapping and nested types in aliases and annotations.

### Type arguments

Explicit type arguments work on calls, optional calls, constructors, tagged templates and instantiation expressions. They are erased without creating runtime type bindings.

Type arguments follow TypeScript's expression disambiguation. For example, `f<number>(42)` executes a call, while ordinary comparisons and shifts keep their JavaScript meaning. Write `(a < b) > (c)` when that comparison is intended. Recognized type-argument forms with unsupported type contents raise a parse error instead of executing a JavaScript fallback.

Use `(f<T>)` when combining a bare instantiation with comparisons or shifts. Ungrouped consecutive forms such as `f<T><U>(x)` remain deliberately unsupported; the reference parsers disagree on some of these boundaries. Generic calls such as `f<T>(x) < g<U>(y)` are supported.

### Const and variance type parameters

Const type parameters are supported on functions, arrows, methods, classes and type signatures. Variance modifiers (`in`, `out`, `in out`) are accepted on aliases, interfaces and classes; they are rejected on function/method type parameters. Duplicate modifiers and reversed `out in` ordering are rejected. Contextual `out` remains usable as an unmodified parameter name.

Modifier applicability and variance correctness that require TypeScript semantic checks remain the responsibility of `tsc`.

### Conditional types

Conditional types support nested branches, function/constructor types and `infer` constraints, including inference syntax inside tuples, templates and mapped types. The parser consumes their syntax without resolving types or enforcing inference scope. A conditional type cannot contain a line break before its `extends`. Nested type work remains bounded by `MaxTypeDepth` and `MaxTokenCount` (see [Limits and diagnostics](./limits-and-diagnostics.md)).

## Import types and type queries

Import types consume a string literal module name, an optional dotted qualifier and type arguments. They erase without loading a module, reading declarations, creating runtime dependencies or changing script/module identity. Runtime `import(...)` expressions keep their JavaScript behavior. Import attributes/options inside these type expressions remain unsupported. As with other supported type references, keep type arguments on the same line as their preceding name or import expression.

A type query supports a value name or `this`, dotted properties and type arguments. Keep type arguments on the same line as the queried name; parenthesize a generic function type argument, as in `typeof f<(<T>() => T)>`.

## Classes

Class fields retain native JavaScript define semantics: an uninitialized typed field still creates a property. Accessibility, readonly and override modifiers are erased; they do not enforce access or immutability at runtime. JavaScript private fields retain their normal semantics. Modifier words also work as property or method names.

### Abstract classes and `declare` fields

Abstract class declarations remain executable JavaScript classes, including their base-class evaluation, constructors, concrete fields/methods and static blocks. Named/default exports retain runtime bindings. Abstract fields, method signatures and getter/setter signatures disappear.

`declare` fields disappear in ordinary or abstract classes, including static fields; they do not create properties or overwrite inherited values. Computed keys belonging to erased members are parsed and validated but never evaluated. For example, `class Child extends Base { declare value: string; }` preserves the value initialized by `Base`.

Abstract members require an abstract class and cannot be static. Abstract bodies, erased-field initializers, `declare` methods/accessors, duplicate modifiers and incompatible modifier combinations are rejected. Getter/setter parameter arity is validated before their signatures disappear. `abstract` must be on the same line as `class`; a newline can leave it as an ordinary JavaScript identifier expression.

Erased `#private` declarations, ambient `declare class` declarations, decorators and auto-accessors remain unsupported. Ordinary private fields work normally. Non-abstract bodyless class getter/setter signatures are rejected because TypeScript emits runtime accessors for them.

This erasure does not enforce abstract instantiation, member implementation, type compatibility or every semantic modifier restriction; use `tsc` for those checks.

## Out of scope

The scope still excludes:

- angle-bracket assertions;
- ambient classes/namespaces;
- erased private declarations;
- escaped type names;
- JSX/TSX;
- decorators and auto-accessors (`accessor value = 1`);
- index signatures in classes;
- `import x = ...`, `export =`, `export as namespace` and `declare global`;
- enums, namespaces and constructor parameter properties;
- general expressions in computed type keys;
- initializers in type-signature patterns;
- attributes on whole type-only imports or import types.

Runtime transforms remain outside the current scope. See [Unsupported syntax](./unsupported-syntax.md) for diagnostic codes and alternatives.
