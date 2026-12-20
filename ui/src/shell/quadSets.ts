/**
 * The Quad's command sets (in-app idea #296, decision 3950): which commands each part of the Quad shows, at which hover level, for
 * each class of element. Pure functions, no store: the level building, the order by use, and the user's editor settings merged over
 * the default table. The default table equals what the Quad showed before the editor existed (every command, the built-in order);
 * the user's settings only change it, and removing them returns to it.
 */

/** The Quad's two command parts a class's set is told by; Properties and Recent are not command sets. */
export type QuadTab = 'edit' | 'selection';
/** 0 hides a command; 1 is the small first level near the pointer, 2 and 3 widen it. */
export type QuadLevel = 0 | 1 | 2 | 3;
export type QuadShown = 1 | 2 | 3;
/** A command from the typed vocabulary (viewport/cad/vocabulary.json) the user added to a class's set. */
export interface QuadAdded { command: string; tab: QuadTab; level: QuadShown }
export interface QuadClassSettings { levels?: Record<string, QuadLevel>; added?: QuadAdded[] }
/** What the editor saves: per class (an IFC type; `*` for every class). */
export interface QuadSettings { version: 1; classes: Record<string, QuadClassSettings> }

export const ALL_CLASSES = '*';
export const EMPTY_SETTINGS: QuadSettings = { version: 1, classes: {} };

/**
 * The Quad's classes beyond an element's IFC type (in-app report #296, decision 4180): what is selected on a sheet and in drawings.
 * A placed view on a sheet (`LapinViewport`, not an element of its own), the sheet with its title block (`LapinSheet`), and an
 * annotation by its kind (`IfcAnnotation.TEXT`, `.DIMENSION`, `.DRAFT`…), which falls back to `IfcAnnotation` and then to every class.
 */
export const VIEWPORT_CLASS = 'LapinViewport';
export const SHEET_CLASS = 'LapinSheet';
export const SHEET_CLASSES: readonly string[] = [SHEET_CLASS, VIEWPORT_CLASS, 'IfcAnnotation.TEXT', 'IfcAnnotation.DIMENSION', 'IfcAnnotation.DRAFT'];

/** The class a Quad's set is told by: an annotation by its predefined type, a view placed on a sheet by its own name, else the type. */
export function quadClass(node: { type: string; props?: Record<string, unknown> }, place?: { kind: string } | null): string {
  if (place?.kind === 'viewport') return VIEWPORT_CLASS;
  const pt = node.props?.predefinedType;
  if (node.type === 'IfcAnnotation' && typeof pt === 'string' && /^[A-Z_]+$/.test(pt)) return `IfcAnnotation.${pt}`;
  return node.type;
}

/** The class a class falls back to before every class: `IfcAnnotation.TEXT` → `IfcAnnotation`; null for a plain class. */
export function parentClass(type: string): string | null {
  const i = type.indexOf('.');
  return i > 0 ? type.slice(0, i) : null;
}

/** A class, its parent, then every class: the order a level is looked up in. */
const chain = (type: string): string[] => (type === ALL_CLASSES ? [ALL_CLASSES] : [type, ...(parentClass(type) ? [parentClass(type)!] : []), ALL_CLASSES]);

