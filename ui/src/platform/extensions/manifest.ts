/**
 * Lapin Extensions (docs/plan-extensions.md): what an extension says of itself, its manifest, as the catalogue's index
 * (`lapin-extensions` on GitHub, published at lapinbim.com/extensions/index.json) carries it, and the pure checks made on it
 * before anything is downloaded: the manifest's schema, the versions (semver) and the range of Lapin versions it works with.
 * The same rules are written for the catalogue's CI (`tools/validate.mjs` in lapin-extensions); a manifest either accepts is
 * accepted by the other.
 */

/**
 * The kinds of extension: content packs (no code) first; Python scripts, which run once the Python console exists; extension
 * modules (docs/plan-extension-modules.md): a signed C# engine module and/or a JS interface plug-in, desktop only.
 */
export const KINDS = ['furniture', 'template', 'types', 'profiles', 'hatches', 'titleBlock', 'priceList', 'symbols', 'lineTypes', 'standards', 'rules', 'barShapes', 'parameters', 'mapping', 'families', 'script', 'module'] as const;
export type ExtensionKind = (typeof KINDS)[number];

export interface KindInfo {
  label: string;
  /** The file the package is. */
  extensions: string[];
  /** Code (a script): installed on the desktop only, and shown with its permissions. */
  code: boolean;
  /** The module whose library it goes into (none: the shell's own). */
  module?: string;
}

export const KIND_INFO: Record<ExtensionKind, KindInfo> = {
  furniture: { label: 'Furniture', extensions: ['lapinlib'], code: false, module: 'furniture' },
  template: { label: 'Project templates', extensions: ['lapin'], code: false },
  // Wall, floor, door, window, column, beam, stair… types with their materials and layers (a .lapintypes, types.importFrom).
  types: { label: 'Types', extensions: ['lapintypes'], code: false, module: 'core' },
  profiles: { label: 'Profiles', extensions: ['lapinprofiles'], code: false, module: 'core' },
  hatches: { label: 'Hatch patterns', extensions: ['pat'], code: false, module: 'core' },
  titleBlock: { label: 'Title blocks', extensions: ['json'], code: false, module: 'core' },
  priceList: { label: 'Price lists', extensions: ['lapinprices'], code: false, module: 'cost' },
  // The libraries of docs/plan-user-extensibility.md §3–§6: each file as the library's Export writes it, kept on this computer and brought into the project on request.
  symbols: { label: 'Symbols', extensions: ['lapinsymbols'], code: false, module: 'core' },
  lineTypes: { label: 'Line types', extensions: ['lin'], code: false, module: 'core' },
  standards: { label: 'Drafting standards', extensions: ['lapinstandards'], code: false, module: 'core' },
  rules: { label: 'Rule packs', extensions: ['lapinrules'], code: false, module: 'core' },
  barShapes: { label: 'Bar shapes', extensions: ['lapinbarshapes'], code: false, module: 'rebar' },
  parameters: { label: 'Shared parameters', extensions: ['lapinparams'], code: false, module: 'core' },
  mapping: { label: 'Table and layer mappings', extensions: ['lapinmapping'], code: false, module: 'core' },
  families: { label: 'Families', extensions: ['lapinfamily', 'lapinpart'], code: false, module: 'studio' },
  script: { label: 'Python scripts', extensions: ['py'], code: true },
  // A .lapinext (a zip, docs/plan-extension-modules.md §1.1): engine/ assemblies, ui/plugin.js, its phrase tables, its licence.
  module: { label: 'Extension modules', extensions: ['lapinext'], code: true },
};

/**
 * What a script may ask for, said to the user before it is installed (a script on the desktop can do what the user can).
 * `full`: an extension module's, which nothing restricts (docs/plan-extension-modules.md §4.2): required for kind `module`,
 * asked by no other kind; its other permissions describe what it does.
 */
export const PERMISSIONS = ['model.read', 'model.write', 'files.read', 'files.write', 'network', 'process', 'full'] as const;
export type Permission = (typeof PERMISSIONS)[number];
export const PERMISSION_LABELS: Record<Permission, string> = {
  'model.read': 'Read the open project',
  'model.write': 'Change the open project',
  'files.read': 'Read files on this computer',
  'files.write': 'Write files on this computer',
  network: 'Reach the internet',
  process: 'Start other programs',
  full: 'Runs code with everything you can do on this computer: read and change your files, use the network, start programs',
};

/**
 * Who may publish an extension module (docs/plan-extension-modules.md §4.1): GitHub accounts the maintainer lists, matched
 * with author.github. The same list is in lapin-extensions' tools/lib.mjs.
 */
export const MODULE_AUTHORS: readonly string[] = ['Ciuntuc-BIM-Studio', 'bau-tech'];

/**
 * The interface's languages besides English (ui/src/i18n): an extension module with an interface half ships one phrase table
 * for each (`ui/i18n/<lang>.json`, §3.3). A test keeps this equal to the translator's list; lapin-extensions' tools/lib.mjs has it too.
 */
