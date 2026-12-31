/**
 * Architecture → Space layout (docs/plan-space-layout.md §1.9, stage 2, decision 3589): the layout editor in a plan view. A
 * layout drawn here is kept in the project as a `LapinSpaceLayout` resource holding its text (`architecture.saveLayout`), so each
 * gesture is one undo step and Undo / Redo bring the text back; the notebook's `[layout]` cells keep theirs in the notebook. The
 * tool is an edit scope: the plan's drawing faded underneath, nothing else picked, the controls in place of Properties, Done or
 * Esc to leave. Build makes the walls, floors and rooms (`architecture.buildLayout`, its elements keeping their GlobalIds when
 * built again); Adjust asks the engine for a straightened proposal (stage 3, `architecture.adjustLayout`) shown as a ghost first.
 */

import { useEffect } from 'react';
import { Hammer, LayoutDashboard, Maximize, Plus, Trash2, WandSparkles } from 'lucide-react';
import { confirmAction } from '../../../shell/prompts';
import { create } from 'zustand';
import { execute, query, useSession } from '../../../engine/session';
import type { NodeDto } from '../../../engine/protocol';
import type { PlanOverlayProps, ToolDef } from '../../../platform/module';
import { enterScope, exitScope, useScope } from '../../../platform/scope';
import { t } from '../../../i18n';
import { placeInGrid, placeInPlan, type LayoutRead } from './read';
import { ghostLines, type LayoutAdjust } from '../../scripting/layout';
import { STARTER, type EditResult } from './edit';
import { EDITOR_DEFAULTS, extentOf, LayoutCanvas, type EditorState } from './LayoutCanvas';
import { zoomHost } from '../../../viewport/zoom';
import { LayoutPanel } from './LayoutPanel';
import { AdjustReport } from './AdjustReport';

/** The resource class a project's layouts are kept in (the engine's `SpaceLayouts.Class`). */
export const LAYOUT_CLASS = 'LapinSpaceLayout';
const SCOPE = 'Space layout';
/** Adjust (stage 3, decision 3588): the engine query that proposes the lines moved toward the targets, topology kept. */
export const ADJUST_QUERY = 'architecture.adjustLayout';

interface ToolState extends EditorState {
  layoutId: string | null;
  read: LayoutRead | null;
  /** The text `read` was read from. */
  readOf: string;
  message: string | null;
  proposal: { text: string; read: LayoutRead; adjust: LayoutAdjust } | null;
  /** Adjust's last report on the requirements (what it fixes, what it cannot meet and why), shown under the panel until the next gesture. */
  report: LayoutAdjust | null;
  /** The roof Build puts on the top storey's outline (`rules.roof`): none, or a shape the roof engine makes. */
  roof: RoofChoice;
}

/** The roofs Build offers beside it (stage 6): none, or `rules.roof`'s shapes. */
export const ROOF_CHOICES = [['none', 'No roof'], ['hipped', 'Hip'], ['gable', 'Gable'], ['shed', 'Shed'], ['flat', 'Flat']] as const;
export type RoofChoice = typeof ROOF_CHOICES[number][0];

export const useSpaceLayout = create<ToolState>(() => ({ ...EDITOR_DEFAULTS, layoutId: null, read: null, readOf: '', message: null, proposal: null, report: null, roof: 'none' }));

export const spaceLayoutOn = () => useScope.getState().scope?.kind === SCOPE;

/** The project's layouts, by name. */
export function projectLayouts(nodes: ReadonlyMap<string, NodeDto> = useSession.getState().nodes): NodeDto[] {
  return [...nodes.values()].filter((n) => n.type === LAYOUT_CLASS).sort((a, b) => a.name.localeCompare(b.name));
}

const textOf = (id: string | null) => (id ? String(useSession.getState().nodes.get(id)?.props.text ?? '') : '');

