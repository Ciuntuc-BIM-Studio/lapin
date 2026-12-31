/** Double-click on a dimension: the value typed for the segment under the cursor drives what it measures (and, in a string, what follows); on a text tag, its words (issue #92); on a text, its words on the drawing (forum topics 383, 409). */

import { promptText } from '../shell/prompts';
import type { Vec2 } from '../platform/module';
import { execute, query, useSession } from '../engine/session';
import { formatLength, parseLength, unitName } from '../engine/unitsStore';
import { openTableEditor } from '../modules/drafting/table/tableStore';
import { askText } from '../shell/AskBox';
import { usePrefs } from '../app/prefs';
import { formatAngle, parseAngle } from './liveInput';
import { editTextInPlace } from './inPlaceText/store';

export interface DimensionInfo {
  value: number | null;
  /** Each segment's value (a string of points). */
  values?: number[];
  /** The segment asked about. */
  segment?: number;
  segments?: number;
  orphan: boolean;
  driving: boolean;
  /** Whether each segment drives (an end of it holds on something). */
  drives?: boolean[];
  kind?: string;
  /** A spot level's element (forum topic 364): its top at the point is the level written. */
  host?: { id: string; name: string | null };
  /** A spot level's: what it stands on (finish or structure), the mark it is drawn with, how thick its element's layers over the core are (decision 1123). */
  reads?: 'finish' | 'structure';
  mark?: string;
  finishOver?: number;
  /** Each point's elements (the ids a selection holds it by: a door for its opening); null: a free point (forum topic 404). */
  ends?: (string[] | null)[];
  /** What typing the asked segment's value moves and what stays, with the element given as `move` or not; why it cannot (decision 4947). */
  moves?: { id: string; name: string }[];
  stays?: { id: string; name: string }[];
  refused?: string | null;
  /** A string's group (forum topic 415): its id, the chain's place from the reference, how many, the first's offset or another's gap. */
  group?: { id: string; index: number; count: number; ids: string[]; offset?: number; gap?: number; generator?: string } | null;
}

/** Whether a dimension's value is being asked: a second click or a double click does not ask again. */
let asking = false;

/**
 * Which element moves when a segment's value is typed with `selected` (forum topic 404, post 8; decision 4947): the selected
 * element when exactly one end of the segment holds on it (that end moves, the other stays), else none (the dimension drives as
 * before). Pure.
 */
export function moverOf(d: Pick<DimensionInfo, 'ends' | 'segment'>, selected: readonly string[]): string | null {
  if (selected.length !== 1 || !d.ends) return null;
  const i = d.segment ?? 0, id = selected[0];
  const onA = !!d.ends[i]?.includes(id), onB = !!d.ends[i + 1]?.includes(id);
  // Both ends on it: asked with it all the same, so the engine says why it cannot.
  return onA || onB ? id : null;
}

/** The prompt naming what moves and what stays (decision 4947). */
export function drivePrompt(d: Pick<DimensionInfo, 'moves' | 'stays'>): { text: string; vars: Record<string, string> } {
  const moves = d.moves ?? [], stays = d.stays ?? [];
  if (!moves.length) return { text: 'Dimension value ({unit}){which}: the element moves to match', vars: {} };
  const vars = { moves: moves[0].name, stays: stays[0]?.name ?? '' };
  if (moves.length > 1) return { text: 'Dimension value ({unit}){which}: „{moves}” and what follows it move, „{stays}” stays', vars };
  return { text: stays.length ? 'Dimension value ({unit}){which}: „{moves}” moves, „{stays}” stays' : 'Dimension value ({unit}){which}: „{moves}” moves', vars };
}

/**
 * `at`: where the double-click was (model coordinates): the segment nearest it is the one edited. `segment`: the one clicked
 * instead. `selected`: what was selected before (a single click on the value keeps it: forum topic 404), whose end alone moves
 * when exactly one end of the segment holds on it. False when the single click is not taken (a dimension that cannot drive).
 */
