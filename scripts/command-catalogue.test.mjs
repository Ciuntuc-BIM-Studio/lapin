// The catalogue scanner (scripts/command-catalogue.mjs): node --test scripts/command-catalogue.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { mkdtempSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { catalogueFromSource, valuesOf } from './command-catalogue.mjs';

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

test('what a command or query gives back, written as // catalogue returns: lines, is the entry\'s returns and never an argument', () => {
  const dir = mkdtempSync(join(tmpdir(), 'cat-'));
  writeFileSync(join(dir, 'S.cs'), `
public static partial class S
{
    static JsonObject Find(IQueryContext q, JsonObject a)
    {
        // catalogue kinds: "wall" or "slab".
        // catalogue returns: {candidates: [{id, kind}],
        // catalogue returns: notes}.
        var kinds = a["kinds"] as JsonArray;
        return new JsonObject();
    }

    public static void Register(IModuleRegistry r)
    {
        r.Query("find", (q, a) => Find(q, a));
        r.Query("zones", (q, a) => Zones(q));
        // catalogue returns: {links, storeys}.
        r.Query("plain", (q, a) => { var id = (string?)a["id"]; return null; });
    }
}
`);
  const c = catalogueFromSource(dir);
  const find = c.queries.find((x) => x.name === 'core.find');
  assert.deepEqual(find.args, [{ name: 'kinds', type: 'list', doc: '"wall" or "slab".' }]);
  assert.equal(find.returns, '{candidates: [{id, kind}], notes}.');
  assert.equal(c.queries.find((x) => x.name === 'core.zones').returns, '{links, storeys}.');
  assert.equal(c.queries.find((x) => x.name === 'core.plain').returns, undefined);
});

test('what a command does, written as // catalogue description: just above its registration, is its description; an alias is listed deprecated with its target', () => {
  const dir = mkdtempSync(join(tmpdir(), 'cat-'));
  writeFileSync(join(dir, 'S.cs'), `
public static partial class S
{
    public static void Register(IModuleRegistry r)
    {
        // A comment of the code's own.
        // catalogue description: Every room's heat loss,
        // catalogue description: in one answer.
        r.Query("heatLoss", (q, _) => null);
        r.Command("setPartValues", "Part values", (ctx, a) => { var v = a["values"] as JsonObject; return null; });
        r.Alias("setFamilyValues", "core.setPartValues");
        // catalogue description: Deprecated: use core.placePart (familyId is its typeId).
        r.Alias("placeFamily", "core.placePart", a =>
        {
            var o = (JsonObject)a.DeepClone();
            o["typeId"] = a["familyId"]?.DeepClone();
            return o;
        });
        r.Command("placePart", "Place part", (ctx, a) => { var t = (string?)a["typeId"]; return null; });
        r.Alias("gone", "core.nothing");
    }
}
`);
  const c = catalogueFromSource(dir);
  assert.equal(c.queries.find((x) => x.name === 'core.heatLoss').description, "Every room's heat loss, in one answer.");
  const set = c.commands.find((x) => x.name === 'core.setPartValues');
  assert.equal(set.description, undefined);
  // The alias's mapping is not read as setPartValues' own arguments.
  assert.deepEqual(set.args.map((x) => x.name), ['values']);
  const old = c.commands.find((x) => x.name === 'core.setFamilyValues');
  assert.deepEqual([old.label, old.deprecated, old.use, old.description], ['Part values', true, 'core.setPartValues', 'Deprecated: use core.setPartValues.']);
  assert.deepEqual(old.args.map((x) => x.name), ['values']);
  const place = c.commands.find((x) => x.name === 'core.placeFamily');
  assert.deepEqual(place.args.map((x) => x.name), ['familyId', 'typeId']);
  assert.equal(place.description, 'Deprecated: use core.placePart (familyId is its typeId).');
  assert.equal(c.commands.find((x) => x.name === 'core.gone'), undefined);
});

test('the scan module\'s commands and queries say their arguments and what they return (Scan to BIM, S3)', async () => {
  const { readCatalogue } = await import('./command-catalogue.mjs');
  const c = readCatalogue();
  const all = [...c.commands, ...c.queries].filter((x) => x.name.startsWith('scan.'));
  assert.deepEqual(all.map((x) => x.name).sort(), ['scan.accept', 'scan.candidatePoints', 'scan.detect', 'scan.deviation', 'scan.deviationPoints', 'scan.options', 'scan.preview', 'scan.reject', 'scan.setOptions', 'scan.zones']);
  for (const e of all) assert.ok(e.returns, `${e.name} says what it returns`);
  const doc = (name, arg) => all.find((x) => x.name === name).args.find((a) => a.name === arg)?.doc ?? '';
  assert.match(doc('scan.detect', 'kinds'), /door/);
  assert.match(doc('scan.accept', 'exteriorThickness'), /seen from one side/);
  assert.match(doc('scan.accept', 'overrides'), /thickness/);
});

test('the values a handler names for a string argument, and its default (in-app report #384)', () => {
  assert.deepEqual(valuesOf('var keep = (string?)a["keep"] ?? "storey"; if (keep is not ("storey" or "world")) throw', 'a', 'keep'), { values: ['storey', 'world'], default: 'storey' });
  assert.deepEqual(valuesOf('var mode = (string?)a["mode"] switch { "cast" => 1, "none" or "off" => 0, _ => 2 };', 'a', 'mode'), { values: ['cast', 'none', 'off'] });
  assert.equal(valuesOf('var x = (string?)a["name"]; if (x == "only") {}', 'a', 'name'), null);
});
