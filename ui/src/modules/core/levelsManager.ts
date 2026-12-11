/**
 * The Levels… manager (forum chat, decision 2783): every level in one table, its name, base level, height and its plan's view
 * range edited in place. The pure parts: the rows from the storeys, what an edit sends, and the checks. The commands are the
 * ones the Levels section of Properties (storey.update), the project browser (element.rename) and the View range dialog
 * (view.setRange, on the level's own plan view) already use.
 */

import type { NodeDto, RelationDto } from '../../engine/protocol';
import { num, storeys } from '../../engine/model';
import { renameCommit } from '../../shell/viewRename';
import { storeyPlanView } from '../../viewport/storeyPlan';

export interface LevelRow { id: string; name: string; elevation: number; height: number; top: number; /** The level's own floor plan view, undefined while it has none (its default plan stands in). */ planId: string | null }

/** The levels, the highest first as the project browser lists them. */
export function levelRows(nodes: Map<string, NodeDto>, relations: Map<string, RelationDto>): LevelRow[] {
  return storeys({ nodes, relations }).slice().reverse().map((s) => {
    const elevation = num(s, 'elevation');
    const height = num(s, 'height', 3);
    return { id: s.id, name: s.name, elevation, height, top: Math.round((elevation + height) * 1e6) / 1e6, planId: storeyPlanView(nodes, s.id)?.id ?? null };
  });
}

/** The name a typed text sets (renameCommit's rules: trimmed, nothing for empty or unchanged). */
export const nameCommit = renameCommit;

/** The ids of levels sharing a name with another (the engine allows it; the dialog says so). */
export function sharedNames(rows: readonly Pick<LevelRow, 'id' | 'name'>[]): Set<string> {
  const by = new Map<string, string[]>();
  for (const r of rows) { const k = r.name.trim().toLowerCase(); by.set(k, [...(by.get(k) ?? []), r.id]); }
  const out = new Set<string>();
  for (const ids of by.values()) if (ids.length > 1) for (const id of ids) out.add(id);
  return out;
}

const same = (a: number, b: number) => Math.abs(a - b) < 1e-9;

/** What an edit of a level's base or height sends to storey.update, as the Levels section of Properties does; null when nothing changes. */
export function storeyEditArgs(row: Pick<LevelRow, 'id' | 'elevation' | 'height'>, field: 'elevation' | 'height', metres: number): Record<string, unknown> | null {
  if (!Number.isFinite(metres)) return null;
  if (field === 'elevation') return same(metres, row.elevation) ? null : { id: row.id, elevation: metres, keepTop: true };
  return same(metres, row.height) ? null : { id: row.id, height: metres };
}

export interface Edge { level: string; offset: number }
export interface RangeView { cutHeight: number; top: Edge; bottom: Edge; depth: Edge }

/** What a plan with no range of its own has (the engine's ViewRanges.Default at DefaultCut). */
export const DEFAULT_RANGE: RangeView = { cutHeight: 1.2, top: { level: 'above', offset: 0 }, bottom: { level: 'self', offset: 0 }, depth: { level: 'self', offset: 0 } };

export type RangeField = 'cut' | 'top' | 'bottom' | 'depth';

/** The value of a range column, in metres (an edge's offset from its level). */
export const rangeValue = (r: RangeView, f: RangeField): number => (f === 'cut' ? r.cutHeight : r[f].offset);

/** What an edit of a range column sends to view.setRange on the plan `id`, as the View range dialog does; null when nothing changes or the edge has no level (unlimited). */
export function rangeEditArgs(id: string, r: RangeView, f: RangeField, metres: number): Record<string, unknown> | null {
  if (!Number.isFinite(metres) || same(metres, rangeValue(r, f))) return null;
  if (f === 'cut') return { id, cutHeight: metres };
  if (r[f].level === 'unlimited') return null;
  return { id, [f]: { ...r[f], offset: metres } };
}
