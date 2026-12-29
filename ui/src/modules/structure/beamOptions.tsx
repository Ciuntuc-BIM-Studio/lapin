/**
 * The Beam tool's top offset and the Column tool's base offset (a tester's report #185).
 *
 * The Beam tool's top offset (a tester's report #185): where the beam's top stands from the top of its level (the level
 * above starts there), set before placing and sent with the beam as the Properties panel's "Top offset" keeps it (0 puts
 * the top there, a negative value lowers it). Kept on this computer like the strip footing's choice.
 */

import { create } from 'zustand';
import { Cell, LengthCell } from '../../shell/cells';
import { useSession } from '../../engine/session';
import { storeys } from '../../engine/model';

const KEY = 'lapin.beam.topOffset';

function read(): number {
  try { const v = JSON.parse(localStorage.getItem(KEY) ?? 'null'); if (typeof v === 'number' && Number.isFinite(v)) return v; } catch { /* the default */ }
  return 0;
}

export const useBeamPrefs = create<{ topOffset: number }>(() => ({ topOffset: read() }));

export function setBeamTopOffset(metres: number | null): void {
  const v = typeof metres === 'number' && Number.isFinite(metres) ? metres : 0;
  try { localStorage.setItem(KEY, JSON.stringify(v)); } catch { /* kept for this session only */ }
  useBeamPrefs.setState({ topOffset: v });
}

/** What addBeam is asked besides the points: the top offset when it is not 0; with both points of a straight beam, its end's top when it slopes. */
export const beamArgs = (a?: { x: number; y: number }, b?: { x: number; y: number }): Record<string, unknown> => {
  const { topOffset } = useBeamPrefs.getState();
  const o: Record<string, unknown> = topOffset ? { topOffset } : {};
  const end = a && b ? beamEndTop(topOffset, Math.hypot(b.x - a.x, b.y - a.y)) : null;
  if (end != null) o.topOffsetEnd = end;
  return o;
};

// ─── A sloped beam (docs/plan-slanted-members.md S1, decision 3783) ───

const END_KEY = 'lapin.beam.topOffsetEnd';
const SLOPE_KEY = 'lapin.beam.slope';

function readNullable(key: string): number | null {
  try { const v = JSON.parse(localStorage.getItem(key) ?? 'null'); if (typeof v === 'number' && Number.isFinite(v)) return v; } catch { /* none */ }
  return null;
}

/**
 * The Beam tool's sloped beam: its end's top offset (null: the start's, a level beam), or its slope (rise over run, positive
 * rising from the first click to the second) from which the end is worked out for each beam drawn. One or the other: setting
 * one clears the other. Kept on this computer.
 */
export const useBeamSlope = create<{ topOffsetEnd: number | null; slope: number | null }>(() => ({ topOffsetEnd: readNullable(END_KEY), slope: readNullable(SLOPE_KEY) }));

function keep(key: string, v: number | null): void {
  try { if (v == null) localStorage.removeItem(key); else localStorage.setItem(key, JSON.stringify(v)); } catch { /* kept for this session only */ }
}

export function setBeamTopOffsetEnd(metres: number | null): void {
  const v = typeof metres === 'number' && Number.isFinite(metres) ? metres : null;
  keep(END_KEY, v); keep(SLOPE_KEY, null);
  useBeamSlope.setState({ topOffsetEnd: v, slope: null });
}

export function setBeamSlope(slope: number | null): void {
  const v = typeof slope === 'number' && Number.isFinite(slope) && slope !== 0 ? slope : null;
  keep(SLOPE_KEY, v); keep(END_KEY, null);
  useBeamSlope.setState({ slope: v, topOffsetEnd: null });
}

/** The end's top offset of a straight beam `run` metres long in plan: the one set, or the start's raised by the slope; null for a level beam. */
export function beamEndTop(topOffset: number, run: number): number | null {
  const { topOffsetEnd, slope } = useBeamSlope.getState();
  const end = topOffsetEnd ?? (slope != null && run > 0 ? topOffset + slope * run : null);
  return end == null || Math.abs(end - topOffset) < 1e-9 ? null : Math.round(end * 1e6) / 1e6;
}

