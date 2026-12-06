// The catalogue scanner (scripts/command-catalogue.mjs): node --test scripts/command-catalogue.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { mkdtempSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { catalogueFromSource } from './command-catalogue.mjs';

const args = (c, name) => c.commands.find((x) => x.name === name)?.args.map((a) => a.name);

test('keys read by a helper that takes the object after other arguments, beside an out parameter, in a class after a nested type', () => {
  const dir = mkdtempSync(join(tmpdir(), 'cat-'));
  writeFileSync(join(dir, 'T.cs'), `
public static partial class T
{
    public sealed class Span
    {
        public int X;
    }

    static JsonObject Take(IModelView m, JsonObject a, double z, out JsonObject? source)
    {
        source = null;
        var level = Json.Number(a["level"]) ?? z;
        return new JsonObject();
    }

    static JsonObject Linked(JsonObject source, JsonObject a) => a["linked"] is JsonValue ? source : source;

    public static void Register(IModuleRegistry r)
    {
        r.Command("add", "Add", (ctx, a) =>
        {
            var attrs = Take(ctx.Model, a, 0, out var source);
            Linked(source!, a);
            foreach (var k in new[] { "skewStart", "skewEnd" }) if (Json.Number(a[k]) is { } sk) attrs[k] = sk;
            return new JsonObject { ["name"] = (string?)a["name"] };
        });
    }
}
`);
  const c = catalogueFromSource(dir);
  assert.deepEqual(args(c, 'core.add')?.sort(), ['level', 'linked', 'name', 'skewEnd', 'skewStart']);
});

test('the tunnel lining commands list axis, level and linked', () => {
  const c = catalogueFromSource();
  for (const n of ['civil.addTunnelLining', 'civil.updateTunnelLining']) {
    for (const k of ['axis', 'level', 'linked', 'skewStart', 'skewEnd']) assert.ok(args(c, n)?.includes(k), `${n} lacks ${k}`);
  }
});

test('keys read through a loop over a named list of literals, each typed by its own loop', () => {
  const c = catalogueFromSource();
  const of = (n) => Object.fromEntries(c.queries.concat(c.commands).find((x) => x.name === n)?.args.map((a) => [a.name, a.type]) ?? []);
  for (const n of ['architecture.roofCutoutPreview', 'architecture.addRoofOpening', 'architecture.updateRoofOpening']) {
    const a = of(n);
    assert.equal(a.width, 'float', `${n} width`);
    assert.equal(a.depth, 'float', `${n} depth`);
    assert.equal(a.covered, 'float', `${n} covered`);
    assert.equal(a.floorMode, 'str', `${n} floorMode`);
    assert.equal(a.wallTypeId, 'str', `${n} wallTypeId`);
  }
});

test('an argument\'s note, written as // catalogue <key>: lines in the handler or a helper it hands its arguments to', () => {
  const dir = mkdtempSync(join(tmpdir(), 'cat-'));
  writeFileSync(join(dir, 'R.cs'), `
public static partial class R
{
    static JsonObject Draft(IModelView m, JsonObject a)
    {
        // catalogue attrs: the fields to change; attrs.layers is a list
        // catalogue attrs: of {material, thickness, role?, name?}.
        foreach (var (k, v) in a["attrs"] as JsonObject ?? []) { }
        return new JsonObject();
    }

    public static void Register(IModuleRegistry r)
    {
        r.Command("update", "Change", (ctx, a) =>
        {
            // catalogue id: the roof's id.
            var id = (string?)a["id"];
            Draft(ctx.Model, a);
            return null;
        });
        r.Command("other", "Other", (ctx, a) => { var id = (string?)a["id"]; return null; });
    }
}
`);
  const c = catalogueFromSource(dir);
  const update = c.commands.find((x) => x.name === 'core.update');
  assert.deepEqual(update.args, [
    { name: 'id', type: 'str', doc: 'the roof\'s id.' },
    { name: 'attrs', type: 'dict', doc: 'the fields to change; attrs.layers is a list of {material, thickness, role?, name?}.' },
  ]);
  assert.deepEqual(c.commands.find((x) => x.name === 'core.other').args, [{ name: 'id', type: 'str' }]);
});