export const UI_LANGUAGES: readonly string[] = ['da', 'de', 'el', 'es', 'fr', 'it', 'lo', 'lt', 'pl', 'pt', 'pt-PT', 'ro', 'ru', 'sv', 'th', 'uk', 'zh', 'ja', 'he', 'vi'];

/** A contract or SDK version an extension module is built against: `1.x` (any minor) or `1.2` (that minor or later). */
export const CONTRACT = /^(0|[1-9]\d*)\.(x|0|[1-9]\d*)$/;

/** The module id of an extension module: its id's last part (`ro.ciuntucbimstudio.planning-plus` → `planning-plus`), the prefix of its commands and CSS classes. */
export const moduleIdOf = (id: string): string => id.slice(id.lastIndexOf('.') + 1);

/**
 * Paid extensions (docs/plan-extensions.md §12, stage 2a): sold by their authors through their own shop, the licence key
 * checked by the store with the shop's provider. The providers accepted, and the kinds that may be sold, named one by one
 * (a kind added later is not for sale until decided: JS plug-ins and C# modules wait for a sandbox). The same lists are in
 * lapin-extensions' tools/lib.mjs.
 */
// Gumroad only: Lemon Squeezy closed sign-ups on 16.11.2026 and stops on 31.03.2027 (decision 660); merchants without a
// licence API (Stripe Managed Payments, Paddle) wait for store-issued keys (docs/plan-extensions.md §12.10). Extension modules
// are free for now: `module` is not among the kinds for sale until the user decides (docs/plan-extension-modules.md §5).
export const PROVIDERS = { gumroad: 'Gumroad' } as const;
export type Provider = keyof typeof PROVIDERS;
export const PAID_KINDS: readonly ExtensionKind[] = ['furniture', 'template', 'types', 'profiles', 'hatches', 'titleBlock', 'priceList', 'symbols', 'lineTypes', 'standards', 'rules', 'barShapes', 'parameters', 'mapping', 'families', 'script'];

/** How a paid extension is bought: its provider, the product there, its checkout and terms pages, a price shown as indicative. */
export interface Purchase { provider: Provider; productId: string; checkoutUrl: string; terms: string; price?: string }

/** The store's address that gives a paid package to a valid licence key. */
export const licensedPath = (id: string, version: string) => `/api/licensed/${id}/${version}`;
export const isPaid = (m: Pick<Manifest, 'purchase'>): m is Manifest & { purchase: Purchase } => m.purchase !== undefined;

export interface Author { name: string; github?: string; url?: string; email?: string; /** Their user name on forum.lapinbim.com (set by the store for what is submitted there). */ forum?: string }

export interface ExtensionPackage {
  /** Where the file is: an https address (the author's GitHub release), or, in a local catalogue, a path beside the index. */
  url: string;
  sha256: string;
  size: number;
  /** A copy kept by lapinbim.com (the browser cannot read GitHub's releases); the same bytes, the same SHA-256. */
  mirror?: string;
  /** The store's counting address (store.lapinbim.com/api/download/<id>/<version>): counts the download, then redirects to the copy. Tried first. */
  download?: string;
  /** The store key's signature of `packageMessage` (signature.ts): its id, version, SHA-256 and size. */
  signature?: { keyId: string; value: string };
}

export interface Manifest {
  /** The manifest's own format. */
  schema: 1;
  /** Lowercase, dots and dashes: `ro.ciuntucbimstudio.mobilier-living`; the folder in the catalogue. */
  id: string;
  name: string;
  /** One line for the list. */
  summary: string;
  description?: string;
  /** Pictures for the store's page: files of its folder in the catalogue, or https addresses (Lapin does not show them). */
  screenshots?: string[];
  /** Semver: 1.2.0. */
  version: string;
  author: Author;
  /** An SPDX expression (MIT, CC-BY-4.0, Apache-2.0 OR MIT): required, shown to the user. */
  license: string;
  /** The Lapin versions it works with: `>=0.1.860`, `>=0.1.860 <0.3.0`, `^0.1.900`, `*`. */
  lapin: string;
  kind: ExtensionKind;
  tags?: string[];
  /** The languages of its content (ISO 639-1). */
  languages?: string[];
  /** What a script asks for (none for a content pack). */
  permissions?: Permission[];
  /** The modules it needs beyond its kind's (a script: `scripting`). */
  requires?: string[];
  /** What is in it: the file's name and, to show before installing, its items. */
  contents: { file: string; items?: string[] };
  package: ExtensionPackage;
  homepage?: string;
  /** Its topic on forum.lapinbim.com. */
  forum?: string;
  /** A price list's prices (and any norm) are the author's and indicative: required true for a price list. */
  indicative?: boolean;
  /** Sold by its author through their own shop (stage 2a): its package comes from the store, for a valid licence key. */
  purchase?: Purchase;
  /** An extension module's engine half: its assembly, a file of the package's engine/ folder (module.json's `assembly`). */
  engine?: { assembly: string };
  /** The engine contract its engine half is built against (`1.x`, `1.2`): required with `engine`. */
  contract?: string;
  /** An extension module's interface half: ui/plugin.js, and ui/plugin.css when `css`. */
  ui?: { css?: boolean };
  /** The interface SDK its plug-in is built against (`1.x`, `1.2`): required with `ui`. */
  sdk?: string;
  /** A licence the user accepts before installing (I accept / Cancel): a text file at the package's root, and its version (a new one asks again). */
  eula?: { file: string; version: string };
  /** Programs of its own (decision 1011): native, at tools/<platform>/<name> in the package, run apart by its engine half; needs `process`. */
  tools?: string[];
  /**
   * An extension module's Python part (docs/plan-extension-sideload.md §2, decision 3512): tools for My tools, each a script of the
   * package under python/ with its label, icon and group (the engine's PythonTool checks the same).
   */
  python?: PythonTool[];
  /**
   * The file formats it reads or writes (docs/plan-format-plugins.md, decision 3250): a format plugin says, per format, whether
   * it imports, exports and links (xref) it, and what it is known not to do. Shown in the details and in the Formats tab;
   * code only (a module or a script), since reading a file is code.
   */
  formats?: FormatCapability[];
}

