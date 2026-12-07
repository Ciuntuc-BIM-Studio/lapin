/**
 * The Free bar tool (decision 928, GitHub #169): a bar in the model through points clicked in 3D (on what the view snaps to: a
 * host's corners and edges, at their heights) or in a plan (at the height asked over the storey's level), laid as a set of bars
 * when asked; and Bar from a line: a drafted line, polyline or arc picked on any view (a section's lies in its plane) made a bar.
 * The bar shows in 3D under the Rebar category, which placing one switches on.
 */

import { Box, Spline, Waypoints } from 'lucide-react';
import type { ToolDef } from '../../platform/module';
import { notify, useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { LengthField, NumberField } from '../../shell/cells';
import { toggleRebar3d } from '../../viewport/rebar3d';
import { PartitionOptions, partitionArg } from './partitions';
import { useRebarCatalog } from './RebarSection';
import { diameterChoices, useRebarRules } from './rebarRules';
import { addBarArgs, clickedPoints, useFreeBarPrefs } from './freeBar';

export function FreeBarOptions() {
  const prefs = useFreeBarPrefs();
  const catalog = useRebarCatalog();
  const rules = useRebarRules();
  const view = useUi((s) => s.view);
  return (
    <>
      <span className="cad-layer on">
        <span className="small muted">Diameter</span>
        <select value={prefs.diameter} data-field="free-bar-tool-diameter" onChange={(e) => useFreeBarPrefs.setState({ diameter: Number(e.target.value) })}>
          {diameterChoices(rules, catalog?.diameters ?? [], prefs.diameter).map((x) => <option key={x} value={x}>Ø{Math.round(x * 1000 * 10) / 10}</option>)}
        </select>
      </span>
      <span className="cad-layer on">
        <span className="small muted">Bars</span>
        <NumberField style={{ width: 44 }} value={prefs.count} min={1} max={1000} integer testId="free-bar-tool-count" onCommit={(n) => { if (n != null) useFreeBarPrefs.setState({ count: n }); }} />
        {prefs.count > 1 && <><span className="small muted">at</span>
          <LengthField style={{ width: 60 }} metres={prefs.spacing} min={0.01} max={10} testId="free-bar-tool-spacing" onCommit={(m) => { if (m != null) useFreeBarPrefs.setState({ spacing: m }); }} /></>}
      </span>
      {view !== '3d' && (
        <span className="cad-layer on" title="A plan's clicks stand this high over the storey's level">
          <span className="small muted">Height</span>
          <LengthField style={{ width: 60 }} metres={prefs.height} min={-50} max={50} onCommit={(m) => { if (m != null) useFreeBarPrefs.setState({ height: m }); }} />
        </span>
      )}
      <label className="cad-layer on small" title="Hosted in the element its first point lies in, and following it when it changes">
        <input type="checkbox" checked={prefs.inHost} data-field="free-bar-tool-host" onChange={(e) => useFreeBarPrefs.setState({ inHost: e.target.checked })} /> In its host
      </label>
      <PartitionOptions />
    </>
  );
}

/** The 3D view's Rebar category switched on if it hides the bars (decision 403), so the bar just placed is seen. */
async function showBars3d() {
  const id = useUi.getState().view3dId ?? '3d';
  const v = await query<{ graphics?: { categories?: Record<string, { hidden?: boolean }> } | null; hiddenByDefault?: string[] }>('view.visibility', { id });
  const own = v?.graphics?.categories?.rebar?.hidden;
  const hidden = typeof own === 'boolean' ? own : (v?.hiddenByDefault ?? []).includes('rebar');
  if (hidden) await toggleRebar3d();
}

async function placed(r: unknown) {
  const id = (r as { id?: string } | null)?.id;
  if (!id) return;
  useUi.setState({ selection: id, selected: [id] });
  if (useUi.getState().view === '3d') await showBars3d();
}

export const freeBar: ToolDef = {
  id: 'rebar.freeBar', label: 'Free bar', icon: Spline, shortcut: 'FB',
  gesture: { kind: 'polyline' },
  inSpace: true,
  legLabels: true,
  options: FreeBarOptions,
  complete: async ({ points, heights }, ctx) => {
    if (points.length < 2) return;
    if (useUi.getState().view === 'drawing') { notify('Draw a free bar in a plan or in 3D; in a section, draft a polyline and use Bar from a line.'); return; }
    const storey = useSession.getState().nodes.get(ctx.storeyId);
    const level = typeof storey?.props.elevation === 'number' ? storey.props.elevation : 0;
    const prefs = useFreeBarPrefs.getState();
    await placed(await ctx.execute('rebar.addBar', addBarArgs(clickedPoints(points, heights, level, prefs.height), prefs, { storeyId: ctx.storeyId, ...partitionArg() })));
  },
};

export const freeBarFromLine: ToolDef = {
  id: 'rebar.freeBarFromLine', label: 'Bar from a line', icon: Waypoints,
  gesture: { kind: 'pick', types: ['IfcAnnotation'] },
  options: FreeBarOptions,
  complete: async ({ entity }, ctx) => {
    if (!entity) return;
    const prefs = useFreeBarPrefs.getState();
    const args: Record<string, unknown> = { fromCurve: entity.id, diameter: prefs.diameter, ...(prefs.inHost ? { host: 'auto' } : {}), ...partitionArg() };
    if (prefs.count > 1) { args.count = prefs.count; args.spacing = prefs.spacing; }
    await placed(await ctx.execute('rebar.addBar', args));
  },
};

/** Bar to the model (decision 1425): the selected bars drawn on views made bars of the model, each replacing its drawing, one undo step each. */
export const barToModel: ToolDef = {
  id: 'rebar.toModel', label: 'Bar to the model', icon: Box,
  run: () => {
    const nodes = useSession.getState().nodes;
    const ids = useUi.getState().selected.filter((id) => nodes.get(id)?.type === 'LapinRebar');
    if (ids.length === 0) { notify('Select bars drawn on a view first.'); return; }
    void (async () => {
      const made: string[] = [];
      for (const id of ids) {
        const r = await execute('rebar.toModel', { id }) as { ids?: string[] } | null;
        made.push(...(r?.ids ?? []));
      }
      if (made.length) useUi.setState({ selection: made[0], selected: made });
    })();
  },
};