/** A slope as typed: "25%" or "25" (per cent), "14°" (degrees), or as shown ("25 % · 14.04°"), as rise over run; null when it is not one (or steeper than 89°). */
export function parseSlope(text: string): number | null {
  const t = text.trim().replace(',', '.');
  if (!t) return null;
  const m = /^(-?\d+(?:\.\d+)?)\s*(%|°|deg)?(?:\s*·.*)?$/.exec(t);
  if (!m) return null;
  const n = Number(m[1]);
  if (m[2] === '°' || m[2] === 'deg') return Math.abs(n) < 89 ? Math.tan((n * Math.PI) / 180) : null;
  return n / 100;
}

/** A slope as shown: per cent and degrees ("25 % · 14.04°"). */
export function formatSlope(slope: number): string {
  const pc = Math.round(slope * 10000) / 100;
  const deg = Math.round((Math.atan(slope) * 180 / Math.PI) * 100) / 100;
  return `${pc} % · ${deg}°`;
}

/** A beam's slope from its attributes: (end − start) over its run in plan; 0 for a level beam (no end of its own). */
export function slopeOfBeam(props: Record<string, unknown>): number {
  const s = props.start as number[] | undefined, e = props.end as number[] | undefined;
  if (!Array.isArray(s) || !Array.isArray(e) || typeof props.topOffsetEnd !== 'number') return 0;
  const run = Math.hypot(e[0] - s[0], e[1] - s[1]);
  return run > 1e-9 ? (props.topOffsetEnd - (typeof props.topOffset === 'number' ? props.topOffset : 0)) / run : 0;
}

/** The End top and Slope fields in the Beam tool's bar. */
export function BeamSlopeOption() {
  const { topOffsetEnd, slope } = useBeamSlope();
  const on = topOffsetEnd != null || slope != null;
  return (
    <>
      <label className={`cad-layer${topOffsetEnd != null ? ' on' : ''}`} style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}
        title="The top of the beam's end (the second click), from the top of its level as the Top offset is: blank for a level beam. A straight beam only.">
        <span>End top</span>
        <LengthCell metres={topOffsetEnd} placeholder="level beam" onCommit={setBeamTopOffsetEnd} />
      </label>
      <label className={`cad-layer${slope != null ? ' on' : ''}`} style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}
        title="The beam's slope from its first click to its second, in % or ° (25% or 14°): the end's top is worked out for each beam. Blank for a level beam.">
        <span>Slope</span>
        <Cell value={slope != null ? formatSlope(slope) : ''} placeholder={on ? '' : 'level beam'} style={{ width: 110 }} testId="beam-slope"
          onCommit={(t) => { if (!t.trim()) { setBeamSlope(null); return; } const v = parseSlope(t); if (v == null) return false; setBeamSlope(v); }} />
      </label>
    </>
  );
}

/** The field in the Beam tool's bar. */
export function BeamOffsetOption() {
  const { topOffset } = useBeamPrefs();
  return (
    <label className={`cad-layer${topOffset ? ' on' : ''}`} style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}
      title="Where the top of the beam stands from the top of its level (where the level above starts): 0 puts it there, a negative offset lowers it. The same as the Top offset in Properties, set before placing.">
      <span>Top offset</span>
      <LengthCell metres={topOffset} onCommit={setBeamTopOffset} />
    </label>
  );
}

const COLUMN_KEY = 'lapin.column.baseOffset';

function readColumn(): number {
  try { const v = JSON.parse(localStorage.getItem(COLUMN_KEY) ?? 'null'); if (typeof v === 'number' && Number.isFinite(v)) return v; } catch { /* the default */ }
  return 0;
}

/**
 * The Column tool's base offset: where the column's base stands from its level, as the Properties panel's "Base offset"
 * keeps it (0 stands it on the level, a negative value lowers it). Kept on this computer like the beam's.
 */
export const useColumnPrefs = create<{ baseOffset: number }>(() => ({ baseOffset: readColumn() }));

export function setColumnBaseOffset(metres: number | null): void {
  const v = typeof metres === 'number' && Number.isFinite(metres) ? metres : 0;
  try { localStorage.setItem(COLUMN_KEY, JSON.stringify(v)); } catch { /* kept for this session only */ }
  useColumnPrefs.setState({ baseOffset: v });
}

const COLUMN_TOP_KEY = 'lapin.column.topOffset';

/**
 * The Column tool's top (in-app report #391, decisions 4931, 4980): its top level, as a wall's (`type`: the engine's default, the
 * storey above unless its type has a height; `above`; a storey's id; `unconnected`, at `height` or its type's or storey's), for
 * this session as the Wall tool's is; and its top offset from that level, as the Properties panel's "Top offset" keeps it, kept on
 * this computer (null, blank: 0 on a level, and with the default top the column keeps its height, as before).
 */
