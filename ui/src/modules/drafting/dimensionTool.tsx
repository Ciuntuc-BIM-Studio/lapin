/** The aligned and linear dimension tool's own parts: what it remembers, how its direction is chosen, how a string previews, and its bar. */

import { create } from 'zustand';
import type { Vec2 } from '../../platform/module';
import { cadHost, finishStep, useCad, type Step } from '../../viewport/cad/session';
import { useLive } from '../../viewport/liveInput';
import { formatLength } from '../../engine/unitsStore';
import { query, useSession } from '../../engine/session';
import type { Shape } from '../../viewport/cad/shapes';
import type { DimLineInfo } from '../../viewport/lineDims';
import { HOLD_CYCLE, HOLD_LABELS, HOLD_TIPS, holdAt, nextHold, type Held, type HoldPlace } from './dimHold';

/**
 * `continuous`: points go on as a string, a chain (remembered); `baseline`: each next point is measured from the first, on a
 * line of its own (remembered; S9); `orient`: the linear dimension's direction, once chosen; `forced`: Tab chose it; `count`:
 * the string's points so far.
 */
interface DimTool { continuous: boolean; baseline: boolean; orient: 'h' | 'v' | null; forced: boolean; count: number; /** What a point holds on (forum topic 432): null, the snaps as they are; else a reference of the element under the cursor. */ hold: HoldPlace | null }

const KEY = 'lapin.dimension.continuous';
const BASELINE_KEY = 'lapin.dimension.baseline';
const HOLD_KEY = 'lapin.dimension.hold';
const stored = (key: string): boolean => { try { return localStorage.getItem(key) === '1'; } catch { return false; } };
const store = (key: string, on: boolean): void => { try { localStorage.setItem(key, on ? '1' : '0'); } catch { /* kept for this session */ } };
const storedHold = (): HoldPlace | null => { try { const v = localStorage.getItem(HOLD_KEY); return (HOLD_CYCLE as readonly (string | null)[]).includes(v) ? (v as HoldPlace) : null; } catch { return null; } };
export const useDimTool = create<DimTool>(() => ({ continuous: stored(KEY), baseline: stored(BASELINE_KEY) && !stored(KEY), orient: null, forced: false, count: 0, hold: storedHold() }));

/** What a point holds on, kept for the next time (forum topic 432). */
export function setHold(hold: HoldPlace | null): void {
  useDimTool.setState({ hold });
  try { if (hold) localStorage.setItem(HOLD_KEY, hold); else localStorage.removeItem(HOLD_KEY); } catch { /* kept for this session */ }
}

// ─── The lines a point may hold on: the plan's storey's walls, columns and beams (view.dimLines), asked again as the model changes ───

let lines: { storeyId: string; nodes: unknown; lines: DimLineInfo[] } | null = null;
let asking: { storeyId: string; nodes: unknown } | null = null;

/** The storey a plan view shows (its `plan:` id, or a plan view's storey); null for a section, an elevation, a drafting view. */
function storeyOfView(viewId: string | undefined): string | null {
  if (!viewId) return null;
  if (viewId.startsWith('plan:')) return viewId.slice(5);
  const v = useSession.getState().nodes.get(viewId);
  const kind = v?.props.kind;
  return (kind === 'plan' || kind == null) && typeof v?.props.storeyId === 'string' ? v.props.storeyId : null;
}

/** The lines of the plan the command runs on, as last asked; asks again (for the next move of the cursor) when they are stale. */
export function holdLines(): DimLineInfo[] {
  const h = cadHost();
  const storeyId = h?.isPlan?.() === false ? null : storeyOfView(h?.viewId);
  if (!storeyId) return [];
  const nodes = useSession.getState().nodes;
  if ((!lines || lines.storeyId !== storeyId || lines.nodes !== nodes) && (!asking || asking.storeyId !== storeyId || asking.nodes !== nodes)) {
    const ask = { storeyId, nodes };
    asking = ask;
    void query<{ lines: { id: string; name: string; kind: string; part?: string; start: [number, number]; end: [number, number]; faces: [number, number]; core: [number, number]; coreCentre?: number; arc?: number }[] }>('view.dimLines', { storeyId })
      .then((r) => {
        if (asking !== ask) return;
        asking = null;
        if (!r) return;
        lines = { storeyId, nodes, lines: r.lines.map((w) => ({ id: w.id, name: w.name, kind: w.kind, part: w.part, a: { x: w.start[0], y: w.start[1] }, b: { x: w.end[0], y: w.end[1] }, faces: w.faces, core: w.core, coreCentre: w.coreCentre, arc: w.arc })) };
      })
      .catch(() => { if (asking === ask) asking = null; });
  }
  return lines && lines.storeyId === storeyId ? lines.lines : [];
}

/** The pick reach at the cursor: 8 pixels. */
const holdTol = (): number => 8 / (cadHost()?.pxPerMetre?.() || 1e6);

