/**
 * Rule packs, the pure side (docs/plan-user-extensibility.md §5.4): the sections a pack holds as the engine gives them — the
 * stairs' sets, the reinforcement's steels, diameters, mandrel and hooks, the roofs' least pitches — and how each is edited as a
 * table: a value set, a step added or removed (the last step of a mandrel or a hook has no "up to"), a set started from another.
 * Every function returns a new section; the dialog sends the whole section to `rules.update`.
 */

export type Section = Record<string, unknown>;
/** What a pack says of itself: the country, the edition of the rules it follows, its language, its sources (one a line). */
export interface PackMeta { country?: string; edition?: string; language?: string; sources?: string[] }
export interface PackItem { id: string; name: string; builtin: boolean; active: boolean; description?: string | null; meta?: PackMeta; stacked?: boolean; own?: string[] }
/** The packs, the one in use (the top of the stack), the stack bottom to top (the project's packs; Lapin's is always under them). */
export interface RulesList { items: PackItem[]; active: string; stack?: string[]; sections: { key: string; label: string }[] }
/** A pack; `own`: the sections it holds itself (one it leaves out is read from the packs under it). */
export interface RulePack { id: string; name: string; builtin: boolean; indicative: boolean; sections: Record<string, Section>; defaults: Record<string, Section>; meta?: PackMeta; own?: string[] }
/** The rules as the project reads them (`rules.effective`): the stack from Lapin's up, each section merged, and the pack each value comes from. */
export interface EffectiveRules { stack: { id: string; name: string; builtin: boolean }[]; sections: Record<string, Section>; from: Record<string, Record<string, string>> }

// ─── The stack (docs/plan-national-packs.md P3) ──────────────────────────────

/** A pack moved one place up (+1) or down (-1) in the stack, bottom to top; the stack as it was at an end. */
export function moveInStack(stack: string[], id: string, delta: -1 | 1): string[] {
  const i = stack.indexOf(id);
  const j = i + delta;
  if (i < 0 || j < 0 || j >= stack.length) return stack;
  const next = [...stack];
  [next[i], next[j]] = [next[j]!, next[i]!];
  return next;
}

/** A pack put on top of the stack (taken from where it was). */
export function onTopOfStack(stack: string[], id: string): string[] {
  return [...stack.filter((x) => x !== id), id];
}

/** A section's values as rows of where each comes from: its path, its value as text, the pack's name. */
export function originRows(eff: EffectiveRules, section: string): { path: string; value: string; pack: string; builtin: boolean }[] {
  const from = eff.from[section] ?? {};
  const names = new Map(eff.stack.map((p) => [p.id, p]));
  const at = (o: unknown, path: string): unknown => path.split('.').reduce<unknown>((x, k) => (x && typeof x === 'object' ? (x as Record<string, unknown>)[k] : undefined), o);
  return Object.entries(from).map(([path, id]) => {
    const v = at(eff.sections[section], path);
    const p = names.get(id);
    return { path, value: v === null || v === undefined ? '—' : typeof v === 'object' ? JSON.stringify(v) : String(v), pack: p?.name ?? id, builtin: p?.builtin ?? false };
  });
}

// ─── Notation in a pack (P1) ─────────────────────────────────────────────────

/** A pack's notation: `{domain: {preset?, values?: {key: text}}}`, as rows. */
export function notationRows(section: Section | undefined): { domain: string; key: string; value: string }[] {
  const rows: { domain: string; key: string; value: string }[] = [];
  for (const [domain, d] of Object.entries(section ?? {})) {
    const o = (d ?? {}) as { preset?: string; values?: Record<string, string> };
    if (o.preset) rows.push({ domain, key: 'preset', value: o.preset });
    for (const [key, value] of Object.entries(o.values ?? {})) rows.push({ domain, key, value });
  }
  return rows;
}

/** One change to a pack's notation, as the Notation section's editor makes it: a preset (null: none), a key's text ('' takes it back), or the domain cleared. */
export type PackNotationChange = { preset: string | null } | { key: string; text: string } | { reset: true };

/** A pack's notation with one domain changed (N6): a new section, a domain left with nothing removed, the others as they were. */
export function setPackNotation(section: Section | undefined, domain: string, change: PackNotationChange): Section {
  const next: Section = { ...(section ?? {}) };
  const d = { ...((next[domain] ?? {}) as { preset?: string; values?: Record<string, string> }) };
  if ('reset' in change) { delete next[domain]; return next; }
  if ('preset' in change) {
    if (change.preset) d.preset = change.preset; else delete d.preset;
  } else {
    const values = { ...(d.values ?? {}) };
    if (change.text === '') delete values[change.key]; else values[change.key] = change.text;
    if (Object.keys(values).length > 0) d.values = values; else delete d.values;
  }
  if (d.preset || d.values) next[domain] = d; else delete next[domain];
  return next;
}

/** The plain `{token}`s a text names that its key does not read (a formula's names are the engine's to check): the rules' check would leave the text out. */
export function unreadTokens(text: string, tokens: string[], symbols: string[]): string[] {
  const named = [...text.replace(/\{=[^}]*\}/g, '').matchAll(/\{([A-Za-z][A-Za-z0-9_]*)\}/g)].map((m) => m[1]!);
  return [...new Set(named.filter((t) => !tokens.includes(t) && !symbols.includes(t)))];
}

// ─── Listed load combinations (P4) ───────────────────────────────────────────

