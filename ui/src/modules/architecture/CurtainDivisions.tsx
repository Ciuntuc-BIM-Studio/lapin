/**
 * A curtain wall grid's named divisions (forum topic 401, decision 1253, docs/plan-curtain-systems.md "Rule-based grid divisions"):
 * one direction's grid as a table, the first division (its rule over the whole wall, as every type had) and the further ones, each
 * with its name, its rule (bays no wider than, a fixed number of bays, a fixed distance with where the rest goes, or a list of
 * offsets), where it begins and ends (an offset from the start, the middle or the end; up: the bottom, the middle or the top) and,
 * for a further one, a member of its own (a deeper transom, say). Used by the type's configurator (Curtain walls…) and by the grid
 * board for a wall's own copy. Pure but for the units store.
 */

import { Plus, Trash2 } from 'lucide-react';
import { useStandards } from '../../engine/unitsStore';
import { Cell, LengthField, NumberField } from '../../shell/cells';
import { formatLengths, parseLengths } from '../core/format';

export type Rule = 'count' | 'spacing' | 'max' | 'offsets';
/** Where a division begins or ends: an offset from the first edge (`start`), the middle (signed) or the last edge (`end`). */
export interface DivisionEnd { from: 'start' | 'middle' | 'end'; at: number }
export interface Division {
  /** A further division's id (b, c…): its lines are labelled b.1, b.2…; the engine gives one to a division without. */
  id?: string; name?: string | null;
  mode: Rule; count?: number; spacing?: number; justify?: 'start' | 'center' | 'end'; offsets?: number[];
  start?: DivisionEnd | null; end?: DivisionEnd | null;
  /** A further division's own member (D4); none: the type's mullion or transom. */
  member?: { width: number; depth: number } | null;
}
/** A direction's grid: its first division, and the further ones. */
export interface Grid extends Division { divisions?: Division[] }

export const RULES: [Rule, string][] = [['max', 'Bays no wider than'], ['count', 'Fixed number of bays'], ['spacing', 'Fixed distance'], ['offsets', 'List of offsets']];
export const ENDS: Record<'u' | 'v', [DivisionEnd['from'], string][]> = {
  u: [['start', 'From the start'], ['middle', 'From the middle'], ['end', 'From the end']],
  v: [['start', 'From the bottom'], ['middle', 'From the middle'], ['end', 'From the top']],
};

/** The divisions of a grid in order, the first one first. */
export function divisionsOf(grid: Grid): Division[] {
  const { divisions, ...first } = grid;
  return [first, ...(divisions ?? [])];
}

/** The grid again from its divisions in order (the first's rule, the rest as its further ones). */
export function gridOf(list: Division[]): Grid {
  const [first, ...more] = list;
  const g: Grid = { ...first };
  delete g.id;
  if (more.length) g.divisions = more; else delete g.divisions;
  return g;
}

/** The next free id for a further division (b to z; a is the added lines', e and s the first division's ends). */
export function nextId(list: Division[]): string {
  const taken = new Set(list.map((d) => d.id));
  return [...'bcdfghijklmnopqrtuvwxyz'].find((c) => !taken.has(c)) ?? 'z';
}

/** An end that is the edge itself is no end (the whole extent), so a plain grid's JSON stays as it was. */
export function endJson(end: DivisionEnd, edge: 'start' | 'end'): DivisionEnd | null {
  return end.from === edge && Math.abs(end.at) < 1e-9 ? null : end;
}

/** A short text of a division's rule, for the board's list. */
export function ruleText(d: Division, len: (m: number) => string): string {
  if (d.mode === 'count') return `${d.count ?? 1} ×`;
  if (d.mode === 'offsets') return (d.offsets ?? []).map(len).join(' ');
  return `${d.mode === 'max' ? '≤ ' : ''}${len(d.spacing ?? 1.5)}`;
}

function EndField({ dir, value, edge, onChange, testId, disabled }: { dir: 'u' | 'v'; value: DivisionEnd | null | undefined; edge: 'start' | 'end'; onChange: (e: DivisionEnd | null) => void; testId: string; disabled?: boolean }) {
  const v = value ?? { from: edge, at: 0 };
  return (
    <span className="row" style={{ gap: 2 }}>
      <select value={v.from} disabled={disabled} data-testid={`${testId}-from`} onChange={(e) => onChange(endJson({ from: e.target.value as DivisionEnd['from'], at: v.at }, edge))}>
        {ENDS[dir].map(([f, label]) => <option key={f} value={f}>{label}</option>)}
      </select>
      <LengthField metres={v.at} readOnly={disabled} testId={`${testId}-at`} style={{ width: 64 }} onCommit={(m) => { if (m != null) onChange(endJson({ from: v.from, at: m }, edge)); }} />
    </span>
  );
}

