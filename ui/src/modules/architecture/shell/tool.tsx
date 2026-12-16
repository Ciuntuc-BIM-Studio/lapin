/**
 * Architecture → Room → Shell (Anvelopă, docs/plan-shell-volume.md §2.6a, decision 3676; stage 2): the shell's edit mode, as
 * Blender's. In model mode the plan shows the built walls, floors and rooms, and the shell only as a thin outline with its name.
 * The tool (or Tab on an element the shell built) enters edit mode: an edit scope (the model faded, nothing else picked) with a
 * contextual ribbon tab, *Shell*, the abstract model drawn over the plan (the storey's footprint, its sides, the storey below as a
 * ghost, the axes, terraces and cantilevers) and the transformation stack in place of Properties. Edits change a draft only
 * (`architecture.shellOp`, a query): nothing in the model changes while editing. Leaving edit mode (Done, Esc, Tab or Apply)
 * applies the draft in one undo step (`architecture.applyShell`: the same GlobalIds, nothing rebuilt when unchanged); Cancel
 * leaves without applying.
 */

import { useEffect, useRef, useState } from 'react';
import { Box, Check, Hammer, Link2, ListChecks, Palette, PenLine, Plus, RotateCcw, Slice, WandSparkles, LayoutGrid, X } from 'lucide-react';
import { create } from 'zustand';
import { engine, execute, query, useSession } from '../../../engine/session';
import type { PlanOverlayProps, RibbonTabDef, ToolDef } from '../../../platform/module';
import { enterScope, exitScope, tabHandlers, useScope } from '../../../platform/scope';
import { useUi } from '../../../app/store';
import { t } from '../../../i18n';
import { changed, inheritance, pushTo, SHELL_CLASS, shellOf, STACK, type ShellRead, type ShellSegment, type ShellSpec } from './read';

const SCOPE = 'Shell';
export const SHELL_TAB_ID = 'shell-edit';

interface ShellState {
  shellId: string | null;
  /** The draft edit mode works on, and the spec as it was when edit mode opened (JSON), to know whether to apply. */
  spec: ShellSpec | null;
  kept: string;
  read: ShellRead | null;
  storey: number;
  selected: string | null;
  message: string | null;
  /** Whether Shift holds a push for every storey above too (the panel's switch; Shift while dragging does the same). */
  above: boolean;
}

export const useShell = create<ShellState>(() => ({ shellId: null, spec: null, kept: '', read: null, storey: 0, selected: null, message: null, above: false }));

export const shellEditOn = () => useScope.getState().scope?.kind === SCOPE;

export function projectShells(nodes = useSession.getState().nodes) {
  return [...nodes.values()].filter((n) => n.type === SHELL_CLASS).sort((a, b) => a.name.localeCompare(b.name));
}

const errorOf = (e: unknown) => (e instanceof Error ? e.message : String(e));

async function readDraft(): Promise<void> {
  const { shellId, spec } = useShell.getState();
  if (!shellId) return;
  const read = await query<ShellRead>('architecture.readShell', spec ? { id: shellId, spec } : { id: shellId });
  if (!read) return;
  const st = useShell.getState();
  useShell.setState({ read, storey: Math.min(st.storey, Math.max(0, read.storeys.length - 1)) });
}

/** An edit made to the draft (a query: nothing in the model changes until edit mode is left). */
export async function shellOp(op: Record<string, unknown>): Promise<boolean> {
  const { shellId, spec } = useShell.getState();
  if (!shellId || !spec) return false;
  try {
    const r = await engine.call<{ spec: ShellSpec; read: ShellRead }>('doc.query', { name: 'architecture.shellOp', args: { id: shellId, spec, op } });
    useShell.setState({ spec: r.spec, read: r.read, message: null });
    return true;
  } catch (e) {
    useShell.setState({ message: errorOf(e) });
    return false;
  }
}