export const COMBINATION_GROUPS = ['G', 'Q', 'S', 'W'] as const;
export const COMBINATION_KINDS = ['uls', 'sls-characteristic', 'sls-frequent', 'sls-quasi'] as const;
export interface ListedCombination { name: string; kind?: string; factors: Partial<Record<(typeof COMBINATION_GROUPS)[number], number>> }

/** A set's listed combinations as lines: `name | kind | G=1.5 Q=1.5` (the kind left out when uls). */
export function formatCombinations(list: ListedCombination[] | undefined): string {
  return (list ?? []).map((c) => {
    const f = COMBINATION_GROUPS.filter((g) => c.factors[g] !== undefined).map((g) => `${g}=${c.factors[g]}`).join(' ');
    return c.kind && c.kind !== 'uls' ? `${c.name} | ${c.kind} | ${f}` : `${c.name} | ${f}`;
  }).join('\n');
}

/** Lines read back into combinations, or the first problem found. Empty lines are skipped. */
export function parseCombinations(text: string): { list: ListedCombination[] } | { error: string } {
  const list: ListedCombination[] = [];
  const lines = text.split('\n');
  for (const raw of lines) {
    const line = raw.trim();
    if (!line) continue;
    const parts = line.split('|').map((x) => x.trim());
    if (parts.length < 2 || parts.length > 3 || !parts[0]) return { error: 'A combination is one line: name | G=1.5 Q=1.5, or name | kind | factors.' };
    const kind = parts.length === 3 ? parts[1]! : 'uls';
    if (!(COMBINATION_KINDS as readonly string[]).includes(kind)) return { error: 'A combination\'s kind is uls, sls-characteristic, sls-frequent or sls-quasi.' };
    const factors: ListedCombination['factors'] = {};
    const rest = parts[parts.length - 1]!.replace(/([GQSW])\s*=\s*(\d+(?:\.\d+)?)/g, (_m, g: (typeof COMBINATION_GROUPS)[number], v: string) => { factors[g] = Number(v); return ''; });
    if (rest.replace(/[\s,;]/g, '') || Object.keys(factors).length === 0) return { error: 'A combination\'s factors are G, Q, S or W, each with = and a number.' };
    list.push(kind === 'uls' ? { name: parts[0]!, factors } : { name: parts[0]!, kind, factors });
  }
  return { list };
}
export interface Finding { module: string; element: string | null; severity: string; message: string }

// ─── Stairs ──────────────────────────────────────────────────────────────────

/** The fields of a stair set, how each is shown: a length (m in the engine), a count, or a slope (a fraction, shown as a percentage). */
export interface StairField { key: string; label: string; kind: 'length' | 'count' | 'slope' }
export const STAIR_FIELDS: StairField[] = [
  { key: 'riserMin', label: 'Riser, least', kind: 'length' }, { key: 'riserTarget', label: 'Riser, aimed at', kind: 'length' }, { key: 'riserMax', label: 'Riser, most', kind: 'length' },
  { key: 'treadMin', label: 'Tread, least', kind: 'length' }, { key: 'treadTarget', label: 'Tread, aimed at', kind: 'length' }, { key: 'treadMax', label: 'Tread, most', kind: 'length' },
  { key: 'stepMin', label: 'Step (2 risers + a tread), least', kind: 'length' }, { key: 'stepMax', label: 'Step, most', kind: 'length' },
  { key: 'minWidth', label: 'Width, least', kind: 'length' }, { key: 'headroom', label: 'Headroom', kind: 'length' },
  { key: 'minRisers', label: 'Risers in a flight, at least', kind: 'count' }, { key: 'maxRisers', label: 'Risers in a flight, at most', kind: 'count' },
  { key: 'maxSlope', label: 'Slope, steepest', kind: 'slope' },
];

/** Lapin's own sets, which stay in every pack. */
export const BUILTIN_SETS = ['residential', 'public', 'entrance', 'ramp'];

export function setStairValue(section: Section, set: string, key: string, value: number): Section {
  const sets = section as Record<string, Record<string, unknown>>;
  return { ...section, [set]: { ...sets[set], [key]: value } };
}

/** A set of one's own started as a copy of another (its values the other's). */
export function addStairSet(section: Section, name: string, from: string): Section | null {
  const n = name.trim();
  const sets = section as Record<string, Record<string, unknown>>;
  if (!n || n.length > 40 || n in sets || !sets[from]) return null;
  return { ...section, [n]: { ...sets[from] } };
}

export function removeStairSet(section: Section, set: string): Section {
  if (BUILTIN_SETS.includes(set)) return section;
  const { [set]: _gone, ...rest } = section;
  return rest;
}

/** A least value above its most (the engine refuses it, saying so): found before sending. */
export function stairProblem(rules: Record<string, unknown>): string | null {
  const n = (k: string) => Number(rules[k]);
  if (n('riserMin') > n('riserMax')) return 'a least riser is above its most';
  if (n('treadMin') > n('treadMax')) return 'a least tread is above its most';
  if (n('stepMin') > n('stepMax')) return 'a least step is above its most';
  return null;
}

// ─── Reinforcement ───────────────────────────────────────────────────────────

export interface Step { upTo?: number; factor: number }

/** A step changed; the last step has no "up to" (it takes everything beyond). */
export function setStep(steps: Step[], at: number, patch: Partial<Step>): Step[] {
  return steps.map((s, i) => (i === at ? { ...s, ...patch } : s));
}

