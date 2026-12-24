/**
 * An array in the inspector (decision 481): an arrangement kept beside its copies, a parametric group (decision 1183). The
 * array selected as one, or any item, shows its rule (the count, the step, a grid's columns, rows and levels, the angle, the
 * path…) to change, the way into its edit mode, selecting it whole and exploding it into plain copies. Its source carries a
 * badge; a copy lists what it changed on its own (its overrides), each reset to the array or all at once.
 */

import { heightArgs, heightOf } from './arrayHeight';
import { Blocks, MousePointer2, Route, SquarePen, RotateCcw } from 'lucide-react';
import { changeArrayPath } from './arrayTool';
import type { NodeDto } from '../../engine/protocol';
import { execute, useSession } from '../../engine/session';
import { select, useUi } from '../../app/store';
import { exitScope, useScope } from '../../platform/scope';
import { ARRAY, arrayItemOf, itemsOf, openArray } from '../../platform/arrays';
import { LengthCell, NumberField } from '../../shell/cells';

/** The array an element belongs to (an item, or a member of an item that is a group), or the array itself. */
export function arrayOf(node: NodeDto, nodes: ReadonlyMap<string, NodeDto>): NodeDto | null {
  if (node.type === ARRAY) return node;
  const it = arrayItemOf(node.id, nodes);
  return it ? nodes.get(it.array) ?? null : null;
}

/** An override's name as the copy's Array section shows it: the attribute's label (its member's name in an item of several), or Place and shape. */
function OverrideName({ name, item, nodes }: { name: string; item: string[]; nodes: ReadonlyMap<string, NodeDto> }) {
  const info = useSession((s) => s.info);
  const slash = name.lastIndexOf('/');
  const [key, attr] = slash >= 0 ? [name.slice(0, slash), name.slice(slash + 1)] : [null, name];
  const relations = useSession((s) => s.relations);
  // The member of this copy with that key (a group's members, or the item's elements).
  const members = item.flatMap((id) => (nodes.get(id)?.type === 'IfcGroup' ? [...relations.values()].filter((r) => r.class === 'IfcRelAssignsToGroup' && r.relating === id).flatMap((r) => r.related) : [id]));
  const member = key ? members.map((id) => nodes.get(id)).find((n) => n?.props.arrayKey === key) : nodes.get(item[0]);
  const label = attr === 'geometry' ? null : info?.nodeTypes.find((t) => t.type === member?.type)?.fields.find((f) => f.key === attr)?.label;
  return (
    <>
      {key && member && <><span data-no-i18n>{member.name}</span>{' · '}</>}
      {attr === 'geometry' ? <span>Place and shape</span> : label ? <span>{label}</span> : <span data-no-i18n>{attr}</span>}
    </>
  );
}

