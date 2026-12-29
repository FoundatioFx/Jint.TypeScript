// Temporary, with .github/workflows/jint-bump.yml: moves the Jint pin to the newest preview
// on Jint's feed. Delete both when Jint 5 is on NuGet.org.
import { appendFileSync, readFileSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

const project = 'src/Jint.TypeScript/Jint.TypeScript.csproj';
const pins = 'eng/upstream.json';

// Orders versions such as 5.0.0-preview.2961: numbers by value, and a release after its previews.
export function compareVersions(a, b) {
    const parse = version => {
        const [core, ...rest] = version.split('-');
        return { core: core.split('.').map(Number), pre: rest.length ? rest.join('-').split('.') : null };
    };
    const x = parse(a), y = parse(b);
    for (let i = 0; i < Math.max(x.core.length, y.core.length); i++) {
        const d = (x.core[i] ?? 0) - (y.core[i] ?? 0);
        if (d) return d;
    }
    if (!x.pre || !y.pre) return x.pre ? -1 : y.pre ? 1 : 0;
    for (let i = 0; i < Math.max(x.pre.length, y.pre.length); i++) {
        if (x.pre[i] === undefined || y.pre[i] === undefined) return x.pre[i] === undefined ? -1 : 1;
        const m = /^\d+$/.test(x.pre[i]), n = /^\d+$/.test(y.pre[i]);
        const d = m && n ? Number(x.pre[i]) - Number(y.pre[i]) : m !== n ? (m ? -1 : 1) : x.pre[i].localeCompare(y.pre[i]);
        if (d) return d;
    }
    return 0;
}

export function newest(versions) {
    if (!versions.length) throw new Error('The Jint feed lists no versions.');
    // These reach file contents, a commit message and a pull request.
    for (const version of versions) if (!/^\d+(\.\d+)*(-[0-9A-Za-z.]+)?$/.test(version)) throw new Error(`Unexpected version ${JSON.stringify(version)} on the Jint feed.`);
    return versions.reduce((best, version) => compareVersions(version, best) > 0 ? version : best);
}

// The commit the package was built from and the Acornima version it needs.
export function readNuspec(xml) {
    const commit = /<repository\b[^>]*\bcommit="([0-9a-f]{40})"/.exec(xml)?.[1];
    const acornima = [...new Set([...xml.matchAll(/<dependency\b[^>]*\bid="Acornima"[^>]*\bversion="([^"]+)"/g)].map(match => match[1]))];
    if (!commit) throw new Error('The Jint package does not name its source commit.');
    if (acornima.length !== 1) throw new Error(`Expected one Acornima version in the Jint package, found ${acornima.length}.`);
    return { commit, acornima: acornima[0] };
}

// Returns the new file contents, or says why this version cannot be pinned without parser work.
export function plan(upstream, projectXml, version, nuspec) {
    const previous = upstream.jint.package;
    if (compareVersions(version, previous) <= 0) return { changed: false, previous, version: previous };
    if (nuspec.acornima !== upstream.acornima.package)
        return { changed: false, previous, version,
            blocked: `Jint ${version} needs Acornima ${nuspec.acornima}; the parser is on ${upstream.acornima.package}.` };
    const reference = `<PackageReference Include="Jint" Version="${previous}" />`;
    if (!projectXml.includes(reference)) throw new Error(`${project} does not reference Jint ${previous}.`);
    const jint = { ...upstream.jint, reviewedHead: nuspec.commit, package: version, packageCommit: nuspec.commit };
    return { changed: true, previous, version,
        project: projectXml.replace(reference, reference.replace(previous, version)),
        upstream: { ...upstream, jint } };
}

async function get(url) {
    const response = await fetch(url);
    if (!response.ok) throw new Error(`${url}: ${response.status}`);
    return response.text();
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
    const upstream = JSON.parse(readFileSync(pins, 'utf8'));
    const packages = upstream.jint.feed.replace(/index\.json$/, 'v3/packages/jint');
    const version = newest(JSON.parse(await get(`${packages}/index.json`)).versions);
    const result = plan(upstream, readFileSync(project, 'utf8'), version, readNuspec(await get(`${packages}/${version}/jint.nuspec`)));
    if (result.changed) {
        writeFileSync(project, result.project);
        writeFileSync(pins, JSON.stringify(result.upstream, null, 2) + '\n');
    }
    const output = { changed: result.changed, previous: result.previous, version: result.version, blocked: result.blocked ?? '' };
    console.log(output);
    if (process.env.GITHUB_OUTPUT)
        appendFileSync(process.env.GITHUB_OUTPUT, Object.entries(output).map(([key, value]) => `${key}=${value}\n`).join(''));
}