export const useColumnTop = create<{ topOffset: number | null; top: string; height: number | null }>(() => ({ topOffset: readNullable(COLUMN_TOP_KEY), top: 'type', height: null }));

export function setColumnTopOffset(metres: number | null): void {
  const v = typeof metres === 'number' && Number.isFinite(metres) ? metres : null;
  keep(COLUMN_TOP_KEY, v);
  useColumnTop.setState({ topOffset: v });
}

/** The Column tool's top level: `type`, `above`, a storey's id or `unconnected`. */
export function setColumnTopLevel(top: string): void { useColumnTop.setState({ top: top || 'type' }); }

/** The Column tool's own height for an unconnected column (null: its type's or its storey's). */
export function setColumnHeight(metres: number | null): void {
  useColumnTop.setState({ height: typeof metres === 'number' && Number.isFinite(metres) && metres > 0 ? metres : null });
}

/** What addColumn is asked besides the point: the base offset when it is not 0; its top level when one is chosen, with its offset or (unconnected) its height. */
export const columnArgs = (): Record<string, unknown> => {
  const { baseOffset } = useColumnPrefs.getState();
  const { topOffset, top, height } = useColumnTop.getState();
  const base = baseOffset ? { baseOffset } : {};
  if (top === 'unconnected') return { ...base, top: null, ...(height != null ? { height } : {}) };
  if (top !== 'type') return { ...base, top, ...(topOffset ? { topOffset } : {}) };
  return { ...base, ...(topOffset != null ? { topOffset } : {}) };
};

/** The field in the Column tool's bar. */
export function ColumnOffsetOption() {
  const { baseOffset } = useColumnPrefs();
  return (
    <label className={`cad-layer${baseOffset ? ' on' : ''}`} style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}
      title="Where the base of the column stands from its level: 0 stands it on the level, a negative offset lowers it. The same as the Base offset in Properties, set before placing.">
      <span>Base offset</span>
      <LengthCell metres={baseOffset} onCommit={setColumnBaseOffset} />
    </label>
  );
}

/** The Column tool's Top level and Top offset (or, unconnected, Height) (in-app report #391, decision 4980). */
export function ColumnTopOffsetOption() {
  const { topOffset, top, height } = useColumnTop();
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  return (
    <>
      <select className={`cad-layer${top !== 'type' ? ' on' : ''}`} value={top} data-field="column-top-level" onChange={(e) => setColumnTopLevel(e.target.value)}
        title="Where the column goes up to: the storey above its own (the default, unless its type has a height), a storey of the project, or a height of its own. Its height follows the storeys when they move">
        <option value="type">Top: as the type</option>
        <option value="above">Top: storey above</option>
        {storeys({ nodes, relations }).map((st) => <option key={st.id} value={st.id} data-no-i18n>{st.name}</option>)}
        <option value="unconnected">Top: unconnected height</option>
      </select>
      {top === 'unconnected'
        ? (
          <label className={`cad-layer${height != null ? ' on' : ''}`} data-field="column-height" style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}
            title="The column's own height; blank: its type's, else its storey's">
            <span>Height</span>
            <LengthCell metres={height} onCommit={setColumnHeight} />
          </label>
        )
        : (
          <label className={`cad-layer${topOffset != null ? ' on' : ''}`} data-field="column-top-offset" style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}
            title="Where the top of the column stands from the top of its level (where the level above starts): 0 puts it there, a negative offset lowers it; blank keeps the column its height. The same as the Top offset in Properties, set before placing.">
            <span>Top offset</span>
            <LengthCell metres={topOffset} onCommit={setColumnTopOffset} />
          </label>
        )}
    </>
  );
}

// ─── A leaning column (docs/plan-slanted-members.md S3, decision 3779) ───

const LEAN_KEY = 'lapin.column.lean';
const TOWARD_KEY = 'lapin.column.leanToward';

/**
 * The Column tool's lean: degrees from vertical (null or 0: plumb) and the plan direction it leans to, degrees from +x
 * (absolute, so the column's rotation does not swing it). Kept on this computer like the base offset.
 */
export const useColumnLean = create<{ lean: number | null; toward: number }>(() => ({ lean: readNullable(LEAN_KEY), toward: readNullable(TOWARD_KEY) ?? 0 }));