/** A step added before the last one, above the one before it (by `by`), the last's factor. */
export function addStep(steps: Step[], by: number): Step[] {
  if (steps.length >= 12) return steps;
  const last = steps[steps.length - 1];
  const before = steps.length > 1 ? steps[steps.length - 2].upTo ?? 0 : 0;
  return [...steps.slice(0, -1), { upTo: before + by, factor: last?.factor ?? 1 }, last ?? { factor: 1 }];
}

/** A step removed (one at least stays, and the last always stays). */
export function removeStep(steps: Step[], at: number): Step[] {
  if (steps.length <= 1) return steps;
  const next = steps.filter((_, i) => i !== at);
  if (at === steps.length - 1) { const { upTo: _u, ...last } = next[next.length - 1]; next[next.length - 1] = last; }
  return next;
}

/** Steps that go up, each above the one before (what the engine asks): the first problem in words, else null. */
export function stepsProblem(steps: Step[], what: string): string | null {
  let last = 0;
  for (let i = 0; i < steps.length - 1; i++) {
    const up = steps[i].upTo;
    if (up == null || !(up > last)) return `the ${what}'s steps go up, each above the one before`;
    last = up;
  }
  return steps.every((s) => s.factor > 0 && s.factor <= 50) ? null : `each step of the ${what} has a factor above 0 and at most 50`;
}

/** Diameters typed as a list (8, 10 12; 14): sorted, each once, between 4 and 50 mm; null when something does not read. */
export function parseDiameters(text: string): number[] | null {
  const nums = text.split(/[\s,;]+/).filter(Boolean).map((x) => Number(x.replace(',', '.')));
  if (nums.length === 0 || nums.some((n) => !Number.isFinite(n) || n < 4 || n > 50)) return null;
  return [...new Set(nums)].sort((a, b) => a - b);
}

export const diametersText = (d: number[]): string => d.join(', ');

/** A steel offered, added (once, trimmed, at most 30 characters). */
export function addSteel(steels: string[], name: string): string[] {
  const n = name.trim();
  return n && n.length <= 30 && !steels.includes(n) ? [...steels, n] : steels;
}

/** A steel taken off (its own info with it); the default moves to the first left when it was the one removed (one steel at least stays). */
export function removeSteel(rebar: Section, name: string): Section {
  const steels = (rebar.steels as string[]).filter((s) => s !== name);
  if (steels.length === 0) return rebar;
  const next: Section = { ...rebar, steels, defaultSteel: rebar.defaultSteel === name ? steels[0] : rebar.defaultSteel };
  const info = { ...((rebar.steelInfo ?? {}) as Record<string, SteelInfo>) };
  if (name in info) { delete info[name]; if (Object.keys(info).length) next.steelInfo = info; else delete next.steelInfo; }
  return next;
}

/** What a steel says of itself (docs/plan-national-packs.md P2, P6): the symbol its bars are written with, fyk in MPa, its ductility class. */
export interface SteelInfo { symbol?: string; fyk?: number; ductility?: string }

/** A steel's own info changed: an empty text or a missing number takes it out; a steel that says nothing has no entry. */
export function setSteelInfo(rebar: Section, name: string, patch: { symbol?: string | null; fyk?: number | null; ductility?: string | null }): Section {
  const all = { ...((rebar.steelInfo ?? {}) as Record<string, SteelInfo>) };
  const one: SteelInfo = { ...(all[name] ?? {}) };
  for (const [k, v] of Object.entries(patch) as [keyof SteelInfo, string | number | null | undefined][]) {
    if (v === undefined) continue;
    if (v === null || v === '' || (typeof v === 'string' && !v.trim())) delete one[k];
    else (one as Record<string, unknown>)[k] = typeof v === 'string' ? v.trim() : v;
  }
  if (Object.keys(one).length) all[name] = one; else delete all[name];
  const next: Section = { ...rebar };
  if (Object.keys(all).length) next.steelInfo = all; else delete next.steelInfo;
  return next;
}

// ─── Roofs ───────────────────────────────────────────────────────────────────

/** A covering's least pitch (degrees, 0 to 89). */
export function setPitch(roofs: Section, covering: string, deg: number): Section {
  const minPitch = (roofs.minPitch ?? {}) as Record<string, number>;
  return { ...roofs, minPitch: { ...minPitch, [covering]: Math.min(89, Math.max(0, deg)) } };
}

// ─── Bolts ───────────────────────────────────────────────────────────────────

/** A grade added (a name of 1 to 20 characters, not already there). */
export function addGrade(grades: string[], name: string): string[] {
  const n = name.trim();
  return n && n.length <= 20 && !grades.includes(n) ? [...grades, n] : grades;
}

/** A grade renamed in place (unchanged when the name is empty, too long or already there). */
export function renameGrade(grades: string[], at: number, name: string): string[] {
  const n = name.trim();
  if (!n || n.length > 20 || grades.some((g, i) => i !== at && g === n)) return grades;
  return grades.map((g, i) => (i === at ? n : g));
}

/** A grade taken off (one at least stays). */
export function removeGrade(grades: string[], at: number): string[] {
  return grades.length <= 1 ? grades : grades.filter((_, i) => i !== at);
}

// ─── Findings ────────────────────────────────────────────────────────────────

