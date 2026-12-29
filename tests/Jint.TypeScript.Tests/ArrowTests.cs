using Xunit;

namespace Jint.TypeScript.Tests;

public class ArrowTests
{
    private static readonly TypeScriptCompiler Compiler = new();

    [Theory]
    [InlineData("const f = (x: number): number => x + 1; f(41)")]
    [InlineData("const f = (x: number = 41) => x + 1; f()")]
    [InlineData("const f = (x): number => x + 1; f(41)")]
    [InlineData("const f = (): number => 42; f()")]
    [InlineData("const f = (...xs: number[]): number => xs[0]; f(42)")]
    [InlineData("const f = ({x}: Result): number => x; f({x: 42})")]
    [InlineData("const f = ([x]: number[]): number => x; f([42])")]
    [InlineData("const f = (x: number, y = 2): number => { return x + y; }; f(40)")]
    [InlineData("const f = (x: Array<Array<number>>): number => x[0][0]; f([[42]])")]
    [InlineData("const f = (x: number = ((y: number) => y)(42)) => x; f()")]
    [InlineData("const f = (x: number = /a/.test('a') ? 42 : 0) => x; f()")]
    [InlineData("const f = (x: number): number => true ? (x) : 0; f(42)")]
    [InlineData("const f = false ? (x: number): number => 1 : (x: number): number => x; f(42)")]
    [InlineData("const id = 42; const f = true ? (id) : pre => (n: number): string => (u): string => pre + n + u; f")]
    [InlineData("const b = 0; const f = false ? (b) : c => (d?): number => c + (d ?? 2); f(40)()")]
    [InlineData("const b = 0; const f = false ? (b) : c => (d?, e = 1): number => c + e + (d ?? 1); f(40)()")]
    public void Executes_typed_arrows(string source) =>
        Assert.Equal(42, new Engine().Evaluate(Compiler.PrepareScript(source)).AsNumber());

    [Theory]
    [InlineData("const f = async (x: number): Promise<number> => x + 1; f(41)")]
    [InlineData("const f = async (x): Promise<number> => x + 1; f(41)")]
    [InlineData("const f = async (): Promise<number> => 42; f()")]
    [InlineData("const f = async (x: number = 41) => x + 1; f()")]
    public void Executes_async_typed_arrows(string source)
    {
        var engine = new Engine();
        engine.Evaluate(Compiler.PrepareScript(source)).UnwrapIfPromise();
        Assert.Equal(42, engine.Evaluate("f(41)").UnwrapIfPromise().AsNumber());
    }

    [Theory]
    [InlineData("const a = 40, b = 2; true ? (a) : b", 40)]
    [InlineData("const a = 40, b = 2; false ? (a) : b + 40", 42)]
    [InlineData("const a = 40, b = 2; false ? (a) : b / 2", 1)]
    [InlineData("const async = x => x; async(42)", 42)]
    [InlineData("const f = (x = true ? 40 : 0, y = 2) => x + y; f()", 42)]
    public void Preserves_parentheses_conditionals_and_calls(string source, double expected) =>
        Assert.Equal(expected, new Engine().Evaluate(Compiler.PrepareScript(source)).AsNumber());

    [Theory]
    [InlineData("const f = c ? (v) : y => y;")]
    [InlineData("false ? (o.x) : y => y * 2")]
    [InlineData("const f = c ? (1) : x => x, g = c ? (a, b) : x => x;")]
    [InlineData("const f = c ? async(1) : x => x;")]
    [InlineData("const f = c ? x => ({a: x}) : x => ({b: x});")]
    [InlineData("const f = desc ? a => (a + 1) : a => a - 1;")]
    [InlineData("const f = a ? (x) : y ? (z) : w => 1;")]
    [InlineData("f(a ? (b) : c => d, e)")]
    [InlineData("const f = c ? (x) : y => /[:)]/.test(y);")]
    [InlineData("const f = c ? (x) : y => y / 2 / 3;")]
    [InlineData("const f = c ? (a + b) : (c + d), g = c ? (a) : [x + 1], h = c ? (a) : -b;")]
    public void Conditional_alternatives_are_not_return_types(string source)
    {
        var options = new Acornima.AstToJsonOptions { IncludeRange = true, IncludeLineColumn = true };
        Assert.Equal(Acornima.AstToJson.ToJson(new Acornima.Parser().ParseScript(source), options),
            Acornima.AstToJson.ToJson(Compiler.ParseScript(source), options));
    }