/** Edit mode on a shell: the project's first (made from the grid's extent, else 12 × 9 m, when there is none). */
export async function editShell(id?: string | null): Promise<boolean> {
  let shellId = id ?? useShell.getState().shellId;
  if (!shellId || !useSession.getState().nodes.has(shellId)) shellId = projectShells()[0]?.id ?? null;
  if (!shellId) {
    const made = await execute('architecture.createShell', {}) as { id?: string } | null;
    shellId = made?.id ?? null;
  }
  if (!shellId) return false;
  const read = await query<ShellRead>('architecture.readShell', { id: shellId });
  if (!read) return false;
  const viewStorey = useUi.getState().storeyId;
  const at = read.storeys.findIndex((s) => s.storeyId === viewStorey);
  useShell.setState({ shellId, spec: read.spec, kept: JSON.stringify(read.spec), read, storey: at >= 0 ? at : 0, selected: null, message: null });
  enterScope({
    id: 'shell:' + shellId, kind: SCOPE, label: read.name,
    includes: () => false,
    properties: ShellPanel,
    tab: SHELL_TAB,
    onDone: () => applyShell(),
  });
  return true;
}

/** The draft applied (one undo step) and built from the footprints; nothing rebuilt when it is what was built. */
export async function applyShell(build = true): Promise<void> {
  const { shellId, spec } = useShell.getState();
  if (!shellId || !spec) return;
  const r = await execute('architecture.applyShell', { id: shellId, spec, build }) as { built?: boolean; counts?: Record<string, number>; warnings?: string[] } | null;
  if (!r) return;
  const made = Object.entries(r.counts ?? {}).filter(([, n]) => n > 0).map(([k, n]) => `${n} ${k}`).join(', ');
  useShell.setState({ kept: JSON.stringify(spec), message: r.built ? `${t('Built')}${made ? `: ${made}` : ''}.` : t('Nothing to build: the model is what the shell makes.') });
  await readDraft();
}

/** Edit mode left without applying the draft. */
export async function cancelShell(): Promise<void> {
  useShell.setState({ spec: null, message: null, selected: null });
  await exitScope(false);
}

/** Leave edit mode, applying (Done, Esc and Tab do the same). */
export const finishShell = () => void exitScope(true);

function setStorey(i: number) { useShell.setState({ storey: i, selected: null }); }

export const shellTool: ToolDef = {
  id: 'architecture.shell', label: 'Building shell', icon: Box, shortcut: 'AV',
  tooltip: 'The building\'s body by storeys, cut into rooms: edit mode on the abstract model, applied on leaving',
  run: () => void editShell(),
};

const later = (id: string, label: string, icon: ToolDef['icon']): ToolDef => ({
  id: `architecture.shell.${id}`, label, icon, tooltip: `Not built yet`, run: () => {}, enabled: () => false,
});

/** The contextual tab edit mode shows (decision 3676): the steps, then Build, Apply and Cancel. */
export const SHELL_TAB: RibbonTabDef = {
  id: SHELL_TAB_ID, label: 'Shell', i18nCtx: 'envelope', order: 10_000, contextual: true,
  groups: [
    {
      label: 'Steps',
      tools: [
        { id: 'architecture.shell.body', label: 'Body', icon: Box, tooltip: 'The body by storeys: push or pull a side, "As below", the source\'s parameters', run: () => useShell.setState({ message: null }) },
        later('knives', 'Knives', Slice), later('rooms', 'Rooms', LayoutGrid),
      ],
      small: [later('roles', 'Roles', PenLine), later('needs', 'Needs', ListChecks), later('adjust', 'Adjust', WandSparkles), later('style', 'Style', Palette)],
    },
    {
      label: 'Storey',
      tools: [{ id: 'architecture.shell.reset', label: 'Reset to below', icon: RotateCcw, tooltip: 'The storey takes the storey below\'s edits again',
        run: () => { const s = useShell.getState(); const st = s.read?.storeys[s.storey]; if (st) void shellOp({ op: 'reset', storeyId: st.storeyId }); },
        enabled: () => { const s = useShell.getState(); return !!s.read?.storeys[s.storey]?.own; } }],
    },
    {
      label: 'Edit mode',
      tools: [
        { id: 'architecture.shell.build', label: 'Build', icon: Hammer, tooltip: 'Apply now and build the walls, floors and a room per storey (the same IDs when built again)', run: () => void applyShell() },
        { id: 'architecture.shell.apply', label: 'Apply', icon: Check, tooltip: 'Leave edit mode, applying the changes in one undo step', run: finishShell },
        { id: 'architecture.shell.cancel', label: 'Cancel', icon: X, tooltip: 'Leave edit mode without applying', run: () => void cancelShell() },
      ],
    },
  ],
};