/** Findings by module, the worst first inside each. */
export function findingsByModule(findings: Finding[]): [string, Finding[]][] {
  const rank: Record<string, number> = { error: 0, warning: 1, info: 2 };
  const by = new Map<string, Finding[]>();
  for (const f of findings) by.set(f.module, [...(by.get(f.module) ?? []), f]);
  return [...by].map(([m, l]) => [m, [...l].sort((a, b) => (rank[a.severity] ?? 3) - (rank[b.severity] ?? 3))] as [string, Finding[]]);
}

// ─── Pack metadata ───────────────────────────────────────────────────────────

/** The sources typed (one a line) as rules.update takes them: blank lines left out. */
export const sourcesFrom = (text: string): string[] => text.split(/\r?\n/).map((l) => l.trim()).filter((l) => l.length > 0);

/** A language code as a pack gives it (sv, ro, pt-BR), or empty; null when it does not read. */
export function languageFrom(text: string): string | null {
  const t = text.trim();
  return t === '' || /^[a-z]{2}(-[A-Z]{2})?$/.test(t) ? t : null;
}

// ─── Loads (docs/plan-national-packs.md N1) ──────────────────────────────────

export type PsiValues = Record<'0' | '1' | '2', number>;
export interface SnowZone { from: number; psi: PsiValues }
/** A factor set as the pack holds it: γ, the expression and ξ, ψ by category, ψ of snow by s0,k, γd by safety class. */
export interface LoadSet {
  label: string; gammaGSup: number; gammaGInf: number; gammaQ: number; expression: '6.10' | '6.10ab'; xi: number;
  psi: Record<string, PsiValues>; snowPsi: SnowZone[]; safetyClasses: Record<string, number>;
  /** Combinations listed explicitly instead of the expression (IS 456 Table 18, WSD/USD); none: the expression. */
  combinations?: ListedCombination[];
}
export interface LoadsSection { sets: Record<string, LoadSet>; imposed: Record<string, number> }

/** Lapin's own sets: a pack may change them; a set of the user's comes and goes. */
export const BUILTIN_LOAD_SETS = ['en', 'cr0'];

/** Each number of a set, its label and its range (as the engine checks it). */
export const LOAD_SET_FIELDS: { key: 'gammaGSup' | 'gammaGInf' | 'gammaQ' | 'xi'; label: string; min: number; max: number }[] = [
  { key: 'gammaGSup', label: 'γG,sup', min: 1, max: 2 }, { key: 'gammaGInf', label: 'γG,inf', min: 0, max: 1.5 },
  { key: 'gammaQ', label: 'γQ', min: 1, max: 2 }, { key: 'xi', label: 'ξ', min: 0.5, max: 1 },
];

export function setLoadSet(loads: LoadsSection, name: string, patch: Partial<LoadSet>): LoadsSection {
  return { ...loads, sets: { ...loads.sets, [name]: { ...loads.sets[name]!, ...patch } } };
}

/** A set of one's own started as a copy of another; null when the name is empty, too long or taken. */
export function addLoadSet(loads: LoadsSection, name: string, from: string): LoadsSection | null {
  const n = name.trim();
  if (!n || n.length > 32 || n in loads.sets || !loads.sets[from]) return null;
  return { ...loads, sets: { ...loads.sets, [n]: { ...loads.sets[from]!, label: n } } };
}

export function removeLoadSet(loads: LoadsSection, name: string): LoadsSection {
  if (BUILTIN_LOAD_SETS.includes(name) || Object.keys(loads.sets).length <= 1) return loads;
  const { [name]: _gone, ...rest } = loads.sets;
  return { ...loads, sets: rest };
}

/** One ψ of a category set (ψ0, ψ1 or ψ2). */
export function setPsi(set: LoadSet, category: string, i: 0 | 1 | 2, value: number): LoadSet {
  const had = set.psi[category] ?? { '0': 0, '1': 0, '2': 0 };
  return { ...set, psi: { ...set.psi, [category]: { ...had, [String(i)]: value } as PsiValues } };
}

/** A safety class given its γd (added or changed); null when the name is empty or too long, or γd out of 0.5–1.5. */
export function setSafetyClass(set: LoadSet, name: string, gammaD: number): LoadSet | null {
  const n = name.trim();
  if (!n || n.length > 32 || !(gammaD >= 0.5 && gammaD <= 1.5)) return null;
  return { ...set, safetyClasses: { ...set.safetyClasses, [n]: gammaD } };
}

export function removeSafetyClass(set: LoadSet, name: string): LoadSet {
  const { [name]: _gone, ...rest } = set.safetyClasses;
  return { ...set, safetyClasses: rest };
}

/** The snow zones in order of their s0,k; a new one starts 1 kN/m² past the last with its ψ. */
export function addSnowZone(set: LoadSet): LoadSet {
  const zones = [...set.snowPsi].sort((a, b) => a.from - b.from);
  const last = zones[zones.length - 1];
  const psi = last?.psi ?? set.psi.snow ?? { '0': 0.5, '1': 0.2, '2': 0 };
  return { ...set, snowPsi: [...zones, { from: last ? last.from + 1 : 0, psi: { ...psi } }] };
}

export function setSnowZone(set: LoadSet, at: number, patch: Partial<SnowZone>): LoadSet {
  return { ...set, snowPsi: set.snowPsi.map((z, i) => (i === at ? { ...z, ...patch, psi: { ...z.psi, ...(patch.psi ?? {}) } } : z)) };
}

export function removeSnowZone(set: LoadSet, at: number): LoadSet {
  return { ...set, snowPsi: set.snowPsi.filter((_, i) => i !== at) };
}