let reading = 0;
/** The layout read again when its text changed (a gesture, Undo, another session's edit). */
async function refresh(): Promise<void> {
  const { layoutId, readOf } = useSpaceLayout.getState();
  const text = textOf(layoutId);
  if (!layoutId) { useSpaceLayout.setState({ read: null, readOf: '' }); return; }
  if (text === readOf && useSpaceLayout.getState().read) return;
  const ticket = ++reading;
  const read = await query<LayoutRead>('architecture.readLayout', { text });
  if (ticket !== reading || !read) return;
  const st = useSpaceLayout.getState();
  const first = !st.read;
  useSpaceLayout.setState({ read, readOf: text, storey: Math.min(st.storey, Math.max(0, read.storeys.length - 1)) });
  if (first && read.ok) fitLayout();
}

/** The plan framed on the layout (every storey and its axes), with a margin for the axes' names and a block dropped beside it. */
export function fitLayout(): void {
  const read = useSpaceLayout.getState().read;
  if (!read?.ok) return;
  const [gx0, gy0, gx1, gy1] = extentOf(read);
  // The grid's corners in the plan: a layout turned in the project (frame:) is framed where it lies.
  const corners = [[gx0, gy0], [gx1, gy0], [gx1, gy1], [gx0, gy1]].map(([x, y]) => placeInPlan(read.frame, { x, y }));
  const [x0, y0, x1, y1] = [Math.min(...corners.map((p) => p.x)), Math.min(...corners.map((p) => p.y)), Math.max(...corners.map((p) => p.x)), Math.max(...corners.map((p) => p.y))];
  const m = Math.max(2, 0.15 * Math.max(x1 - x0, y1 - y0));
  zoomHost()?.zoomWindow({ x: x0 - m, y: y0 - m }, { x: x1 + m, y: y1 + m });
}

let unsubscribe: (() => void) | null = null;

/** The tool switched on: the project's first layout (or none yet), its storey the plan's. */
export function openSpaceLayout(): void {
  if (!spaceLayoutOn()) {
    enterScope({
      id: 'space-layout', kind: SCOPE, label: t('Rooms on the axes'),
      includes: () => false,
      properties: SpaceLayoutPanel,
      onDone: () => {
        unsubscribe?.(); unsubscribe = null;
        useSpaceLayout.setState({ proposal: null, report: null, message: null });
      },
    });
  }
  const first = projectLayouts()[0]?.id ?? null;
  const keep = useSpaceLayout.getState().layoutId;
  useSpaceLayout.setState({ layoutId: keep && useSession.getState().nodes.has(keep) ? keep : first, readOf: '', read: null, message: null });
  unsubscribe?.();
  unsubscribe = useSession.subscribe((s, prev) => { if (s.nodes !== prev.nodes) void refresh(); });
  void refresh();
}

export const leaveSpaceLayout = () => void exitScope();

/** A new layout in the project, from the starter (three bays by two, a small house's programme). */
export async function newLayout(): Promise<void> {
  const r = await execute('architecture.saveLayout', { text: STARTER }) as { id?: string } | null;
  if (r?.id) { useSpaceLayout.setState({ layoutId: r.id, readOf: '', read: null, storey: 0, message: null }); await refresh(); }
}

/**
 * Delete layout (architecture.deleteLayout, one undo step): the layout taken out of the project, what it built kept as plain
 * walls, floors and rooms; asked first. The panel goes on with the next layout, if there is one.
 */
export async function deleteLayout(): Promise<void> {
  const { layoutId } = useSpaceLayout.getState();
  const node = layoutId ? useSession.getState().nodes.get(layoutId) : null;
  if (!layoutId || !node) return;
  if (!(await confirmAction('Delete the layout „{name}”? What it built stays as it is: walls, floors and rooms of their own. Undo brings the layout back.', { name: node.name }))) return;
  await execute('architecture.deleteLayout', { id: layoutId });
  if (useSession.getState().error) return;
  const next = projectLayouts().find((l) => l.id !== layoutId)?.id ?? null;
  useSpaceLayout.setState({ layoutId: next, readOf: '', read: null, storey: 0, message: null, proposal: null, report: null });
  await refresh();
}