let registered = false;
/** Tab: on an element a shell built, its edit mode; in edit mode, leave it applying. */
export function registerShellKeys(): void {
  if (registered) return;
  registered = true;
  tabHandlers.add(() => {
    const target = document.activeElement as HTMLElement | null;
    if (target?.closest?.('input, select, textarea, [contenteditable=true]')) return false;
    if (shellEditOn()) { finishShell(); return true; }
    if (useScope.getState().scope) return false;
    const ui = useUi.getState();
    const id = shellOf(ui.selection ? useSession.getState().nodes.get(ui.selection) : undefined);
    if (!id || !useSession.getState().nodes.has(id)) return false;
    void editShell(id);
    return true;
  });
}

// ─── The panel ─────────────────────────────────────────────────────────

/** The transformation stack, the storeys and their inheritance, the selected side, the source's parameters. */
export function ShellPanel() {
  const st = useShell();
  const nodes = useSession((s) => s.nodes);
  const [by, setBy] = useState('');
  const read = st.read;
  if (!read) return <div className="pad muted small">…</div>;
  const storey = read.storeys[st.storey];
  const seg = storey?.segments.find((s) => s.id === st.selected) ?? null;
  const inh = inheritance(read, st.storey);
  const dirty = changed(st.spec, st.kept);
  const node = st.shellId ? nodes.get(st.shellId) : undefined;
  const push = (above: boolean) => {
    const v = Number(by.replace(',', '.'));
    if (!storey || !seg || !Number.isFinite(v) || v === 0) return;
    void shellOp({ op: 'push', storeyId: storey.storeyId, segment: seg.id, by: v, above }).then((ok) => ok && setBy(''));
  };
  return (
    <div className="pad shell-panel" data-testid="shell-panel">
      <b data-no-i18n>{node?.name ?? read.name}</b>{dirty && <span className="muted small"> · {t('changed, applied on leaving')}</span>}
      <div className="shell-stack" data-testid="shell-stack">
        {STACK.map((s) => (
          <div key={s.id} className={`shell-step${s.live ? ' live' : ''}${s.id === 'body' ? ' on' : ''}`} data-step={s.id} title={s.live ? undefined : t('Not built yet')}>
            <span>{t(s.label)}</span>
            <span className="muted small">{s.id === 'build' ? (read.upToDate ? t('built') : read.builtCount ? t('out of date') : t('one room per storey')) : s.live ? '' : `${t('Stage')} ${s.stage}`}</span>
          </div>
        ))}
      </div>
      <div className="row wrap shell-storeys" data-testid="shell-storeys">
        {read.storeys.map((s, i) => (
          <button key={s.storeyId} type="button" className={`btn small${i === st.storey ? ' primary' : ''}`} onClick={() => setStorey(i)} data-storey={s.name}
            title={s.own ? t('Edits of its own') : t('As below')}>
            {!s.own && i > 0 && <Link2 size={11} />}<span data-no-i18n>{s.name}</span>
          </button>
        ))}
      </div>
      {storey && <>
        <p className="small" data-testid="shell-inheritance">
          {inh.kind === 'own' ? t('Edits of its own') : inh.kind === 'below' && inh.from ? `${t('As below')} (${inh.from})` : inh.kind === 'below' ? t('As below') : t('The body as cut')}
          {' · '}<span data-no-i18n>{storey.area.toFixed(2)} m²</span>
          {storey.own && <> <button type="button" className="btn small" data-testid="shell-reset" onClick={() => void shellOp({ op: 'reset', storeyId: storey.storeyId })}><RotateCcw size={11} />{t('Reset to below')}</button></>}
        </p>
        {storey.terraces.length > 0 && <p className="small shell-terrace">{t('Terrace on the roof below')}: <span data-no-i18n>{storey.terraces.reduce((a, r) => a + r.area, 0).toFixed(2)} m²</span></p>}
        {storey.cantilevers.length > 0 && <p className="small shell-cantilever">{t('Cantilever (for the structure)')}: <span data-no-i18n>{storey.cantilevers.reduce((a, r) => a + r.area, 0).toFixed(2)} m²</span></p>}
        {[...read.problems, ...storey.problems].map((p, i) => <p key={i} className="small warn">{p}</p>)}
        {seg ? (
          <div className="shell-side" data-testid="shell-side">
            <div className="small"><b>{t('Side')}</b> <span data-no-i18n>{seg.id} · {seg.facing ?? '—'} · {seg.length.toFixed(2)} m{seg.axis ? ` · ${seg.axis}` : ''}</span></div>
            <div className="row">
              <input className="input small" value={by} onChange={(e) => setBy(e.target.value)} placeholder={t('Move by (m), + out')} data-testid="shell-by"
                onKeyDown={(e) => { if (e.key === 'Enter') push(e.shiftKey); }} />
              <button type="button" className="btn small" onClick={() => push(false)} data-testid="shell-push">{t('This storey')}</button>
              <button type="button" className="btn small" onClick={() => push(true)} data-testid="shell-push-above">{t('And above')}</button>
            </div>
          </div>
        ) : <p className="muted small">{t('Click a side of the footprint to move it, or drag it (Shift: this storey and above).')}</p>}
      </>}
      {read.params.length > 0 && (
        <div className="shell-params" data-testid="shell-params">
          <div className="small"><b>{t('Parameters')}</b></div>
          {read.params.map((p) => (
            <label key={p.key} className="row small">
              <span className="grow">{t(p.label)}</span>
              {p.derived || p.project
                ? <span className="muted" title={p.project ? t('Given by the project: the top of the highest storey') : undefined} data-no-i18n>{p.value?.toFixed(2)}</span>
                : <ParamInput value={p.value} onSet={(v) => void shellOp({ op: 'values', values: { [p.key]: v } })} testId={`shell-param-${p.key}`} />}
            </label>
          ))}
        </div>
      )}
      <div className="row wrap">
        <button type="button" className="btn small primary" onClick={() => void applyShell()} data-testid="shell-build"><Hammer size={12} />{t('Build')}</button>
        <button type="button" className="btn small" onClick={finishShell} data-testid="shell-apply"><Check size={12} />{t('Apply')}</button>
        <button type="button" className="btn small" onClick={() => void cancelShell()} data-testid="shell-cancel"><X size={12} />{t('Cancel')}</button>
        {projectShells(nodes).length === 0 && <button type="button" className="btn small" onClick={() => void editShell()}><Plus size={12} />{t('New shell')}</button>}
      </div>
      {st.message && <p className="small" data-testid="shell-message">{st.message}</p>}
    </div>
  );
}

