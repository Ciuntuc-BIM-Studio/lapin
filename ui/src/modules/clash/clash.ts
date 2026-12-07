/**
 * Clash detection's data in the interface (docs/plan-visualisation.md, stage 2): the search sets and tests the engine
 * keeps (clash.list), a test's clashes (clash.results), the commands that change them, and how a clash is shown: the
 * pair selected, a section box round where they meet and the camera looking at it (BimGo's framing, MIT-0).
 */

import { execute, query } from '../../engine/session';

/** A rule's operators and fields, as the engine keeps them (Lapin.Clash.SearchSets; edited in the one condition editor, shell/conditionGroup). */
export type RuleOp = 'is' | 'isOneOf' | 'isNot' | 'isNotAnyOf' | 'contains' | 'notContains' | 'startsWith' | 'atLeast' | 'atMost' | 'greater' | 'less' | 'between' | 'exists' | 'missing';
export type RuleField = 'class' | 'predefinedType' | 'type' | 'storey' | 'material' | 'name' | 'link' | 'parameter' | 'category' | 'group' | 'phase' | 'demolished' | 'structural' | 'field';
export interface SetRule { field: RuleField; op: RuleOp; values: string[]; parameter?: string }
export interface RuleGroup { matchAll: boolean; rules: SetRule[]; groups: RuleGroup[] }
export interface SearchSet extends RuleGroup { id: string; name: string; count?: number }
export type ClashStatus = 'new' | 'active' | 'reviewed' | 'approved' | 'resolved';
export const STATUSES: ClashStatus[] = ['new', 'active', 'reviewed', 'approved', 'resolved'];
export const STATUS_LABELS: Record<ClashStatus, string> = { new: 'New', active: 'Active', reviewed: 'Reviewed', approved: 'Approved', resolved: 'Resolved' };
export interface RunSummary { date: string; found: number; new: number; reopened: number; resolved: number; countA: number; countB: number; pairs: number; truncated: boolean; seconds: number; id?: string; name?: string }
export interface ClashTest {
  id: string; name: string; kind: 'hard' | 'clearance' | 'openings'; setA: string; setB: string | null; tolerance: number; enabled: boolean;
  counts: Record<ClashStatus, number>; lastRun: RunSummary | null; stale?: boolean;
  /** How many groups it keeps. */
  groups?: number;
}
/**
 * A group the test keeps (GitHub issue #15, decision 1452): its own status (setting it sets every member's), who has
 * it and notes, its clashes by number, their counts by status and whether any differs from the group's (mixed).
 */
export interface KeptGroup {
  id: string; name: string; status: ClashStatus; members: number[]; created: string; updated?: string; assignedTo?: string; notes?: string; remark?: string;
  counts: Record<ClashStatus, number>; mixed: boolean;
}
export interface Clash {
  n: number; key: string; a: string; b: string; at: [number, number, number]; d: number; crossing: boolean; status: ClashStatus;
  found: string; seen: string; resolved?: string; assignedTo?: string; notes?: string; remark?: string;
  aName?: string | null; aClass?: string | null; aStorey?: string | null; aLink?: string | null;
  bName?: string | null; bClass?: string | null; bStorey?: string | null; bLink?: string | null;
  /** Its group, when the clashes are asked grouped. */
  group?: string;
  /** The kept group it is in, by id. */
  keptGroup?: string;
}
export type GroupBy = 'none' | 'storey' | 'element' | 'classes' | 'status' | 'kept';
export const GROUP_LABELS: Record<GroupBy, string> = { none: 'No groups', storey: 'By storey', element: 'By element', classes: 'By classes', status: 'By status', kept: 'Kept groups' };
/** The groupings that can be kept as groups. */
export const KEEPABLE: GroupBy[] = ['storey', 'element', 'classes'];
export interface ClashList { sets: SearchSet[]; tests: ClashTest[]; fields: RuleField[]; ops: RuleOp[] }

/** Operators that take several values (one per line or comma). */
export const isList = (op: RuleOp) => op === 'isOneOf' || op === 'isNotAnyOf' || op === 'between';

