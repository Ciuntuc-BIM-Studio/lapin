/**
 * STRETCH (GitHub #130, decision 1370): AutoCAD's STRETCH and Archicad's marquee stretch, in plans and drawing views (a symbol's
 * or a title block's board too). A crossing window (two corners, or CPolygon's corners) takes what it touches; then a base point
 * and a second point, or a typed distance along the cursor. What lies wholly inside moves; of what the window cuts, the ends and
 * corners inside it move by the vector (a wall's end, a floor's or a roof's corners, a polyline's points), the rest stay. One undo
 * step (edit.batch). The plan of it is viewport/stretch.ts.
 */

import { select, useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import type { Grip, Vec2 } from '../../platform/module';
import { gripsOf } from '../../platform/modules';
import { cadLog, moved, registerCommand, shapesOf, useCad, type Step } from '../../viewport/cad/session';
import type { Shape } from '../../viewport/cad/shapes';
import { lassoTest } from '../../viewport/selectBox';
import { insidePolygon, stretchPlan, stretchSteps, type StretchElement } from '../../viewport/stretch';

const corners = (a: Vec2, b: Vec2): Vec2[] => [a, { x: b.x, y: a.y }, b, { x: a.x, y: b.y }];

/** What the window takes, each with its grips in this view and whether it lies wholly inside. */
function taken(region: Vec2[]): StretchElement[] {
  const host = useCad.getState().host;
  if (!host?.inRegion) return [];
  const crossing = host.inRegion(lassoTest(region, false));
  const wholly = new Set(host.inRegion(lassoTest(region, true)));
  const nodes = useSession.getState().nodes;
  const out: StretchElement[] = [];
  for (const id of crossing) {
    // A grid's axis (grid#tag) and what cannot be edited (a reference, a pinned element) stay.
    const n = id.includes('#') ? undefined : nodes.get(id);
    if (!n || n.editable === false || n.props.pinned === true) continue;
    const grips = gripsOf(n, { view: host.viewId }).filter((g: Grip) => !g.view || g.view === host.viewId);
    out.push({ id, grips, whollyInside: wholly.has(id) });
  }
  return out;
}

function stretch(): Step {
  const first = (): Step => ({
    prompt: 'Select objects to stretch by crossing window: first corner [CPolygon]', want: 'point',
    point: (a) => ({
      prompt: 'Opposite corner', want: 'point', base: a,
      preview: (c) => [{ type: 'polyline', pts: corners(a, c), closed: true }],
      point: (b) => chosen(corners(a, b)),
    }),
    keywords: { CP: () => polygon([]) },
  });
  const polygon = (pts: Vec2[]): Step => ({
    prompt: 'Crossing polygon: next corner [Undo], Enter to close', want: 'point', base: pts[pts.length - 1] ?? null,
    preview: (c) => [{ type: 'polyline', pts: [...pts, c], closed: pts.length >= 2 }],
    point: (p) => polygon([...pts, p]),
    keywords: { U: () => (pts.length > 1 ? polygon(pts.slice(0, -1)) : first()) },
    enter: () => (pts.length >= 3 ? chosen(pts) : (cadLog('A polygon needs three corners.'), first())),
  });
  const chosen = (region: Vec2[]): Step | null => {
    const elements = taken(region);
    if (!elements.length) { cadLog('Nothing crosses the window.'); return first(); }
    const within = (p: Vec2) => insidePolygon(region, p);
    const look = stretchPlan(elements, within, { x: 0, y: 0 });
    if (!look.move.length && !look.points.length) { cadLog('Nothing in the window has a point to stretch.'); return first(); }
    select(null);
    for (const e of elements) select(e.id, true);
    const ghost = shapesOf(look.move);
    const base = (): Step => ({
      prompt: 'Base point', want: 'point',
      point: (from) => ({
        prompt: 'Second point', want: 'point', base: from, trace: ghost,
        preview: (c): Shape[] => {
          const d = { x: c.x - from.x, y: c.y - from.y };
          return [...ghost.map((s) => moved(s, d)), ...look.points.map((p): Shape => ({ type: 'line', a: p, b: { x: p.x + d.x, y: p.y + d.y } }))];
        },
        point: async (to) => {
          const by = { x: to.x - from.x, y: to.y - from.y };
          const plan = stretchPlan(elements, within, by);
          const steps = stretchSteps(plan, by);
          if (steps.length === 1) await execute(steps[0].command, steps[0].args);
          else if (steps.length > 1) await execute('edit.batch', { steps, label: 'Stretch' });
          if (useSession.getState().error) return null;
          const stretched = elements.length - plan.move.length - plan.skipped.length;
          cadLog(`Stretched: ${plan.move.length} moved, ${Math.max(0, stretched)} reshaped${plan.skipped.length ? `, ${plan.skipped.length} left as they were (no way to stretch them)` : ''}.`);
          useUi.setState({ selected: [...plan.move, ...elements.filter((e) => !plan.skipped.includes(e.id) && !plan.move.includes(e.id)).map((e) => e.id)] });
          return null;
        },
      }),
    });
    return base();
  };
  return first();
}

registerCommand({ names: ['STRETCH', 'STR'], label: 'Stretch', start: stretch });
