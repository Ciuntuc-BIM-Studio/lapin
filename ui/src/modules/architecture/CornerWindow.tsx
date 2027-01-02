/**
 * Corner windows (forum topic 677, docs/plan-corner-windows.md): one window round the L corner where two walls meet, a leg in each
 * wall, both walls cut to the corner. The tool: click near the corner (leg A goes in the wall the click is nearer); its Properties
 * give both legs (from the outer corner along the exterior faces) and the corner post. A leg selected: its corner's fields, and
 * one grip on each leg's far jamb.
 */
import { create } from 'zustand';
import { useEffect, useState } from 'react';
import type { Grip, ToolDef, Vec2 } from '../../platform/module';
import { WindowIcon } from '../../icons';
import { notify, useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { num, ofClass, relatingOf } from '../../engine/model';
import { LengthField } from '../../shell/cells';
import { arcOf, pointAt, project } from '../../viewport/arc';
import { newElement, typedBy } from './NewElement';
import { JoineryThumb } from './Thumbs';

/** What the next corner window is put with: both legs (m, from the outer corner) and the post (0: none). */
export const useCornerWindowTool = create<{ legA: number; legB: number; post: number }>(() => ({ legA: 1.2, legB: 0.9, post: 0 }));

/** The corner data a leg carries (engine: CornerWindows.Key). */
interface CornerData { leg?: 'A' | 'B'; other?: string; legA?: number; legB?: number; post?: number }

export const cornerOf = (node: NodeDto | undefined): CornerData | null =>
  node?.type === 'IfcWindow' && node.props.corner && typeof (node.props.corner as CornerData).other === 'string' ? node.props.corner as CornerData : null;

/** The corner window's primary leg (leg A) of a leg. */
export function primaryOf(node: NodeDto): NodeDto | undefined {
  const c = cornerOf(node);
  if (!c) return undefined;
  return c.leg === 'B' ? useSession.getState().nodes.get(c.other!) : node;
}

/** The window type the tool puts: the one chosen in the configurator, else the project's first. */
const typeId = (): string | null => {
  const s = useSession.getState();
  const wanted = useUi.getState().windowTypeId;
  return (wanted && s.nodes.get(wanted)?.type === 'IfcWindowType' ? wanted : ofClass(s, 'IfcWindowType')[0]?.id) ?? null;
};

/** The tool's ghost: the engine's answer for the last spot asked, the legs' outlines; asked again as the cursor moves. */
let ghost: { key: string; lines: Vec2[][] } = { key: '', lines: [] };
let asking = '';
function ghostAt(at: Vec2): Vec2[][] {
  const { legA, legB, post } = useCornerWindowTool.getState();
  const key = `${at.x.toFixed(1)},${at.y.toFixed(1)},${legA},${legB},${post}`;
  if (key !== ghost.key && key !== asking) {
    asking = key;
    const id = typeId();
    void query<{ legs?: number[][][]; problem?: string }>('architecture.cornerWindowPreview', { x: at.x, y: at.y, legA, legB, post, ...(id ? { typeId: id } : {}) }).then((r) => {
      if (asking !== key) return;
      ghost = { key, lines: (r?.legs ?? []).map((leg) => [...leg, leg[0]].map(([x, y]) => ({ x, y }))) };
    });
  }
  return ghost.key === key ? ghost.lines : [];
}

export function CornerWindowToolProperties() {
  const s = useCornerWindowTool();
  return (
    <div className="pad new-element" data-testid="corner-window-tool">
      <label className="field-line" title="In the wall clicked, from the outer corner along the exterior face to the far jamb"><span className="eyebrow">Leg A</span>
        <LengthField metres={s.legA} min={0.3} max={20} testId="corner-window-leg-a" onCommit={(m) => { if (m != null) useCornerWindowTool.setState({ legA: m }); }} />
      </label>
      <label className="field-line" title="In the other wall, from the outer corner along the exterior face to the far jamb"><span className="eyebrow">Leg B</span>
        <LengthField metres={s.legB} min={0.3} max={20} testId="corner-window-leg-b" onCommit={(m) => { if (m != null) useCornerWindowTool.setState({ legB: m }); }} />
      </label>
      <PostField post={s.post} onChange={(post) => useCornerWindowTool.setState({ post })} testId="corner-window-tool-post" />
      <p className="muted small">Click near the corner where two walls meet in an L: leg A goes in the wall nearer the click. Its window type is the one chosen in Doors &amp; windows.</p>
    </div>
  );
}

/** The corner post: none (the frames meet at the corner) or a post of its size, square in plan. */
function PostField({ post, onChange, testId }: { post: number; onChange: (post: number) => void; testId: string }) {
  const on = post > 0;
  return <>
    <label className="field-line" title="None: the two legs' frames meet at the corner. A post: a frame member at the corner, square in plan">
      <span className="eyebrow">Corner post</span>
      <select data-testid={testId} value={on ? 'post' : 'none'} onChange={(e) => onChange(e.target.value === 'post' ? 0.1 : 0)}>
        <option value="none">None</option>
        <option value="post">A post</option>
      </select>
    </label>
    {on && <label className="field-line"><span className="eyebrow">Post size</span>
      <LengthField metres={post} min={0.02} max={1} testId={`${testId}-size`} onCommit={(m) => { if (m != null && m > 0) onChange(m); }} />
    </label>}
  </>;
}

const NewWindow = newElement('IfcWindowType', 'windowTypeId', 'joinery');
function CornerToolProperties() { return <><CornerWindowToolProperties /><NewWindow /></>; }

/** The tool: a click near the corner of two walls. */
export const cornerWindowPart: ToolDef = {
  id: 'architecture.cornerWindow', label: 'Corner window', icon: WindowIcon, shortcut: 'WK',
  properties: CornerToolProperties,
  typed: typedBy('IfcWindowType', 'windowTypeId', 'joinery', JoineryThumb),
  gesture: { kind: 'point', ghost: ghostAt },
  complete: async ({ points: [p] }, ctx) => {
    const { legA, legB, post } = useCornerWindowTool.getState();
    const id = typeId();
    const r = await ctx.execute('architecture.addCornerWindow', { x: p.x, y: p.y, legA, legB, post, ...(id ? { typeId: id } : {}) }) as { id?: string } | null;
    if (r?.id) notify('Corner window placed: select it to change its legs, its post, its sill and height.');
  },
};

/** A corner window's own fields in a leg's Properties: both legs, the post; its sill and height are the window's. */
export function CornerWindowFields({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const primary = primaryOf(node);
  const c = cornerOf(primary);
  const [widths, setWidths] = useState<number[] | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  useEffect(() => {
    let live = true;
    void query<{ widths?: number[]; problem?: string }>('architecture.cornerWindow', { id: node.id }).then((r) => {
      if (!live) return;
      setWidths(r?.widths ?? null);
      setProblem(r?.problem ?? null);
    });
    return () => { live = false; };
  }, [node.id, nodes]);
  if (!primary || !c) return null;
  const update = (args: Record<string, unknown>) => void execute('architecture.updateCornerWindow', { id: node.id, ...args });
  return (
    <div className="corner-window" data-testid="corner-window-fields">
      <span className="eyebrow">Corner window</span>
      <dl className="fields">
        <dt>This leg</dt><dd>{cornerOf(node)?.leg === 'B' ? 'Leg B' : 'Leg A'}</dd>
        <dt title="From the outer corner along the exterior face of its wall to the far jamb">Leg A</dt>
        <dd><LengthField testId="corner-leg-a" metres={c.legA ?? 1.2} min={0.3} onCommit={(v) => { if (v != null) update({ legA: v }); }} /></dd>
        <dt title="From the outer corner along the exterior face of its wall to the far jamb">Leg B</dt>
        <dd><LengthField testId="corner-leg-b" metres={c.legB ?? 0.9} min={0.3} onCommit={(v) => { if (v != null) update({ legB: v }); }} /></dd>
        {widths && <><dt title="Each leg's window, between the corner and its far jamb">Windows</dt><dd className="num">{Math.round(widths[0] * 1000)} + {Math.round(widths[1] * 1000)}</dd></>}
      </dl>
      <PostField post={c.post ?? 0} onChange={(post) => update({ post })} testId="corner-post" />
      {problem && <p className="muted small" role="alert">{problem}</p>}
    </div>
  );
}

/** A leg's grips: its far jamb, dragged, sets that leg's width from the outer corner; the corner stays. */
export function cornerLegGrips(node: NodeDto): Grip[] {
  const c = cornerOf(node);
  const s = useSession.getState();
  const opening = relatingOf(s, node.id, 'IfcRelFillsElement');
  const wall = opening ? relatingOf(s, opening.id, 'IfcRelVoidsElement') : null;
  const arc = wall ? arcOf(wall.props) : null;
  if (!c || !opening || !arc) return [];
  const along = num(opening, 'along');
  const at = num(opening, 'cornerAt');
  const width = num(node, 'width');
  const away = along >= at ? 1 : -1;
  const key = c.leg === 'B' ? 'legB' : 'legA';
  return [{
    key: 'corner-leg', kind: 'end', at: pointAt(arc, along + (away * width) / 2), title: 'Drag the far jamb: this leg\'s width from the outer corner',
    step: (to) => {
      const leg = away * (project(arc, to) - at);
      return leg > 0.3 ? { command: 'architecture.updateCornerWindow', args: { id: node.id, [key]: leg } } : null;
    },
  }];
}