/** What the engine would refuse in a set, found before sending: two zones from the same s0,k, a value out of range. */
export function loadSetProblem(set: LoadSet): string | null {
  for (const f of LOAD_SET_FIELDS) if (!(set[f.key] >= f.min && set[f.key] <= f.max)) return `${f.label} is between ${f.min} and ${f.max}`;
  const froms = set.snowPsi.map((z) => z.from);
  if (new Set(froms).size !== froms.length) return 'two snow zones start at the same s0,k';
  if (froms.some((f) => !(f >= 0 && f <= 20))) return "a snow zone's s0,k is between 0 and 20 kN/m²";
  const psis = [...Object.values(set.psi), ...set.snowPsi.map((z) => z.psi)];
  if (psis.some((p) => [p['0'], p['1'], p['2']].some((v) => !(v >= 0 && v <= 1)))) return 'ψ0, ψ1 and ψ2 are between 0 and 1';
  return null;
}

// ─── Climate (docs/plan-national-packs.md N2) ────────────────────────────────

/** A region of a pack's climate list: its name, sk (kN/m²), vb,0 (m/s) or qb (kN/m²), a note. */
export interface Region { name: string; sk?: number; vb0?: number; qb?: number; note?: string }
export interface ClimateSection { regionLabel: string; regions: Region[] }

/** qb from vb,0 as the engine works it out: ½ · 1.25 kg/m³ · vb,0², in kN/m² (four decimals). */
export const qbFromVb0 = (vb0: number): number => Math.round(0.5 * 1.25 * vb0 * vb0 / 1000 * 1e4) / 1e4;

/** What the engine would refuse in a region, in words; null when it reads. */
export function regionProblem(r: Region): string | null {
  const n = r.name.trim();
  if (!n || n.length > 80) return "a region's name is 1 to 80 characters";
  if (r.sk != null && !(r.sk >= 0 && r.sk <= 20)) return `${n}: sk is between 0 and 20 kN/m²`;
  if (r.vb0 != null && !(r.vb0 >= 0 && r.vb0 <= 60)) return `${n}: vb,0 is between 0 and 60 m/s`;
  if (r.qb != null && !(r.qb >= 0 && r.qb <= 10)) return `${n}: qb is between 0 and 10 kN/m²`;
  if (r.vb0 != null && r.qb != null) return `${n}: give vb,0 or qb, not both`;
  if (r.sk == null && r.vb0 == null && r.qb == null) return `${n}: a region gives sk, vb,0 or qb`;
  return null;
}

export function regionsProblem(c: ClimateSection): string | null {
  const seen = new Set<string>();
  for (const r of c.regions) {
    const p = regionProblem(r);
    if (p) return p;
    const k = r.name.trim().toLowerCase();
    if (seen.has(k)) return `the region ${r.name.trim()} is listed twice`;
    seen.add(k);
  }
  return c.regions.length > 500 ? 'a pack lists at most 500 regions' : null;
}

/** A region changed in place; a value set to null is taken off. */
export function setRegion(c: ClimateSection, at: number, patch: { name?: string; sk?: number | null; vb0?: number | null; qb?: number | null; note?: string | null }): ClimateSection {
  return {
    ...c,
    regions: c.regions.map((r, i) => {
      if (i !== at) return r;
      const next: Record<string, unknown> = { ...r, ...patch };
      for (const k of Object.keys(next)) if (next[k] == null || next[k] === '') delete next[k];
      return next as unknown as Region;
    }),
  };
}

/** A region added at the end (its values empty until typed); null when the name is empty, too long or taken. */
export function addRegion(c: ClimateSection, name: string): ClimateSection | null {
  const n = name.trim();
  if (!n || n.length > 80 || c.regions.some((r) => r.name.toLowerCase() === n.toLowerCase())) return null;
  return { ...c, regions: [...c.regions, { name: n, sk: 0 }] };
}

export function removeRegion(c: ClimateSection, at: number): ClimateSection {
  return { ...c, regions: c.regions.filter((_, i) => i !== at) };
}

const numberIn = (t: string | undefined): number | undefined => {
  const s = (t ?? '').trim().replace(',', '.');
  if (s === '') return undefined;
  const n = Number(s);
  return Number.isFinite(n) ? n : NaN;
};

/**
 * Regions pasted from a table, one a line: name, sk, vb,0 (and a note), the columns split by tabs or semicolons (a decimal comma
 * reads). A first line whose sk does not read is a header, left out. The regions, or the first line that does not read.
 */
export function parseRegions(text: string): { regions: Region[]; problem: string | null } {
  const lines = text.split(/\r?\n/).map((l) => l.trim()).filter((l) => l.length > 0);
  const regions: Region[] = [];
  for (let i = 0; i < lines.length; i++) {
    const cells = lines[i]!.split(/\t|;/).map((c) => c.trim());
    const [name, skText, vbText, ...rest] = cells;
    const sk = numberIn(skText);
    const vb0 = numberIn(vbText);
    if (i === 0 && (Number.isNaN(sk) || Number.isNaN(vb0))) continue;
    if (Number.isNaN(sk) || Number.isNaN(vb0)) return { regions, problem: `line ${i + 1} does not read: name; sk; vb,0` };
    const r: Region = { name: (name ?? '').trim() };
    if (sk != null) r.sk = sk;
    if (vb0 != null) r.vb0 = vb0;
    const note = rest.join(' ').trim();
    if (note) r.note = note;
    const p = regionProblem(r);
    if (p) return { regions, problem: `line ${i + 1}: ${p}` };
    regions.push(r);
  }
  return { regions, problem: null };
}

