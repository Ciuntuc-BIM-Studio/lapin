// The catalogue's rules, the same as Lapin's own (lapin-pro: ui/src/platform/extensions/manifest.ts and packs.ts): a
// manifest's schema, the Lapin versions it names, its licence, and each kind's package file. Node 22, no dependencies.
import { createHash } from 'node:crypto';

export const KINDS = {
  furniture: { ext: ['lapinlib'], code: false },
  template: { ext: ['lapin'], code: false },
  types: { ext: ['lapintypes'], code: false },
  profiles: { ext: ['lapinprofiles'], code: false },
  hatches: { ext: ['pat'], code: false },
  titleBlock: { ext: ['json'], code: false },
  priceList: { ext: ['lapinprices'], code: false },
  symbols: { ext: ['lapinsymbols'], code: false },
  lineTypes: { ext: ['lin'], code: false },
  standards: { ext: ['lapinstandards'], code: false },
  rules: { ext: ['lapinrules'], code: false },
  barShapes: { ext: ['lapinbarshapes'], code: false },
  parameters: { ext: ['lapinparams'], code: false },
  mapping: { ext: ['lapinmapping'], code: false },
  families: { ext: ['lapinfamily'], code: false },
  script: { ext: ['py'], code: true },
  // An extension module (lapin-pro: docs/plan-extension-modules.md): a .lapinext zip with a C# engine half and/or a JS
  // interface plug-in, desktop only; its layout is checked by lapinext.mjs.
  module: { ext: ['lapinext'], code: true },
};
/** `full`: an extension module's (nothing restricts its code), required for kind module and asked by no other kind. */
export const PERMISSIONS = ['model.read', 'model.write', 'files.read', 'files.write', 'network', 'process', 'full'];

/** Who may publish an extension module (plan-extension-modules §4.1): GitHub accounts the maintainer lists, matched with author.github. */
export const MODULE_AUTHORS = ['Ciuntuc-BIM-Studio', 'bau-tech'];
/** The interface's languages besides English (lapin-pro ui/src/i18n): a plug-in ships ui/i18n/<lang>.json for each (§3.3). */
export const UI_LANGUAGES = ['da', 'de', 'el', 'es', 'fr', 'it', 'lo', 'lt', 'pl', 'pt', 'ro', 'ru', 'sv', 'th', 'uk', 'zh'];
/** A contract or SDK version a module is built against: 1.x (any minor) or 1.2 (that minor or later). */
export const CONTRACT = /^(0|[1-9]\d*)\.(x|0|[1-9]\d*)$/;
/** A file or folder name inside a .lapinext. */
export const PACKAGE_NAME = /^[A-Za-z0-9][A-Za-z0-9._-]*$/;
const EULA_FILE = /^[A-Za-z0-9][A-Za-z0-9._-]*\.(?:txt|md)$/;
/** The fixed files at a .lapinext's root. */
export const RESERVED_ROOT = ['manifest.json', 'module.json', 'LICENSE.txt', 'FILES.sha256'];
/** An extension module's module id: its id's last part (ro.ciuntucbimstudio.planning-plus → planning-plus), the prefix of its commands and CSS classes. */
export const moduleIdOf = (id) => id.slice(id.lastIndexOf('.') + 1);
export const MAX_PACKAGE = 64 * 1024 * 1024;

/**
 * Paid extensions (lapin-pro: docs/plan-extensions.md §12, stage 2a): sold by their authors through their own shop, whose
 * public licence API the store asks. The providers accepted, and the kinds that may be sold (named one by one, so a kind
 * added later is not for sale until someone decides it: JS plug-ins and C# modules wait for a sandbox). Extension
 * modules are free for now: `module` is not among them until the user decides (plan-extension-modules §5).
 */
// Gumroad only: Lemon Squeezy closed sign-ups on 16.11.2026 and stops on 31.03.2027 (Lapin decision 660); merchants
// without a licence API (Stripe Managed Payments, Paddle) wait for store-issued keys (lapin-pro plan-extensions §12.10).
export const PROVIDERS = { gumroad: 'Gumroad' };
export const PAID_KINDS = ['furniture', 'template', 'types', 'profiles', 'hatches', 'titleBlock', 'priceList', 'symbols', 'lineTypes', 'standards', 'rules', 'barShapes', 'parameters', 'mapping', 'families', 'script'];
const PRODUCT_ID = /^[A-Za-z0-9_=+/.-]{1,100}$/;
/** The store's address that gives a paid package to a valid licence key: https://<store>/api/licensed/<id>/<version>. */
export const licensedPath = (id, version) => `/api/licensed/${id}/${version}`;
export const isPaid = (m) => !!m && typeof m === 'object' && m.purchase !== undefined;

