/**
 * Elevations in any direction (in-app report #319): View → Free elevation draws one in plan as the Section tool draws a section
 * (its line's start, its end, then the side it looks to), the elevation's marker standing on that line and reaching as far as
 * it (`view.addFreeElevation {atLine}`); and an elevation's Direction in its properties, north, south, east, west or custom with
 * the angle it looks at (`view.setDirection`), one undo step each. The marker's grips are the elevations' own (sections.tsx).
 */

import { useEffect, useState } from 'react';
import { MoveDiagonal2 } from 'lucide-react';
import { execute } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import type { ToolDef, Vec2 } from '../../platform/module';
import { useUi } from '../../app/store';
import { frontDiscipline } from './disciplines';
import { sectionByThreeClicks, sectionPreview } from './sections';
import { parseSigned } from './thermal';

/** The elevation the three clicks make: its line from start to end, looking left of it (the side clicked). */
export function freeElevationArgs(a: Vec2, b: Vec2, side?: Vec2 | null) {
  const { start, end } = sectionByThreeClicks(a, b, side);
  return { start: [start.x, start.y], end: [end.x, end.y], atLine: true };
}

export const freeElevationTool: ToolDef = {
  id: 'view.freeElevation', label: 'Free elevation', icon: MoveDiagonal2, shortcut: 'EF',
  gesture: { kind: 'threePoints', preview: sectionPreview, hint: 'click its marker line’s start, its end, then the side it looks to · Esc cancels' },
  complete: async ({ points: [a, b, c] }, ctx) => {
    if (!a || !b) return;
    const r = await ctx.execute('view.addFreeElevation', { ...freeElevationArgs(a, b, c), discipline: frontDiscipline() }) as { id?: string } | null;
    if (r?.id) useUi.setState({ view: 'drawing', drawingViewId: r.id, tool: null });
  },
};

/** The angle (°, anticlockwise from +X) an elevation looks at: its own when custom, else its compass direction's. */
export function elevationAngle(node: NodeDto): number {
  const along = node.props.lookAlong;
  if (node.props.direction === 'custom' && Array.isArray(along) && typeof along[0] === 'number' && typeof along[1] === 'number') {
    const deg = (Math.atan2(along[1], along[0]) * 180) / Math.PI;
    return Math.round(((deg % 360) + 360) % 360 * 100) / 100;
  }
  // A south elevation looks north (+Y), an east one west, a west one east, a north one south.
  return ({ south: 90, east: 180, west: 0, north: 270 } as Record<string, number>)[String(node.props.direction ?? 'south')] ?? 90;
}

const DIRECTIONS = [['north', 'North'], ['south', 'South'], ['east', 'East'], ['west', 'West'], ['custom', 'Custom']] as const;

/** An elevation's Direction in its properties: the compass ones or custom, with the angle it looks at. */
export function ElevationDirectionSection({ node }: { node: NodeDto }) {
  const direction = String(node.props.direction ?? 'south');
  const angle = elevationAngle(node);
  const [text, setText] = useState(String(angle));
  useEffect(() => setText(String(angle)), [angle]);
  const set = (args: Record<string, unknown>) => void execute('view.setDirection', { id: node.id, ...args });
  const commit = () => {
    const v = parseSigned(text);
    if (v == null || Math.abs(v - angle) < 1e-6) { setText(String(angle)); return; }
    set({ direction: 'custom', angle: v });
  };
  return (
    <dl className="fields" data-testid="elevation-direction">
      <dt title="The side the elevation is seen from: a compass direction, or custom at an angle of its own">Direction</dt>
      <dd>
        <select data-field="elevation-direction" value={direction} disabled={!node.editable}
          onChange={(e) => set(e.target.value === 'custom' ? { direction: 'custom', angle } : { direction: e.target.value })}>
          {DIRECTIONS.map(([k, l]) => <option key={k} value={k}>{l}</option>)}
        </select>
      </dd>
      {direction === 'custom' && <>
        <dt title="The direction the elevation looks in, in degrees anticlockwise from +X (east): 90 looks north, as a south elevation does">Looks at (°)</dt>
        <dd><input className="cell num" inputMode="decimal" size={6} data-field="elevation-angle" value={text} disabled={!node.editable}
          onChange={(e) => setText(e.target.value)} onBlur={commit} onKeyDown={(e) => { if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); }} /></dd>
      </>}
    </dl>
  );
}

/** Whether a node is an elevation whose direction is chosen (a detail callout's view keeps its parent's). */
export const isDirectedElevation = (n: NodeDto) => n.type === 'LapinView' && n.props.kind === 'elevation';