function ParamInput({ value, onSet, testId }: { value: number | null; onSet: (v: number) => void; testId: string }) {
  const [text, setText] = useState(value == null ? '' : String(value));
  useEffect(() => setText(value == null ? '' : String(value)), [value]);
  const commit = () => { const v = Number(text.replace(',', '.')); if (Number.isFinite(v) && v !== value) onSet(v); };
  return <input className="input small" style={{ width: 70 }} value={text} data-testid={testId} onChange={(e) => setText(e.target.value)} onBlur={commit} onKeyDown={(e) => { if (e.key === 'Enter') commit(); }} />;
}

// ─── Over the plan ─────────────────────────────────────────────────────

/** Model mode: each shell's thin outline on the plan's storey, with its name; read again as the model changes. */
const useOutlines = create<{ reads: Record<string, ShellRead>; of: unknown }>(() => ({ reads: {}, of: null }));
let outlineTimer: ReturnType<typeof setTimeout> | undefined;
function refreshOutlines(nodes: ReturnType<typeof useSession.getState>['nodes']) {
  if (useOutlines.getState().of === nodes) return;
  useOutlines.setState({ of: nodes });
  clearTimeout(outlineTimer);
  outlineTimer = setTimeout(async () => {
    const reads: Record<string, ShellRead> = {};
    for (const n of projectShells(nodes)) {
      const r = await query<ShellRead>('architecture.readShell', { id: n.id });
      if (r) reads[n.id] = r;
    }
    useOutlines.setState({ reads });
  }, 300);
}