/** A gesture's result: its text saved (one undo step), or what it said. */
export async function applyEdit(r: EditResult): Promise<void> {
  const { layoutId } = useSpaceLayout.getState();
  if (r.error !== undefined) { useSpaceLayout.setState({ message: r.error }); return; }
  if (!layoutId || r.text === textOf(layoutId)) return;
  useSpaceLayout.setState({ message: r.note ?? null, proposal: null, report: null });
  await execute('architecture.saveLayout', { id: layoutId, text: r.text });
  await refresh();
}

/** Build: the layout made into walls, floors and rooms, the roof chosen beside it on top (again: replaced, keeping their GlobalIds). */
export async function buildLayout(): Promise<void> {
  const { layoutId, roof } = useSpaceLayout.getState();
  const node = layoutId ? useSession.getState().nodes.get(layoutId) : null;
  if (!node) return;
  const r = await execute('architecture.buildLayout', { text: textOf(layoutId), name: node.name, ...(roof !== 'none' ? { rules: { roof } } : {}) }) as { counts?: Record<string, number>; warnings?: string[] } | null;
  if (!r) return;
  const made = Object.entries(r.counts ?? {}).filter(([, n]) => n > 0).map(([k, n]) => `${n} ${k}`).join(', ');
  const warnings = (r.warnings ?? []).filter((w) => !/is in the programme but on no storey/.test(w));
  useSpaceLayout.setState({ message: `${t('Built')}${made ? `: ${made}` : ''}.${warnings.length ? ` ${warnings.slice(0, 3).join(' ')}` : ''}` });
}

/** Adjust (stage 3): the engine's proposal (lines moved toward the targets, topology kept), dashed until accepted or discarded. */
export async function adjustLayout(): Promise<void> {
  const { layoutId, read } = useSpaceLayout.getState();
  if (!layoutId || !read?.ok) return;
  const adjust = await query<LayoutAdjust>(ADJUST_QUERY, { text: textOf(layoutId) });
  if (!adjust?.ok || adjust.text == null) { useSpaceLayout.setState({ message: adjust?.errors?.[0]?.message ?? 'Adjust could not make a proposal.' }); return; }
  if (!adjust.moved.length) { useSpaceLayout.setState({ proposal: null, report: adjust.unmet.length ? adjust : null, message: 'Nothing to move: the drawing is as close to its targets as Adjust can bring it.' }); return; }
  const proposed = await query<LayoutRead>('architecture.readLayout', { text: adjust.text });
  if (proposed?.ok) useSpaceLayout.setState({ proposal: { text: adjust.text, read: proposed, adjust }, report: adjust, message: 'The proposal is shown dashed: accept it or discard it.' });
}

export const spaceLayoutTool: ToolDef = {
  id: 'architecture.spaceLayout', label: 'Space layout', icon: LayoutDashboard, shortcut: 'SY',
  tooltip: 'Rooms drawn on the axes with cuts, blocks and a brush, then built into walls, floors and rooms',
  run: () => openSpaceLayout(),
};

const setEditor = (s: Partial<EditorState>) => useSpaceLayout.setState(s);