/** Where a point at `at` goes and what it holds on, by the choice made (null: as snapped, or nothing to hold on there). */
export function heldAt(at: Vec2, base?: Vec2 | null, along?: Vec2 | null): Held | null {
  const hold = useDimTool.getState().hold;
  if (!hold) return null;
  // Without the string's direction yet, the way from the previous point to the cursor.
  const l = base ? Math.hypot(at.x - base.x, at.y - base.y) : 0;
  const way = along ?? (base && l > 1e-9 ? { x: (at.x - base.x) / l, y: (at.y - base.y) / l } : null);
  return holdAt(holdLines(), at, hold, { tol: holdTol(), base, along: way });
}

/** A point of a dimension string and the element it was told to hold on. */
export interface DimPoint { p: Vec2; hold?: string }
/** A point clicked, put on the reference chosen (and the element it holds on). */
export function placed(p: Vec2, base?: Vec2 | null, along?: Vec2 | null): DimPoint {
  const h = heldAt(p, base, along);
  return h ? { p: h.point, hold: h.element } : { p };
}

/** What the cursor lights while a point is asked: the reference chosen of the element under it, and what it is. */
export function holdHighlight(base?: Vec2 | null, along?: Vec2 | null): (at: Vec2) => { shapes: Shape[]; label?: string } | null {
  const lit = (at: Vec2) => {
    const h = heldAt(at, base, along);
    return h ? { shapes: [{ type: 'line', a: h.line[0], b: h.line[1] } as Shape], label: HOLD_TIPS[h.what] } : null;
  };
  holdSteps.add(lit);
  return lit;
}
/** The steps whose point may hold on a reference: ↓ and ↑ cycle it while one of them waits. */
const holdSteps = new WeakSet<NonNullable<Step['highlight']>>();
const takesHold = (step: Step | null | undefined): boolean => !!step?.highlight && holdSteps.has(step.highlight);

/** Continuous (a chain) or single, kept for the next time; a chain is not a baseline. */
export function setContinuous(on: boolean): void {
  useDimTool.setState(on ? { continuous: true, baseline: false } : { continuous: false });
  store(KEY, on);
  if (on) store(BASELINE_KEY, false);
}

/** How the next points go on after a dimension's first two: one at a time, as a chain, or each from the first (a baseline). */
export type StringMode = 'single' | 'chain' | 'baseline';
export const stringMode = (s: Pick<DimTool, 'continuous' | 'baseline'> = useDimTool.getState()): StringMode => (s.baseline ? 'baseline' : s.continuous ? 'chain' : 'single');
export function setStringMode(mode: StringMode): void {
  useDimTool.setState({ continuous: mode === 'chain', baseline: mode === 'baseline' });
  store(KEY, mode === 'chain');
  store(BASELINE_KEY, mode === 'baseline');
}

/** The commands whose linear direction Tab flips: DIMLINEAR, and the one Dimension tool when it draws a linear dimension. */
const LINEAR_COMMANDS = new Set(['DIMLINEAR', 'DIMENSION']);

/**
 * A linear dimension's direction from where its line is (the cursor against the middle of the two points): horizontal
 * when it is above or below, vertical when beside. Once chosen it holds until the cursor is clearly on the other side
 * (past 60° towards it from the horizontal, or 30° from it), and Tab's choice (`forced`) holds for good.
 */
export function pickDirection(a: Vec2, b: Vec2, at: Vec2, prev: 'h' | 'v' | null, forced = false): 'h' | 'v' {
  if (prev && forced) return prev;
  const dx = Math.abs(at.x - (a.x + b.x) / 2), dy = Math.abs(at.y - (a.y + b.y) / 2);
  // On the middle itself there is no side to read: keep what was.
  if (prev && Math.hypot(dx, dy) < 1e-9) return prev;
  const angle = (Math.atan2(dy, dx) * 180) / Math.PI; // 0: beside, 90: above or below
  if (!prev) return angle >= 45 ? 'h' : 'v';
  if (prev === 'h') return angle < 30 ? 'v' : 'h';
  return angle > 60 ? 'h' : 'v';
}

/** A click on the string's last point again (within `tol`) finishes it, as a double-click does. */
export const isSamePoint = (p: Vec2, q: Vec2, tol: number): boolean => Math.hypot(p.x - q.x, p.y - q.y) <= tol;

/** The values a string shows while it is drawn: each segment's length along its line, in the project's unit, at the segment's middle on the line. */
export function segmentLabels(pts: Vec2[], at: Vec2, u: Vec2): { at: Vec2; text: string }[] {
  const n = { x: -u.y, y: u.x };
  const onLine = pts.map((p) => { const o = (at.x - p.x) * n.x + (at.y - p.y) * n.y; return { x: p.x + n.x * o, y: p.y + n.y * o }; });
  const out: { at: Vec2; text: string }[] = [];
  for (let i = 0; i + 1 < onLine.length; i++) {
    const len = Math.abs((onLine[i + 1].x - onLine[i].x) * u.x + (onLine[i + 1].y - onLine[i].y) * u.y);
    out.push({ at: { x: (onLine[i].x + onLine[i + 1].x) / 2, y: (onLine[i].y + onLine[i + 1].y) / 2 }, text: formatLength(len) });
  }
  return out;
}