const ringPts = (pts: [number, number][], toScreen: PlanOverlayProps['toScreen']) => pts.map(([x, y]) => { const q = toScreen({ x, y }); return `${q.x},${q.y}`; }).join(' ');

export function ShellPlan(props: PlanOverlayProps) {
  const on = useScope((s) => s.scope?.kind === SCOPE);
  const nodes = useSession((s) => s.nodes);
  const hasShells = projectShells(nodes).length > 0;
  useEffect(() => { if (hasShells && !on) refreshOutlines(nodes); }, [nodes, hasShells, on]);
  if (on) return <ShellEdit {...props} />;
  return hasShells ? <ShellOutlines {...props} /> : null;
}

function ShellOutlines({ toScreen, view }: PlanOverlayProps) {
  const reads = useOutlines((s) => s.reads);
  const items: React.ReactNode[] = [];
  for (const [id, r] of Object.entries(reads)) {
    const s = r.storeys.find((x) => x.storeyId === view.storeyId);
    if (!s) continue;
    s.rings.forEach((ring, i) => items.push(<polygon key={`${id}-${i}`} points={ringPts(ring.points, toScreen)} className="shell-outline" />));
    const first = s.rings[0]?.points[0];
    if (first) { const q = toScreen({ x: first[0], y: first[1] }); items.push(<text key={`${id}-n`} x={q.x + 4} y={q.y - 4} className="shell-outline-name" data-no-i18n>{r.name}</text>); }
  }
  return <g className="shell-outlines" data-testid="shell-outlines" pointerEvents="none">{items}</g>;
}

type Drag = { seg: ShellSegment; at: { x: number; y: number } | null; above: boolean } | null;