/** A Python tool an extension module brings for My tools: its script (python/….py in the package), its label, icon and group. */
export interface PythonTool { file: string; label: string; icon?: string; group?: string }

/** One file format an extension handles: its name, its files' extensions, what it does with it, and its known limits. */
export interface FormatCapability {
  /** As users call it: `Vectorworks`, `SketchUp`, `DWG`. */
  name: string;
  /** Its files' extensions, lowercase without the dot: `vwx`, `skp`. */
  extensions?: string[];
  /** Opens or brings the file into a project. */
  import?: boolean;
  /** Writes the file. */
  export?: boolean;
  /** Links the file as an external reference, read again when it changes. */
  xref?: boolean;
  /** What it is known not to do yet (versions, objects left out), one sentence each. */
  limits?: string[];
}

/** The kinds that may declare formats: those with code. */
export const FORMAT_KINDS: readonly ExtensionKind[] = ['module', 'script'];
export const MAX_FORMATS = 16;
const FILE_EXT = /^[a-z0-9]{1,10}$/;

/** What is wrong with a manifest's `formats`, pushed onto `e` (decision 3250; lapin-extensions' tools/lib.mjs is to say the same). */
function validateFormats(o: Record<string, unknown>, e: string[]): void {
  const f = o.formats;
  if (f === undefined) return;
  if (!FORMAT_KINDS.includes(o.kind as ExtensionKind)) e.push('formats are for an extension with code (a module or a script).');
  if (!Array.isArray(f) || f.length === 0 || f.length > MAX_FORMATS) { e.push(`formats must be a list of 1 to ${MAX_FORMATS} formats.`); return; }
  const names = new Set<string>();
  for (const x of f as unknown[]) {
    const c = x as Record<string, unknown> | null;
    if (!c || typeof c !== 'object' || Array.isArray(c)) { e.push('Each format is { name, extensions?, import?, export?, xref?, limits? }.'); continue; }
    const name = typeof c.name === 'string' ? c.name.trim() : '';
    if (!name || name.length > 60) e.push('A format\'s name is required, at most 60 characters.');
    else if (names.has(name.toLowerCase())) e.push(`The format „${name}” is listed twice.`);
    else names.add(name.toLowerCase());
    for (const k of ['import', 'export', 'xref'] as const) if (c[k] !== undefined && typeof c[k] !== 'boolean') e.push(`A format's ${k} must be true or false.`);
    if (c.import !== true && c.export !== true && c.xref !== true) e.push(`The format „${name || '?'}” does something: import, export or xref must be true.`);
    if (c.extensions !== undefined && (!Array.isArray(c.extensions) || c.extensions.length === 0 || c.extensions.length > 8 || c.extensions.some((x) => typeof x !== 'string' || !FILE_EXT.test(x)))) e.push('A format\'s extensions must be 1 to 8 file extensions, lowercase, without the dot (vwx).');
    if (c.limits !== undefined && (!Array.isArray(c.limits) || c.limits.length > 12 || c.limits.some((x) => !str(x) || x.length > 200))) e.push('A format\'s limits must be at most 12 sentences of at most 200 characters.');
    const extra = Object.keys(c).filter((k) => !['name', 'extensions', 'import', 'export', 'xref', 'limits'].includes(k));
    if (extra.length) e.push(`A format has no field ${extra.join(', ')}.`);
  }
}

export interface CatalogueIndex {
  format: 'lapin-extensions-index';
  version: 1;
  generated?: string;
  extensions: Manifest[];
}