/** Regions pasted into a list: one of a name already there replaced, a new one added at the end. */
export function mergeRegions(c: ClimateSection, regions: Region[]): ClimateSection {
  const next = [...c.regions];
  for (const r of regions) {
    const at = next.findIndex((x) => x.name.toLowerCase() === r.name.toLowerCase());
    if (at >= 0) next[at] = r; else next.push(r);
  }
  return { ...c, regions: next };
}

// ─── Accessibility (docs/plan-national-packs.md N3) ──────────────────────────

/** The limits a pack checks (null: not checked), whether ramps are checked against the stairs' set ramp, the rooms' functions. */
export interface AccessibilitySection {
  doorClearWidth: number | null; corridorWidth: number | null; turningDiameter: number | null; checkRamps: boolean;
  corridorFunctions: string[]; turningFunctions: string[];
}

/** Each limit, its label and its range in metres (as the engine checks it). */
export const ACCESS_LIMITS: { key: 'doorClearWidth' | 'corridorWidth' | 'turningDiameter'; label: string; min: number; max: number }[] = [
  { key: 'doorClearWidth', label: "A door's least clear width", min: 0.5, max: 2.5 },
  { key: 'corridorWidth', label: "A corridor's least width", min: 0.6, max: 5 },
  { key: 'turningDiameter', label: 'Turning circle, diameter', min: 1, max: 3 },
];

/** A limit set (null: not checked); null when it is out of its range. */
export function setAccessLimit(a: AccessibilitySection, key: typeof ACCESS_LIMITS[number]['key'], metres: number | null): AccessibilitySection | null {
  const f = ACCESS_LIMITS.find((x) => x.key === key)!;
  if (metres != null && !(metres >= f.min && metres <= f.max)) return null;
  return { ...a, [key]: metres };
}

/** Room functions typed as a list (Bath, WC; Bedroom): trimmed, each once (whatever its case), at most 30. */
export function functionsFrom(text: string): string[] {
  const out: string[] = [];
  for (const t of text.split(/[,;\n]+/).map((x) => x.trim()).filter((x) => x.length > 0 && x.length <= 60))
    if (!out.some((o) => o.toLowerCase() === t.toLowerCase())) out.push(t);
  return out.slice(0, 30);
}

/** Whether a pack checks anything of accessibility. */
export const checksAccessibility = (a: AccessibilitySection): boolean =>
  a.doorClearWidth != null || a.corridorWidth != null || a.turningDiameter != null || a.checkRamps;

// ─── Best practices (docs/plan-fem.md §12.12) ────────────────────────────────

/** One practice: the measure's key, the limit it keeps, the label shown and who asks for it. */
export interface BestPracticeItem { key: string; limit: number; label?: string; source?: string }
export interface BestPracticesSection { items?: BestPracticeItem[] }

/** The measures the engine reports (BestPracticeRuleSection.Metrics), with the limit a new practice starts at (0.95 d, a common office practice). */
export const BEST_PRACTICE_METRICS: { key: string; label: string; min: number; max: number; limit: number }[] = [
  { key: 'concrete.leverArm', label: 'Lever arm z/d', min: 0.5, max: 1, limit: 0.95 },
];

export function bestPracticeItems(section: Section): BestPracticeItem[] {
  const items = (section as BestPracticesSection).items;
  return Array.isArray(items) ? items : [];
}

/** The measures not listed yet, each added at the limit it starts from; once per measure (the engine refuses a second). */
export function addBestPractice(section: Section): Section {
  const items = bestPracticeItems(section);
  const next = BEST_PRACTICE_METRICS.find((m) => !items.some((i) => i.key === m.key));
  return next ? { ...section, items: [...items, { key: next.key, limit: next.limit }] } : section;
}

export function setBestPractice(section: Section, key: string, patch: Partial<BestPracticeItem>): Section {
  return { ...section, items: bestPracticeItems(section).map((i) => (i.key === key ? { ...i, ...patch } : i)) };
}

export function removeBestPractice(section: Section, key: string): Section {
  return { ...section, items: bestPracticeItems(section).filter((i) => i.key !== key) };
}

/** The first thing the engine would refuse: a limit outside its measure's bounds, or a measure it cannot read. */
export function bestPracticeProblem(section: Section): string | null {
  for (const i of bestPracticeItems(section)) {
    const m = BEST_PRACTICE_METRICS.find((x) => x.key === i.key);
    if (!m) return `Lapin cannot measure ${i.key}`;
    if (!Number.isFinite(i.limit) || i.limit < m.min || i.limit > m.max) return `${m.label}: the limit is between ${m.min} and ${m.max}`;
  }
  return null;
}

// ─── Concrete NDP profiles (docs/plan-fem.md §12.13) ─────────────────────────

/** A profile of a project's own: its name (what `analysisDesign` stores), its label and the NDP values it sets. */
export interface NdpProfileItem { name: string; label?: string; values?: { leverArmMax?: number | null } }
export interface NdpsSection { profiles?: NdpProfileItem[] }

/** The names the engine will not take as a project's own, and the lever arm cap's range. */
export const NDP_RESERVED = ['recommended'];
export const NDP_LEVER_ARM = { min: 0.5, max: 1 };

/**
 * The pack the editors may read: only the one read for the pack on show (docs/plan-fem.md §12.13). A pack arrives a round trip
 * after the pick, so until it does the editors would be drawing the previous pack's values beside the newly chosen pack's identity,
 * and an edit made then would write those older values into the pack just selected.
 */