    [Theory]
    [InlineData("const f = true ? (x): number => x + 1 : 0; f(41)")]
    [InlineData("const f = true ? (x): number => { return x ? x + 1 : 0; } : 0; f(41)")]
    [InlineData("const f = true ? (x): RegExp => /[:)]/ : 3; f(1).test(':') ? 42 : 0")]
    [InlineData("const f = true ? (x): number => x++ / 2 : null; f(84)")]
    [InlineData("const f = true ? (x): number => x-- / 2 + 4 / 2 : null; f(80)")]
    [InlineData("const f = true ? (x): number => x! / 2 : null; f(84)")]
    [InlineData("const f = true ? (x): number => x.default / 2 : null; f({ default: 84 })")]
    [InlineData("const f = true ? (x): number => { if (x) /}/.test('}'); return 42; } : null; f(1)")]
    [InlineData("const f = true ? (x): number => { while (x) /}/.test(x--); return 42 } : null; f(1)")]
    [InlineData("const f = true ? (x): number => { {} /}/.test(x); return 42 } : null; f(1)")]
    [InlineData("const f = true ? (x): number => { function g() {} /}/.test(x); return 42 } : null; f(1)")]
    [InlineData("const f = true ? (x): number => (x) / 2 + [x][0] / 2 : null; f(42)")]
    [InlineData("const f = true ? (x): number => (x as number) / 2 : null; f(84)")]
    [InlineData("const f = true ? (x): number => `${/}/.test(x) ? x : { a: 1 }.a / 1}`.length / 1 + 41 : null; f(1)")]
    [InlineData("const f = true ? (x): number => x ? { a: x }.a / 2 : /:/ : null; f(84)")]
    [InlineData("const id = x => x; const f = true ? (x): number => id<number, string>(x) : null; f(42)")]
    [InlineData("const id = x => x; const f = true ? (x): number => id<Map<number, string>, [a: 1]>(x) / 1 : null; f(42)")]
    [InlineData("const id = x => x; const f = true ? (x): number => id?.<number, string>(x) : null; f(42)")]
    [InlineData("const f = true ? (x): any => new Map<string, number>([['a', x]]) : null; f(42).get('a')")]
    [InlineData("const f = true ? (x): any => x as Map<string, number> : null; f(42)")]
    [InlineData("const f = true ? (x): any => <T, U = T>(y: T): number => x + y : null; f(40)(2)")]
    [InlineData("const f = true ? (x): any => async <T extends object, U = T>(y: T): Promise<number> => y : null; f(1) ? 42 : 0")]
    [InlineData("const f = true ? (x): any => function g<T extends object, U = T>(y: T): { a: number } { return y; } : null; f(1)(42)")]
    [InlineData("const f = true ? (x): any => class A<T, U = T> extends Map<T, U> implements B<T, U>, C { } : null; new (f(1))().size + 42")]
    [InlineData("const f = true ? (x): any => { function g(): void {} /}/.test(x); return 42 } : null; f(1)")]
    [InlineData("const a = 1, f = true ? (x): any => a < x / 2 : null; f(84) ? 42 : 0")]
    [InlineData("const a = 1, b = 2, c = 3, d = 4, f = true ? (a) : x => a < b, e = c > (d); f + 41")]
    [InlineData("const y = 42, f = false ? (y) : x => function (z): number { return z; }; f(1)(42)")]
    [InlineData("const f = true ? (x): any => String.raw`C:\\x\\u${x}` : null; f(1) === 'C:\\\\x\\\\u1' ? 42 : 0")]
    [InlineData("const f = true ? (x): any => (y: number): number => x + y : null; f(40)(2)")]
    [InlineData("const y = 40, f = false ? (y) : x => (z: number): number => x + z; f(40)(2)")]
    [InlineData("const y = 40, f = false ? (y) : x => (z?: { a: number }, ...w): number => x + w[0]; f(40)(0, 2)")]
    [InlineData("const y = 40, f = false ? (y) : x => (): number => x; f(42)()")]
    [InlineData("const y = 40, f = false ? (y) : x => async (z: number): Promise<number> => z; f(40)(2) ? 42 : 0")]
    [InlineData("const y = 40, f = false ? (y) : x => <T>(z: T): T => z; f(40)(42)")]
    [InlineData("const f = true ? (x): any => new Set<number>() : null; f().size + 42")]
    [InlineData("const f = true ? (x): any => (function (): number { return x }) : null; f(42)()")]
    [InlineData("const f = true ? (x): any => ((y: number): number => x + y) : null; f(40)(2)")]
    [InlineData("const o = { async: () => 42 }, f = true ? (x): any => o.async() : null; f()")]
    [InlineData("const f = true ? (x): any => (async function* (): AsyncGenerator<number> { yield x })() : null; f(1).next ? 42 : 0")]
    [InlineData("const f = true ? (x): any => async function () { return x }() : null; f(1).then ? 42 : 0")]
    [InlineData("const f = true ? (x): any => function* (): any { yield /[:)]/.test(x) }().next().value : null; f(':') ? 42 : 0")]
    [InlineData("const f = true ? (x): any => x as <T extends unknown>() => T : null; f(() => 42)()")]
    [InlineData("const f = true ? (x): any => x satisfies number extends string ? 1 : 2 : null; f(42)")]
    [InlineData("const f = true ? (x): any => x as Array<number> / 2 / 1 : null; f(84)")]
    [InlineData("const f = true ? (x): any => x as const ? x as { a: 1, b: 2 } : 0 : null; f(42)")]
    [InlineData("const o = { as: 42 }, f = true ? (x): any => x.as : null; f(o)")]
    [InlineData("const f = true ? (x): number => { return x as Array<number> / 2; } : null; f(84)")]
    [InlineData("const f = true ? (x): number => { let as = x; return (as as Array<number> / 2) + ((x satisfies { a: 1 } / 2)); } : null; f(42)")]
    [InlineData("const f = true ? (x): number => x<number> / 2 : null; f(84)")]
    [InlineData("const f = true ? (x): number => x<Array<number>> /* a */ / 2 / 1 : null; f(84)")]
    [InlineData("const f = true ? (x): number => x<{ a: 1 }>\n/ 2 : null; f(84)")]
    [InlineData("const f = true ? (x): number => (x<number> / 2) : null; f(84)")]
    [InlineData("const f = true ? (x): number => { return x<Array<Map<string, number>>> / 2; } : null; f(84)")]
    [InlineData("const f = true ? (x): number => [x<{ a: 1 }> / 2, x<1> / 4][0] : null; f(84)")]
    [InlineData("const f = true ? (x): number => { return (x<number>\n/2); } : null; f(84)")]
    [InlineData("const f = true ? (x): number => { let y: Array<number>\n/[:)]/.test(x); return x; } : null; f(42)")]
    [InlineData("const f = true ? (x): number => { return x<number>\n/2; } : null; f(84)")]
    [InlineData("const f = true ? (x): number => { let y: Array<number>\n/ } /.test('}'); return x; } : null; f(42)")]
    [InlineData("const f = true ? (x): number => { let y: number\n/ } /.test('}'); return x; } : null; f(42)")]
    [InlineData("const f = true ? (x): number => { let a = 1, y\n/ } /.test('}'); return x; } : null; f(42)")]
    [InlineData("const f = true ? (x): any => { let type = x; return [type as () => void / 2, type as { a: 1 } / 2][1]; } : null; f(84)")]
    [InlineData("const f = true ? (x): number => { let a = x<Map<1, null>>, y\n/ } /.test('}'); return x; } : null; f(42)")]
    [InlineData("const f = true ? (x): number => { let a = 1, [y]: any = [x], z!: { a: 1 }[]\n/ } /.test('}'); return x; } : null; f(42)")]
    [InlineData("const f = true ? (x): number => { type A<T> = Array<T>\n/ } /.test('}'); return x; } : null; f(42)")]
    [InlineData("const f = true ? (x): number => { interface A { }\n/ } /.test('}'); return x; } : null; f(42)")]
    [InlineData("const f = true ? (x): number => { let y: () => void\nx = x / 2\nlet z: Map<\nnumber,\nnumber>\nreturn x<number>\n/ 2 } : null; f(168)")]
    [InlineData("const f = true ? (x): number => { let y = x ? x<number, number> : 0 / 1, z = { let: x<number>\n/ 2 }; return z.let; } : null; f(84)")]
    [InlineData("const f = true ? async (x): Promise<boolean> => await /}/.test(x) : null; f('}').then ? 42 : 0")]
    [InlineData("const f = true ? async (x): Promise<boolean> => { return await !/}/.test(x); } : null; f('}').then ? 42 : 0")]
    [InlineData("const f = true ? async (x): Promise<any> => await\n[x, /}/][0] : null; f('}').then ? 42 : 0")]
    [InlineData("const f = true ? (x): any => async () => await /}/.test(x) : null; f('}')().then ? 42 : 0")]
    [InlineData("const f = true ? (x): any => ({ *m() { yield !/}/.test(x); yield /}/.test(x); } }) : null; [...f('}').m()][1] ? 42 : 0")]
    [InlineData("const f = true ? (x): any => class { static *m() { yield /}/.test(x); } } : null; [...f('}').m()][0] ? 42 : 0")]
    [InlineData("const yield = 84, f = true ? (x): number => { return yield / 2 / 1; } : null; f(1)")]
    [InlineData("const await = 84, f = true ? (x): number => (await / 2) : null; f(1)")]
    [InlineData("const await = 84, f = true ? (x): number => { return await / 2 / 1; } : null; f(1)")]
    [InlineData("const f = true ? (x): number => x < (x<number> / 2) ? 0 : 42 : null; f(84)")]
    [InlineData("const f = true ? (x): number => (x < 1 || x > /[:)]/.lastIndex) ? 42 : 0 : null; f(84)")]
    [InlineData("const type = 42, f = true ? (x): any => type as <K extends number, V>() => K : null; f(1)")]
    // A nested ambiguous arrow claims the colon after its own body first.
    [InlineData("const a = 42, T = 0, f = true ? (a) : T => T ? (b): number => b : 0; f")]
    [InlineData("const f = true ? (a): any => a ? (b): Map<string, number> => b : 0 : null; f(1)(42)")]
    [InlineData("const a = 42, f = true ? (a) : b => b ? ([1]) : c => c; f")]
    [InlineData("const f = true ? (a): any => a ? ([42]) : b => b : null; f(1)[0]")]
    [InlineData("const f = true ? (a): any => a ? (a ? 42 : 0) : b => b : null; f(1)")]
    [InlineData("const f = false ? 1 : true ? () => (42) : b => b; f()")]
    // A new line ends the body, so the colon of the next case is not its own.
    [InlineData("const a = 42; let f; switch (1) { case 1: f = true ? (a) : b => b\n case 2: } f")]
    [InlineData("const a = 42; let f; switch (1) { case 1: f = true ? (a) : b => { }\n case 2: } f")]
    [InlineData("const f = true ? class A<T, U> { } > 1 : false ? (): Map<string, number> => 0 : 1; f ? 0 : 42")]
    [InlineData("const f = true ? (x): any => x.\n  toString().\n  length : null; f(1) + 41")]
    [InlineData("const async = (...x) => 42, f = true ? (x): any => async() : null; f(1)")]
    [InlineData("const async = (...x) => 42, f = true ? (x): any => async(...x) : null; f([1])")]
    [InlineData("const f = true ? (x): any => async (): Promise<number> => x : null; f(1)().then ? 42 : 0")]
    [InlineData("const y = 40, f = false ? (y) : x => async (): Promise<number> => x; f(1)().then ? 42 : 0")]
    [InlineData("const f = true ? (x): any => (x ? (42) : 0) : null; f(1)")]
    [InlineData("const f = true ? (x): boolean => !/[:)]/.test(x) : null; f('a') ? 42 : 0")]
    [InlineData("const f = true ? (x): number => { let y = x\n++/[:)]/.lastIndex; return y; } : null; f(42)")]
    [InlineData("const f = true ? ((x): number => x + 1) : 0; f(41)")]
    [InlineData("const f = true ? (x): (y: number) => number => y => x + y : 0; f(40)(2)")]
    public void Conditional_consequents_keep_annotated_arrows(string source) =>
        Assert.Equal(42, new Engine().Evaluate(Compiler.PrepareScript(source)).AsNumber());