function ShellEdit({ toScreen, toWorld, scale, view }: PlanOverlayProps) {
  const st = useShell();
  const [drag, setDrag] = useState<Drag>(null);
  const svgRef = useRef<SVGSVGElement | null>(null);
  const read = st.read;
  // The plan's storey picks the storey edited when the plan moves to another storey (as the space layout's tool does); a storey
  // picked in the panel stays picked while the plan stays where it is.
  const seen = useRef<string | null>(null);
  useEffect(() => {
    if (!read || !view.storeyId || seen.current === view.storeyId) return;
    seen.current = view.storeyId;
    const i = read.storeys.findIndex((s) => s.storeyId === view.storeyId);
    if (i >= 0 && i !== useShell.getState().storey) setStorey(i);
  }, [view.storeyId, read]);
  if (!read) return null;
  const s = read.storeys[st.storey];
  if (!s) return null;
  const below = st.storey > 0 ? read.storeys[st.storey - 1] : null;
  const px = 1 / scale;
  const all = read.storeys.flatMap((x) => x.rings.flatMap((r) => r.points));
  const [x0, y0] = [Math.min(...all.map((p) => p[0])), Math.min(...all.map((p) => p[1])) - 1];
  const world = (e: { clientX: number; clientY: number }) => {
    const m = svgRef.current?.getScreenCTM();
    if (!m) return null;
    const q = new DOMPoint(e.clientX, e.clientY).matrixTransform(m.inverse());
    return toWorld(q.x, q.y);
  };
  const press = (e: React.PointerEvent<SVGLineElement>, seg: ShellSegment) => {
    if (e.button !== 0) return;
    e.stopPropagation();
    svgRef.current = e.currentTarget.ownerSVGElement;
    useShell.setState({ selected: seg.id, message: null });
    let current: Drag = { seg, at: null, above: e.shiftKey };
    setDrag(current);
    const p0 = world(e);
    const move = (ev: PointerEvent) => {
      const p = world(ev);
      if (!p || !p0 || Math.hypot(p.x - p0.x, p.y - p0.y) < 6 * px) return;
      current = { seg, at: p, above: ev.shiftKey };
      setDrag(current);
    };
    const up = () => {
      window.removeEventListener('pointermove', move, true);
      window.removeEventListener('pointerup', up, true);
      const d = current;
      setDrag(null);
      if (!d?.at) return;
      const r = pushTo(d.seg, d.at, read.axes, 0.1, 12 * px);
      if (Math.abs(r.by) >= 0.001) void shellOp({ op: 'push', storeyId: s.storeyId, segment: d.seg.id, by: r.by, above: d.above });
    };
    window.addEventListener('pointermove', move, true);
    window.addEventListener('pointerup', up, true);
  };
  const line = (a: [number, number], b: [number, number]) => { const [p, q] = [toScreen({ x: a[0], y: a[1] }), toScreen({ x: b[0], y: b[1] })]; return { x1: p.x, y1: p.y, x2: q.x, y2: q.y }; };
  let preview: React.ReactNode = null;
  if (drag?.at) {
    const r = pushTo(drag.seg, drag.at, read.axes, 0.1, 12 * px);
    const [nx, ny] = [drag.seg.b[1] - drag.seg.a[1], drag.seg.a[0] - drag.seg.b[0]];
    const l = Math.hypot(nx, ny) || 1;
    const off: [number, number] = [nx / l * r.by, ny / l * r.by];
    const a: [number, number] = [drag.seg.a[0] + off[0], drag.seg.a[1] + off[1]];
    const b: [number, number] = [drag.seg.b[0] + off[0], drag.seg.b[1] + off[1]];
    const mid = toScreen({ x: (a[0] + b[0]) / 2, y: (a[1] + b[1]) / 2 });
    preview = <g data-testid="shell-push-preview">
      <line {...line(a, b)} className="shell-preview" />
      <text x={mid.x + 6} y={mid.y - 6} className="shell-preview-text" data-no-i18n>{`${r.by > 0 ? '+' : ''}${r.by.toFixed(2)} m${r.axis ? ` → ${r.axis}` : ''}${drag.above ? ' ⇡' : ''}`}</text>
    </g>;
  }
  return (
    <g className="shell-edit" data-testid="shell-edit" data-storey={s.name}>
      {/* The axes are the project's grid, which the plan draws already: snapped to, not drawn again. */}
      {below?.rings.map((r, i) => <polygon key={`g${i}`} points={ringPts(r.points, toScreen)} className="shell-ghost" data-testid="shell-ghost" />)}
      <path d={s.rings.map((r) => 'M' + ringPts(r.points, toScreen).replace(/ /g, ' L') + ' Z').join(' ')} className="shell-body" fillRule="evenodd" data-testid="shell-footprint" />
      {s.terraces.map((r, i) => <polygon key={`t${i}`} points={ringPts(r.points, toScreen)} className="shell-terrace-area" />)}
      {s.cantilevers.map((r, i) => <polygon key={`c${i}`} points={ringPts(r.points, toScreen)} className="shell-cantilever-area" />)}
      {s.segments.map((seg) => (
        <g key={seg.id}>
          <line {...line(seg.a, seg.b)} className={`shell-side-line${seg.id === st.selected ? ' on' : ''}`} />
          <line {...line(seg.a, seg.b)} className="shell-side-hit" data-overlay-hit data-segment={seg.id} data-facing={seg.facing ?? ''} pointerEvents="all"
            onPointerDown={(e) => press(e, seg)} />
        </g>
      ))}
      {preview}
      {!s.orthogonal && (() => { const q = toScreen({ x: x0, y: y0 }); return <text x={q.x} y={q.y + 14} className="shell-warn">{t('Not orthogonal: read, not built in this stage')}</text>; })()}
    </g>
  );
}