export const loadClashes = () => query<ClashList>('clash.list');
export const loadResults = (id: string, groupBy: GroupBy = 'none') => query<{ test: ClashTest; clashes: Clash[]; groups?: KeptGroup[] }>('clash.results', { id, groupBy });
export const reportFile = (id: string, format: 'xml' | 'pdf', groupBy: GroupBy = 'none') => query<{ name: string; data: string }>('clash.reportFile', { id, format, groupBy });
export const loadMembers = (set: RuleGroup) => query<{ count: number; ids: string[] }>('clash.members', { set });
export const loadValues = (field: RuleField, parameter?: string) => query<{ value: string; count: number; label: string }[]>('clash.values', { field, parameter });
export const seedClashes = () => execute('clash.seed', {});
export const runClashes = (ids?: string[]) => execute('clash.run', ids ? { ids } : {}) as Promise<RunSummary[] | null>;
export const saveSet = (set: Partial<SearchSet>) => execute('clash.setSet', set) as Promise<{ id: string } | null>;
export const deleteSet = (id: string) => execute('clash.deleteSet', { id });
export const saveTest = (test: Partial<ClashTest>) => execute('clash.setTest', test) as Promise<{ id: string } | null>;
export const deleteTest = (id: string) => execute('clash.deleteTest', { id });
export const setStatus = (id: string, numbers: number[], patch: { status?: ClashStatus; assignedTo?: string; notes?: string }) => execute('clash.setStatus', { id, numbers, ...patch });
export const clashRemarks = (id: string, numbers: number[] | undefined, author: string) => execute('clash.remarks', { id, numbers, author }) as Promise<{ added: number; updated: number; ids: string[] } | null>;
/** One remark a kept group, its status the group's (decision 1452). */
export const groupRemarks = (id: string, groups: string[], author: string) => execute('clash.remarks', { id, groups, author }) as Promise<{ added: number; updated: number; ids: string[] } | null>;
export const makeGroup = (id: string, numbers: number[], name?: string) => execute('clash.group', { id, numbers, ...(name ? { name } : {}) }) as Promise<{ group: string; name: string } | null>;
export const keepGroups = (id: string, groupBy: GroupBy) => execute('clash.keepGroups', { id, groupBy }) as Promise<{ groups: number } | null>;
export const setGroup = (id: string, group: string, patch: { name?: string; status?: ClashStatus; assignedTo?: string; notes?: string }) => execute('clash.setGroup', { id, group, ...patch });
export const ungroup = (id: string, patch: { groups?: string[]; numbers?: number[] }) => execute('clash.ungroup', { id, ...patch });

/** Values typed in a rule's box: one per line or comma for a list ("600, 800"), the text whole otherwise. */
export function valuesOf(text: string, op: RuleOp): string[] {
  if (!isList(op)) return [text];
  return text.split(/[\n;]|,(?!\d{3}\b)/).map((s) => s.trim()).filter((s) => s.length > 0);
}

export const valuesText = (r: SetRule) => (isList(r.op) ? r.values.join(', ') : r.values[0] ?? '');

type Vec = [number, number, number];
export interface Box { min: Vec; max: Vec }
export interface Framing { box: { min: Vec; max: Vec }; target: { x: number; y: number; z: number }; azimuth: number; pitch: number; distance: number }

/**
 * Where to look at a clash (after BimGo's ClashFraming): a section box round where the two boxes meet (or the gap
 * between them), 1 m more on every side and at least 2 m along each axis; the camera 20° down, far enough to see the
 * box, from the one of eight directions that sees both elements most from the side (a wall and a pipe through it: at
 * 45° to both; along a duct you see nothing), the turn from where it looks now kept small.
 */
export function framing(at: Vec, a: Box | null, b: Box | null, azimuthNow = 0): Framing {
  const MARGIN = 1, MIN = 2, PITCH = -0.349;
  let min: Vec = [at[0], at[1], at[2]], max: Vec = [at[0], at[1], at[2]];
  if (a && b) {
    const lo: Vec = [0, 1, 2].map((k) => Math.max(a.min[k], b.min[k])) as Vec;
    const hi: Vec = [0, 1, 2].map((k) => Math.min(a.max[k], b.max[k])) as Vec;
    // Apart (clearance): the gap between them.
    min = [0, 1, 2].map((k) => Math.min(lo[k], hi[k])) as Vec;
    max = [0, 1, 2].map((k) => Math.max(lo[k], hi[k])) as Vec;
  }
  for (let k = 0; k < 3; k++) {
    min[k] -= MARGIN; max[k] += MARGIN;
    const short = MIN - (max[k] - min[k]);
    if (short > 0) { min[k] -= short / 2; max[k] += short / 2; }
  }
  // Each element's run in plan, when it has one (longer one way than the other).
  const runs: number[] = [];
  for (const x of [a, b]) {
    if (!x) continue;
    const dx = x.max[0] - x.min[0], dy = x.max[1] - x.min[1];
    if (Math.max(dx, dy) > 1.5 * Math.min(dx, dy)) runs.push(dx >= dy ? 0 : Math.PI / 2);
  }
  const turn = (y: number) => Math.abs(Math.atan2(Math.sin(y - azimuthNow), Math.cos(y - azimuthNow)));
  let best = azimuthNow, score = -Infinity;
  for (let k = 0; k < 8; k++) {
    const yaw = (k * Math.PI) / 4 - Math.PI;
    const side = runs.length ? Math.min(...runs.map((r) => Math.abs(Math.sin(yaw - r)))) : 1;
    const s = side - 0.1 * turn(yaw);
    if (s > score) { score = s; best = yaw; }
  }
  const size = Math.hypot(max[0] - min[0], max[1] - min[1], max[2] - min[2]);
  return { box: { min, max }, target: { x: at[0], y: at[1], z: at[2] }, azimuth: best, pitch: PITCH, distance: Math.max(2.5, size * 1.1) };
}