/** The controls, in place of Properties while the tool is on. */
export function SpaceLayoutPanel() {
  const st = useSpaceLayout();
  const nodes = useSession((s) => s.nodes);
  const layouts = projectLayouts(nodes);
  const node = st.layoutId ? nodes.get(st.layoutId) : undefined;
  const text = node ? String(node.props.text ?? '') : '';
  return (
    <div className="pad sl-tool" data-testid="space-layout-tool">
      <b>Space layout</b>
      <div className="row wrap">
        {layouts.length > 0 && (
          <select value={st.layoutId ?? ''} data-testid="sl-layouts" aria-label="Layout" onChange={(e) => { useSpaceLayout.setState({ layoutId: e.target.value, readOf: '', read: null, storey: 0 }); void refresh(); }} data-no-i18n>
            {layouts.map((l) => <option key={l.id} value={l.id}>{l.name}</option>)}
          </select>
        )}
        <button type="button" className="btn small" data-testid="sl-fit" title="Frame the plan on the layout" onClick={fitLayout} disabled={!st.read?.ok}><Maximize size={12} />Fit</button>
        <button type="button" className="btn small" data-testid="sl-new" title="A new layout: three bays by two and a small house's programme, to cut" onClick={() => void newLayout()}><Plus size={12} />New layout</button>
        {node && <button type="button" className="btn small" data-testid="sl-delete" title="Take the layout out of the project; what it built stays (Undo brings it back)" onClick={() => void deleteLayout()}><Trash2 size={12} />Delete layout</button>}
      </div>
      {!node
        ? <p className="muted small">The project has no space layout yet: start one with New layout, or write one in a notebook's layout cell.</p>
        : (
          <LayoutPanel
            read={st.read} text={text} state={st} setState={setEditor} onEdit={(r) => void applyEdit(r)} message={st.message}
            actions={<>
              <button type="button" className="btn small primary" data-testid="sl-build" title="Walls, floors and rooms from the layout; built again, they keep their IDs" onClick={() => void buildLayout()} disabled={!st.read?.ok}><Hammer size={12} />Build</button>
              <select value={st.roof} data-testid="sl-roof" aria-label={t('Roof')} title={t('The roof Build puts on the top storey\'s outline')}
                onChange={(e) => useSpaceLayout.setState({ roof: e.target.value as RoofChoice })}>
                {ROOF_CHOICES.map(([v, label]) => <option key={v} value={v}>{t(label)}</option>)}
              </select>
              <button type="button" className="btn small" data-testid="sl-adjust" title="Straighten the drawing onto the axes and the module, toward the target areas (shown first as a proposal)" onClick={() => void adjustLayout()} disabled={!st.read?.ok}><WandSparkles size={12} />Adjust</button>
              {st.proposal && <>
                <button type="button" className="btn small" data-testid="sl-accept" onClick={() => void applyEdit({ text: st.proposal!.text })}>Accept</button>
                <button type="button" className="btn small" data-testid="sl-discard" onClick={() => useSpaceLayout.setState({ proposal: null, report: null, message: null })}>Discard</button>
              </>}
            </>}
          />
        )}
      {node && st.report && <AdjustReport adjust={st.report} />}
    </div>
  );
}

/**
 * The layout over a plan: shown while the tool is on, on the layout storey of the plan's storey (by name, else by order from
 * the ground floor up, as Build places them) until another tab is chosen.
 */
export function SpaceLayoutPlan({ toScreen, toWorld, scale, view }: PlanOverlayProps) {
  const on = useScope((s) => s.scope?.kind === SCOPE);
  const st = useSpaceLayout();
  const nodes = useSession((s) => s.nodes);
  const storeyName = view.storeyId ? nodes.get(view.storeyId)?.name : undefined;
  useEffect(() => {
    if (!on || !st.read || !storeyName) return;
    const i = st.read.storeys.findIndex((x) => x.name.toLowerCase() === storeyName.toLowerCase());
    if (i >= 0 && i !== useSpaceLayout.getState().storey) useSpaceLayout.setState({ storey: i });
  }, [on, storeyName, st.readOf]);   // eslint-disable-line react-hooks/exhaustive-deps
  if (!on || !st.read?.ok || !st.layoutId) return null;
  const text = String(nodes.get(st.layoutId)?.props.text ?? '');
  // The layout drawn where its frame puts it in the plan; the pointer read back into its grid.
  const f = st.read.frame;
  const frame = f
    ? { toScreen: (p: { x: number; y: number }) => toScreen(placeInPlan(f, p)), toWorld: (x: number, y: number) => placeInGrid(f, toWorld(x, y)), scale }
    : { toScreen, toWorld, scale };
  return (
    <LayoutCanvas
      read={st.read} text={text} state={st} setState={setEditor} onEdit={(r) => void applyEdit(r)}
      frame={frame} ghost={st.proposal ? ghostLines(st.read, st.proposal.read, st.storey) : undefined}
      bounds={{ x: -20000, y: -20000, w: 40000, h: 40000 }}
    />
  );
}