/** The default table: the level of a command per class, `*` for the rest. A command not in it is level 2 (Edit) or 3 (Selection). */
export const DEFAULT_TABLE: Readonly<Record<string, Readonly<Record<string, QuadLevel>>>> = {
  [ALL_CLASSES]: { 'quad.move': 1, 'quad.copy': 1, 'quad.delete': 1, 'quad.rotate': 2, 'quad.mirror': 2, 'quad.scale': 2 },
  // A view on a sheet: open it, and take it off; pinning, its title and placing again at another scale come next.
  [VIEWPORT_CLASS]: { 'quad.vp.open': 1, 'quad.vp.remove': 1, 'quad.vp.pin': 2 },
  // The sheet and its title block: draw on it and its title block first, then its PDF.
  [SHEET_CLASS]: { 'quad.sheet.annotate': 1, 'quad.sheet.titleBlock': 1, 'quad.sheet.pdf': 2 },
  // A text: moved, copied, deleted, then turned; mirroring and scaling a text come last.
  'IfcAnnotation.TEXT': { 'quad.rotate': 2, 'quad.mirror': 3, 'quad.scale': 3 },
  // A dimension measures what it is on: moving its line and deleting it first; turning, mirroring and scaling it last.
  'IfcAnnotation.DIMENSION': { 'quad.copy': 2, 'quad.rotate': 3, 'quad.mirror': 3, 'quad.scale': 3 },
};
const TAB_LEVEL: Record<QuadTab, QuadShown> = { edit: 2, selection: 3 };

/** The classes the editor lists when the project has not told its own. */
export const COMMON_CLASSES: readonly string[] = ['IfcWall', 'IfcDoor', 'IfcWindow', 'IfcSlab', 'IfcColumn', 'IfcBeam', 'IfcSpace', 'IfcRoof', 'IfcStair', 'IfcCovering', 'IfcFurnishingElement', ...SHEET_CLASSES];

/** The names the editor gives the classes that are not an element's type. */
export const CLASS_LABELS: Readonly<Record<string, string>> = {
  [VIEWPORT_CLASS]: 'View on a sheet', [SHEET_CLASS]: 'Sheet and title block',
  'IfcAnnotation.TEXT': 'Text', 'IfcAnnotation.DIMENSION': 'Dimension', 'IfcAnnotation.DRAFT': 'Drafted shape',
};

export interface BuiltInRow { id: string; label: string; tab: QuadTab }
/** The CAD modify commands and Delete: what every element's Quad starts with. */
export const MODIFY_ROWS: readonly BuiltInRow[] = [
  { id: 'quad.move', label: 'Move', tab: 'edit' }, { id: 'quad.copy', label: 'Copy', tab: 'edit' }, { id: 'quad.rotate', label: 'Rotate', tab: 'edit' },
  { id: 'quad.mirror', label: 'Mirror', tab: 'edit' }, { id: 'quad.scale', label: 'Scale', tab: 'edit' }, { id: 'quad.delete', label: 'Delete', tab: 'edit' },
];
/** A placed view's own commands (shell/quadSheet.ts runs them). */
export const VIEWPORT_ROWS: readonly BuiltInRow[] = [
  { id: 'quad.vp.open', label: 'Open the view', tab: 'edit' }, { id: 'quad.vp.pin', label: 'Pin or unpin', tab: 'edit' },
  { id: 'quad.vp.remove', label: 'Take off the sheet', tab: 'edit' },
];
/** The sheet's own commands (shell/quadSheet.ts runs them). */
export const SHEET_ROWS: readonly BuiltInRow[] = [
  { id: 'quad.sheet.annotate', label: 'Draw on the sheet', tab: 'edit' }, { id: 'quad.sheet.titleBlock', label: 'Title blocks…', tab: 'edit' },
  { id: 'quad.sheet.pdf', label: 'Export PDF', tab: 'edit' },
];

/** The commands a class's Quad has without opening it once: a view's or a sheet's own, else the modify commands. */
export function builtInRows(type: string): readonly BuiltInRow[] {
  if (type === VIEWPORT_CLASS) return VIEWPORT_ROWS;
  if (type === SHEET_CLASS) return SHEET_ROWS;
  return MODIFY_ROWS;
}

/** The id a vocabulary command gets in the Quad. */
export const addedId = (command: string): string => `cad.${command}`;

/** The default level of a command for a class. */
export function defaultLevel(type: string, id: string, tab: QuadTab): QuadLevel {
  for (const c of chain(type)) { const l = DEFAULT_TABLE[c]?.[id]; if (l !== undefined) return l; }
  return TAB_LEVEL[tab];
}