export function packReadFor<T>(loaded: { id: string; pack: T } | null, selected: string | null): T | null {
  return loaded && loaded.id === selected ? loaded.pack : null;
}

export function ndpProfiles(section: Section): NdpProfileItem[] {
  const profiles = (section as NdpsSection).profiles;
  return Array.isArray(profiles) ? profiles : [];
}

/** A profile added with the first free name (office, office 2…), the values of the recommended one (none set). */
export function addNdpProfile(section: Section): Section {
  const profiles = ndpProfiles(section);
  if (profiles.length >= 20) return section;
  // Trimmed like the check reads them, so "office " in a pack's file makes the new one "office 2" rather than a duplicate.
  const taken = new Set(profiles.map((p) => p.name.trim().toLowerCase()));
  let name = 'office';
  for (let i = 2; taken.has(name); i++) name = `office ${i}`;
  return { ...section, profiles: [...profiles, { name, label: '', values: {} }] };
}

/** A profile changed by its place in the list (so its name may be typed); its values kept. */
export function setNdpProfile(section: Section, at: number, patch: Partial<NdpProfileItem>): Section {
  return { ...section, profiles: ndpProfiles(section).map((p, i) => (i === at ? { ...p, ...patch } : p)) };
}

export function removeNdpProfile(section: Section, at: number): Section {
  return { ...section, profiles: ndpProfiles(section).filter((_, i) => i !== at) };
}

/** The first thing the engine would refuse: a name empty, taken twice or Lapin's own, a cap outside 0.5–1. */
export function ndpProblem(section: Section): string | null {
  const names = new Set<string>();
  for (const p of ndpProfiles(section)) {
    const name = p.name.trim();
    if (!name) return 'A profile needs a name';
    if (name.length > 40) return `${name}: the name is at most 40 characters`;
    if (NDP_RESERVED.includes(name.toLowerCase())) return `“${name}” is Lapin's own profile: give the profile another name`;
    if (names.has(name.toLowerCase())) return `${name}: the name is used twice`;
    names.add(name.toLowerCase());
    const cap = p.values?.leverArmMax;
    if (cap != null && (!Number.isFinite(cap) || cap < NDP_LEVER_ARM.min || cap > NDP_LEVER_ARM.max)) return `${name}: the lever arm cap is between ${NDP_LEVER_ARM.min} and ${NDP_LEVER_ARM.max}`;
  }
  return null;
}

// ─── Steel and timber NDP profiles, timber classes (decisions 1410, 1411) ───

/** A value a list section's item may set: a number within its bounds, or a yes/no; `choices` for one of a few texts. */
export interface PackField { key: string; label: string; title: string; min?: number; max?: number; flag?: boolean; choices?: string[]; /** The value an empty cell takes. */ def?: number }

/** A list section as the engine reads it: its list's key, the most items, the reserved names, its values, the item a new row starts as. */
export interface PackListSpec {
  section: string; list: 'profiles' | 'classes'; max: number; reserved: string[]; fields: PackField[];
  /** The values a new row starts with (a timber class: C24's, so it reads at once). */
  start: Record<string, number | boolean>; base: string;
  /** Built-in names whose rows may leave values out (the built-in's are taken). */
  builtins?: string[];
}

export interface PackListItem { name: string; label?: string; values?: Record<string, number | boolean | string | null> }

/** EN 1993-1-1's NDPs a profile may set (the engine's SteelNdpRuleSection.Specs). */
export const STEEL_NDP_SPEC: PackListSpec = {
  section: 'steelNdps', list: 'profiles', max: 20, reserved: ['recommended'], base: 'office', start: {},
  fields: [
    { key: 'gammaM0', def: 1, label: 'γM0', title: 'Resistance of cross-sections (6.1); 1.0 recommended', min: 1, max: 1.5 },
    { key: 'gammaM1', def: 1, label: 'γM1', title: 'Resistance of members to instability (6.1); 1.0 recommended', min: 1, max: 1.5 },
    { key: 'gammaM2', def: 1.25, label: 'γM2', title: 'Net sections and connections (6.1); 1.25 recommended', min: 1, max: 1.5 },
    { key: 'lambdaLt0', def: 0.4, label: 'λ̄LT,0', title: 'Lateral torsional buckling of rolled sections (6.3.2.3); 0.4 recommended, at most 0.4', min: 0.2, max: 0.4 },
    { key: 'betaLt', def: 0.75, label: 'β', title: 'Lateral torsional buckling of rolled sections (6.3.2.3); 0.75 recommended, at least 0.75', min: 0.75, max: 1 },
    { key: 'ltbModification', label: 'f', title: 'χLT modified by f for the moment\'s shape (6.3.2.3(2))', flag: true },
  ],
};

/** EN 1995-1-1's NDPs (and the deflection limits) a profile may set (the engine's TimberNdpRuleSection.Specs). */
export const TIMBER_NDP_SPEC: PackListSpec = {
  section: 'timberNdps', list: 'profiles', max: 20, reserved: ['recommended'], base: 'office', start: {},
  fields: [
    { key: 'gammaMSolid', def: 1.3, label: 'γM solid', title: 'Solid timber (Table 2.3); 1.3 recommended', min: 1, max: 2 },
    { key: 'gammaMGlulam', def: 1.25, label: 'γM glulam', title: 'Glued laminated timber (Table 2.3); 1.25 recommended', min: 1, max: 2 },
    { key: 'kcr', def: 0.67, label: 'kcr', title: 'Cracks in shear (6.1.7); 0.67 recommended', min: 0.3, max: 1 },
    { key: 'instLimit', def: 300, label: 'L/winst', title: 'The instantaneous deflection limit, the span over it (Table 7.2); 300 by default', min: 100, max: 1000 },
    { key: 'finLimit', def: 250, label: 'L/wfin', title: 'The final deflection limit, the span over it (Table 7.2); 250 by default', min: 100, max: 1000 },
  ],
};