/** A test's clashes as a CSV list (comma separated, quoted, UTF-8 with its mark). */
export function clashCsv(test: ClashTest, clashes: Clash[]): string {
  const q = (s: string | null | undefined) => (s == null ? '' : /[",\n]/.test(s) ? `"${s.replace(/"/g, '""')}"` : s);
  const rows = [['No.', 'Status', 'Element A', 'Class A', 'Storey A', 'Element B', 'Class B', 'Storey B', test.kind === 'hard' ? 'Depth (mm)' : 'Distance (mm)', 'Crossing', 'X', 'Y', 'Z', 'Assigned to', 'Notes', 'Found', 'Resolved'].join(',')];
  for (const c of clashes)
    rows.push([c.n, c.status, q(c.aName), q(c.aClass), q(c.aStorey), q(c.bName), q(c.bClass), q(c.bStorey), Math.round(c.d * 1000), c.crossing ? 'yes' : 'no',
      c.at[0].toFixed(3), c.at[1].toFixed(3), c.at[2].toFixed(3), q(c.assignedTo), q(c.notes), c.found, c.resolved ?? ''].join(','));
  return '﻿' + rows.join('\n') + '\n';
}

const esc = (s: string | null | undefined) => (s ?? '').replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[c]!);

/**
 * A test's clashes as one HTML page (after BimGo's report): the project and test, the counts, then each clash under its
 * group with its picture (the 3D view framed on it, as PNG data), the pair, depth or gap, status, who has it and notes.
 * Self-contained: it opens anywhere and prints on A4.
 */
export function clashHtml(project: string, test: ClashTest, clashes: Clash[], pictures: ReadonlyMap<number, string>): string {
  const counts = STATUSES.map((s) => `${clashes.filter((c) => c.status === s).length} ${STATUS_LABELS[s].toLowerCase()}`).join(' · ');
  let group: string | undefined;
  const rows: string[] = [];
  for (const c of clashes) {
    if (c.group !== undefined && c.group !== group) { group = c.group; rows.push(`<h2>${esc(group)}</h2>`); }
    const pic = pictures.get(c.n);
    rows.push(`<section class="clash">${pic ? `<img src="${pic}" alt="Clash ${c.n}">` : ''}<div><h3>${c.n}. ${esc(c.aName || c.aClass)} × ${esc(c.bName || c.bClass)}</h3>`
      + `<p><b>${esc(STATUS_LABELS[c.status])}</b> · ${test.kind === 'clearance' && !c.crossing ? 'gap' : 'depth'} ${Math.round(c.d * 1000)} mm · ${esc(c.aStorey ?? c.bStorey ?? '')}</p>`
      + `<p class="muted">${esc(c.aClass)}${c.aLink ? ` (${esc(c.aLink)})` : ''} × ${esc(c.bClass)}${c.bLink ? ` (${esc(c.bLink)})` : ''} · at ${c.at.map((v) => v.toFixed(2)).join(', ')}</p>`
      + (c.assignedTo ? `<p>Assigned to: ${esc(c.assignedTo)}</p>` : '') + (c.notes ? `<p>${esc(c.notes)}</p>` : '') + '</div></section>');
  }
  return `<!doctype html><html><head><meta charset="utf-8"><title>${esc(test.name)}</title><style>
body{font:13px/1.45 system-ui,sans-serif;margin:24px;color:#222}h1{font-size:20px;margin:0}h2{font-size:15px;margin:20px 0 6px;border-bottom:1px solid #ccc}
h3{font-size:14px;margin:0 0 4px}.muted{color:#777}.clash{display:flex;gap:14px;align-items:flex-start;margin:10px 0;page-break-inside:avoid}
.clash img{width:320px;border:1px solid #ddd}@page{size:A4;margin:14mm}</style></head><body>
<h1>Clash report · ${esc(test.name)}</h1><p class="muted">${esc(project)} · ${test.lastRun ? esc(test.lastRun.date) : ''}${test.stale ? ' · out of date: the model has changed since this run' : ''}</p>
<p>${counts}</p>${rows.join('\n')}</body></html>`;
}
