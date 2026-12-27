/**
 * Levels…: every level in one table (forum chat, decision 2783). The name, base level and height are edited in place with the
 * commands the project browser and the Levels section of Properties use (element.rename, storey.update), and the plan's view
 * range (Top, Cut plane, Bottom, View depth: each an offset from the level the View range dialog sets it on) through
 * view.setRange on the level's own plan view, which is made when a range is first set on a level that has none. Enter moves down,
 * one command and one undo step per edit; the engine's refusal is shown here.
 */

import { useEffect, useMemo, useState, type KeyboardEvent } from 'react';
import { useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { Dialog } from '../../shell/Dialog';
import { Cell, LengthField } from '../../shell/cells';
import { useRenameReadOnly } from '../../shell/NameEdit';
import { useStandards } from '../../engine/unitsStore';
import { DEFAULT_RANGE, levelRows, nameCommit, rangeEditArgs, rangeValue, sharedNames, storeyEditArgs, type LevelRow, type RangeField, type RangeView } from './levelsManager';
import { level } from './format';

interface RangeDto { cutHeight: number; range: { top: RangeView['top']; bottom: RangeView['bottom']; depth: RangeView['depth'] } }
const RANGE_COLS: [RangeField, string, string][] = [
  ['top', 'Top', 'What is seen above the cut plane, up to here'],
  ['cut', 'Cut plane', 'Where the plan cuts, above the level'],
  ['bottom', 'Bottom', 'Below the cut plane, down to here, is drawn'],
  ['depth', 'View depth', 'Below Bottom, down to here, is drawn faint'],
];
const EDGE_NAMES: Record<string, string> = { self: 'this level', above: 'the level above', below: 'the level below', unlimited: 'unlimited' };

export function LevelsDialog() {
  useStandards((s) => s.units);
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const error = useSession((s) => s.error);
  const readOnly = useRenameReadOnly();
  const rows = useMemo(() => levelRows(nodes, relations), [nodes, relations]);
  const shared = useMemo(() => sharedNames(rows), [rows]);
  const [ranges, setRanges] = useState<Map<string, RangeView>>(new Map());
  // Bumped when the engine refuses an edit: the rows are drawn again from the model, the typed text gone.
  const [again, setAgain] = useState(0);
  const close = () => useUi.setState({ dialog: null });
  useEffect(() => { useSession.setState({ error: null }); }, []);
  // The ranges of the levels' own plans, read again when the model changes.
  const plans = rows.flatMap((r) => (r.planId ? [r.planId] : [])).join('|');
  useEffect(() => {
    let live = true;
    void Promise.all(plans.split('|').filter(Boolean).map(async (id) => [id, await query<RangeDto>('view.range', { id })] as const)).then((all) => {
      if (!live) return;
      setRanges(new Map(all.flatMap(([id, d]) => (d ? [[id, { cutHeight: d.cutHeight, ...d.range }] as [string, RangeView]] : []))));
    });
    return () => { live = false; };
  }, [plans, nodes]);

  const run = async (command: string, args: Record<string, unknown>) => { const r = await execute(command, args); if (r === null && useSession.getState().error) setAgain((n) => n + 1); return r; };
  const rename = (row: LevelRow, typed: string) => { const name = nameCommit(row.name, typed); if (name) void run('element.rename', { id: row.id, name }); };
  const storey = (row: LevelRow, field: 'elevation' | 'height', m: number | null) => { const a = m == null ? null : storeyEditArgs(row, field, m); if (a) void run('storey.update', a); };
  const range = async (row: LevelRow, field: RangeField, m: number | null) => {
    if (m == null) return;
    const current = (row.planId ? ranges.get(row.planId) : undefined) ?? DEFAULT_RANGE;
    if (rangeEditArgs('-', current, field, m) === null) return;
    // A level with no plan view of its own gets one (as the View range dialog does for the plan in front).
    let id = row.planId;
    if (!id) { id = ((await run('view.create', { kind: 'plan', storeyId: row.id })) as { id?: string } | null)?.id ?? null; if (!id) return; }
    const a = rangeEditArgs(id, current, field, m);
    if (a) void run('view.setRange', a);
  };
  // Enter commits the cell (Cell blurs it) and the same column's cell on the row below takes the focus.
  const down = (e: KeyboardEvent<HTMLTableSectionElement>) => {
    const t = e.target as HTMLElement;
    if (e.key !== 'Enter' || !(t instanceof HTMLInputElement) || !t.dataset.field) return;
    const next = t.closest('tr')?.nextElementSibling?.querySelector<HTMLInputElement>(`input[data-field="${t.dataset.field}"]`);
    if (next) { e.preventDefault(); next.focus(); next.select(); }
  };

  return (
    <Dialog title="Levels" onClose={close} resizable dataDialog="levels" testId="levels-dialog"
      footer={<><span className="muted small grow">Enter moves down · each edit is one undo step</span><button type="button" className="btn" data-levels-new onClick={() => useUi.setState({ dialog: 'newLevels' })}>New levels…</button><button type="button" className="btn primary" onClick={close}>Done</button></>}>
      <div style={{ maxHeight: '60vh', overflow: 'auto' }}>
        <table className="layer-table" data-levels-table>
          <thead><tr>
            <th>Name</th><th>Base level</th><th>Height</th><th title="Base level plus height: worked out, not stored">Top level</th>
            {RANGE_COLS.map(([f, label, tip]) => <th key={f} title={tip}>{label}</th>)}
          </tr></thead>
          <tbody onKeyDown={down}>
            {rows.map((row) => {
              const r = (row.planId ? ranges.get(row.planId) : undefined) ?? DEFAULT_RANGE;
              return (
                <tr key={`${row.id}:${again}`} data-level-row={row.id}>
                  <td><Cell value={row.name} readOnly={readOnly} testId="level-name" onCommit={(t) => { rename(row, t); }} />
                    {shared.has(row.id) && <span className="muted small" title="Another level has this name; the project allows it">same name</span>}</td>
                  <td><LengthField metres={row.elevation} readOnly={readOnly} testId="level-elevation" onCommit={(m) => storey(row, 'elevation', m)} /></td>
                  <td><LengthField metres={row.height} readOnly={readOnly} testId="level-height" onCommit={(m) => storey(row, 'height', m)} /></td>
                  <td className="num muted small">{level(row.top)}</td>
                  {RANGE_COLS.map(([f]) => (
                    <td key={f}><LengthField metres={rangeValue(r, f)} readOnly={readOnly || (f !== 'cut' && r[f].level === 'unlimited')} testId={`level-${f}`}
                      title={f === 'cut' ? undefined : EDGE_NAMES[r[f].level] ?? (r[f].level.startsWith('storey:') ? nodes.get(r[f].level.slice(7))?.name ?? 'a deleted storey' : undefined)} onCommit={(m) => void range(row, f, m)} /></td>
                  ))}
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
      {error && <p className="error-text" role="alert">{error}</p>}
      <p className="muted small">Top, Bottom and View depth are offsets from the level the View range dialog sets them on (a column's tooltip names it). A level without a plan of its own shows the default and gets its plan when a range is first set. Moving the base keeps the top where it is, as in Properties; change Height to move the top.</p>
    </Dialog>
  );
}
