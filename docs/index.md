---
layout: home

hero:
  name: Jint.TypeScript
  text: TypeScript scripting for .NET
  tagline: Let users customize business rules, validate data and automate workflows in TypeScript, then run their scripts inside your application with Jint. Parsed natively in C#, with no Node.js in the execution path.
  image:
    src: https://raw.githubusercontent.com/FoundatioFx/Foundatio/main/media/foundatio-icon.png
    alt: Jint.TypeScript
  actions:
    - theme: brand
      text: Get Started
      link: /guide/getting-started
    - theme: alt
      text: Try the Playground
      link: /playground
    - theme: alt
      text: View on GitHub
      link: https://github.com/FoundatioFx/Jint.TypeScript

features:
  - icon: ✍️
    title: A Better Editing Experience
    details: Interfaces, generics and type annotations give script authors IntelliSense, navigation and type checking in their editor.
    link: /guide/what-is-jint-typescript
  - icon: ⚙️
    title: Native .NET Execution
    details: TypeScript is parsed in C# and its types erased as the grammar is consumed. Jint runs official Acornima ASTs — no transpiler, no second AST.
    link: /guide/what-is-jint-typescript#how-it-works
  - icon: ♻️
    title: Prepare Once, Run Often
    details: Prepare a script or module once and execute it repeatedly in fresh engines, without parsing it again.
    link: /guide/getting-started
  - icon: 📦
    title: Modules and Imports
    details: Load imports from a directory or from virtual files with bounded module loaders and prepared-code caching.
    link: /guide/modules
  - icon: 🔁
    title: Incremental Adoption
    details: Existing JavaScript keeps running. Add annotations as you go, or convert supported JSDoc to TypeScript.
    link: /guide/jsdoc-migration
  - icon: 📍
    title: Original Locations
    details: Parse errors and runtime stack locations point at the original TypeScript source, with bounded resource limits and cooperative cancellation.
    link: /guide/limits-and-diagnostics
  - icon: 🧪
    title: Playground in Your Browser
    details: Monaco with TypeScript IntelliSense, multiple files, JSON input and host logs, executed by Jint.TypeScript compiled to WebAssembly.
    link: /playground
  - icon: 🧭
    title: Clear Boundaries
    details: Erasable syntax only. Enums, runtime namespaces and parameter properties are rejected with clear errors, and documented alternatives.
    link: /guide/unsupported-syntax
---

## Quick Example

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

Reuse `rule` for later orders without parsing it again. [Try TypeScript in the playground](/playground), or read [Getting Started](/guide/getting-started).