/** ↓ (on) and ↑ (back) cycle what the next point holds on while a dimension's point is asked (forum topic 432; Tab is the cursor box's and the panels'). */
export function cycleHold(step: 1 | -1): void { setHold(nextHold(useDimTool.getState().hold, step)); }

if (typeof window !== 'undefined') {
  window.addEventListener('keydown', (e) => {
    if ((e.key !== 'ArrowDown' && e.key !== 'ArrowUp') || e.ctrlKey || e.metaKey || e.altKey || e.shiftKey) return;
    if (!takesHold(useCad.getState().step)) return;
    if ((e.target as HTMLElement | null)?.closest?.('input, select, textarea')) return;
    e.preventDefault();
    e.stopPropagation();
    cycleHold(e.key === 'ArrowDown' ? 1 : -1);
  }, true);
}

/** Tab flips a linear dimension's direction, and holds it. */
export function flipOrient(): void {
  const { orient } = useDimTool.getState();
  useDimTool.setState({ orient: orient === 'h' ? 'v' : 'h', forced: true });
}

if (typeof window !== 'undefined') {
  window.addEventListener('keydown', (e) => {
    if (e.key !== 'Tab' || e.ctrlKey || e.metaKey || e.altKey) return;
    const cad = useCad.getState();
    const live = useLive.getState();
    if (!LINEAR_COMMANDS.has(cad.command ?? '') || !cad.step?.base || useDimTool.getState().orient === null || live.len || live.ang || live.rel) return;
    if ((e.target as HTMLElement | null)?.closest?.('input, select, textarea')) return;
    e.preventDefault();
    e.stopPropagation();
    if (e.repeat) return;
    flipOrient();
  }, true);
}

/** DIMALIGNED's and DIMLINEAR's bar: single, chain or baseline, what a point holds on (↓ ↑), a linear dimension's direction (Tab), and the finish button of a chain. */
export function DimensionOptions() {
  const dim = useDimTool();
  const command = useCad((s) => s.command);
  const mode = stringMode(dim);
  return (
    <>
      <StringModePicker mode={mode} />
      <HoldPicker hold={dim.hold} />
      <StringTail orient={command && LINEAR_COMMANDS.has(command) ? dim.orient : null} count={mode === 'chain' ? dim.count : 0} />
    </>
  );
}

/** How a string goes on: single, chain (Continuous) or baseline. */
export function StringModePicker({ mode }: { mode: StringMode }) {
  return (
    <select className="cad-layer" value={mode} data-dim-mode title="Single: one dimension at a time. Chain: each next point measured from the last, one string (C). Baseline: each next point measured from the first, on a line of its own (B)"
        onChange={(e) => setStringMode(e.target.value as StringMode)}>
        <option value="single">One by one</option>
        <option value="chain">Chain</option>
        <option value="baseline">Baseline (from the first)</option>
      </select>
  );
}

/** What a point holds on over a wall, a column or a beam: as snapped, or one of the references a temporary dimension measures (↓ ↑ cycle it). */
export function HoldPicker({ hold }: { hold: HoldPlace | null }) {
  return (
    <select className={`cad-layer${hold ? ' on' : ''}`} value={hold ?? 'snap'} data-dim-hold
      title="What a point holds on over a wall, a column or a beam: as snapped, or the reference chosen, as the temporary dimensions measure (↓ ↑ change it while a point is asked)"
      onChange={(e) => setHold(e.target.value === 'snap' ? null : (e.target.value as HoldPlace))}>
      {HOLD_CYCLE.map((h) => <option key={h ?? 'snap'} value={h ?? 'snap'}>{HOLD_LABELS[h ?? 'snap']}</option>)}
    </select>
  );
}

/** A linear dimension's direction (Tab flips it) and a chain's finish button: the end of both dimension bars. */
export function StringTail({ orient, count }: { orient: 'h' | 'v' | null; count: number }) {
  return (
    <>
      {orient && (
        <button type="button" className="cad-toggle" data-dim-orient={orient} title="Tab flips it" onClick={flipOrient}>
          {orient === 'h' ? 'Horizontal · Tab' : 'Vertical · Tab'}
        </button>
      )}
      {count >= 2 && (
        <button type="button" className="cad-toggle on" data-dim-finish title="Make the string (Enter, right-click, or the last point again)" onClick={() => void finishStep()}>{`Finish string (${count} points)`}</button>
      )}
    </>
  );
}
