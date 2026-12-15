/**
 * Picking references in the model for the notebook (docs/plan-python-notebook-2.md §1.5, decision 3504): a code or
 * reference cell's Pick (Ctrl+Shift+R) starts a pick in the plan or the 3D view. Elements are the window's own selection
 * (a click, Shift adds), so picking them is selecting them; a point is a point tool with the snaps; a part is a face tool
 * whose hover lights the named part under the cursor (`elements.partAt`). Enter ends, Esc cancels. Then a name is asked
 * (proposed from what was picked: refs.ts) and the line of `lapin.ref` goes in at the code cell's cursor, or into the
 * notebook's reference cell (made at the top when there is none). Use selection takes the selection at once; Re-pick
 * makes a reference again under its name. What a reference holds is lit in the views while its chip is hovered.
 */

import { create } from 'zustand';
import { Crosshair, Spline } from 'lucide-react';
import { query, useSession } from '../../engine/session';
import { notify, select, setTool, useUi } from '../../app/store';
import { t } from '../../i18n';
import type { ToolDef, ToolInput, ToolContext } from '../../platform/module';
import { addCell, updateCell, useScripting } from './store';
import { insertAtCursor, isRefName, parseRefs, proposeName, refLine, upsertRef, type RefEntry } from './refs';

export type PickMode = 'elements' | 'point' | 'part';

/** A part as `elements.parts` / `elements.part` give it. */
export interface PartDto {
  name: string; label?: string; kind: 'edge' | 'face'; points: number[][]; closed?: boolean; fragile?: boolean;
}

/** What was picked, waiting for its name. */
export interface Pending {
  entry: Omit<RefEntry, 'name'>;
  classes: string[];
  proposed: string;
  /** A part picked: the element's parts to choose from. */
  parts?: PartDto[];
}

export interface RefPickState {
  /** Picking now (the bar over the notebook says how). */
  active: boolean;
  mode: PickMode;
  /** Where the reference goes: at a code cell's cursor, or into the reference cell. */
  target: { cellId: string | null; into: 'cursor' | 'refs' } | null;
  /** A reference picked again: its name kept, its line replaced. */
  repick: string | null;
  pending: Pending | null;
}

export const useRefPick = create<RefPickState>(() => ({ active: false, mode: 'elements', target: null, repick: null, pending: null }));

export const POINT_TOOL = 'scripting.refPoint';
export const PART_TOOL = 'scripting.refPart';

/** Each code cell's cursor (a character offset), as its editor last had it. */
const cursors = new Map<string, number>();
export const rememberCursor = (cellId: string, pos: number): void => { cursors.set(cellId, pos); };

/** The names already used: the references' and what the code cells assign at the start of a line. */
function takenNames(): Set<string> {
  const names = new Set<string>();
  for (const c of useScripting.getState().cells) {
    if (c.kind === 'refs') for (const r of parseRefs(c.source)) names.add(r.name);
    if (c.kind === 'code') for (const m of c.source.matchAll(/^([A-Za-z_]\w*)\s*=(?!=)/gm)) names.add(m[1]);
  }
  return names;
}

const ourTool = () => { const tool = useUi.getState().tool; return tool === POINT_TOOL || tool === PART_TOOL; };

/** Start picking for a cell (null: for the reference cell); `repick`: the reference of that name made again. */
export function startPick(cellId: string | null, repick: string | null = null): void {
  const cell = cellId ? useScripting.getState().cells.find((c) => c.id === cellId) : undefined;
  const into = cell?.kind === 'code' && !repick ? 'cursor' : 'refs';
  useRefPick.setState({ active: true, mode: 'elements', target: { cellId, into }, repick, pending: null });
  if (useUi.getState().tool) setTool(null);
  select(null);
}

export function setPickMode(mode: PickMode): void {
  if (!useRefPick.getState().active) return;
  useRefPick.setState({ mode });
  setTool(mode === 'point' ? POINT_TOOL : mode === 'part' ? PART_TOOL : null);
}

export function cancelPick(): void {
  if (ourTool()) setTool(null);
  useRefPick.setState({ active: false, mode: 'elements', target: null, repick: null, pending: null });
}

/** The elements of a selection a reference may name: those the model has, not its storeys' or project's own structure. */
function selectedIds(): string[] {
  const ui = useUi.getState();
  const nodes = useSession.getState().nodes;
  const ids = ui.selected.length ? ui.selected : ui.selection ? [ui.selection] : [];
  return ids.filter((id) => nodes.has(id));
}