/** The level a command has for a class: the user's setting for the class, for its parent and for every class, then the default table. */
export function levelOf(settings: QuadSettings, type: string, id: string, tab: QuadTab): QuadLevel {
  for (const c of chain(type)) { const l = settings.classes[c]?.levels?.[id]; if (l !== undefined) return l; }
  return defaultLevel(type, id, tab);
}

/** The level a class would have without its own setting: what a setting equal to it is not kept for. */
function inheritedLevel(settings: QuadSettings, type: string, id: string, tab: QuadTab): QuadLevel {
  if (type === ALL_CLASSES) return defaultLevel(type, id, tab);
  return levelOf(withoutClass(settings, type), type, id, tab);
}

/** The vocabulary commands the user added for a class, then for its parent and for every class. */
export function addedFor(settings: QuadSettings, type: string): QuadAdded[] {
  const out: QuadAdded[] = [];
  for (const c of chain(type)) for (const a of settings.classes[c]?.added ?? []) if (!out.some((o) => o.command === a.command)) out.push(a);
  return out;
}

export interface Listed { id: string }

/**
 * The commands of one tab to show: those of a level up to `upTo` (`'all'`: every one not hidden, the Quad as it was), in the order
 * given, or by how often each was used when `counts` is given (the most used first; equals keep their order).
 */
export function arrange<C extends Listed>(cmds: readonly C[], tab: QuadTab, type: string, settings: QuadSettings, upTo: QuadShown | 'all', counts?: Readonly<Record<string, number>> | null): C[] {
  const shown = cmds.filter((c) => { const l = levelOf(settings, type, c.id, tab); return l > 0 && (upTo === 'all' || l <= upTo); });
  if (!counts) return shown;
  return shown.map((c, i) => ({ c, i })).sort((a, b) => (counts[b.c.id] ?? 0) - (counts[a.c.id] ?? 0) || a.i - b.i).map((x) => x.c);
}

/** How many commands a level adds to the one below it (the Quad shows "more" while one is left). */
export function hiddenByLevel<C extends Listed>(cmds: readonly C[], tab: QuadTab, type: string, settings: QuadSettings, upTo: QuadShown): number {
  return arrange(cmds, tab, type, settings, 'all').length - arrange(cmds, tab, type, settings, upTo).length;
}

// ─── Hover levels ───────────────────────────────────────────────────────────

/** The delays: the Quad widens to level 2 after the pointer stays 450 ms (or hovers its panel for 120 ms) and to level 3 after 1.3 s (or 700 ms of hovering). */
export const STAY_2 = 450;
export const STAY_3 = 1300;
export const HOVER_2 = 120;
export const HOVER_3 = 700;

/** The level the Quad has reached: `sinceOpen` ms since it opened, and `insideFor` ms the pointer has been over it (0: outside). Never goes back down. */
export function hoverLevel(sinceOpen: number, insideFor: number): QuadShown {
  if (sinceOpen >= STAY_3 || insideFor >= HOVER_3) return 3;
  if (sinceOpen >= STAY_2 || insideFor >= HOVER_2) return 2;
  return 1;
}

// ─── What the user chose, per class ─────────────────────────────────────────

export type Counts = Record<string, Record<string, number>>;

/** The counts after `id` was chosen from the Quad of a class. */
export function bumped(counts: Counts, type: string, id: string): Counts {
  const own = counts[type] ?? {};
  return { ...counts, [type]: { ...own, [id]: (own[id] ?? 0) + 1 } };
}

/** The counts to order a class's commands by (empty: no learning yet). */
export const countsFor = (counts: Counts, type: string): Record<string, number> => counts[type] ?? {};

export function parseCounts(raw: unknown): Counts {
  const out: Counts = {};
  if (!raw || typeof raw !== 'object') return out;
  for (const [type, m] of Object.entries(raw as Record<string, unknown>)) {
    if (!m || typeof m !== 'object') continue;
    const row: Record<string, number> = {};
    for (const [id, n] of Object.entries(m as Record<string, unknown>)) if (typeof n === 'number' && Number.isFinite(n) && n > 0) row[id] = Math.floor(n);
    if (Object.keys(row).length) out[type] = row;
  }
  return out;
}