    [Fact]
    public void Nested_conditional_alternatives_use_a_linear_token_budget()
    {
        static string Nested(string test) => "v = " + string.Concat(Enumerable.Repeat(test, 28)) + "[" + string.Join(',', Enumerable.Repeat("1", 5000))
            + "]" + string.Concat(Enumerable.Repeat("})", 28));
        const int baseline = 10_000 + 28 * 10;
        new TypeScriptCompiler(new() { MaxTokenCount = baseline * 3 }).ParseScript(Nested("c ? (a) : ({k: "));
        // Later alternatives must not scan a suffix that contains arrows again either.
        foreach (var (open, close) in new[]
        {
            ("c ? (0) : x => ", ""), ("c ? (a) : x => ", ""), ("c ? (a): T => ", " : 0"), ("c ? (a) : x => (", ")"),
            ("c ? (a): T => (", ") : 0"), ("c ? (a): T => { return ", "} : 0"), ("c ? (a) : [x => ", "]"), ("c ? (0) : (x => 1) ? ", " : 0")
        })
        {
            var source = "v = " + string.Concat(Enumerable.Repeat(open, 60)) + "[" + string.Join(',', Enumerable.Repeat("1", 5000)) + "]"
                + string.Concat(Enumerable.Repeat(close, 60)) + ";";
            new TypeScriptCompiler(new() { MaxTokenCount = 40_000 }).ParseScript(source);
        }
        // Deep runtime literals must not be measured against the type nesting limit.
        Compiler.ParseScript("v = c ? (a) : (" + new string('[', 80) + new string(']', 80) + ");");
    }

    [Theory]
    [InlineData("(x: number)")]
    [InlineData("async(x: number)")]
    [InlineData("const f = (x: number)\n=> x;")]
    [InlineData("const f = (x: number): number\n=> x;")]
    [InlineData("const f = (x = 1: number) => x;")]
    [InlineData("const f = (...x: number[] = []) => x;")]
    [InlineData("const f = (...x: number[], y: number) => y;")]
    [InlineData("const f = (x?: number = 1) => x;")]
    [InlineData("const f = (x: number, x: number) => x;")]
    public void Rejects_invalid_typed_arrows(string source) =>
        Assert.Throws<TypeScriptParseException>(() => Compiler.ParseScript(source));
}