/** A lean as typed (degrees, 0 to 60; blank or 0 is plumb): null when it is not one. */
export function parseLean(text: string): number | null | undefined {
  const t = text.trim().replace(',', '.').replace(/\s*(°|deg)$/, '');
  if (!t) return null;
  const n = Number(t);
  if (!Number.isFinite(n) || n < 0 || n > 60) return undefined;
  return n === 0 ? null : n;
}

/** A direction as typed (degrees, any; kept from −180 to 180): undefined when it is not one. */
export function parseToward(text: string): number | undefined {
  const t = text.trim().replace(',', '.').replace(/\s*(°|deg)$/, '');
  const n = Number(t || '0');
  if (!Number.isFinite(n)) return undefined;
  const a = ((n % 360) + 540) % 360 - 180;
  return Math.round(a * 1e6) / 1e6;
}

export function setColumnLean(lean: number | null): void {
  keep(LEAN_KEY, lean);
  useColumnLean.setState({ lean });
}

export function setColumnLeanToward(toward: number): void {
  keep(TOWARD_KEY, toward);
  useColumnLean.setState({ toward });
}

/** What addColumn is asked for its lean: lean and leanToward when it leans, nothing for a plumb column. */
export const columnLeanArgs = (): Record<string, unknown> => {
  const { lean, toward } = useColumnLean.getState();
  return lean ? { lean, leanToward: toward } : {};
};

const TOP_CLICK_KEY = 'lapin.column.topByClick';

/**
 * The Column tool's Top by click (docs/plan-slanted-members.md S3, done in S4): on, the tool takes two clicks, the base point then
 * the top's point in plan, and the engine works out the lean and its direction from the column's height (addColumn's topX, topY).
 * Kept on this computer.
 */
export const useColumnTopClick = create<{ on: boolean }>(() => ({ on: (() => { try { return JSON.parse(localStorage.getItem(TOP_CLICK_KEY) ?? 'false') === true; } catch { return false; } })() }));

export function setColumnTopClick(on: boolean): void {
  try { localStorage.setItem(TOP_CLICK_KEY, JSON.stringify(on)); } catch { /* kept for this session only */ }
  useColumnTopClick.setState({ on });
}

/** What addColumn is asked for a top clicked at `top` for a base clicked at `base` whose insertion point is `at` (the anchor's offset kept): the top's plan point, no lean of its own. */
export const columnTopArgs = (base: { x: number; y: number }, top: { x: number; y: number }, at: { x: number; y: number }): Record<string, unknown> =>
  Math.hypot(top.x - base.x, top.y - base.y) < 1e-6 ? {} : { topX: top.x + at.x - base.x, topY: top.y + at.y - base.y };

/** The Top by click switch in the Column tool's bar. */
export function ColumnTopClickOption() {
  const { on } = useColumnTopClick();
  return (
    <label className={`cad-layer${on ? ' on' : ''}`} style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}
      title="Place the column by two clicks: its base point, then where its top stands in plan. Its lean and its direction come from its height.">
      <input type="checkbox" checked={on} onChange={(e) => setColumnTopClick(e.target.checked)} data-testid="column-top-click" />
      <span>Top by click</span>
    </label>
  );
}

/** The Lean and Towards fields in the Column tool's bar. */
export function ColumnLeanOption() {
  const { lean, toward } = useColumnLean();
  return (
    <>
      <label className={`cad-layer${lean ? ' on' : ''}`} style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}
        title="How far the column leans from vertical, in degrees (0 to 60), from its base point: blank for a plumb column. Its height stays vertical, its section square to its axis.">
        <span>Lean</span>
        <Cell value={lean ? `${lean}°` : ''} placeholder="plumb" style={{ width: 60 }} testId="column-lean"
          onCommit={(t) => { const v = parseLean(t); if (v === undefined) return false; setColumnLean(v); }} />
      </label>
      <label className={`cad-layer${lean ? ' on' : ''}`} style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}
        title="The direction in plan the column leans to, in degrees from the x axis (0 east, 90 north), whatever its rotation.">
        <span>Towards</span>
        <Cell value={`${toward}°`} style={{ width: 60 }} testId="column-lean-toward"
          onCommit={(t) => { const v = parseToward(t); if (v === undefined) return false; setColumnLeanToward(v); }} />
      </label>
    </>
  );
}