export async function editDimension(id: string, at?: Vec2, opts: { segment?: number; selected?: readonly string[] } = {}): Promise<boolean> {
  const node = useSession.getState().nodes.get(id);
  // A drafting table opens its editor (issue #71).
  if (node?.props.predefinedType === 'TABLE') { openTableEditor(id); return true; }
  // A long table's part placed on its own (stage 5) opens its table.
  if (node?.props.predefinedType === 'TABLEPART' && typeof node.props.of === 'string') { openTableEditor(node.props.of); return true; }
  // A text tag (issue #92): its words asked again, the tag changed in one step.
  if (node?.props.predefinedType === 'TAG' && typeof node.props.text === 'string') {
    const text = await askText('Text tag', 'What it says ({fields} of the element live)', node.props.text);
    if (text != null && text.trim() && text !== node.props.text) await execute('drafting.updateTag', { id, text });
    return true;
  }
  // A text (forum topic 383, decision 1167): its words edited on the drawing itself (forum topic 409), one step; Preferences →
  // Mouse may turn it off.
  if (node?.props.predefinedType === 'TEXT' && typeof node.props.text === 'string' && node.editable && usePrefs.getState().doubleClickEdits !== false) {
    editTextInPlace(id);
    return true;
  }
  if (node?.props.predefinedType !== 'DIMENSION') return false;
  if (asking) return true;
  asking = true;
  try {
    const where = opts.segment != null ? { segment: opts.segment } : at ? { at: [at.x, at.y] } : {};
    let d = await query<DimensionInfo>('drafting.dimension', { id, ...where });
    if (!d || d.value == null) return true;
    // Clicked once (opts.segment) on a dimension that cannot drive: not taken, the click selects it as before.
    if ((d.orphan || !d.driving || d.kind) && opts.segment != null) return false;
    if (d.orphan) { useSession.setState({ error: 'The dimension lost its element: free it in its properties first.' }); return true; }
    if (!d.driving) { useSession.setState({ error: 'Neither end of this segment holds on an element: there is nothing to move.' }); return true; }
    // An angle held on two elements (decision 738): typed in degrees, the second element turns about where they meet.
    if (d.kind === 'angular') {
      const answer = await promptText('Angle (°): the element turns to match', formatAngle(d.value));
      const v = answer == null ? null : parseAngle(answer);
      if (v != null && v > 0) await execute('drafting.setDimensionValue', { id, value: v });
      return true;
    }
    // The element selected before, at one end of the segment: that end moves, the other stays (forum topic 404, decision 4947).
    const move = moverOf(d, opts.selected ?? []);
    if (move) {
      const m = await query<DimensionInfo>('drafting.dimension', { id, segment: d.segment ?? 0, move });
      if (m) d = m;
      if (d.refused) { useSession.setState({ error: d.refused }); return true; }
    }
    const which = (d.segments ?? 1) > 1 ? ` (segment ${(d.segment ?? 0) + 1} of ${d.segments})` : '';
    const p = drivePrompt(d);
    const answer = await promptText(p.text, formatLength(d.value!), { unit: unitName(), which, ...p.vars });
    const v = answer == null ? null : parseLength(answer);
    if (v != null && v > 0) await execute('drafting.setDimensionValue', { id, value: v, ...(d.segment != null ? { segment: d.segment } : {}), ...(move ? { move } : {}) });
    return true;
  } finally {
    asking = false;
  }
}

/**
 * The value of a dimension a plain click lands on (forum topic 404, post 8; decision 4947): the marks' values (`data.texts`)
 * within `reach` (model units) of `p`, the nearest; null when none, or Preferences → Mouse turned the click off. A dimension
 * alone selected keeps its value's grip (dragged, the value moves), so it is not taken.
 */
export function dimensionValueAt(p: Vec2, reach: number, marks: readonly { id: string; data?: Record<string, unknown> }[] | undefined,
  nodes: ReadonlyMap<string, { props: Record<string, unknown> }>, selected: readonly string[]): { id: string; segment: number } | null {
  if (usePrefs.getState().dimensionValueClick === false || !marks) return null;
  let best: { id: string; segment: number; d: number } | null = null;
  for (const m of marks) {
    if (nodes.get(m.id)?.props.predefinedType !== 'DIMENSION' || (selected.length === 1 && selected[0] === m.id)) continue;
    const texts = Array.isArray(m.data?.texts) ? (m.data!.texts as unknown[]) : [];
    texts.forEach((t, segment) => {
      if (!Array.isArray(t) || typeof t[0] !== 'number' || typeof t[1] !== 'number') return;
      const d = Math.hypot(t[0] - p.x, t[1] - p.y);
      if (d <= reach && (!best || d < best.d)) best = { id: m.id, segment, d };
    });
  }
  const b = best as { id: string; segment: number; d: number } | null;
  return b ? { id: b.id, segment: b.segment } : null;
}
