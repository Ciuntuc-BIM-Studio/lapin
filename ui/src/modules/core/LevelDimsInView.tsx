/**
 * A level selected in a section or an elevation (forum topic 404, plan-direct-editing T2, decision 4984): its temporary
 * dimensions to the level below and to the level above, and its marker's number, each typed to move it (storey.moveLevel,
 * one undo step). What references the level follows it (the engine's LevelMoves): what stands on it goes with it, the walls
 * and columns going up to it stretch or shrink. The dot at a dimension's reference end switches what moves with it: the other
 * levels stay where they are (the default), or the levels above shift with it.
 *
 * - The distance to the level below: typed, this level moves (or, shifting, it and the levels above).
 * - The distance to the level above: typed, this level moves under it; shifting, the levels above move instead.
 * - The marker's number (its elevation), clicked: a box asks for the new elevation and what the levels above do.
 */

import { create } from 'zustand';
import { Marks, type Shown } from '../../viewport/TempDimMarks';
import type { DrawingOverlayProps, MarkDto } from '../../platform/module';
import { useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { storeys } from '../../engine/model';
import { formatLength } from '../../engine/unitsStore';
import { ask } from '../../shell/AskBox';
import { t } from '../../i18n';
import type { NodeDto } from '../../engine/protocol';

/** Whether the levels above shift with a level typed (false: they stay where they are). For this session. */
export const useLevelShift = create<{ shift: boolean }>(() => ({ shift: false }));

/** Where the engine's drawing put a level (its mark's data): its elevation, its line's height and ends, its markers' labels. */
export interface LevelMarkData { z: number; y: number; x0: number; x1: number; labels?: { at: [number, number]; side: 'start' | 'end'; height?: number }[] }

export function levelData(mark: MarkDto | undefined): LevelMarkData | null {
  const l = (mark?.data as { level?: LevelMarkData } | undefined)?.level;
  return l && typeof l.z === 'number' && typeof l.y === 'number' ? l : null;
}

/** The levels next to one (lowest first): the nearest below and above it, by elevation. */
export function neighbours(levels: { id: string; z: number }[], id: string): { below: { id: string; z: number } | null; above: { id: string; z: number } | null } {
  const me = levels.find((l) => l.id === id);
  if (!me) return { below: null, above: null };
  const below = levels.filter((l) => l.id !== id && l.z < me.z - 1e-9).sort((a, b) => b.z - a.z)[0] ?? null;
  const above = levels.filter((l) => l.id !== id && l.z > me.z + 1e-9).sort((a, b) => a.z - b.z)[0] ?? null;
  return { below, above };
}

/** The command a typed distance makes: to the level below (this level moves), or to the level above (this one, or shifting the ones above). */
export function levelMoveFor(which: 'below' | 'above', id: string, z: number, near: { id: string; z: number }, v: number, shift: boolean): { command: string; args: Record<string, unknown> } {
  const round = (x: number) => Math.round(x * 1e6) / 1e6;
  if (which === 'below') return { command: 'storey.moveLevel', args: { id, elevation: round(near.z + v), shift } };
  return shift
    ? { command: 'storey.moveLevel', args: { id: near.id, elevation: round(z + v), shift: true } }
    : { command: 'storey.moveLevel', args: { id, elevation: round(near.z - v), shift: false } };
}

const num = (n: NodeDto | undefined, k: string) => (typeof n?.props[k] === 'number' ? (n.props[k] as number) : 0);

export function LevelDimsInView({ toScreen, drawing }: DrawingOverlayProps) {
  const tool = useUi((s) => s.tool);
  const selected = useUi((s) => s.selected);
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const shift = useLevelShift((s) => s.shift);
  const id = !tool && selected.length === 1 && nodes.get(selected[0])?.type === 'IfcBuildingStorey' ? selected[0] : null;
  const mark = id ? drawing?.marks?.find((m) => m.id === id && levelData(m)) : undefined;
  const level = levelData(mark);
  if (!id || !level || !drawing?.frame || drawing.developed) return null;
  const storey = nodes.get(id);
  if (!storey || storey.editable === false) return null;
  const levels = storeys({ nodes, relations }).map((s) => ({ id: s.id, z: num(s, 'elevation') }));
  const { below, above } = neighbours(levels, id);
  const z = level.z;
  // Up the drawing at the line's left end, the values measured along the view's up (its y is the model's z, less the level's offset).
  const dy = level.y - z;
  const pt = (s: number, out: number) => { const p = toScreen({ x: level.x0, y: s + dy }); return { x: p.x + out, y: p.y }; };
  const modeTitle = shift
    ? t('The levels above move with this one: click to keep them where they are')
    : t('The other levels stay where they are: click to move the levels above with this one');
  const cycle = () => useLevelShift.setState({ shift: !useLevelShift.getState().shift });
  const items: Shown[] = [];
  for (const [which, near] of [['below', below], ['above', above]] as const) {
    if (!near) continue;
    items.push({
      key: `level:${which}`, row: 0, a: near.z, b: z, pt, steps: 1, value: Math.abs(z - near.z),
      data: { level: which, shift: String(shift) },
      refTitle: modeTitle, cycleRef: cycle,
      valueTitle: which === 'below'
        ? t('Click to type the distance to the level below: this level moves')
        : shift ? t('Click to type the distance to the level above: the levels above move') : t('Click to type the distance to the level above: this level moves'),
      commit: (v) => { const c = levelMoveFor(which, id, z, near, v, shift); return execute(c.command, c.args); },
    });
  }
  const typeElevation = async () => {
    const r = await ask(t('Level elevation'), [
      { key: 'elevation', label: t('Elevation'), value: formatLength(z), length: true },
      { key: 'shift', label: t('The levels above'), value: shift ? 'shift' : 'stay', choices: [{ value: 'stay', label: t('stay where they are') }, { value: 'shift', label: t('move with it') }] },
    ]);
    if (!r || typeof r.elevation !== 'number') return;
    const moving = r.shift === 'shift';
    useLevelShift.setState({ shift: moving });
    await execute('storey.moveLevel', { id, elevation: Math.round(r.elevation * 1e6) / 1e6, shift: moving });
  };
  // The markers' labels (the level's name and its number): a click types its elevation.
  const hot = (level.labels ?? []).map((l, i) => {
    const p = toScreen({ x: l.at[0], y: l.at[1] });
    const h = Math.max(12, Math.abs(toScreen({ x: l.at[0], y: l.at[1] + (l.height ?? 0.25) }).y - p.y) + 6);
    const w = Math.max(60, (storey.name.length + 8) * h * 0.55);
    return (
      <g key={i} data-overlay-hit data-level-number={l.side} style={{ pointerEvents: 'all', cursor: 'text' }} onClick={() => void typeElevation()}>
        <rect x={l.side === 'end' ? p.x : p.x - w} y={p.y - h} width={w} height={h + 4} className="temp-dim-hit" />
        <title>{t('Click to type the level\'s elevation: it moves, and what references it follows')}</title>
      </g>
    );
  });
  return (
    <g className="temp-dims" data-testid="level-dims" data-view="section">
      <Marks items={items} live />
      {hot}
    </g>
  );
}
