import { test } from 'node:test';
import assert from 'node:assert/strict';
import { compareVersions, newest, plan, readNuspec } from '../bump-jint.mjs';

const commit = 'a'.repeat(40);
const upstream = () => ({
    acornima: { package: '1.9.6' },
    jint: { reviewedHead: 'b'.repeat(40), package: '5.0.0-preview.2961', feed: 'https://example.test/nuget/index.json', packageCommit: 'b'.repeat(40) }
});
const projectXml = '<ItemGroup>\n    <PackageReference Include="Jint" Version="5.0.0-preview.2961" />\n    <PackageReference Include="Acornima" Version="1.9.6" />\n</ItemGroup>';

test('picks the newest version by number, not by text', () => {
    assert.equal(newest(['5.0.0-preview.2961', '5.0.0-preview.10000', '5.0.0-preview.999']), '5.0.0-preview.10000');
    assert.ok(compareVersions('5.0.0', '5.0.0-preview.2961') > 0);
    assert.ok(compareVersions('5.0.1-preview.1', '5.0.0') > 0);
    assert.equal(compareVersions('5.0.0-preview.7', '5.0.0-preview.7'), 0);
    assert.throws(() => newest([]), /no versions/);
    assert.throws(() => newest(['5.0.0-preview.1', '5.0.0"; echo x']), /Unexpected version/);
});

test('reads the source commit and the single Acornima version from a nuspec', () => {
    const dependency = '<dependency id="Acornima" version="1.9.6" exclude="Build,Analyzers" />';
    const xml = `<repository type="git" url="https://example.test" commit="${commit}" /><group>${dependency}</group><group>${dependency}</group>`;
    assert.deepEqual(readNuspec(xml), { commit, acornima: '1.9.6' });
    assert.throws(() => readNuspec(dependency), /source commit/);
    assert.throws(() => readNuspec(xml.replace('1.9.6', '1.9.7')), /found 2/);
});

test('moves the reference and the pins together', () => {
    const result = plan(upstream(), projectXml, '5.0.0-preview.2970', { commit, acornima: '1.9.6' });
    assert.equal(result.changed, true);
    assert.match(result.project, /Include="Jint" Version="5\.0\.0-preview\.2970"/);
    assert.match(result.project, /Include="Acornima" Version="1\.9\.6"/);
    assert.deepEqual(result.upstream.jint, { reviewedHead: commit, package: '5.0.0-preview.2970', feed: 'https://example.test/nuget/index.json', packageCommit: commit });
});

test('changes nothing when the pin is current or the feed is behind it', () => {
    for (const version of ['5.0.0-preview.2961', '5.0.0-preview.2900'])
        assert.deepEqual(plan(upstream(), projectXml, version, { commit, acornima: '1.9.6' }),
            { changed: false, previous: '5.0.0-preview.2961', version: '5.0.0-preview.2961' });
});

test('leaves a version that needs another Acornima to a manual parser update', () => {
    const result = plan(upstream(), projectXml, '5.0.0-preview.2970', { commit, acornima: '1.9.7' });
    assert.equal(result.changed, false);
    assert.match(result.blocked, /needs Acornima 1\.9\.7; the parser is on 1\.9\.6/);
});

test('fails when the project does not reference the pinned version', () => {
    assert.throws(() => plan(upstream(), projectXml.replace('2961', '2960'), '5.0.0-preview.2970', { commit, acornima: '1.9.6' }), /does not reference/);
});