function propose(entry: Omit<RefEntry, 'name'>, classes: string[], parts?: PartDto[]): void {
  if (ourTool()) setTool(null);
  const { repick } = useRefPick.getState();
  const proposed = repick ?? proposeName(entry, classes, takenNames());
  useRefPick.setState({ active: false, pending: { entry, classes, proposed, parts } });
}

/** Enter: the elements picked (the selection) become the reference. */
export function finishPick(): void {
  const s = useRefPick.getState();
  if (!s.active) return;
  if (s.mode !== 'elements') { notify(t('Click in the view to pick, or press Esc')); return; }
  const ids = selectedIds();
  if (!ids.length) { notify(t('Nothing picked: click elements in the plan or the 3D view (Shift adds), or press Esc')); return; }
  const nodes = useSession.getState().nodes;
  propose({ kind: 'elements', ids }, ids.map((id) => nodes.get(id)!.type));
}

/** Use selection: what is selected now becomes a reference for the cell (or the reference cell), its name asked. */
export function selectionAsRef(cellId: string | null): void {
  const ids = selectedIds();
  if (!ids.length) { notify(t('Nothing is selected: select elements in a view first')); return; }
  const cell = cellId ? useScripting.getState().cells.find((c) => c.id === cellId) : undefined;
  useRefPick.setState({ active: true, mode: 'elements', target: { cellId, into: cell?.kind === 'code' ? 'cursor' : 'refs' }, repick: null, pending: null });
  finishPick();
}

/** A point picked by the point tool: on its storey, z over the storey's elevation (the 3D view's height where it gives one). */
export function pickedPoint(input: ToolInput, ctx: ToolContext): void {
  const p = input.points[0];
  if (!p || !useRefPick.getState().active) return;
  const storey = useSession.getState().nodes.get(ctx.storeyId);
  const elevation = Number(storey?.props.elevation ?? 0) || 0;
  const z = input.heights?.[0] != null ? input.heights[0] - elevation : 0;
  propose({ kind: 'point', ids: [], point: [p.x, p.y, z], ...(storey?.name ? { storey: storey.name } : {}) }, []);
}

/** A part picked by the part tool: the named part under the click, and the element's parts to choose from. */
export async function pickedPart(input: ToolInput): Promise<void> {
  const node = input.entity;
  if (!node || !input.face || !useRefPick.getState().active) return;
  const [at, all] = await Promise.all([
    query<PartDto | null>('elements.partAt', { id: node.id, point: input.face.point, ...(input.face.normal ? { normal: input.face.normal } : {}) }),
    query<{ parts: PartDto[] } | null>('elements.parts', { id: node.id }),
  ]);
  const parts = all?.parts ?? [];
  const part = at?.name ?? parts[0]?.name;
  if (!part) { notify(t('That element has no part to refer to: pick another, or pick it as an element')); return; }
  const kind = (at?.kind ?? parts.find((x) => x.name === part)?.kind) === 'edge' ? 'edge' : 'face';
  // A raw face picked is the one offered too, beside the named ones.
  const offered = at && !parts.some((x) => x.name === at.name) ? [...parts, at] : parts;
  propose({ kind, ids: [node.id], part }, [node.type], offered);
}

/** The pending reference's part changed in the name dialog: its kind follows; the name too when it was the proposed one. */
export function choosePart(name: string): void {
  const p = useRefPick.getState().pending;
  const part = p?.parts?.find((x) => x.name === name);
  if (!p || !part) return;
  const entry = { ...p.entry, part: name, kind: part.kind === 'edge' ? 'edge' as const : 'face' as const };
  const { repick } = useRefPick.getState();
  useRefPick.setState({ pending: { ...p, entry, proposed: repick ?? proposeName(entry, p.classes, takenNames()) } });
}

/**
 * The pending reference named and written: at the code cell's cursor, else into the reference cell (in place of the line
 * of the same name). Returns what was wrong with the name, or null when written.
 */