export function ArraySection({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const scope = useScope((s) => s.scope);
  const arr = arrayOf(node, nodes);
  if (!arr) return null;
  const p = arr.props;
  const items = itemsOf(arr);
  const index = node.type === ARRAY ? -1 : arrayItemOf(node.id, nodes)?.index ?? -1;
  const open = scope?.id === arr.id;
  const overrides = index > 0 ? items[index]?.overrides ?? [] : [];
  const live = items.filter((i) => i.ids?.length).length;
  const kind = String(p.kind ?? 'row');
  const set = (args: Record<string, unknown>) => void execute('array.update', { id: arr.id, ...args });
  const str = (args: Record<string, unknown>) => void execute('studio.updateLightString', { id: arr.id, ...args });
  const head = typeof p.strand === 'string' ? nodes.get(p.strand) ?? arr : arr;
  const cable = typeof head.props.cableId === 'string' ? nodes.get(head.props.cableId) : undefined;
  const cableRadius = typeof cable?.props.radius === 'number' ? cable.props.radius : 0;
  const vec = (key: string, i: number): number => (Array.isArray(p[key]) ? Number((p[key] as number[])[i] ?? 0) : 0);
  const setVec = (key: string, i: number, m: number | null) => {
    if (m == null) return;
    const v = [0, 1, 2].map((k) => (k === i ? m : vec(key, k)));
    set({ [key]: v });
  };
  const num = (key: string) => (typeof p[key] === 'number' ? (p[key] as number) : null);
  const alongNode = typeof p.along === 'string' ? nodes.get(p.along) : undefined;
  return (
    <>
      <p className="pad" data-testid="array-title"><span>Array</span> <span data-no-i18n>„{arr.name}”</span>{index >= 0 && <> · <span>{`item ${index + 1} of ${items.length}`}</span></>}
        {index === 0 && <> <span className="chip" data-testid="array-source">Source</span></>}</p>
      {/* Its source: what changes on it reaches the copies (decision 1183). */}
      {index === 0 && <p className="muted small pad">The source: what you change on it reaches every copy that does not differ from the array.</p>}
      {index > 0 && open && overrides.length === 0 && <p className="muted small pad">Changes to this copy alone are kept as overrides.</p>}
      {/* A copy's overrides (stage 4): each reset to the array, or all. */}
      {overrides.length > 0 && <dl className="fields" data-testid="array-overrides">
        <dt>Differs from the array</dt>
        <dd>
          {overrides.map((o) => (
            <div key={o} className="row">
              <OverrideName name={o} item={items[index].ids ?? []} nodes={nodes} /><span className="grow" />
              <button type="button" className="btn small" data-action="array-reset-one" title="Reset to the array" aria-label="Reset to the array" onClick={() => void execute('array.reset', { id: node.id, keys: [o] })}><RotateCcw size={12} /></button>
            </div>
          ))}
          <button type="button" className="btn small" data-action="array-reset" onClick={() => void execute('array.reset', { id: node.id })}><RotateCcw size={12} />Reset to the array</button>
        </dd>
      </dl>}
      <dl className="fields">
        <dt>Kind</dt>
        <dd className="ro">{kind === 'string' ? 'Light string' : kind === 'path' ? 'Along a path' : kind === 'polar' ? 'Round a centre' : kind === 'grid' ? 'In a grid' : 'In a row'}</dd>
        {kind !== 'grid' && kind !== 'string' && <>
          <dt>Copies</dt>
          <dd><NumberField value={live} onCommit={(n) => { if (n != null && n >= 1) set({ count: Math.round(n), ...(kind === 'row' && typeof p.spacing === 'number' ? { spacing: null } : {}) }); }} /></dd>
        </>}
        {kind === 'grid' && <>
          <dt>Columns</dt><dd><NumberField value={num('count') ?? 1} onCommit={(n) => { if (n != null && n >= 1) set({ count: Math.round(n) }); }} /></dd>
          <dt>Rows</dt><dd><NumberField value={num('rows') ?? 1} onCommit={(n) => { if (n != null && n >= 1) set({ rows: Math.round(n) }); }} /></dd>
          <dt>Levels</dt><dd><NumberField value={num('levels') ?? 1} onCommit={(n) => { if (n != null && n >= 1) set({ levels: Math.round(n), ...(n > 1 && !Array.isArray(p.levelStep) ? { levelStep: [0, 0, 3] } : {}) }); }} /></dd>
          <dt>Step x</dt><dd><LengthCell metres={vec('step', 0)} onCommit={(m) => setVec('step', 0, m)} /></dd>
          <dt>Step y</dt><dd><LengthCell metres={vec('step', 1)} onCommit={(m) => setVec('step', 1, m)} /></dd>
          <dt>Step z</dt><dd><LengthCell metres={vec('step', 2)} onCommit={(m) => setVec('step', 2, m)} /></dd>
          <dt>Row step x</dt><dd><LengthCell metres={vec('rowStep', 0)} onCommit={(m) => setVec('rowStep', 0, m)} /></dd>
          <dt>Row step y</dt><dd><LengthCell metres={vec('rowStep', 1)} onCommit={(m) => setVec('rowStep', 1, m)} /></dd>
          <dt>Level step z</dt><dd><LengthCell metres={vec('levelStep', 2)} onCommit={(m) => setVec('levelStep', 2, m)} /></dd>
        </>}
        {kind === 'row' && Array.isArray(p.fit) && <>
          {/* Between two points (forum topic 381, decision 1176): the end from the start, and a spacing or the count shared out. */}
          <dt>Placed</dt><dd className="ro">Between two points</dd>
          <dt>End x from the start</dt><dd><LengthCell metres={vec('fit', 0)} onCommit={(m) => setVec('fit', 0, m)} /></dd>
          <dt>End y from the start</dt><dd><LengthCell metres={vec('fit', 1)} onCommit={(m) => setVec('fit', 1, m)} /></dd>
          <dt>Spacing</dt><dd><LengthCell metres={num('spacing')} placeholder="shared out" onCommit={(m) => set({ spacing: m && m > 0 ? m : null })} /></dd>
        </>}
        {kind === 'row' && !Array.isArray(p.fit) && <>
          <dt>Step x</dt><dd><LengthCell metres={vec('step', 0)} onCommit={(m) => setVec('step', 0, m)} /></dd>
          <dt>Step y</dt><dd><LengthCell metres={vec('step', 1)} onCommit={(m) => setVec('step', 1, m)} /></dd>
          <dt>Step z</dt><dd><LengthCell metres={vec('step', 2)} onCommit={(m) => setVec('step', 2, m)} /></dd>
        </>}
        {kind === 'polar' && <>
          <dt>Angle filled (°)</dt><dd><NumberField value={num('angle')} onCommit={(n) => { if (n != null) set({ angle: n }); }} /></dd>
          <dt>Centre x</dt><dd><LengthCell metres={Array.isArray(p.center) ? Number((p.center as number[])[0]) : 0} onCommit={(m) => { if (m != null) set({ center: [m, Array.isArray(p.center) ? Number((p.center as number[])[1]) : 0] }); }} /></dd>
          <dt>Centre y</dt><dd><LengthCell metres={Array.isArray(p.center) ? Number((p.center as number[])[1]) : 0} onCommit={(m) => { if (m != null) set({ center: [Array.isArray(p.center) ? Number((p.center as number[])[0]) : 0, m] }); }} /></dd>
        </>}
        {/* A light string (decision 4509): changed as a whole (every part alternating along it), its copies keeping their ids. */}
        {kind === 'string' && <>
          <dt>Copies</dt><dd><NumberField value={num('count') ?? live} onCommit={(n) => { if (n != null && n >= 2) str({ count: Math.round(n), spacing: null }); }} /></dd>
          <dt>Spacing</dt><dd><LengthCell metres={num('spacing')} placeholder="shared out" onCommit={(m) => str(m && m > 0 ? { spacing: m, count: null } : { spacing: null, count: live })} /></dd>
          <dt>Start distance</dt><dd><LengthCell metres={num('start') ?? 0} onCommit={(m) => { if (m != null) str({ start: m }); }} /></dd>
          <dt>End distance</dt><dd><LengthCell metres={num('end') ?? 0} onCommit={(m) => { if (m != null) str({ end: m }); }} /></dd>
          {!p.spiral && <>
            <dt>Sag between the points (0: taut)</dt><dd><LengthCell metres={num('sag') ?? 0} onCommit={(m) => { if (m != null && m >= 0) str({ sag: m }); }} /></dd>
            <dt>Hooks every (0: at the points)</dt><dd><LengthCell metres={num('sagEvery') ?? 0} onCommit={(m) => { if (m != null && m >= 0) str({ sagEvery: m }); }} /></dd>
            <dt>Hangs as</dt>
            <dd><select value={String(p.sagShape ?? 'catenary')} onChange={(e) => str({ sagShape: e.target.value })}>
              <option value="catenary">A catenary (a real cable)</option><option value="parabola">A parabola</option>
            </select></dd>
          </>}
          <dt>Cable radius (0: no cable)</dt><dd><LengthCell metres={cableRadius} onCommit={(m) => { if (m != null) str({ cable: m > 0 ? m : null }); }} /></dd>
        </>}
        {kind === 'path' && <>
          <dt>Path</dt><dd className="ro">{alongNode ? <span data-no-i18n>{alongNode.name}</span> : typeof p.pathLost === 'string' && p.pathLost ? <><span>Drawn points</span> <span data-no-i18n>(„{p.pathLost}”)</span></> : 'Drawn points'}</dd>
          {/* The path it followed deleted (decision 1183): said, the copies kept along its last line. */}
          {typeof p.pathLost === 'string' && <dd className="ro" data-testid="array-path-lost" style={{ gridColumn: '1 / -1' }}>Its path was deleted: the copies stay where they are, along the line it had.</dd>}
          <dt>Spacing</dt><dd><LengthCell metres={num('spacing')} placeholder="shared out" onCommit={(m) => set({ spacing: m && m > 0 ? m : null })} /></dd>
          <dt>Start distance</dt><dd><LengthCell metres={num('start') ?? 0} onCommit={(m) => { if (m != null) set({ start: m }); }} /></dd>
          <dt>End distance</dt><dd><LengthCell metres={num('end') ?? 0} onCommit={(m) => { if (m != null) set({ end: m }); }} /></dd>
          <dt>Offset from the path (+ left)</dt><dd><LengthCell metres={num('offset') ?? 0} onCommit={(m) => { if (m != null) set({ offset: m }); }} /></dd>
          <dt>Orientation</dt>
          <dd><select value={String(p.orient ?? 'tangent')} onChange={(e) => set({ orient: e.target.value })}>
            <option value="tangent">Along the path</option><option value="fixed">Fixed</option>
          </select></dd>
          <dt>Turn round</dt>
          <dd><input type="checkbox" checked={p.flip === true} onChange={(e) => set({ flip: e.target.checked })} /></dd>
          <dt>Height</dt>
          <dd><select value={heightOf(p.level)} data-testid="array-height" onChange={(e) => set(heightArgs(e.target.value, num('rise') ?? 0))}>
            <option value="none">As the original</option><option value="ground">On the ground</option><option value="line">On the line</option>
          </select></dd>
          {heightOf(p.level) !== 'none' && <><dt>Rise above it</dt><dd><LengthCell metres={num('rise') ?? 0} onCommit={(m) => { if (m != null) set({ rise: m }); }} /></dd></>}
        </>}
      </dl>
      <div className="pad row-wrap">
        {!open && <button type="button" className="btn" data-action="array-edit" title="Double-click an item does the same" onClick={() => openArray(arr.id, node.type === ARRAY ? null : node.id)}><SquarePen size={14} />Edit the array</button>}
        {!open && node.id !== arr.id && <button type="button" className="btn" data-action="array-select" onClick={() => select(arr.id)}><MousePointer2 size={14} />Select the array</button>}
        {kind === 'path' && <button type="button" className="btn" data-action="array-repath" title="Click another line, polyline, arc or spline in the plan" onClick={() => void changeArrayPath(arr.id)}><Route size={14} />Change the path</button>}
        <button type="button" className="btn" data-action="array-explode" title="The copies stay as plain elements" onClick={() => void execute('array.explode', { id: arr.id }).then((r) => {
          const ids = (r as { ids?: string[] } | null)?.ids ?? [];
          if (ids.length) useUi.setState({ selected: ids, selection: ids[ids.length - 1] ?? null });
          if (open) void exitScope(false);
        })}><Blocks size={14} />Explode</button>
      </div>
    </>
  );
}

/**
 * The open array's breadcrumb in the edit bar (decision 1183): Array 3 › item 5, or › Source for the original; the item
 * selected in it, nothing when none is.
 */
export function ArrayCrumb() {
  const scope = useScope((s) => s.scope);
  const selection = useUi((s) => s.selection);
  const nodes = useSession((s) => s.nodes);
  const it = selection ? arrayItemOf(selection, nodes) : undefined;
  if (!scope || !it || it.array !== scope.id) return null;
  return (
    <span className="scope-what" data-testid="array-crumb">
      <span aria-hidden>›</span>{it.index === 0 ? <span>Source</span> : <span>{`item ${it.index + 1}`}</span>}
    </span>
  );
}
