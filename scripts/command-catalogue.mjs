#!/usr/bin/env node
/**
 * The command catalogue (docs/python.md, docs/mcp.md; decision 489): every engine command and query with the
 * arguments its handler reads, found in the engine's source, written as engine/src/Platform/Lapin.Protocol/catalogue.json.
 * The engine embeds it and serves it as `session.catalogue` (with each command's label and module as the running engine
 * has them), so the MCP bridge and the Python package (python/lapinbim) know the arguments in an installed app too,
 * where there is no source.
 *
 * What it reads, per handler (`r.Command("name", "Label", …)` / `r.Query("name", …)`, up to the next one or the end of
 * the registering method): every `a["key"]` (or `a?["key"]`), `P(a, "x", "y")`, `Number(a, "k")`, and the keys read by the helpers it hands
 * its `a` to (`Args.Ids(a)`, `WallsAlong.Add(ctx, a, …)`: any static method of the engine taking a JsonObject, two levels
 * deep). A key's type is guessed from how it is read ((string?) or Args.Str → str, Json.Number → float, TryGetValue<bool> → bool,
 * `as JsonArray` → list, `as JsonObject` → dict), else left out. Keys read further away are not seen; the command's error
 * then names what is missing.
 *
 * The Lapin.Protocol build runs it before compiling (Lapin.Protocol.csproj), so the embedded file follows the source.
 *
 *   node scripts/command-catalogue.mjs            write the file (only when it changed)
 *   node scripts/command-catalogue.mjs --check    fail when the file is not what the source makes
 *   node scripts/command-catalogue.mjs --print    write it to stdout
 *   node scripts/command-catalogue.mjs --root <engine/src> --out <file>
 *                                                 another repository's (a premium module's, docs/overrides.md): its own
 *                                                 commands, written to <file>, which its module embeds as
 *                                                 Lapin.catalogue.json (CommandCatalogue.ModuleResource)
 */

