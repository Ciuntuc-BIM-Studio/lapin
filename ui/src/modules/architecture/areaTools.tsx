/**
 * The area tools (docs/plan-area-plans.md, forum topic 385, decision 1192): an area found from the walls round a click, to
 * their outside face, their centreline or their inside face (it follows them); an area drawn; the area schemes; an area
 * legend. An area goes into the scheme and storey of the area plan in front.
 */

import { ClipboardList, Grid2x2Check, LayoutDashboard, ListChecks, SquareDashed, SquareMinus, SquarePlus } from 'lucide-react';
import { create } from 'zustand';
import type { ToolContext, ToolDef } from '../../platform/module';
import { notify, useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { frontView } from '../../viewport/frontView';

type Face = 'outside' | 'centre' | 'inside' | 'scheme';
/** The wall face the next area from walls follows. */
export const useAreaFace = create<{ face: Face }>(() => ({ face: 'outside' }));

const FACES: { id: Face; label: string; hint: string }[] = [
  { id: 'outside', label: 'Outside face', hint: 'To the outer face of the walls round the click: a gross floor area' },
  { id: 'centre', label: 'Centreline', hint: 'Along the centrelines of the outer walls round the click' },
  { id: 'inside', label: 'Inside face', hint: 'To the inner face of the outer walls round the click (the partitions inside do not split it)' },
  { id: 'scheme', label: 'By wall role', hint: 'Each outer wall to the face the scheme gives its role (façades to the outside face, party walls to the centreline); walls the scheme ignores, such as fences, close nothing' },
];

/** The Area tool's bar: the wall face it follows. */
export function AreaFaceBar() {
  const face = useAreaFace((s) => s.face);
  return (
    <span className="outline-shape" data-testid="area-face">
      {FACES.map(({ id, label, hint }) => (
        <button key={id} type="button" className={`cad-toggle${face === id ? ' on' : ''}`} data-face={id} aria-pressed={face === id} title={hint} onClick={() => useAreaFace.setState({ face: id })}>{label}</button>
      ))}
    </span>
  );
}

/** The area plan in front (its view's id), or null with a word to the user. */
async function areaPlan(): Promise<string | null> {
  const viewId = await frontView();
  const view = viewId ? useSession.getState().nodes.get(viewId) : undefined;
  if (!viewId || typeof view?.props.areaScheme !== 'string') {
    notify('Areas are drawn in an area plan: open one (Area schemes…).');
    return null;
  }
  return viewId;
}

/** An area found from the walls round a click, along the face chosen; it stays on them when they move. */
export const area: ToolDef = {
  id: 'architecture.area', label: 'Area', icon: Grid2x2Check, shortcut: 'AA',
  tooltip: 'An area of the area plan\'s scheme: click inside the building, its outline found from the outer walls',
  gesture: { kind: 'point' },
  options: AreaFaceBar,
  complete: async ({ points: [p] }, ctx: ToolContext) => {
    const viewId = await areaPlan();
    if (viewId) await ctx.execute('architecture.addArea', { viewId, storeyId: ctx.storeyId, x: p.x, y: p.y, face: useAreaFace.getState().face });
  },
};

/** An area drawn: its corners, then the first one again (or Enter); it keeps the outline drawn. */
export const areaOutline: ToolDef = {
  id: 'architecture.areaOutline', label: 'Area by outline', icon: SquareDashed,
  gesture: { kind: 'polygon' },
  complete: async ({ points }, ctx: ToolContext) => {
    if (points.length < 3) return;
    const viewId = await areaPlan();
    if (viewId) await ctx.execute('architecture.addArea', { viewId, storeyId: ctx.storeyId, points: points.map((q) => [q.x, q.y]) });
  },
};

/** The area selected, else null with a word to the user. */
function selectedArea(): string | null {
  const { nodes } = useSession.getState();
  const id = useUi.getState().selected.find((x) => nodes.get(x)?.type === 'LapinArea');
  if (!id) notify('Select the area first, then draw the region over or against its outline.');
  return id ?? null;
}

/** A region drawn over or against the selected area's outline, added to it (a cantilever that counts) or taken out of it (a void, a shaft). */
function adjustTool(op: 'add' | 'subtract'): ToolDef {
  return {
    id: op === 'add' ? 'architecture.areaAdd' : 'architecture.areaSubtract',
    label: op === 'add' ? 'Add to area' : 'Subtract from area',
    icon: op === 'add' ? SquarePlus : SquareMinus,
    tooltip: op === 'add'
      ? 'A region added to the selected area over its automatic outline (a cantilever that counts): it stays when the walls move; Reset to automatic drops it'
      : 'A region taken out of the selected area (a void, a shaft): it stays when the walls move; Reset to automatic drops it',
    gesture: { kind: 'polygon' },
    complete: async ({ points }, ctx: ToolContext) => {
      if (points.length < 3) return;
      const id = selectedArea();
      if (id) await ctx.execute('architecture.adjustArea', { id, op, points: points.map((q) => [q.x, q.y]) });
    },
  };
}
export const areaAdd = adjustTool('add');
export const areaSubtract = adjustTool('subtract');

/** The area schemes: their types, colours and checks, their area plans and schedules. */
export const areaSchemes: ToolDef = { id: 'architecture.areaSchemes', label: 'Area schemes', icon: LayoutDashboard, run: () => useUi.setState({ dialog: 'areaSchemes' }) };

/** The building summary (forum topic 200, decision 5011): the building's figures, their settings and the values typed over them; also in the Project menu. */
export const buildingSummary: ToolDef = { id: 'architecture.buildingSummary', label: 'Building summary', icon: ClipboardList, run: () => useUi.setState({ dialog: 'buildingSummary' }) };

/** An area legend: click where it goes on the area plan; its types, their totals and the scheme's checks. */
export const areaLegend: ToolDef = {
  id: 'architecture.areaLegend', label: 'Area legend', icon: ListChecks,
  gesture: { kind: 'point' },
  complete: async ({ points: [p] }) => {
    const viewId = await areaPlan();
    if (viewId) await execute('architecture.addAreaLegend', { viewId, x: p.x, y: p.y });
  },
};