/** One direction's divisions as a table: add, delete, rename, rule, value, where the rest goes, start and end, a further one's member depth. */
export function DivisionsTable({ dir, grid, onChange, disabled, memberWidth }: { dir: 'u' | 'v'; grid: Grid; onChange: (g: Grid) => void; disabled?: boolean; memberWidth: number }) {
  const units = useStandards((s) => s.units);
  const list = divisionsOf(grid);
  const set = (i: number, patch: Partial<Division>) => onChange(gridOf(list.map((d, k) => (k === i ? { ...d, ...patch } : d))));
  const add = () => onChange(gridOf([...list, { id: nextId(list), name: `${dir === 'u' ? 'Mullions' : 'Transoms'} ${list.length + 1}`, mode: 'spacing', spacing: 0.6, justify: 'start' }]));
  const remove = (i: number) => onChange(gridOf(list.filter((_, k) => k !== i)));
  return (
    <div className="divisions" data-testid={`divisions-${dir}`} style={{ overflowX: 'auto', maxWidth: '100%' }}>
      <table className="layer-table">
        <thead>
          <tr><th>Name</th><th>Rule</th><th>Value</th><th>Begins at</th><th>Ends at</th>{list.length > 1 && <th>Member depth</th>}<th /></tr>
        </thead>
        <tbody>
          {list.map((d, i) => (
            <tr key={d.id ?? 'first'} data-division={d.id ?? 'first'}>
              <td><input value={d.name ?? ''} disabled={disabled} placeholder={i === 0 ? (dir === 'u' ? 'Mullions' : 'Transoms') : d.id} style={{ width: 90 }}
                onChange={(e) => set(i, { name: e.target.value || null })} /></td>
              <td>
                <select value={d.mode} disabled={disabled} data-testid={`division-rule-${dir}-${i}`}
                  onChange={(e) => set(i, { mode: e.target.value as Rule, count: d.count ?? 3, spacing: d.spacing ?? 1.5, justify: d.justify ?? 'center' })}>
                  {RULES.map(([m, l]) => <option key={m} value={m}>{l}</option>)}
                </select>
              </td>
              <td>
                <span className="row" style={{ gap: 2 }}>
                  {d.mode === 'count' && <NumberField value={d.count ?? 1} integer min={1} max={200} readOnly={disabled} style={{ width: 48 }} title="Bays" onCommit={(n) => { if (n != null) set(i, { count: n }); }} />}
                  {(d.mode === 'spacing' || d.mode === 'max') && <LengthField metres={d.spacing ?? 1.5} min={0.1} readOnly={disabled} style={{ width: 64 }} testId={`division-value-${dir}-${i}`} title="Spacing" onCommit={(m) => { if (m != null) set(i, { spacing: m }); }} />}
                  {d.mode === 'spacing' && (
                    <select value={d.justify ?? 'center'} disabled={disabled} title="The rest" onChange={(e) => set(i, { justify: e.target.value as Division['justify'] })}>
                      <option value="center">split at both ends</option><option value="start">at the start</option><option value="end">at the end</option>
                    </select>
                  )}
                  {d.mode === 'offsets' && <Cell value={formatLengths(d.offsets ?? [], units)} readOnly={disabled} style={{ width: 120 }} title="Distances from where the division begins, separated by spaces or semicolons"
                    onCommit={(t) => { const v = parseLengths(t, units); if (!v) return false; set(i, { offsets: v.filter((x) => x > 0) }); }} />}
                </span>
              </td>
              <td><EndField dir={dir} value={d.start} edge="start" disabled={disabled} testId={`division-start-${dir}-${i}`} onChange={(start) => set(i, { start })} /></td>
              <td><EndField dir={dir} value={d.end} edge="end" disabled={disabled} testId={`division-end-${dir}-${i}`} onChange={(end) => set(i, { end })} /></td>
              {list.length > 1 && <td>{i > 0 && <LengthField metres={d.member?.depth ?? null} placeholder="the type's" readOnly={disabled} style={{ width: 64 }} title="Its mullions or transoms this deep; empty: the type's"
                onCommit={(m) => set(i, { member: m != null && m > 0 ? { width: d.member?.width ?? memberWidth, depth: m } : null })} />}</td>}
              <td>{i > 0 && <button type="button" className="icon" disabled={disabled} title="Delete the division" aria-label="Delete the division" data-action={`division-delete-${dir}-${i}`} onClick={() => remove(i)}><Trash2 size={13} /></button>}</td>
            </tr>
          ))}
        </tbody>
      </table>
      <button type="button" className="btn small" disabled={disabled} data-action={`division-add-${dir}`} onClick={add}><Plus size={13} />Add a division</button>
    </div>
  );
}