// ─── The editor's settings ──────────────────────────────────────────────────

const isLevel = (n: unknown): n is QuadLevel => n === 0 || n === 1 || n === 2 || n === 3;

/** The settings read from saved or imported text or an object: only what is well formed is kept; anything else gives the defaults. */
export function parseSettings(raw: unknown): QuadSettings {
  let o: unknown = raw;
  if (typeof raw === 'string') { try { o = JSON.parse(raw); } catch { return EMPTY_SETTINGS; } }
  const classes: Record<string, QuadClassSettings> = {};
  const src = (o as { classes?: unknown } | null)?.classes;
  if (!src || typeof src !== 'object') return EMPTY_SETTINGS;
  for (const [type, v] of Object.entries(src as Record<string, unknown>)) {
    if (!v || typeof v !== 'object') continue;
    const c: QuadClassSettings = {};
    const lv = (v as { levels?: unknown }).levels;
    if (lv && typeof lv === 'object') {
      const levels: Record<string, QuadLevel> = {};
      for (const [id, n] of Object.entries(lv as Record<string, unknown>)) if (isLevel(n)) levels[id] = n;
      if (Object.keys(levels).length) c.levels = levels;
    }
    const ad = (v as { added?: unknown }).added;
    if (Array.isArray(ad)) {
      const added = ad.filter((a): a is QuadAdded => !!a && typeof a.command === 'string' && a.command !== '' && (a.tab === 'edit' || a.tab === 'selection') && (a.level === 1 || a.level === 2 || a.level === 3))
        .map((a) => ({ command: a.command, tab: a.tab, level: a.level }));
      if (added.length) c.added = added;
    }
    if (c.levels || c.added) classes[type] = c;
  }
  return { version: 1, classes };
}

export const serializeSettings = (s: QuadSettings): string => JSON.stringify(s, null, 2);

/** The settings with one command's level for a class changed; a level equal to the default removes the setting, so the file holds only differences. */
export function withLevel(s: QuadSettings, type: string, id: string, tab: QuadTab, level: QuadLevel): QuadSettings {
  const cls = s.classes[type] ?? {};
  const levels = { ...(cls.levels ?? {}) };
  if (level === inheritedLevel(s, type, id, tab)) delete levels[id];
  else levels[id] = level;
  return put(s, type, { ...cls, levels });
}

/** The settings with a vocabulary command added to a class (one entry per command), or taken away. */
export function withAdded(s: QuadSettings, type: string, a: QuadAdded): QuadSettings {
  const cls = s.classes[type] ?? {};
  return put(s, type, { ...cls, added: [...(cls.added ?? []).filter((x) => x.command !== a.command), a] });
}
export function withoutAdded(s: QuadSettings, type: string, command: string): QuadSettings {
  const cls = s.classes[type] ?? {};
  return put(s, type, { ...cls, added: (cls.added ?? []).filter((x) => x.command !== command) });
}
/** The settings without a class's changes: it goes back to the default table. */
export function withoutClass(s: QuadSettings, type: string): QuadSettings {
  const { [type]: _gone, ...rest } = s.classes;
  void _gone;
  return { version: 1, classes: rest };
}

function put(s: QuadSettings, type: string, cls: QuadClassSettings): QuadSettings {
  const clean: QuadClassSettings = {};
  if (cls.levels && Object.keys(cls.levels).length) clean.levels = cls.levels;
  if (cls.added?.length) clean.added = cls.added;
  const { [type]: _old, ...rest } = s.classes;
  void _old;
  return { version: 1, classes: Object.keys(clean).length ? { ...rest, [type]: clean } : rest };
}

/** Whether the settings change anything from the default table. */
export const isDefaultSettings = (s: QuadSettings): boolean => Object.keys(s.classes).length === 0;