/** A timber class's characteristic values (the engine's TimberClassRuleSection.Specs); a new row starts as C24 (EN 338:2016). */
export const TIMBER_CLASS_SPEC: PackListSpec = {
  section: 'timberClasses', list: 'classes', max: 40, reserved: [], base: 'class',
  start: { fmk: 24, ft0k: 14.5, fc0k: 21, fvk: 4, e0mean: 11000, e005: 7400, rhok: 350, glulam: false },
  builtins: ['C14', 'C16', 'C18', 'C20', 'C22', 'C24', 'C27', 'C30', 'GL24h', 'GL28h', 'GL30h', 'GL24c', 'GL28c', 'GL30c'],
  fields: [
    { key: 'fmk', label: 'fm,k', title: 'Bending strength (MPa)', min: 5, max: 80 },
    { key: 'ft0k', label: 'ft,0,k', title: 'Tension parallel to the grain (MPa)', min: 2, max: 60 },
    { key: 'fc0k', label: 'fc,0,k', title: 'Compression parallel to the grain (MPa)', min: 5, max: 60 },
    { key: 'fvk', label: 'fv,k', title: 'Shear strength (MPa)', min: 0.5, max: 10 },
    { key: 'e0mean', label: 'E0,mean', title: 'Mean modulus of elasticity parallel to the grain (MPa)', min: 3000, max: 25000 },
    { key: 'e005', label: 'E0,05', title: 'Fifth percentile modulus of elasticity (MPa)', min: 2000, max: 22000 },
    { key: 'rhok', label: 'ρk', title: 'Characteristic density (kg/m³)', min: 200, max: 900 },
    { key: 'glulam', label: 'Glulam', title: 'Glued laminated: its γM, kh and βc are glulam\'s', flag: true },
  ],
};

export function packItems(section: Section, spec: PackListSpec): PackListItem[] {
  const items = (section as Record<string, unknown>)[spec.list];
  return Array.isArray(items) ? (items as PackListItem[]) : [];
}

/** An item added with the first free name (office, office 2…; class, class 2…) and the spec's starting values. */
export function addPackItem(section: Section, spec: PackListSpec): Section {
  const items = packItems(section, spec);
  if (items.length >= spec.max) return section;
  const taken = new Set(items.map((p) => p.name.trim().toLowerCase()));
  let name = spec.base;
  for (let i = 2; taken.has(name); i++) name = `${spec.base} ${i}`;
  return { ...section, [spec.list]: [...items, { name, label: '', values: { ...spec.start } }] };
}

/** An item changed by its place in the list; a value set to null is left out (the default again). */
export function setPackItem(section: Section, spec: PackListSpec, at: number, patch: { name?: string; label?: string; value?: [string, number | boolean | null] }): Section {
  return {
    ...section,
    [spec.list]: packItems(section, spec).map((p, i) => {
      if (i !== at) return p;
      const next: PackListItem = { ...p, ...(patch.name !== undefined ? { name: patch.name } : {}), ...(patch.label !== undefined ? { label: patch.label } : {}) };
      if (patch.value) {
        const [key, v] = patch.value;
        const values = { ...(p.values ?? {}) };
        if (v === null) delete values[key]; else values[key] = v;
        next.values = values;
      }
      return next;
    }),
  };
}

export function removePackItem(section: Section, spec: PackListSpec, at: number): Section {
  return { ...section, [spec.list]: packItems(section, spec).filter((_, i) => i !== at) };
}

/** The first thing the engine would refuse: a name empty, too long, twice or Lapin's own; a value outside its bounds; a new class missing a value. */
export function packItemProblem(section: Section, spec: PackListSpec): string | null {
  const names = new Set<string>();
  for (const p of packItems(section, spec)) {
    const name = p.name.trim();
    if (!name) return 'A row needs a name';
    if (name.length > 40) return `${name}: the name is at most 40 characters`;
    if (spec.reserved.includes(name.toLowerCase())) return `“${name}” is Lapin's own profile: give the profile another name`;
    if (names.has(name.toLowerCase())) return `${name}: the name is used twice`;
    names.add(name.toLowerCase());
    for (const f of spec.fields) {
      const v = p.values?.[f.key];
      if (v == null || f.flag) continue;
      if (typeof v !== 'number' || !Number.isFinite(v) || v < (f.min ?? -Infinity) || v > (f.max ?? Infinity)) return `${name}: ${f.label} is between ${f.min} and ${f.max}`;
    }
    const builtin = (spec.builtins ?? []).some((b) => b.toLowerCase() === name.toLowerCase());
    if (spec.list === 'classes' && !builtin) {
      const missing = spec.fields.filter((f) => !f.flag && p.values?.[f.key] == null).map((f) => f.label);
      if (missing.length > 0) return `${name}: a class Lapin does not ship gives all its values (${missing.join(', ')} missing)`;
    }
  }
  return null;
}