import { existsSync, readFileSync, readdirSync, utimesSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
export const repoRoot = resolve(here, '..');
export const catalogueFile = join(repoRoot, 'engine/src/Platform/Lapin.Protocol/catalogue.json');

/** Every .cs file under `root` (bin and obj left out), with its text and the module whose folder holds it. */
function sources(root) {
  const out = [];
  const moduleOf = (dir) => {
    for (let d = dir; d.startsWith(root); d = dirname(d)) {
      const f = join(d, 'module.json');
      if (existsSync(f)) try { return JSON.parse(readFileSync(f, 'utf8')).id; } catch { break; }
    }
    return 'core';
  };
  const walk = (dir) => {
    for (const e of readdirSync(dir, { withFileTypes: true }).sort((x, y) => x.name.localeCompare(y.name))) {
      const f = join(dir, e.name);
      if (e.isDirectory()) { if (e.name !== 'bin' && e.name !== 'obj') walk(f); continue; }
      if (e.name.endsWith('.cs')) out.push({ file: f, src: readFileSync(f, 'utf8'), module: moduleOf(dir) });
    }
  };
  if (existsSync(root)) walk(root);
  return out;
}

/** The body of a member starting at `at`: to the brace closing at its own indentation, or to the `;` ending an expression body. */
function bodyAt(src, at) {
  const lineStart = src.lastIndexOf('\n', at) + 1;
  const indent = /^ */.exec(src.slice(lineStart))[0];
  const arrow = src.indexOf('=>', at), brace = src.indexOf('{', at);
  if (arrow >= 0 && (brace < 0 || arrow < brace) && !src.slice(at, arrow).includes('\n' + indent + '{')) {
    const end = src.indexOf(';\n', arrow);
    return src.slice(at, end < 0 ? src.length : end);
  }
  const close = src.indexOf(`\n${indent}}`, at);
  return src.slice(at, close < 0 ? src.length : close);
}

/** A type's declaration at the start of a line (not the word in a comment). */
const TYPE_DECL = /^( *)(?:(?:public|internal|private|protected|static|sealed|abstract|partial|readonly|file|unsafe) +)*(?:record +(?:struct|class) +|class +|struct +|record +|interface +)(\w+)/gm;

/** The type a member at `at`, indented by `indent`, belongs to: the last declared before it less indented. */
const ownerAt = (types, at, indent, src) => types.filter((c) => c.index < at && c[1].length < indent && encloses(src, c, at)).at(-1)?.[2];

/** Whether the type declared by match `c` is still open at `at`: its closing brace (at its own indentation) comes after, or is not found. */
function encloses(src, c, at) {
  if (src === undefined) return true;
  const close = src.indexOf(`\n${c[1]}}`, c.index);
  return close < 0 || close >= at;
}

const ARG = (name) => new RegExp(`\\b${name}\\??\\["(\\w+)"\\]`, 'g');

/** The type a key seems read as, from the text round one of its reads: str, float, int, bool, list, dict; null when unclear. */
function typeHint(before, after) {
  if (/\(string\??\)\s*$/.test(before) || /\b(?:Args\.)?Str\(\s*$/.test(before)) return 'str';
  if (/\((double|float)\??\)\s*$/.test(before) || /Number\(\s*$/.test(before)) return 'float';
  if (/\((int|long)\??\)\s*$/.test(before)) return 'int';
  if (/\(bool\??\)\s*$/.test(before)) return 'bool';
  if (/(?:Try)?Point3?\(\s*$|StoredPoints3?\(\s*$/.test(before)) return 'list';
  const a = after.slice(0, 80);
  if (/^\s*(?:as|is(?: not)?) JsonArray/.test(a)) return 'list';
  if (/^\s*(?:as|is(?: not)?) JsonObject/.test(a)) return 'dict';
  if (/^[^;\n]{0,40}GetValue<bool>/.test(a)) return 'bool';
  if (/^[^;\n]{0,40}GetValue<(?:double|float)>/.test(a)) return 'float';
  if (/^[^;\n]{0,40}GetValue<(?:int|long)>/.test(a)) return 'int';
  if (/^[^;\n]{0,40}GetValue<string>/.test(a)) return 'str';
  return null;
}

/** The engine's named lists of string literals (`static readonly string[] Name = ["a", …]` or `= { "a", … }`), as "Class.Name" and "Name" (null when several differ). */
const namedLists = new Map();
function indexNamedLists(files) {
  namedLists.clear();
  const decl = /^( +)(?:(?:public|internal|private|protected|static|readonly)\s+)*static readonly string\[\] (\w+) = (?:new(?:\s*string)?\[\]\s*)?[[{]([^\]};]*)[\]}];/gm;
  for (const { src } of files) {
    const classes = [...src.matchAll(TYPE_DECL)];
    for (const m of src.matchAll(decl)) {
      const names = [...m[3].matchAll(/"([\w.-]+)"/g)].map((x) => x[1]);
      if (names.length === 0 || /[^\s",\w.-]/.test(m[3])) continue;
      const owner = ownerAt(classes, m.index, m[1].length, src);
      if (owner) namedLists.set(`${owner}.${m[2]}`, names);
      // By its name alone only while no other class has a list of that name.
      const prev = namedLists.get(m[2]);
      namedLists.set(m[2], prev === undefined || (prev && prev.join() === names.join()) ? names : null);
    }
  }
}

/**
 * The values a string key takes, where its handler names them (report #384: `keep` was listed as a bare str): read into a
 * variable, `var keep = (string?)a["keep"] ?? "storey";`, then `keep is not ("storey" or "world")`, `keep is "a" or "b"`,
 * `keep == "a"` or `keep switch { "a" => …, "b" or "c" => … }` in the lines after it; or read straight into one of those
 * (`(string?)a["mode"] is "x" or "y"`, `((string?)a["k"] ?? "d") switch { … }`). {values, default?} when it names two or more.
 */
export function valuesOf(body, v, key) {
  const values = new Set();
  let def;
  const lit = (text) => [...text.matchAll(/"([\w .:/+-]*)"/g)].map((m) => m[1]);
  const read = `\\(string\\??\\)\\s*${v}\\??\\["${key}"\\]`;
  // Straight: (string?)a["k"] is "x" or "y" / is not ("x" or "y") / == "x"; or (… ?? "d") switch.
  for (const m of body.matchAll(new RegExp(`${read}(?:\\s*\\?\\?\\s*"([\\w .:/+-]*)")?\\s*\\)?\\s*(is not \\(|is \\(?|== |switch\\s*\\{)`, 'g'))) {
    if (m[1] !== undefined) def = m[1];
    collect(body.slice(m.index + m[0].length), m[2]);
  }
  // Into a variable.
  for (const m of body.matchAll(new RegExp(`\\bvar (\\w+) = ${read}(?:\\s*\\?\\?\\s*"([\\w .:/+-]*)")?\\s*;`, 'g'))) {
    if (m[2] !== undefined) def = m[2];
    const rest = body.slice(m.index + m[0].length, m.index + m[0].length + 1500);
    for (const u of rest.matchAll(new RegExp(`\\b${m[1]}\\s*(is not \\(|is \\(?|== |switch\\s*\\{)`, 'g'))) collect(rest.slice(u.index + u[0].length), u[1]);
  }
  function collect(after, how) {
    if (how.startsWith('switch')) {
      // The arms up to the switch's close: each `"a" or "b" =>`.
      let depth = 1, end = 0;
      for (; end < after.length && depth > 0; end++) { if (after[end] === '{') depth++; else if (after[end] === '}') depth--; }
      for (const arm of after.slice(0, end).matchAll(/(?:^|[,{\n])\s*((?:"[\w .:/+-]*"\s*(?:or\s*)?)+)=>/g)) for (const x of lit(arm[1])) values.add(x);
      return;
    }
    if (how === '== ') { const m = /^"([\w .:/+-]*)"/.exec(after); if (m) values.add(m[1]); return; }
    // is "a" or "b" / is not ("a" or "b") / is ("a" or "b"): the literals of that pattern only.
    const m = /^\s*((?:"[\w .:/+-]*"\s*(?:or\s*)?)+)/.exec(after);
    if (m) for (const x of lit(m[1])) values.add(x);
  }
  if (def !== undefined) values.add(def);
  return values.size >= 2 ? { values: [...values], ...(def !== undefined ? { default: def } : {}) } : null;
}

/** The keys `body` reads from its JsonObject named `v`, each with the types it seems read as. */
function keysRead(body, v) {
  const keys = new Map();
  const add = (k, t) => { if (!keys.has(k)) keys.set(k, new Set()); if (t) keys.get(k).add(t); };
  for (const m of body.matchAll(ARG(v))) add(m[1], typeHint(body.slice(Math.max(0, m.index - 30), m.index), body.slice(m.index + m[0].length)));
  // A key read through the variable of a loop over literals: `foreach (var k in new[] { "skewStart", "skewEnd" }) … a[k]`
  // (or the first of each tuple of `new[] { ("x", …), … }`).
  for (const loop of body.matchAll(/foreach \(var (?:\(([\w, ]+)\)|(\w+)) in new(?:\s*(?:string)?\[\])? ?\{([^}]*)\}\)/g)) {
    const vars = (loop[1] ?? loop[2]).split(',').map((x) => x.trim());
    const names = [...loop[3].matchAll(loop[1] ? /\(\s*"([\w.-]+)"/g : /"([\w.-]+)"/g)].map((x) => x[1]);
    const rest = body.slice(loop.index + loop[0].length);
    for (const m of rest.matchAll(new RegExp(`\\b${v}\\??\\[${vars[0]}\\]`, 'g')))
      for (const n of names) add(n, typeHint(rest.slice(Math.max(0, m.index - 30), m.index), rest.slice(m.index + m[0].length)));
  }
  // Or over a named list of literals (`foreach (var k in RoofCutouts.NumberFields) … a[k]`, the list a `static readonly
  // string[] NumberFields = ["depth", …]` of the engine's source, by its class and name or by its name alone).
  for (const loop of body.matchAll(/foreach \(var (\w+) in ((?:\w+\.)?\w+)\)/g)) {
    const names = namedLists.get(loop[2]);
    if (!names) continue;
    // Up to the next loop, which may read the same variable name from another list.
    const tail = body.slice(loop.index + loop[0].length);
    const next = tail.search(/\bforeach \(/);
    const rest = next < 0 ? tail : tail.slice(0, next);
    for (const m of rest.matchAll(new RegExp(`\\b${v}\\??\\[${loop[1]}\\]`, 'g')))
      for (const n of names) add(n, typeHint(rest.slice(Math.max(0, m.index - 30), m.index), rest.slice(m.index + m[0].length)));
  }
  // P(a, "x", "y") and Args.Point(a, "x", "y"): two numbers; Number(a, "k"): one.
  for (const m of body.matchAll(new RegExp(`\\(${v}, "(\\w+)", "(\\w+)"`, 'g'))) { add(m[1], 'float'); add(m[2], 'float'); }
  for (const m of body.matchAll(new RegExp(`Number\\(${v}, "(\\w+)"\\)`, 'g'))) add(m[1], 'float');
  for (const m of body.matchAll(new RegExp(`\\(${v}, "(\\w+)"\\)`, 'g'))) add(m[1], null);
  return keys;
}

/** Every static method taking a JsonObject: "Class.Method" → [{param, body}]. */
function helperIndex(files) {
  const index = new Map();
  const decl = /^( +)(?:(?:public|internal|private|protected|static|readonly|unsafe|override|async|sealed|new)\s+)*static\s+[\w<>[\]?,.() ]+?\s(\w+)\(([^)]*\bJsonObject\??\s+\w+[^)]*)\)/gm;
  for (const { src } of files) {
    const classes = [...src.matchAll(TYPE_DECL)];
    for (const m of src.matchAll(decl)) {
      const owner = ownerAt(classes, m.index, m[1].length, src);
      if (!owner) continue;
      const key = `${owner}.${m[2]}`;
      if (!index.has(key)) index.set(key, []);
      // The parameter names in order (null for a type that is not a JsonObject, an `out` one included): a call hands its
      // `a` at some position, and the method reads it under the name at that position, not under its last JsonObject's.
      const params = m[3].split(',').map((p) => /^\s*(?:(?:this|in|ref)\s+)?JsonObject\??\s+(\w+)/.exec(p)?.[1] ?? null);
      index.get(key).push({ params, body: bodyAt(src, m.index), owner });
    }
  }
  return index;
}

/** `body` without its `r.Alias(…);` calls (an alias's mapping reads keys of its own, not of the handler before it). */
function withoutAliases(body) {
  for (let at = body.search(/\br\.Alias\(/); at >= 0; at = body.search(/\br\.Alias\(/)) {
    const open = body.indexOf('(', at) + 1;
    const len = argsOf(body, open).join(',').length;
    let end = body.indexOf(')', open + len);
    if (end < 0) end = body.length;
    body = body.slice(0, at) + body.slice(end + 1);
  }
  return body;
}

/** The arguments of the call whose `(` has just been passed at `at`, split at the top-level commas and trimmed. */
function argsOf(src, at) {
  const out = [];
  let depth = 0, from = at;
  for (let i = at; i < src.length; i++) {
    const c = src[i];
    if (c === '(' || c === '[' || c === '{') depth++;
    else if (c === ')' || c === ']' || c === '}') {
      if (depth === 0) { out.push(src.slice(from, i).trim()); break; }
      depth--;
    } else if (c === ',' && depth === 0) { out.push(src.slice(from, i).trim()); from = i + 1; }
  }
  return out;
}

/**
 * The handler body and the bodies of the helpers it hands `v` to, `depth` levels deep, each with the name it reads `v` under:
 * `visit(body, name)` for each, the handler's first.
 */
function withHelpers(body, v, owner, index, visit, depth = 2, seen = new Set()) {
  visit(body, v);
  if (depth <= 0) return;
  // Qualified (Args.Ids(a), WallsAlong.Add(ctx, a, …), Options.From(ctx.Model, a)) and unqualified calls to a helper of the same class.
  // `v` may stand at any position of the call (`AxisAttrs(ctx.Model, a, fallback, out var source)`, `Linked(source, a)`).
  for (const m of body.matchAll(/(?:\b(\w+)\.)?\b(\w+)\(/g)) {
    const name = `${m[1] ?? owner}.${m[2]}`;
    if (!index.has(name)) continue;
    const pos = argsOf(body, m.index + m[0].length).indexOf(v);
    if (pos < 0) continue;
    for (const h of index.get(name)) {
      const key = `${name}#${pos}`;
      if (seen.has(key) || !h.params[pos]) continue;
      seen.add(key);
      withHelpers(h.body, h.params[pos], h.owner, index, visit, depth - 1, seen);
    }
  }
}

/** The keys a handler body reads through `v` and through the helpers it hands `v` to, `depth` levels deep. */
function keysWithHelpers(body, v, owner, index, depth = 2) {
  const keys = new Map();
  withHelpers(body, v, owner, index, (b, name) => {
    for (const [k, t] of keysRead(b, name)) { if (!keys.has(k)) keys.set(k, new Set()); for (const x of t) keys.get(k).add(x); }
  }, depth);
  return keys;
}

/**
 * What an argument holds, written where it is read, for what its name and type cannot say (a list of objects and their
 * keys, the values a string takes): `// catalogue <key>: <text>` lines in the handler or a helper it hands its arguments
 * to; the lines for one key are one note, in order. Served as the argument's `doc` (the MCP bridge's lapin_info, the
 * Python package's docstrings). `// catalogue returns: <text>` says what the command or query gives back: the entry's
 * `returns` (never an argument). What it does is `// catalogue description: <text>` on the comment lines just above its
 * registration (`descriptionAbove`), so a one-line registration has one too: the entry's `description`.
 */
function notesWithHelpers(body, v, owner, index) {
  const notes = new Map();
  withHelpers(body, v, owner, index, (b) => {
    for (const [, key, text] of b.matchAll(/^[ \t]*\/\/[ \t]*catalogue[ \t]+(\w+):[ \t]*(.*\S)[ \t]*$/gm))
      if (key !== 'description') notes.set(key, notes.has(key) ? `${notes.get(key)} ${text}` : text);
  });
  return notes;
}

/** The values each string key takes, where the handler or a helper it hands its arguments to names them (`valuesOf`). */
function valuesWithHelpers(body, v, owner, index, keys) {
  const out = new Map();
  withHelpers(body, v, owner, index, (b, name) => {
    for (const k of keys) if (!out.has(k) && valuesOf(b, name, k)) out.set(k, valuesOf(b, name, k));
  });
  return out;
}

/** The `// catalogue description: …` lines among the comment lines just above `at` (a registration), in order; undefined when none. */
function descriptionAbove(src, at) {
  const lines = [];
  let end = src.lastIndexOf('\n', at - 1);
  while (end > 0) {
    const start = src.lastIndexOf('\n', end - 1) + 1;
    const line = src.slice(start, end).trim();
    if (!line.startsWith('//')) break;
    const m = /^\/\/\s*catalogue\s+description:\s*(.*\S)\s*$/.exec(line);
    if (m) lines.unshift(m[1]);
    end = start - 1;
  }
  return lines.length ? lines.join(' ') : undefined;
}

const typeOf = (set) => (set.size === 1 ? [...set][0] : null);

/** The names a loop just before `at` gives its variable `v`: the first string of each tuple (or each string) of its `new[] { … }`. */
function loopNames(src, at, v) {
  const before = src.slice(Math.max(0, at - 400), at);
  const loop = [...before.matchAll(new RegExp(`foreach \\(var (?:\\(([\\w, ]+)\\)|(\\w+)) in new(?:\\[\\])? ?\\{([^}]*)\\}\\)`, 'g'))].at(-1);
  if (!loop) return [];
  const vars = (loop[1] ?? loop[2]).split(',').map((x) => x.trim());
  if (vars[0] !== v) return [];
  return [...loop[3].matchAll(loop[1] ? /\(\s*"([\w.-]+)"/g : /"([\w.-]+)"/g)].map((x) => x[1]);
}

/**
 * The catalogue the source makes: {format, commands: [{name, module, label?, args: [{name, type?, doc?}], description?, returns?,
 * deprecated?, use?}], queries: [...]},
 * each list sorted by name, a command's arguments in the order its handler reads them.
 */
/**
 * The typed vocabulary (decision 3800): each command word with its AutoCAD and Rhino names, where it runs, its prompts and the
 * engine commands it ends in, from ui/src/viewport/cad/vocabulary.json (what the command line, HELP and the guide's Commands
 * page read). Written as `words` beside the commands; the engine ignores it until it serves it.
 */
export function vocabularyWords() {
  const file = join(repoRoot, 'ui/src/viewport/cad/vocabulary.json');
  if (!existsSync(file)) return [];
  return JSON.parse(readFileSync(file, 'utf8')).words.map(({ command, label, autocad, rhino, where, prompts, engine, tool }) => ({ command, label, autocad, rhino, where, prompts, engine, ...(tool ? { tool } : {}) }));
}

/**
 * The adjustable commands (engine/src/Platform/Lapin.Platform/AdjustLast.cs): each `Adjust("name", Kind("arg", min: …, max: …), …),`
 * line as [name, [{name, kind, min?, max?}]], the kinds length, angle, count, factor and vector; a choice as {name, kind, options}.
 */
export function adjustFromSource(files) {
  const out = [];
  for (const { file, src } of files) {
    if (!file.endsWith('AdjustLast.cs')) continue;
    for (const m of src.matchAll(/^\s*Adjust\("([\w.-]+)",(.*)\),\s*$/gm)) {
      const params = [...m[2].matchAll(/(Length|Angle|Count|Factor|Vector|Choice)\("(\w+)"((?:,\s*(?:(?:min|max):\s*[-\d.eE]+|carries:\s*"\w+"|"\w+"))*)\)/g)].map((p) => {
        // A choice's words (what several regions become): its options, in order.
        if (p[1] === 'Choice') return { name: p[2], kind: 'choice', options: [...p[3].matchAll(/"(\w+)"/g)].map((o) => o[1]) };
        const bound = (k) => { const b = new RegExp(`${k}:\\s*([-\\d.eE]+)`).exec(p[3]); return b ? { [k]: Number(b[1]) } : {}; };
        const carries = /carries:\s*"(\w+)"/.exec(p[3])?.[1];
        return { name: p[2], kind: p[1].toLowerCase(), ...bound('min'), ...bound('max'), ...(carries ? { carries } : {}) };
      });
      out.push([m[1], params]);
    }
  }
  return out;
}

export function catalogueFromSource(root = join(repoRoot, 'engine/src')) {
  const files = sources(root);
  indexNamedLists(files);
  const index = helperIndex(files);
  const commands = new Map(), queries = new Map();
  for (const { src, module } of files) {
    // A name given as a literal, or as the variable of a loop over literals just above
    // (`foreach (var (command, cls) in new[] { ("updateScaffoldType", …), … }) r.Command(command, "Change type", …)`).
    const marks = [...src.matchAll(/\.(Command|Query)\((?:"([\w.-]+)"|([a-z]\w*)),\s*/g)].filter((m) => m[2] || loopNames(src, m.index, m[3]).length);
    if (!marks.length) continue;
    const classes = [...src.matchAll(TYPE_DECL)];
    marks.forEach((m, i) => {
      let body = src.slice(m.index, marks[i + 1]?.index ?? src.length);
      const end = body.search(/\n {4}\}\n/); // the registering method's end
      if (end > 0) body = body.slice(0, end);
      // An alias registered after it (its mapping reads keys of its own) is not part of its handler.
      body = withoutAliases(body);
      // The handler's JsonObject: (ctx, a) => … or a method group; most handlers name it a.
      const param = /\(\s*\w+\s*,\s*(\w+)\s*\)\s*=>/.exec(body)?.[1] ?? 'a';
      const owner = ownerAt(classes, m.index, /^ */.exec(src.slice(src.lastIndexOf('\n', m.index) + 1))[0].length, src) ?? '';
      const keys = keysWithHelpers(body, param, owner, index);
      const notes = notesWithHelpers(body, param, owner, index);
      const values = valuesWithHelpers(body, param, owner, index, [...keys.keys()]);
      // A method group (`r.Command("x", "X", Run)`): the method's own keys.
      const group = m[1] === 'Command' ? /^"(?:[^"\\]|\\.)*",\s*([\w.]+)\s*\)/.exec(body.slice(m[0].length)) : /^([\w.]+)\s*\)/.exec(body.slice(m[0].length));
      if (group && !keys.size) {
        const [cls, meth] = group[1].includes('.') ? group[1].split('.').slice(-2) : [owner, group[1]];
        for (const h of index.get(`${cls}.${meth}`) ?? []) {
          for (const [k, t] of keysWithHelpers(h.body, h.params.find(Boolean), h.owner, index)) keys.set(k, t);
          for (const [k, t] of notesWithHelpers(h.body, h.params.find(Boolean), h.owner, index)) notes.set(k, t);
        }
      }
      const names = (m[2] ? [m[2]] : loopNames(src, m.index, m[3])).map((n) => (n.includes('.') ? n : `${module}.${n}`));
      const label = m[1] === 'Command' ? /^"((?:[^"\\]|\\.)*)"/.exec(body.slice(m[0].length))?.[1] : undefined;
      const description = descriptionAbove(src, src.lastIndexOf('\n', m.index) + 1);
      for (const name of names) {
        const entry = {
          name, module, ...(label !== undefined ? { label: JSON.parse(`"${label}"`) } : {}),
          args: [...keys].filter(([k]) => k !== 'returns').map(([k, t]) => ({ name: k, ...(typeOf(t) ? { type: typeOf(t) } : {}), ...((!typeOf(t) || typeOf(t) === 'str') && values.has(k) ? values.get(k) : {}), ...(notes.has(k) ? { doc: notes.get(k) } : {}) })),
          ...(description ? { description } : {}),
          ...(notes.has('returns') ? { returns: notes.get('returns') } : {}),
        };
        (m[1] === 'Command' ? commands : queries).set(name, entry);
      }
    });
  }
  // Old names kept for one release (`r.Alias("name", "target"` or `…, a => new JsonObject { … a["key"] … })`, IModuleRegistry.Alias):
  // listed as their target is (a command's or a query's), deprecated, with the name to use; their arguments the keys the
  // mapping reads, then the target's.
  for (const { src, module } of files) {
    for (const m of src.matchAll(/\.Alias\("([\w.-]+)",\s*"([\w.-]+)"/g)) {
      const name = m[1].includes('.') ? m[1] : `${module}.${m[1]}`, use = m[2];
      const target = commands.get(use) ?? queries.get(use);
      if (!target) continue;
      const stmt = argsOf(src, m.index + '.Alias('.length)[2] ?? '';
      const param = /^\(?\s*(\w+)\s*\)?\s*=>/.exec(stmt)?.[1];
      const read = param ? [...keysRead(stmt, param)].map(([k, t]) => ({ name: k, ...(typeOf(t) ? { type: typeOf(t) } : {}) })) : [];
      const description = descriptionAbove(src, src.lastIndexOf('\n', m.index) + 1) ?? `Deprecated: use ${use}.`;
      const entry = {
        name, module, ...(target.label !== undefined ? { label: target.label } : {}),
        args: [...read, ...target.args.filter((x) => !read.some((r) => r.name === x.name))], description, deprecated: true, use,
      };
      (commands.has(use) ? commands : queries).set(name, entry);
    }
  }
  // What Adjust last operation can do again with other values (docs/plan-adjust-last.md, decision 4801): AdjustLast.cs's lines.
  for (const [name, adjust] of adjustFromSource(files)) {
    const c = commands.get(name);
    if (c) commands.set(name, { ...c, adjust });
  }
  const sorted = (map) => [...map.values()].sort((x, y) => (x.name < y.name ? -1 : x.name > y.name ? 1 : 0));
  return { format: 1, commands: sorted(commands), queries: sorted(queries) };
}

/** The catalogue as the file holds it: one entry a line, so a change shows as the lines it changes. */
export function catalogueText(c) {
  const list = (xs) => xs.map((x) => `    ${JSON.stringify(x)}`).join(',\n');
  const words = c.words?.length ? `,\n  "words": [\n${list(c.words)}\n  ]` : '';
  return `{\n  "format": ${c.format},\n  "commands": [\n${list(c.commands)}\n  ],\n  "queries": [\n${list(c.queries)}\n  ]${words}\n}\n`;
}

/** The catalogue as written: from the repo's file when it is there, else made from the source; null when neither is. */
export function readCatalogue() {
  if (existsSync(catalogueFile)) try { return JSON.parse(readFileSync(catalogueFile, 'utf8')); } catch { /* made below */ }
  const c = catalogueFromSource();
  return c.commands.length ? c : null;
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url) && process.argv.includes('--root')) {
  // A premium repository's catalogue: its own source, its own file.
  const arg = (k) => process.argv[process.argv.indexOf(k) + 1];
  if (!process.argv.includes('--out')) { console.error('--root takes --out <file>'); process.exit(1); }
  const text = catalogueText(catalogueFromSource(resolve(arg('--root'))));
  const out = resolve(arg('--out'));
  if (!existsSync(out) || readFileSync(out, 'utf8') !== text) writeFileSync(out, text);
  const c = JSON.parse(text);
  console.log(`command catalogue: ${c.commands.length} commands, ${c.queries.length} queries → ${out}`);
} else if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const text = catalogueText({ ...catalogueFromSource(), words: vocabularyWords() });
  const now = existsSync(catalogueFile) ? readFileSync(catalogueFile, 'utf8') : null;
  if (process.argv.includes('--print')) process.stdout.write(text);
  else if (process.argv.includes('--check')) {
    if (now !== text) { console.error(`${catalogueFile} is not what the engine's source makes: run node scripts/command-catalogue.mjs`); process.exit(1); }
    console.log('command catalogue up to date');
  } else if (now !== text) {
    writeFileSync(catalogueFile, text);
    const c = JSON.parse(text);
    console.log(`command catalogue: ${c.commands.length} commands, ${c.queries.length} queries → ${catalogueFile}`);
  } else {
    // Unchanged: its time moved on, so the build's incremental check does not run this again for nothing.
    const t = new Date();
    utimesSync(catalogueFile, t, t);
  }
}