export function confirmRef(name: string): string | null {
  const { pending, target, repick } = useRefPick.getState();
  if (!pending) return null;
  const n = name.trim();
  if (!isRefName(n)) return t('A name is letters, digits and _, not starting with a digit, and not a word of Python');
  const entry = { ...pending.entry, name: n } as RefEntry;
  // A new reference never takes a name in use (a reference's, or one a code cell assigns); one picked again keeps its own.
  if (n !== repick && takenNames().has(n)) return t('That name is used already');
  const cells = useScripting.getState().cells;
  const cell = target?.cellId ? cells.find((c) => c.id === target.cellId) : undefined;
  if (target?.into === 'cursor' && cell) {
    const r = insertAtCursor(cell.source, cursors.get(cell.id), refLine(entry));
    cursors.set(cell.id, r.cursor);
    updateCell(cell.id, r.code);
  } else {
    const refs = (cell?.kind === 'refs' ? cell : undefined) ?? cells.find((c) => c.kind === 'refs');
    if (refs) updateCell(refs.id, upsertRef(refs.source, entry));
    else addCell('refs', -1, upsertRef('', entry));
  }
  useRefPick.setState({ active: false, mode: 'elements', target: null, repick: null, pending: null });
  return null;
}

/** The tools a pick uses: off the ribbon, found by their ids (the module's `legacyTools`). */
export const refTools: ToolDef[] = [
  { id: POINT_TOOL, label: 'Pick a point for a reference', icon: Crosshair, gesture: { kind: 'point' }, inSpace: true, complete: (input, ctx) => pickedPoint(input, ctx) },
  { id: PART_TOOL, label: 'Pick a part for a reference', icon: Spline, gesture: { kind: 'face', types: ['*'], query: 'elements.partAt' }, complete: (input) => pickedPart(input) },
];

// ------------------------------------------------------------ what a reference holds, lit in the views

/** A line to light (model x, y, z), round when closed; and points. */
export interface HighlightLine { points: number[][]; closed: boolean }
export interface RefHighlightState { key: string | null; lines: HighlightLine[]; points: number[][] }

export const useRefHighlight = create<RefHighlightState>(() => ({ key: null, lines: [], points: [] }));

const MAX_LIT = 30;

/** The lines of an element: its named parts', else its body's faces (element.bodies). */
async function elementLines(ids: string[]): Promise<HighlightLine[]> {
  const lines: HighlightLine[] = [];
  const parts = await query<({ id: string; parts: PartDto[] } | null)[]>('elements.parts', { ids });
  const bare: string[] = [];
  ids.forEach((id, i) => {
    const ps = parts?.[i]?.parts ?? [];
    if (!ps.length) { bare.push(id); return; }
    for (const p of ps) if (p.points.length >= 2) lines.push({ points: p.points, closed: p.kind === 'face' || !!p.closed });
  });
  if (bare.length) {
    const bodies = await query<{ elements: { parts: { vertices: number[][]; faces: { outer: number[] }[] }[] }[] }>('element.bodies', { ids: bare });
    for (const e of bodies?.elements ?? []) for (const part of e.parts) for (const f of part.faces) lines.push({ points: f.outer.map((k) => part.vertices[k]), closed: true });
  }
  return lines;
}

/** Light what a reference holds (its chip hovered); `clearHighlight` when the pointer leaves. */
export async function highlightRef(r: RefEntry): Promise<void> {
  const key = `${r.name}:${r.kind}:${r.ids.join(',')}:${r.part ?? ''}:${r.point?.join(',') ?? ''}`;
  useRefHighlight.setState({ key });
  let lines: HighlightLine[] = [];
  let points: number[][] = [];
  if (r.kind === 'point' && r.point) {
    const storey = r.storey ? [...useSession.getState().nodes.values()].find((n) => n.type === 'IfcBuildingStorey' && (n.name === r.storey || n.id === r.storey)) : undefined;
    points = [[r.point[0], r.point[1], r.point[2] + (Number(storey?.props.elevation ?? 0) || 0)]];
  } else if (r.kind === 'elements') {
    lines = await elementLines(r.ids.filter((id) => useSession.getState().nodes.has(id)).slice(0, MAX_LIT));
  } else if (r.ids[0] && r.part) {
    const p = await query<PartDto>('elements.part', { id: r.ids[0], part: r.part });
    if (p?.points.length) lines = [{ points: p.points, closed: p.kind === 'face' || !!p.closed }];
  }
  if (useRefHighlight.getState().key === key) useRefHighlight.setState({ lines, points });
}

export function clearHighlight(): void {
  if (useRefHighlight.getState().key !== null) useRefHighlight.setState({ key: null, lines: [], points: [] });
}