const ID = /^[a-z0-9]+(?:[.-][a-z0-9]+)*$/;
const SEMVER = /^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(?:-([0-9A-Za-z.-]+))?(?:\+[0-9A-Za-z.-]+)?$/;
const SHA256 = /^[0-9a-f]{64}$/;
const SPDX_TOKEN = /^(?:[A-Za-z0-9][A-Za-z0-9.+-]*|LicenseRef-[A-Za-z0-9.-]+)$/;
const FORUM_USER = /^[A-Za-z0-9_.-]{1,60}$/;
/** A screenshot: a file in the extension's folder (screenshot.webp, screenshot-2.png…) or an https address. */
export const SCREENSHOT_FILE = /^screenshot(?:-[1-9])?\.(?:png|webp|jpg)$/;
export const MAX_SCREENSHOTS = 6;
const isScreenshot = (x) => typeof x === 'string' && (SCREENSHOT_FILE.test(x) || /^https:\/\/[^\s"'<>]+$/i.test(x));
/** A signature by a store key (docs/plan-extensions.md §9.7 in lapin-pro): the key's id (16 hex) and 64 bytes in base64. */
export const isSignature = (s) => !!s && typeof s === 'object' && /^[0-9a-f]{16}$/.test(s.keyId ?? '') && /^[A-Za-z0-9+/]{86}==$/.test(s.value ?? '');
const str = (v) => typeof v === 'string' && v.trim().length > 0;
const https = (u) => /^https:\/\/[^\s/$.?#].[^\s]*$/i.test(u);

export const sha256 = (bytes) => createHash('sha256').update(bytes).digest('hex');

/** Whether a text is an SPDX licence expression (its grammar). */
export function isSpdx(expr) {
  const tokens = String(expr).replace(/[()]/g, ' $& ').trim().split(/\s+/).filter(Boolean);
  if (!tokens.length) return false;
  let depth = 0, wantId = true;
  for (let i = 0; i < tokens.length; i++) {
    const t = tokens[i];
    if (t === '(') { if (!wantId) return false; depth++; continue; }
    if (t === ')') { if (wantId || --depth < 0) return false; continue; }
    if (t === 'AND' || t === 'OR') { if (wantId) return false; wantId = true; continue; }
    if (t === 'WITH') { if (wantId || !SPDX_TOKEN.test(tokens[i + 1] ?? '')) return false; i++; continue; }
    if (!wantId || !SPDX_TOKEN.test(t.replace(/\+$/, ''))) return false;
    wantId = false;
  }
  return depth === 0 && !wantId;
}

/** An SPDX expression evaluated: whether it can be taken under licences for which `ok` holds (OR: either side; AND: both). */
function holds(expr, ok) {
  if (!isSpdx(expr)) return false;
  const tokens = String(expr).replace(/[()]/g, ' $& ').trim().split(/\s+/);
  let i = 0;
  const atom = () => {
    if (tokens[i] === '(') { i++; const v = or(); i++; return v; }
    const id = tokens[i++].replace(/\+$/, '');
    if (tokens[i] === 'WITH') i += 2;
    return ok(id);
  };
  const and = () => { let v = atom(); while (tokens[i] === 'AND') { i++; v = atom() && v; } return v; };
  const or = () => { let v = and(); while (tokens[i] === 'OR') { i++; v = and() || v; } return v; };
  return or();
}

/** The licences Lapin calls permissive (shown so); others are accepted and shown with "read its terms". */
export const PERMISSIVE = new Set(['MIT', 'MIT-0', 'Apache-2.0', 'BSD-2-Clause', 'BSD-3-Clause', 'ISC', '0BSD', 'Zlib', 'Unlicense', 'CC0-1.0', 'CC-BY-4.0', 'PDDL-1.0', 'ODC-By-1.0', 'BSL-1.0', 'PSF-2.0']);
export const isPermissive = (expr) => holds(expr, (id) => PERMISSIVE.has(id));

/** Licences forbidding commercial use besides the Creative Commons NC family (any id with -NC). */
export const NON_COMMERCIAL = new Set(['PolyForm-Noncommercial-1.0.0', 'NCGL-UK-2.0']);
export const isNonCommercialId = (id) => /-NC(?:-|$)/i.test(id) || NON_COMMERCIAL.has(id) || /^LicenseRef-.*non-?commercial/i.test(id);

/**
 * Whether an extension may not be used commercially: no way to take it but under a non-commercial licence (`MIT OR
 * CC-BY-NC-4.0` can be taken under MIT). Accepted in the catalogue, marked „Non-commercial” in Lapin (lapin-pro:
 * ui/src/platform/extensions/manifest.ts, the same rule) and in what validate.mjs prints.
 */
export const isNonCommercial = (expr) => isSpdx(expr) && !holds(expr, (id) => !isNonCommercialId(id));

/** Whether a range of Lapin versions reads (>=0.1.860, >=0.1.860 <0.3.0, ^0.1.900, ~1.2.0, 0.1.x, *, ranges joined by ||). */
export function isRange(range) {
  if (!str(range)) return false;
  return range.split('||').every((part) => part.trim().split(/\s+/).filter(Boolean).every((w) => {
    if (w === '*' || w === 'x') return true;
    const m = /^(\^|~|>=|<=|>|<|=)?v?(.+)$/.exec(w);
    if (!m) return false;
    if (!m[1] && /^\d+(\.(\d+|x|\*))?(\.(x|\*))?$/.test(m[2])) return true;
    return SEMVER.test(m[2]);
  }));
}

/** What is wrong with a manifest, in sentences (none: it is good). `local`: package paths beside a local index allowed. */
export function validateManifest(o, { local = false } = {}) {
  const e = [];
  if (!o || typeof o !== 'object' || Array.isArray(o)) return ['The manifest is not a JSON object.'];
  if (o.schema !== 1) e.push('schema must be 1.');
  if (!str(o.id) || !ID.test(o.id) || o.id.length > 64) e.push('id must be lowercase letters and digits, joined by dots or dashes, at most 64 characters.');
  if (!str(o.name) || o.name.length > 80) e.push('name is required, at most 80 characters.');
  if (!str(o.summary) || o.summary.length > 200) e.push('summary is required, at most 200 characters.');
  if (o.description !== undefined && typeof o.description !== 'string') e.push('description must be text.');
  if (!str(o.version) || !SEMVER.test(o.version)) e.push('version must be a semantic version (1.0.0).');
  const a = o.author;
  if (!a || typeof a !== 'object' || !str(a.name)) e.push('author.name is required.');
  else {
    if (a.github !== undefined && (!str(a.github) || !/^[A-Za-z0-9-]{1,39}$/.test(a.github))) e.push('author.github must be a GitHub user name.');
    if (a.url !== undefined && (!str(a.url) || !https(a.url))) e.push('author.url must be an https address.');
    if (a.forum !== undefined && (!str(a.forum) || !FORUM_USER.test(a.forum))) e.push('author.forum must be a user name on forum.lapinbim.com.');
  }
  if (!str(o.license)) e.push('license is required: an SPDX expression (MIT, CC-BY-4.0…).');
  else if (!isSpdx(o.license)) e.push(`license „${o.license}” is not an SPDX expression.`);
  // A draft may leave the range for the release it waits on (PLACEHOLDER): it is never published so (placeholdersOf).
  if (!isRange(o.lapin) && o.lapin !== PLACEHOLDER) e.push('lapin must be a range of Lapin versions (>=0.1.860).');
  const kind = KINDS[o.kind];
  if (!kind) e.push(`kind must be one of ${Object.keys(KINDS).join(', ')}.`);
  if (o.tags !== undefined && (!Array.isArray(o.tags) || o.tags.length > 12 || o.tags.some((t) => !str(t) || t.length > 30))) e.push('tags must be at most 12 short texts.');
  if (o.languages !== undefined && (!Array.isArray(o.languages) || o.languages.some((l) => typeof l !== 'string' || !/^[a-z]{2}$/.test(l)))) e.push('languages must be two-letter codes (ro, en).');
  if (o.permissions !== undefined && (!Array.isArray(o.permissions) || o.permissions.some((p) => !PERMISSIONS.includes(p)))) e.push(`permissions must be among ${PERMISSIONS.join(', ')}.`);
  if (kind && !kind.code && Array.isArray(o.permissions) && o.permissions.length) e.push('A content pack asks for no permission: it holds no code.');
  if (o.kind === 'module') validateModule(o, e);
  else {
    if (Array.isArray(o.permissions) && o.permissions.includes('full')) e.push('Only an extension module asks for full access.');
    for (const k of ['engine', 'contract', 'ui', 'sdk', 'eula', 'tools']) if (o[k] !== undefined) e.push(`${k} is for an extension module only.`);
  }
  if (o.requires !== undefined && (!Array.isArray(o.requires) || o.requires.some((r) => !str(r) || !ID.test(r)))) e.push('requires must be module ids.');
  const c = o.contents;
  if (!c || typeof c !== 'object' || !str(c.file) || /[\\/]/.test(c.file)) e.push("contents.file is required: the package file's name.");
  else {
    if (kind && !kind.ext.some((x) => c.file.toLowerCase().endsWith(`.${x}`))) e.push(`A ${o.kind} package is a .${kind.ext.join(' or .')} file.`);
    if (c.items !== undefined && (!Array.isArray(c.items) || c.items.some((i) => typeof i !== 'string'))) e.push('contents.items must be a list of names.');
  }
  const p = o.package;
  if (!p || typeof p !== 'object') e.push('package is required: url, sha256 and size.');
  else {
    if (!str(p.url) || (!https(p.url) && !local)) e.push('package.url must be an https address (the release of the package).');
    if (!str(p.sha256) || !SHA256.test(p.sha256)) e.push("package.sha256 must be the file's SHA-256, 64 lowercase hex digits.");
    if (!Number.isInteger(p.size) || p.size <= 0 || p.size > MAX_PACKAGE) e.push(`package.size must be the file's size in bytes, at most ${MAX_PACKAGE}.`);
    if (p.mirror !== undefined && (!str(p.mirror) || !https(p.mirror))) e.push('package.mirror must be an https address.');
    if (p.download !== undefined && (!str(p.download) || !https(p.download))) e.push('package.download must be an https address.');
    if (p.signature !== undefined && !isSignature(p.signature)) e.push('package.signature must be { keyId, value }: a store key id and an Ed25519 signature in base64.');
  }
  if (o.screenshots !== undefined && (!Array.isArray(o.screenshots) || o.screenshots.length > MAX_SCREENSHOTS || o.screenshots.some((x) => !isScreenshot(x)))) e.push(`screenshots must be at most ${MAX_SCREENSHOTS} https addresses or files of its folder (screenshot.webp, screenshot-2.png).`);
  for (const k of ['homepage', 'forum']) if (o[k] !== undefined && (!str(o[k]) || !https(o[k]))) e.push(`${k} must be an https address.`);
  if (o.purchase !== undefined) {
    const b = o.purchase;
    if (!b || typeof b !== 'object' || Array.isArray(b)) e.push('purchase must be { provider, productId, checkoutUrl, terms, price? }.');
    else {
      if (!Object.hasOwn(PROVIDERS, b.provider)) e.push(`purchase.provider must be one of ${Object.keys(PROVIDERS).join(', ')}.`);
      if (typeof b.productId !== 'string' || !PRODUCT_ID.test(b.productId)) e.push("purchase.productId must be the product's id at its provider.");
      if (!str(b.checkoutUrl) || !https(b.checkoutUrl)) e.push('purchase.checkoutUrl must be an https address (where it is bought).');
      if (!str(b.terms) || !https(b.terms)) e.push("purchase.terms must be an https address (the seller's terms of sale and refunds).");
      if (b.price !== undefined && (!str(b.price) || b.price.length > 40)) e.push('purchase.price must be a short text (29 EUR), at most 40 characters.');
    }
    if (kind && !PAID_KINDS.includes(o.kind)) e.push(`A ${o.kind} extension cannot be sold yet.`);
    if (p && typeof p === 'object') {
      let path = null;
      try { path = new URL(p.url).pathname; } catch { /* reported above */ }
      if (str(p.url) && https(p.url) && path !== licensedPath(o.id, o.version)) e.push(`A paid package is given by the store to a licence key: package.url must be https://store.lapinbim.com${licensedPath(o.id, o.version)}.`);
      if (p.mirror !== undefined || p.download !== undefined) e.push('A paid package has no public copy: no package.mirror or package.download.');
    }
  }
  if (o.kind === 'rules' && o.indicative !== true) e.push('A rule pack says its values are indicative: indicative must be true.');
  if (o.kind === 'priceList' && o.indicative !== true) e.push('A price list says its prices are indicative: indicative must be true.');
  if (o.indicative !== undefined && typeof o.indicative !== 'boolean') e.push('indicative must be true or false.');
  return e;
}

/** An extension module's own fields (plan-extension-modules §1, §4, §5), as lapin-pro's manifest.ts checks them. */
/** A tool's name (lapin-pro decision 1011): its engine's ExtensionTools.IsName, the interface's manifest.ts TOOL_NAME. */
export const TOOL_NAME = /^[A-Za-z0-9][A-Za-z0-9_-]{0,63}$/;
/** The platforms a package may carry tools for, as .NET names them (lapin-pro ExtensionTools.Rids). */
export const TOOL_RIDS = ['osx-arm64', 'osx-x64', 'win-x64', 'win-arm64', 'linux-x64', 'linux-arm64'];

function validateModule(o, e) {
  const a = o.author;
  if (!a || typeof a !== 'object' || typeof a.github !== 'string' || !MODULE_AUTHORS.some((x) => x.toLowerCase() === a.github.toLowerCase())) e.push(`An extension module is published by the authors the maintainer lists (author.github one of ${MODULE_AUTHORS.join(', ')}).`);
  if (!Array.isArray(o.permissions) || !o.permissions.includes('full')) e.push('An extension module runs code with full access: permissions must include full.');
  if (o.engine === undefined && o.ui === undefined) e.push('An extension module has an engine half, an interface half, or both: engine or ui is required.');
  if (o.engine !== undefined) {
    const g = o.engine;
    if (!g || typeof g !== 'object' || Array.isArray(g) || Object.keys(g).some((k) => k !== 'assembly') || typeof g.assembly !== 'string' || !PACKAGE_NAME.test(g.assembly) || !g.assembly.toLowerCase().endsWith('.dll')) e.push("engine must be { assembly }: the engine module's .dll, a file name in the package's engine/ folder.");
    if (typeof o.contract !== 'string' || !CONTRACT.test(o.contract)) e.push('contract must be the engine contract it is built against (1.x, 1.2).');
  } else if (o.contract !== undefined) e.push('contract goes with engine.');
  if (o.ui !== undefined) {
    const u = o.ui;
    if (!u || typeof u !== 'object' || Array.isArray(u) || Object.keys(u).some((k) => k !== 'css') || (u.css !== undefined && typeof u.css !== 'boolean')) e.push('ui must be { css? }: the plug-in is ui/plugin.js, its styles ui/plugin.css when css is true.');
    if (typeof o.sdk !== 'string' || !CONTRACT.test(o.sdk)) e.push('sdk must be the interface SDK it is built against (1.x, 1.2).');
  } else if (o.sdk !== undefined) e.push('sdk goes with ui.');
  if (o.tools !== undefined) {
    // Programs of its own (lapin-pro decision 1011, contract 1.2): native, at tools/<platform>/<name>, run apart by its engine half.
    const t = o.tools;
    if (!Array.isArray(t) || t.length === 0 || t.length > 16 || t.some((x) => typeof x !== 'string' || !TOOL_NAME.test(x)) || new Set(t.map((x) => String(x).toLowerCase())).size !== t.length) e.push('tools must be the names of its programs (letters, digits, - and _), each once.');
    else if (o.engine === undefined) e.push('tools go with engine: its engine half runs them.');
    if (!Array.isArray(o.permissions) || !o.permissions.includes('process')) e.push('An extension module with tools runs programs: permissions must include process.');
  }
  if (o.eula !== undefined) {
    const l = o.eula;
    if (!l || typeof l !== 'object' || Array.isArray(l) || typeof l.file !== 'string' || !EULA_FILE.test(l.file) || RESERVED_ROOT.includes(l.file) || !str(l.version) || l.version.length > 40) e.push("eula must be { file, version }: a .txt or .md file at the package's root (not LICENSE.txt) and its version.");
  }
}

// ------------------------------------------------------------ the catalogue's own rules for modules (not Lapin's)

/**
 * Where an extension module's package is built from (stage S6): the source repository and the exact commit, the lapin-pro
 * commit it builds against (the contract assemblies, @lapin/extension-kit, the shared libraries' lockfile), and the
 * toolchain. The catalogue's CI rebuilds the package from these (tools/build-module.mjs) and it must come out byte for byte
 * the manifest's package. Catalogue-only: it sits in `package`, which describes the zip and is never in the zip, so the
 * package's own manifest.json stays the catalogue's but for `package`, as Lapin checks.
 */
export const SOURCE_KEYS = ['repo', 'commit', 'tag', 'lapinPro', 'lapinProRepo', 'dotnet', 'node'];
export const LAPIN_PRO_REPO = 'https://github.com/Ciuntuc-BIM-Studio/lapin-pro';
const COMMIT = /^[0-9a-f]{40}$/;
const GIT_URL = /^https:\/\/[A-Za-z0-9.-]+(?::\d+)?\/[A-Za-z0-9._\/-]+$/;
const TAG = /^[A-Za-z0-9][A-Za-z0-9._\/-]{0,99}$/;

/** What the index says of a module's package, set by publish.mjs from the package itself (never written by hand). */
export const PACKAGE_MODULE_KEYS = ['requires', 'files', 'unpacked', 'desktopOnly'];

/** The marker of a value the publisher has still to fill in: a manifest holding it is a draft, never published. */
export const PLACEHOLDER = 'PLACEHOLDER';

/** Where a manifest still holds a placeholder ("license", "eula.version"…): none, it may be published. */
export function placeholdersOf(o, path = '') {
  if (typeof o === 'string') return o.includes(PLACEHOLDER) ? [path || '(the manifest)'] : [];
  if (Array.isArray(o)) return o.flatMap((v, i) => placeholdersOf(v, `${path}[${i}]`));
  if (o && typeof o === 'object') return Object.entries(o).flatMap(([k, v]) => placeholdersOf(v, path ? `${path}.${k}` : k));
  return [];
}
export const isDraft = (m) => placeholdersOf(m).length > 0;

/**
 * The catalogue's rules beyond Lapin's manifest rules (validateManifest stays equal to Lapin's manifest.ts): a module names
 * its source (package.source), another kind does not; package.module, when there, is what publish.mjs wrote.
 */
export function catalogueProblems(o) {
  const e = [];
  const p = o?.package;
  if (!p || typeof p !== 'object') return e;
  if (o.kind !== 'module') {
    if (p.source !== undefined) e.push('package.source is for an extension module only.');
    if (p.module !== undefined) e.push('package.module is for an extension module only.');
    return e;
  }
  const s = p.source;
  if (!s || typeof s !== 'object' || Array.isArray(s)) {
    e.push('An extension module names its source: package.source { repo, commit, lapinPro, dotnet, node } (its package is rebuilt from it, byte for byte).');
    return e;
  }
  for (const k of Object.keys(s)) if (!SOURCE_KEYS.includes(k)) e.push(`package.source.${k} is not a source field (${SOURCE_KEYS.join(', ')}).`);
  if (typeof s.repo !== 'string' || !GIT_URL.test(s.repo)) e.push('package.source.repo must be the https address of its git repository.');
  if (s.commit !== PLACEHOLDER && (typeof s.commit !== 'string' || !COMMIT.test(s.commit))) e.push('package.source.commit must be the full commit (40 lowercase hex digits) the package is built from.');
  if (s.tag !== undefined && (typeof s.tag !== 'string' || !TAG.test(s.tag))) e.push('package.source.tag must be a tag name (v1.0.0), which must point at the commit.');
  if (s.lapinPro !== PLACEHOLDER && (typeof s.lapinPro !== 'string' || !COMMIT.test(s.lapinPro))) e.push('package.source.lapinPro must be the full lapin-pro commit it builds against.');
  if (s.lapinProRepo !== undefined && (typeof s.lapinProRepo !== 'string' || !GIT_URL.test(s.lapinProRepo))) e.push('package.source.lapinProRepo must be an https git address.');
  if (o.engine !== undefined && (typeof s.dotnet !== 'string' || !/^\d+\.\d+\.\d+$/.test(s.dotnet))) e.push('package.source.dotnet must be the exact .NET SDK it builds with (10.0.300).');
  if (s.dotnet !== undefined && (typeof s.dotnet !== 'string' || !/^\d+\.\d+\.\d+$/.test(s.dotnet))) e.push('package.source.dotnet must be an exact .NET SDK version (10.0.300).');
  if (typeof s.node !== 'string' || !/^\d+(?:\.\d+){0,2}$/.test(s.node)) e.push('package.source.node must be the Node version it builds with (22, or 22.22.3).');
  const x = p.module;
  if (x !== undefined) {
    const okReq = (r) => r && typeof r === 'object' && !Array.isArray(r) && Object.entries(r).every(([k, v]) => ID.test(k) && typeof v === 'string');
    if (!x || typeof x !== 'object' || Array.isArray(x) || Object.keys(x).some((k) => !PACKAGE_MODULE_KEYS.includes(k))
      || !okReq(x.requires) || !Number.isInteger(x.files) || x.files < 1 || !Number.isInteger(x.unpacked) || x.unpacked < 1 || x.desktopOnly !== true) e.push('package.module is written by publish.mjs: { requires, files, unpacked, desktopOnly: true }.');
  }
  return e;
}

// ------------------------------------------------------------ what the store key signs

/**
 * The text a package's signature is over: its id, version, SHA-256 and size, so a signed manifest names one exact file.
 * Lapin builds the same text (ui/src/platform/extensions/signature.ts in lapin-pro).
 */
export const packageMessage = (m) => `lapin-extension-package\n1\n${m.id}\n${m.version}\n${m.package.sha256}\n${m.package.size}\n`;
/** A store key's id: the first 16 hex digits of the SHA-256 of its 32 raw public bytes. */
export const keyIdOf = (rawPublicKey) => sha256(rawPublicKey).slice(0, 16);

// ------------------------------------------------------------ the package files, by kind

const utf8 = (b) => { try { return new TextDecoder('utf-8', { fatal: true }).decode(b).replace(/^﻿/, ''); } catch { throw new Error('the file is not UTF-8 text'); } };
const json = (b) => { try { return JSON.parse(utf8(b)); } catch (x) { throw new Error(x.message.startsWith('the file') ? x.message : 'the file is not JSON'); } };

/** A pack file as its library's Export writes it: its format name and a version Lapin can read. */
function packJson(bytes, format, what) {
  const o = json(bytes);
  if (!o || typeof o !== 'object' || Array.isArray(o) || o.format !== format) throw new Error(`not a Lapin ${what}`);
  if (typeof o.version !== 'number' || o.version > 1) throw new Error(`the ${what} was written by a newer Lapin`);
  return o;
}

/** Checks a package's file for its kind; throws a sentence when it is not what Lapin takes. Returns what it holds. */
export function checkPackage(kind, bytes) {
  switch (kind) {
    case 'furniture': {
      const o = json(bytes);
      if (o.format !== 'lapin-furniture-library' || typeof o.version !== 'number' || o.version > 1) throw new Error('not a Lapin furniture library, version 1 (My furniture → Export)');
      if (!Array.isArray(o.items) || !o.items.length) throw new Error('the furniture library has no item');
      for (const it of o.items) if (!str(it?.name) || !str(it?.type?.class) || typeof it?.type?.spec !== 'object' || !str(it?.type?.spec?.kind)) throw new Error('an item has no name, type class or spec kind');
      return o.items.map((i) => i.name);
    }
    case 'template': {
      // A .lapin is a zip (format 3, docs/format-lapin.md in lapin-pro): its local file header first.
      if (bytes.length < 22 || bytes[0] !== 0x50 || bytes[1] !== 0x4b || bytes[2] !== 0x03 || bytes[3] !== 0x04) throw new Error('not a .lapin file (a zip)');
      return [];
    }
    case 'types': {
      // A type pack (Manage → Type packs… → Export types…, the engine's types.export): types with what they are made of.
      const o = json(bytes);
      if (o.format !== 'lapin-type-pack' || typeof o.version !== 'number' || o.version > 1) throw new Error('not a Lapin type pack, version 1 (Manage → Type packs… → Export types…)');
      const item = (t) => str(t?.ref) && str(t?.class) && str(t?.name) && t.attrs && typeof t.attrs === 'object' && !Array.isArray(t.attrs);
      if (!Array.isArray(o.types) || !o.types.length) throw new Error('the type pack has no type');
      if (!o.types.every(item) || (o.resources !== undefined && (!Array.isArray(o.resources) || !o.resources.every(item)))) throw new Error('an item has no ref, class, name or attrs');
      if (o.types.some((t) => !t.class.endsWith('Type'))) throw new Error('a type pack holds types only');
      const refs = [...o.types, ...(o.resources ?? [])].map((t) => t.ref);
      if (new Set(refs).size !== refs.length) throw new Error('a ref is in the pack twice');
      if (o.types.some((t) => t.material !== undefined && !(o.resources ?? []).some((r) => r.ref === t.material))) throw new Error("a type's material is not in the pack");
      if ((o.resources ?? []).some((r) => /^Ifc(Project|Site|Building|BuildingStorey|Space|Rel)/.test(r.class))) throw new Error('the spatial structure and relationships do not come with types');
      return o.types.map((t) => t.name);
    }
    case 'profiles': {
      const o = json(bytes);
      if (o.format !== 'lapin-profiles' || typeof o.version !== 'number' || o.version > 1) throw new Error('not a Lapin profile library, version 1');
      if (!str(o.name) || !Array.isArray(o.profiles) || !o.profiles.length) throw new Error('the profile library has no name or no profile');
      for (const p of o.profiles) if (!str(p?.name) || !str(p?.kind)) throw new Error('a profile has no name or kind');
      return o.profiles.map((p) => p.name);
    }
    case 'hatches': {
      const names = [];
      let lines = 0;
      for (const raw of utf8(bytes).split(/\r?\n/)) {
        const line = raw.replace(/;.*$/, '').trim();
        if (!line) continue;
        if (line.startsWith('*')) {
          if (names.length && !lines) throw new Error(`the pattern ${names.at(-1)} has no line`);
          const name = line.slice(1).split(',')[0].trim();
          if (!name) throw new Error('a pattern has no name');
          names.push(name.toUpperCase()); lines = 0;
        } else {
          if (!names.length) throw new Error('not a .pat file: it does not start with a *NAME line');
          if (!/^-?[\d.]+(\s*,\s*-?[\d.eE+-]+)+$/.test(line)) throw new Error(`a line of ${names.at(-1)} is not numbers`);
          lines++;
        }
      }
      if (!names.length || !lines) throw new Error('the file has no complete hatch pattern');
      return names;
    }
    case 'titleBlock': {
      const o = json(bytes);
      if ((o.format !== undefined && o.format !== 'lapin.titleBlock') || !str(o.name) || !Array.isArray(o.template?.items)) throw new Error('not a Lapin title block (Title blocks → Export)');
      return [o.name];
    }
    case 'priceList': {
      const o = json(bytes);
      if (o.format !== 'lapin-price-list' || typeof o.version !== 'number' || o.version > 1) throw new Error('not a Lapin price list, version 1');
      if (!str(o.name) || !/^[A-Z]{3}$/.test(o.currency ?? '')) throw new Error('the price list has no name or currency');
      if (o.indicative !== true) throw new Error('a price list says its prices are indicative (indicative: true)');
      if (!Array.isArray(o.rows) || !o.rows.length) throw new Error('the price list has no row');
      for (const r of o.rows) {
        if (!str(r?.c) || typeof r.n !== 'string' || typeof r.u !== 'string') throw new Error('a row has no code, description or unit');
        for (const k of ['m', 'l', 'e', 't', 'h', 'q']) if (r[k] !== undefined && !(typeof r[k] === 'number' && Number.isFinite(r[k]) && r[k] >= 0)) throw new Error(`the row ${r.c} has a price that is not a number`);
      }
      return [`${o.rows.length} rows`];
    }
    case 'symbols': {
      const o = packJson(bytes, 'lapin-symbols', 'symbol library');
      if (!Array.isArray(o.symbols) || !o.symbols.length) throw new Error('the symbol library has no symbol');
      for (const s of o.symbols) if (!str(s?.name) || !Array.isArray(s?.def?.items) || !s.def.items.length) throw new Error('a symbol has no name or draws nothing');
      return o.symbols.map((s) => s.name);
    }
    case 'lineTypes': {
      const names = [];
      let pattern = 0;
      for (const raw of utf8(bytes).split(/\r?\n/)) {
        const line = raw.replace(/;.*$/, '').trim();
        if (!line) continue;
        if (line.startsWith('*')) {
          if (names.length && !pattern) throw new Error(`the line type ${names.at(-1)} has no pattern`);
          const name = line.slice(1).split(',')[0].trim();
          if (!name) throw new Error('a line type has no name');
          names.push(name); pattern = 0;
        } else {
          if (!names.length) throw new Error('not a .lin file: it does not start with a *NAME line');
          if (!/^[Aa]\s*,/.test(line)) throw new Error(`a line of ${names.at(-1)} does not start with A,`);
          pattern++;
        }
      }
      if (!names.length || !pattern) throw new Error('the file has no complete line type');
      return names;
    }
    case 'standards': {
      const o = packJson(bytes, 'lapin-standards', 'standards file');
      if (!o.drafting || typeof o.drafting !== 'object' || Array.isArray(o.drafting)) throw new Error('the standards file has no drafting standards');
      return [str(o.name) ? o.name : 'standards'];
    }
    case 'rules': {
      const o = packJson(bytes, 'lapin-rules', 'rule pack');
      if (!str(o.name)) throw new Error('the rule pack has no name');
      if (o.indicative === false) throw new Error('a rule pack from an extension says its values are indicative');
      if (!Object.keys(o).some((k) => !['format', 'version', 'name', 'description', 'indicative'].includes(k))) throw new Error('the rule pack has no rules');
      return [o.name];
    }
    case 'barShapes': {
      const o = packJson(bytes, 'lapin-bar-shapes', 'bar shapes file');
      if (!Array.isArray(o.shapes) || !o.shapes.length) throw new Error('the bar shapes file has no shape');
      for (const s of o.shapes) if (!str(s?.code) || typeof s?.label !== 'string') throw new Error('a shape has no code or label');
      return o.shapes.map((s) => `${s.code} ${s.label}`.trim());
    }
    case 'parameters': {
      const o = packJson(bytes, 'lapin-parameters', 'parameters file');
      if (!Array.isArray(o.parameters) || !o.parameters.length) throw new Error('the parameters file has no parameter');
      for (const p of o.parameters) if (!str(p?.name) || !str(p?.kind)) throw new Error('a parameter has no name or kind');
      return o.parameters.map((p) => p.name);
    }
    case 'mapping': {
      const o = json(bytes);
      if (o.app !== 'lapin' || (o.kind !== 'table' && o.kind !== 'layers')) throw new Error('not a Lapin mapping file');
      if (typeof o.version === 'number' && o.version > 1) throw new Error('written by a newer Lapin');
      if (o.kind === 'table') {
        if (!str(o.target) || !Array.isArray(o.mapping) || !o.mapping.length || o.mapping.some((e) => typeof e?.header !== 'string')) throw new Error('the table mapping has no target or a column without heading');
        return [o.target];
      }
      if (!Array.isArray(o.layers) || !o.layers.length || o.layers.some((e) => typeof e?.layer !== 'string')) throw new Error('the layer map has no layer or a layer without name');
      return o.layers.map((l) => l.layer);
    }
    case 'families': {
      const o = packJson(bytes, 'lapin-family', 'family');
      if (!str(o.name)) throw new Error('the family has no name');
      if (!o.def || typeof o.def !== 'object' || Array.isArray(o.def)) throw new Error('the family has no definition');
      return [o.name];
    }
    case 'script': {
      const text = utf8(bytes);
      if (text.includes('\0')) throw new Error('the script is not text');
      if (!/^# lapin:/m.test(text.split('\n').slice(0, 5).join('\n'))) throw new Error('a script starts with its header line: # lapin: name="…", version="…"');
      return [];
    }
    case 'module': throw new Error('an extension module is checked with its manifest: lapinext.mjs, checkLapinext');
    default: throw new Error(`no such kind: ${kind}`);
  }
}
