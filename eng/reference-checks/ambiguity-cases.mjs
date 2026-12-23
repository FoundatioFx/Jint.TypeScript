// Ordinary JavaScript that resembles type arguments or typed arrows, plus the small annotation forms beside it.
export function ambiguityCases(parse) {
  const sources = [
    'const x=5, n=4; x < 0 ? 0 : x > (n - 1) ? n - 1 : x;',
    'const f=(...a)=>a.length, a=1, b=2, c=3, d=4; f(a < b - 1, c > (d));',
    'const i=1, n=2, j=3; String([i < n, j >\n -1]);',
    'const a=1, b=2, z=3, w=1; const lo = a < b\nconst hi = z > (w); String([lo, hi]);',
    'const a=1; a << 24 >> (24);',
    'const a=1, b=2, c=3; String([a < b, b > c]);',
    'const f=x=>x, z={}; f<z.infer<typeof z>>(1);',
    'const f=x=>x; f<{ value: number }[], (a: string) => void>(1);',
    'const f=x=>x; f<typeof f>(1) as number;',
    'const flag=true, h=1; const r = flag ? (h) : x => x; r;',
    'const c=false; const r = c ? x => ({a:x}) : x => ({b:x}); JSON.stringify(r(1));',
    'const c=true; const r = c ? (x): number => x : null; r(42);',
    'const c=true; const r = c ? (x: number): number => x + 1 : (y: number): number => y; r(1);',
    'const c=true, d=false; const r = c ? d ? 1 : (x): number => x : 2; r(3);',
    'try { throw 1; } catch (e: unknown) { e; }',
    'try { throw {message: 42}; } catch ({ message }: any) { message; }',
    'let value!: number; value = 42; value;',
    'type E<A, B> = (<T>() => T extends A ? 1 : 2) extends (<T>() => T extends B ? 1 : 2) ? true : false; 42;',
    'type F = A extends (x: any) => infer R ? R : never; 42;',
  ];
  const cases = sources.map((source, i) => ({ name: `ambiguity-${i}`, source }));
  const invalid = [];
  for (const source of ['let value!;', 'let value!: number = 1;', 'const f = a<b, c>;', 'try {} catch (e:) {}',
    'try {} catch (e?: unknown) {}', 'type T = [a: ];', 'const r = c ? (x): number => x;']) {
    try { parse(source, { sourceType: 'script', plugins: ['typescript'] }); } catch { invalid.push({ name: `ambiguity-invalid-${invalid.length}`, source }); }
  }
  return { cases, invalid };
}