const ID = /^[a-z0-9]+(?:[.-][a-z0-9]+)*$/;
const SEMVER = /^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(?:-([0-9A-Za-z.-]+))?(?:\+[0-9A-Za-z.-]+)?$/;
const SHA256 = /^[0-9a-f]{64}$/;
const LANG = /^[a-z]{2}$/;
/** An SPDX expression's shape: identifiers (or LicenseRef-…), WITH exceptions, AND / OR, brackets. */
const SPDX_TOKEN = /^(?:[A-Za-z0-9][A-Za-z0-9.+-]*|LicenseRef-[A-Za-z0-9.-]+)$/;
/** At most this big (bytes): a pack, a template with its images. */
export const MAX_PACKAGE = 64 * 1024 * 1024;

/** The SPDX licences Lapin calls permissive (shown so): others are accepted and shown as they are. */
export const PERMISSIVE = new Set(['MIT', 'MIT-0', 'Apache-2.0', 'BSD-2-Clause', 'BSD-3-Clause', 'ISC', '0BSD', 'Zlib', 'Unlicense', 'CC0-1.0', 'CC-BY-4.0', 'PDDL-1.0', 'ODC-By-1.0', 'BSL-1.0', 'PSF-2.0']);

/** Whether a text is an SPDX licence expression (its grammar, not the list of identifiers). */
export function isSpdx(expr: string): boolean {
  const tokens = expr.replace(/[()]/g, ' $& ').trim().split(/\s+/).filter(Boolean);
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

/**
 * An SPDX expression evaluated: whether it can be taken under licences for which `ok` holds (OR: either side is enough;
 * AND: both are needed; a WITH exception goes with its licence). False for what is not an SPDX expression.
 */
function holds(expr: string, ok: (id: string) => boolean): boolean {
  if (!isSpdx(expr)) return false;
  const tokens = expr.replace(/[()]/g, ' $& ').trim().split(/\s+/);
  let i = 0;
  // or := and ('OR' and)*; and := atom ('AND' atom)*; atom := '(' or ')' | id ['WITH' id]
  const atom = (): boolean => {
    if (tokens[i] === '(') { i++; const v = or(); i++; return v; }
    const id = tokens[i++].replace(/\+$/, '');
    if (tokens[i] === 'WITH') i += 2;
    return ok(id);
  };
  const and = (): boolean => { let v = atom(); while (tokens[i] === 'AND') { i++; v = atom() && v; } return v; };
  const or = (): boolean => { let v = and(); while (tokens[i] === 'OR') { i++; v = and() || v; } return v; };
  return or();
}

/** Whether the expression can be taken under licences Lapin calls permissive only. */
export const isPermissive = (expr: string): boolean => holds(expr, (id) => PERMISSIVE.has(id));

/** Licences that forbid commercial use, besides the Creative Commons NC family (any SPDX id with -NC: CC-BY-NC-4.0, CC-BY-NC-SA-4.0, CC-BY-NC-ND-4.0…). */
export const NON_COMMERCIAL = new Set(['PolyForm-Noncommercial-1.0.0', 'NCGL-UK-2.0']);

/** Whether a licence id forbids commercial use: -NC in it (Creative Commons), one of the known others, a LicenseRef saying non-commercial. */
export function isNonCommercialId(id: string): boolean {
  const bare = id.replace(/\+$/, '');
  return /-NC(?:-|$)/i.test(bare) || NON_COMMERCIAL.has(bare) || /^LicenseRef-.*non-?commercial/i.test(bare);
}

/**
 * Whether what the extension holds may not be used commercially: no way to take it but under a non-commercial licence
 * (`MIT OR CC-BY-NC-4.0` can be taken under MIT; `CC-BY-NC-4.0 AND MIT` cannot). Shown as „Non-commercial” in Browse
 * and the details (decision 499, §9.2); accepted in the catalogue.
 */
export const isNonCommercial = (expr: string): boolean => isSpdx(expr) && !holds(expr, (id) => !isNonCommercialId(id));

const str = (v: unknown): v is string => typeof v === 'string' && v.trim().length > 0;
const isHttps = (u: string) => /^https:\/\/[^\s/$.?#].[^\s]*$/i.test(u);

/** What is wrong with a manifest, in sentences; none: it is a good one. `local`: a catalogue on this computer, whose files may be paths. */
export function validateManifest(m: unknown, opts: { local?: boolean } = {}): string[] {
  const e: string[] = [];
  if (!m || typeof m !== 'object' || Array.isArray(m)) return ['The manifest is not a JSON object.'];
  const o = m as Record<string, unknown>;
  if (o.schema !== 1) e.push('schema must be 1.');
  if (!str(o.id) || !ID.test(o.id) || o.id.length > 64) e.push('id must be lowercase letters and digits, joined by dots or dashes, at most 64 characters.');
  if (!str(o.name) || o.name.length > 80) e.push('name is required, at most 80 characters.');
  if (!str(o.summary) || o.summary.length > 200) e.push('summary is required, at most 200 characters.');
  if (o.description !== undefined && typeof o.description !== 'string') e.push('description must be text.');
  if (!str(o.version) || !SEMVER.test(o.version)) e.push('version must be a semantic version (1.0.0).');
  const a = o.author as Record<string, unknown> | undefined;
  if (!a || typeof a !== 'object' || !str(a.name)) e.push('author.name is required.');
  else {
    if (a.github !== undefined && (!str(a.github) || !/^[A-Za-z0-9-]{1,39}$/.test(a.github))) e.push('author.github must be a GitHub user name.');
    if (a.url !== undefined && (!str(a.url) || !isHttps(a.url))) e.push('author.url must be an https address.');
    if (a.forum !== undefined && (!str(a.forum) || !/^[A-Za-z0-9_.-]{1,60}$/.test(a.forum))) e.push('author.forum must be a user name on forum.lapinbim.com.');
  }
  if (!str(o.license)) e.push('license is required: an SPDX expression (MIT, CC-BY-4.0…).');
  else if (!isSpdx(o.license)) e.push(`license „${o.license}” is not an SPDX expression.`);
  if (!str(o.lapin) || parseRange(o.lapin) === null) e.push('lapin must be a range of Lapin versions (>=0.1.860).');
  const kind = o.kind as ExtensionKind;
  if (!KINDS.includes(kind)) e.push(`kind must be one of ${KINDS.join(', ')}.`);
  if (o.tags !== undefined && (!Array.isArray(o.tags) || o.tags.some((t) => !str(t) || t.length > 30) || o.tags.length > 12)) e.push('tags must be at most 12 short texts.');
  if (o.languages !== undefined && (!Array.isArray(o.languages) || o.languages.some((l) => typeof l !== 'string' || !LANG.test(l)))) e.push('languages must be two-letter codes (ro, en).');
  const perms = o.permissions;
  if (perms !== undefined && (!Array.isArray(perms) || perms.some((p) => !PERMISSIONS.includes(p as Permission)))) e.push(`permissions must be among ${PERMISSIONS.join(', ')}.`);
  if (KINDS.includes(kind) && !KIND_INFO[kind].code && Array.isArray(perms) && perms.length) e.push('A content pack asks for no permission: it holds no code.');
  if (kind === 'module') validateModule(o, e);
  else {
    if (Array.isArray(perms) && perms.includes('full')) e.push('Only an extension module asks for full access.');
    for (const k of ['engine', 'contract', 'ui', 'sdk', 'eula', 'tools', 'python'] as const) if (o[k] !== undefined) e.push(`${k} is for an extension module only.`);
  }
  if (o.requires !== undefined && (!Array.isArray(o.requires) || o.requires.some((r) => !str(r) || !ID.test(r)))) e.push('requires must be module ids.');
  const c = o.contents as Record<string, unknown> | undefined;
  if (!c || typeof c !== 'object' || !str(c.file) || /[\\/]/.test(c.file)) e.push('contents.file is required: the package file\'s name.');
  else {
    if (KINDS.includes(kind) && !KIND_INFO[kind].extensions.some((x) => (c.file as string).toLowerCase().endsWith(`.${x}`))) e.push(`A ${kind} package is a .${KIND_INFO[kind].extensions.join(' or .')} file.`);
    if (c.items !== undefined && (!Array.isArray(c.items) || c.items.some((i) => typeof i !== 'string'))) e.push('contents.items must be a list of names.');
  }
  const p = o.package as Record<string, unknown> | undefined;
  if (!p || typeof p !== 'object') e.push('package is required: url, sha256 and size.');
  else {
    if (!str(p.url) || (!isHttps(p.url) && !opts.local)) e.push('package.url must be an https address (the release of the package).');
    if (!str(p.sha256) || !SHA256.test(p.sha256)) e.push('package.sha256 must be the file\'s SHA-256, 64 lowercase hex digits.');
    if (typeof p.size !== 'number' || !Number.isInteger(p.size) || p.size <= 0 || p.size > MAX_PACKAGE) e.push(`package.size must be the file's size in bytes, at most ${MAX_PACKAGE}.`);
    if (p.mirror !== undefined && (!str(p.mirror) || !isHttps(p.mirror))) e.push('package.mirror must be an https address.');
    if (p.download !== undefined && (!str(p.download) || !isHttps(p.download))) e.push('package.download must be an https address.');
    const sig = p.signature as { keyId?: unknown; value?: unknown } | undefined;
    if (sig !== undefined && (!sig || typeof sig !== 'object' || !/^[0-9a-f]{16}$/.test(String(sig.keyId ?? '')) || !/^[A-Za-z0-9+/]{86}==$/.test(String(sig.value ?? '')))) e.push('package.signature must be { keyId, value }: a store key id and an Ed25519 signature in base64.');
  }
  const shots = o.screenshots;
  if (shots !== undefined && (!Array.isArray(shots) || shots.length > 6 || shots.some((x) => typeof x !== 'string' || !(/^screenshot(?:-[1-9])?\.(?:png|webp|jpg)$/.test(x) || /^https:\/\/[^\s"'<>]+$/i.test(x))))) e.push('screenshots must be at most 6 https addresses or files of its folder (screenshot.webp, screenshot-2.png).');
  for (const k of ['homepage', 'forum'] as const) if (o[k] !== undefined && (!str(o[k]) || !isHttps(o[k] as string))) e.push(`${k} must be an https address.`);
  if (kind === 'priceList' && o.indicative !== true) e.push('A price list says its prices are indicative: indicative must be true.');
  if (kind === 'rules' && o.indicative !== true) e.push('A rule pack says its values are indicative: indicative must be true.');
  if (o.indicative !== undefined && typeof o.indicative !== 'boolean') e.push('indicative must be true or false.');
  validateFormats(o, e);
  if (o.purchase !== undefined) {
    const b = o.purchase as Record<string, unknown> | null;
    if (!b || typeof b !== 'object' || Array.isArray(b)) e.push('purchase must be { provider, productId, checkoutUrl, terms, price? }.');
    else {
      if (typeof b.provider !== 'string' || !Object.hasOwn(PROVIDERS, b.provider)) e.push(`purchase.provider must be one of ${Object.keys(PROVIDERS).join(', ')}.`);
      if (typeof b.productId !== 'string' || !/^[A-Za-z0-9_=+/.-]{1,100}$/.test(b.productId)) e.push("purchase.productId must be the product's id at its provider.");
      if (!str(b.checkoutUrl) || !isHttps(b.checkoutUrl)) e.push('purchase.checkoutUrl must be an https address (where it is bought).');
      if (!str(b.terms) || !isHttps(b.terms)) e.push("purchase.terms must be an https address (the seller's terms of sale and refunds).");
      if (b.price !== undefined && (!str(b.price) || b.price.length > 40)) e.push('purchase.price must be a short text (29 EUR), at most 40 characters.');
    }
    if (KINDS.includes(kind) && !PAID_KINDS.includes(kind)) e.push(`A ${kind} extension cannot be sold yet.`);
    if (p && typeof p === 'object') {
      let path: string | null = null;
      try { path = new URL(String(p.url)).pathname; } catch { /* reported above */ }
      if (str(p.url) && isHttps(p.url) && path !== licensedPath(String(o.id), String(o.version))) e.push(`A paid package is given by the store to a licence key: package.url must be https://store.lapinbim.com${licensedPath(String(o.id), String(o.version))}.`);
      if (p.mirror !== undefined || p.download !== undefined) e.push('A paid package has no public copy: no package.mirror or package.download.');
    }
  }
  return e;
}

/** An extension module's own fields (docs/plan-extension-modules.md §1, §4, §5); its package's layout is checked by the catalogue's CI and the engine. */
function validateModule(o: Record<string, unknown>, e: string[]): void {
  const a = o.author as Record<string, unknown> | undefined;
  if (!a || typeof a !== 'object' || typeof a.github !== 'string' || !MODULE_AUTHORS.some((x) => x.toLowerCase() === (a.github as string).toLowerCase())) e.push(`An extension module is published by the authors the maintainer lists (author.github one of ${MODULE_AUTHORS.join(', ')}).`);
  if (!Array.isArray(o.permissions) || !o.permissions.includes('full')) e.push('An extension module runs code with full access: permissions must include full.');
  if (o.engine === undefined && o.ui === undefined && o.python === undefined) e.push('An extension module has an engine half, an interface half, Python tools, or several: engine, ui or python is required.');
  if (o.engine !== undefined) {
    const g = o.engine as Record<string, unknown> | null;
    if (!g || typeof g !== 'object' || Array.isArray(g) || Object.keys(g).some((k) => k !== 'assembly') || typeof g.assembly !== 'string' || !PACKAGE_NAME.test(g.assembly) || !g.assembly.toLowerCase().endsWith('.dll')) e.push("engine must be { assembly }: the engine module's .dll, a file name in the package's engine/ folder.");
    if (typeof o.contract !== 'string' || !CONTRACT.test(o.contract)) e.push('contract must be the engine contract it is built against (1.x, 1.2).');
  } else if (o.contract !== undefined) e.push('contract goes with engine.');
  if (o.ui !== undefined) {
    const u = o.ui as Record<string, unknown> | null;
    if (!u || typeof u !== 'object' || Array.isArray(u) || Object.keys(u).some((k) => k !== 'css') || (u.css !== undefined && typeof u.css !== 'boolean')) e.push('ui must be { css? }: the plug-in is ui/plugin.js, its styles ui/plugin.css when css is true.');
    if (typeof o.sdk !== 'string' || !CONTRACT.test(o.sdk)) e.push('sdk must be the interface SDK it is built against (1.x, 1.2).');
  } else if (o.sdk !== undefined) e.push('sdk goes with ui.');
  if (o.tools !== undefined) {
    const t = o.tools as unknown[];
    if (!Array.isArray(t) || t.length === 0 || t.length > 16 || t.some((x) => typeof x !== 'string' || !TOOL_NAME.test(x)) || new Set(t.map((x) => String(x).toLowerCase())).size !== t.length) e.push('tools must be the names of its programs (letters, digits, - and _), each once.');
    else if (o.engine === undefined) e.push('tools go with engine: its engine half runs them.');
    if (!Array.isArray(o.permissions) || !o.permissions.includes('process')) e.push('An extension module with tools runs programs: permissions must include process.');
  }
  if (o.python !== undefined) {
    const p = o.python as unknown[];
    const ok = (x: unknown) => {
      if (!x || typeof x !== 'object' || Array.isArray(x)) return false;
      const t = x as Record<string, unknown>;
      return Object.keys(t).every((k) => ['file', 'label', 'icon', 'group'].includes(k))
        && typeof t.file === 'string' && PYTHON_FILE.test(t.file) && !t.file.split('/').some((s) => s === '..' || s.startsWith('.'))
        && str(t.label) && t.label.length <= 80
        && (t.icon === undefined || (str(t.icon) && t.icon.length <= 80)) && (t.group === undefined || (str(t.group) && t.group.length <= 80));
    };
    if (!Array.isArray(p) || p.length === 0 || p.length > 64 || !p.every(ok) || new Set(p.map((x) => (x as { file: string }).file)).size !== p.length)
      e.push('python must be a list of tools: { file, label, icon?, group? }, each file a .py under python/.');
  }
  if (o.eula !== undefined) {
    const l = o.eula as Record<string, unknown> | null;
    if (!l || typeof l !== 'object' || Array.isArray(l) || typeof l.file !== 'string' || !EULA_FILE.test(l.file) || RESERVED_ROOT.includes(l.file) || !str(l.version) || l.version.length > 40) e.push('eula must be { file, version }: a .txt or .md file at the package\'s root (not LICENSE.txt) and its version.');
  }
}

/** A file or folder name inside a .lapinext: letters, digits, dots, dashes and underscores. */
export const PACKAGE_NAME = /^[A-Za-z0-9][A-Za-z0-9._-]*$/;
/** A tool's name (decision 1011): the engine's ExtensionTools.IsName. */
const TOOL_NAME = /^[A-Za-z0-9][A-Za-z0-9_-]{0,63}$/;
/** A Python tool's script in a package: python/<name>.py, in subfolders too. */
const PYTHON_FILE = /^python\/(?:[A-Za-z0-9_][A-Za-z0-9_.+-]*\/)*[A-Za-z0-9_][A-Za-z0-9_.+-]*\.py$/;
const EULA_FILE = /^[A-Za-z0-9][A-Za-z0-9._-]*\.(?:txt|md)$/;
/** The fixed files at a .lapinext's root. */
export const RESERVED_ROOT = ['manifest.json', 'module.json', 'LICENSE.txt', 'FILES.sha256'];

/** An index read: its good manifests, and what was wrong with the others (an entry left out, never the whole index). */
export function readIndex(json: unknown, opts: { local?: boolean } = {}): { extensions: Manifest[]; problems: string[] } {
  if (!json || typeof json !== 'object' || (json as CatalogueIndex).format !== 'lapin-extensions-index') throw new Error('This is not a catalogue of Lapin extensions.');
  if (typeof (json as CatalogueIndex).version !== 'number' || (json as CatalogueIndex).version > 1) throw new Error('The catalogue was written for a newer Lapin: update Lapin to read it.');
  const list = (json as CatalogueIndex).extensions;
  if (!Array.isArray(list)) throw new Error('The catalogue lists no extension.');
  const extensions: Manifest[] = [], problems: string[] = [];
  const seen = new Set<string>();
  for (const m of list) {
    const errs = validateManifest(m, opts);
    const id = (m as Manifest | null)?.id ?? '?';
    if (errs.length) { problems.push(`${id}: ${errs[0]}`); continue; }
    if (seen.has(id)) { problems.push(`${id}: listed twice.`); continue; }
    seen.add(id);
    extensions.push(m as Manifest);
  }
  return { extensions, problems };
}

// ------------------------------------------------------------ versions

export interface Version { major: number; minor: number; patch: number; pre: string[] }

export function parseVersion(v: string): Version | null {
  const m = SEMVER.exec(v.trim());
  if (!m) return null;
  return { major: +m[1], minor: +m[2], patch: +m[3], pre: m[4] ? m[4].split('.') : [] };
}

/** Semver's order: <0 when a comes first; a pre-release before its release. */
export function compareVersions(a: string, b: string): number {
  const x = parseVersion(a), y = parseVersion(b);
  if (!x || !y) return 0;
  for (const k of ['major', 'minor', 'patch'] as const) if (x[k] !== y[k]) return x[k] - y[k];
  if (!x.pre.length || !y.pre.length) return y.pre.length - x.pre.length;
  for (let i = 0; i < Math.max(x.pre.length, y.pre.length); i++) {
    const p = x.pre[i], q = y.pre[i];
    if (p === undefined) return -1;
    if (q === undefined) return 1;
    const pn = /^\d+$/.test(p), qn = /^\d+$/.test(q);
    if (pn && qn && +p !== +q) return +p - +q;
    if (pn !== qn) return pn ? -1 : 1;
    if (p !== q) return p < q ? -1 : 1;
  }
  return 0;
}

type Comparator = { op: '>=' | '>' | '<=' | '<' | '='; v: string };

/** A range as sets of comparators (any set may hold; each of its comparators must): `>=0.1.860 <0.3.0 || ^1.0.0`; null: not a range. */
export function parseRange(range: string): Comparator[][] | null {
  const sets: Comparator[][] = [];
  for (const part of range.split('||')) {
    const words = part.trim().split(/\s+/).filter(Boolean);
    const set: Comparator[] = [];
    for (const w of words.length ? words : ['*']) {
      if (w === '*' || w === 'x') continue;
      const m = /^(\^|~|>=|<=|>|<|=)?v?(.+)$/.exec(w);
      if (!m) return null;
      const op = m[1] ?? '=';
      // x-ranges: 0.1.x, 1.x
      const xr = /^(\d+)(?:\.(\d+|x|\*))?(?:\.(\d+|x|\*))?$/.exec(m[2]);
      if (xr && (xr[2] === undefined || xr[3] === undefined || /[x*]/.test(xr[2] + xr[3])) && op === '=') {
        const maj = +xr[1];
        if (xr[2] === undefined || /[x*]/.test(xr[2])) { set.push({ op: '>=', v: `${maj}.0.0` }, { op: '<', v: `${maj + 1}.0.0` }); continue; }
        const min = +xr[2];
        set.push({ op: '>=', v: `${maj}.${min}.0` }, { op: '<', v: `${maj}.${min + 1}.0` });
        continue;
      }
      const v = parseVersion(m[2]);
      if (!v) return null;
      if (op === '^') {
        const upper = v.major > 0 ? `${v.major + 1}.0.0` : v.minor > 0 ? `0.${v.minor + 1}.0` : `0.0.${v.patch + 1}`;
        set.push({ op: '>=', v: m[2] }, { op: '<', v: upper });
      } else if (op === '~') set.push({ op: '>=', v: m[2] }, { op: '<', v: `${v.major}.${v.minor + 1}.0` });
      else set.push({ op: op as Comparator['op'], v: m[2] });
    }
    sets.push(set);
  }
  return sets;
}

/** Whether a version is in a range; a version that is not semver (a development build's) is in none but `*`. */
export function satisfies(version: string, range: string): boolean {
  const sets = parseRange(range);
  if (!sets) return false;
  if (sets.some((s) => s.length === 0)) return true;
  if (!parseVersion(version)) return false;
  return sets.some((set) => set.every(({ op, v }) => {
    const c = compareVersions(version, v);
    return op === '>=' ? c >= 0 : op === '>' ? c > 0 : op === '<=' ? c <= 0 : op === '<' ? c < 0 : c === 0;
  }));
}

/** What the app is, for the checks: its version, whether its engine runs in the browser, the modules it has. */
export interface AppFacts { version: string; browser: boolean; hasModule: (id: string) => boolean }

/** Whether an extension can be installed here, and why not (a sentence) when it cannot. */
export function compatibility(m: Manifest, app: AppFacts): { ok: true } | { ok: false; reason: string } {
  if (!satisfies(app.version, m.lapin)) return { ok: false, reason: `It works with Lapin ${m.lapin}; this is Lapin ${app.version}.` };
  const info = KIND_INFO[m.kind];
  if (m.kind === 'module' && app.browser) return { ok: false, reason: 'Desktop app only.' };
  if (info.code && app.browser) return { ok: false, reason: 'Scripts are installed in the desktop app; the browser takes content packs only.' };
  if (info.module && !app.hasModule(info.module)) return { ok: false, reason: `This edition of Lapin has no ${info.module} module.` };
  return { ok: true };
}

/** Whether a script can run yet: it needs the Python console (the scripting module, docs/plan-python-scripting.md). */
export const runnable = (m: Manifest, app: Pick<AppFacts, 'hasModule'>): boolean => (m.requires ?? []).every((r) => app.hasModule(r)) && (m.kind !== 'script' || app.hasModule('scripting'));
