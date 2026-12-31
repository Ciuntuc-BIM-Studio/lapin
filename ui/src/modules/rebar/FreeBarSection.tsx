/**
 * A free bar in the inspector (decision 928, GitHub #169): what it is (its shape, lengths nominal and developed, mass, what the
 * bend check found), its diameter, steel, bend radius and hooks, its set (count, spacing), mark and partition, and its points
 * typed one by one, inserted or removed. Every change is one `rebar.updateBar`.
 */

import { useEffect, useState } from 'react';
import { Crosshair } from 'lucide-react';
import type { NodeDto } from '../../engine/protocol';
import type { ToolDef } from '../../platform/module';
import { activate } from '../../platform/modules';
import { notify } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { LengthField, NumberField } from '../../shell/cells';
import { lengthText } from '../../engine/unitsStore';
import { PartitionInput } from './partitions';
import { LabelBlock, MarkPrefixField, useRebarCatalog } from './RebarSection';
import { ShownBlock } from './ShownFields';
import { diameterChoices, useRebarRules } from './rebarRules';
import { insertPoint, isFreeBar, pointsOf, removePoint, type P3 } from './freeBar';

interface BarDescribed {
  shape: string; shapeLabel: string; planar: boolean; mark: string; count: number; nominalLength: number; developedLength: number; mass: number;
  bendRadius: number; mandrelRadius: number; bvbs: string; issues: { code: string; point: number; message: string }[];
  /** The area (mm²) and mass per metre (kg/m) it is counted at: its own, else its diameter's (decision 3405). */
  area?: number; massPerMetre?: number; ownMass?: boolean;
  /** The members it is anchored into, with the length of its centreline in each (decision 3493; null: not measured). */
  anchored?: { host: string; name: string; length: number | null }[];
}

function useBarDescribed(id: string): BarDescribed | null {
  const nodes = useSession((s) => s.nodes);
  const [d, setD] = useState<BarDescribed | null>(null);
  useEffect(() => { let live = true; void query<BarDescribed>('rebar.describeBar', { id }).then((r) => { if (live) setD(r ?? null); }); return () => { live = false; }; }, [id, nodes]);
  return d;
}

type HookEnd = 'start' | 'end';
/** What the bend and cover checks say, by their code, each followed by the point's number. */
const ISSUE: Record<string, string> = {
  fold: 'The bar turns back on itself at point', tight: 'Too tight a bend at point',
  cover: 'Less than the cover from the host\'s face at point', outside: 'Outside its host at point',
  anchorage: 'Anchored less than its anchorage at point',
};

/** The classes a bar is hosted in or anchored into (FreeBarHosts.HostClasses, and a script's proxy). */
const ANCHOR_CLASSES = ['IfcBeam', 'IfcColumn', 'IfcSlab', 'IfcWall', 'IfcFooting', 'IfcStair', 'IfcPile', 'IfcMember', 'IfcRamp', 'IfcBuildingElementProxy'];

const anchorsOf = (p: Record<string, unknown>): string[] => (Array.isArray(p.anchorHosts) ? p.anchorHosts.filter((x): x is string => typeof x === 'string') : []);

/** The bar the next click in a view anchors into the member clicked (or no longer, clicked again). */
let anchoring: string | null = null;

/** A click on a member in a view (plan or 3D): the bar chosen in its properties anchored into it, or no longer (decision 3491). */
const pickAnchorTool: ToolDef = {
  id: 'rebar.pickAnchor', label: 'Pick a member to anchor into', icon: Crosshair,
  gesture: { kind: 'pick', types: ANCHOR_CLASSES },
  complete: async ({ entity }, ctx) => {
    if (!anchoring || !entity) return;
    const bar = useSession.getState().nodes.get(anchoring);
    if (!bar) return;
    if (bar.props.host === entity.id) { notify('That is the bar\'s host: pick a member its ends continue into.'); return; }
    const now = anchorsOf(bar.props);
    const next = now.includes(entity.id) ? now.filter((x) => x !== entity.id) : [...now, entity.id];
    await ctx.execute('rebar.updateBar', { id: anchoring, anchorHosts: next });
  },
};
const hookAngle = (p: Record<string, unknown>, end: HookEnd): number => {
  const h = (p.hooks as Record<string, { angle?: number }> | undefined)?.[end];
  return typeof h?.angle === 'number' ? h.angle : 0;
};

export function FreeBarSection({ node }: { node: NodeDto }) {
  const catalog = useRebarCatalog();
  const rules = useRebarRules();
  const d = useBarDescribed(node.id);
  if (!isFreeBar(node)) return null;
  const p = node.props;
  const set = (args: Record<string, unknown>) => void execute('rebar.updateBar', { id: node.id, ...args });
  const pts = pointsOf(p);
  const setPoints = (next: P3[]) => set({ points: next });
  const diameter = typeof p.diameter === 'number' ? p.diameter : 0.012;
  const count = typeof p.count === 'number' ? p.count : 1;
  const steels = catalog?.steels ?? [];
  const steel = typeof p.steel === 'string' ? p.steel : steels[0] ?? '';
  return (
    <div className="layers" data-field="free-bar">
      {d && (
        <div className="small" data-field="free-bar-facts">
          <div><span className="eyebrow">Shape</span> <span>{d.shapeLabel}</span>{d.planar ? '' : <span data-no-i18n> (3D)</span>}</div>
          <div><span className="eyebrow">Nominal length</span> <span data-no-i18n>{lengthText(d.nominalLength)}</span> · <span className="eyebrow">Developed</span> <span data-no-i18n>{lengthText(d.developedLength)}</span></div>
          <div><span className="eyebrow">Bars</span> <span data-no-i18n>{d.count}</span> · <span className="eyebrow">Mass</span> <span data-no-i18n>{d.mass.toFixed(2)} kg</span></div>
          <div className="muted">{d.planar ? 'BVBS: BF2D' : 'BVBS: bent in 3D, not in BF2D'}</div>
          {d.issues.map((x, i) => (
            <div key={i} className="warn" data-field="free-bar-issue" title={x.message}>
              {x.code === 'mandrel' ? <span>Bend radius under the mandrel's</span>
                : <><span>{ISSUE[x.code] ?? 'Too tight a bend at point'}</span> <span data-no-i18n>{x.point + 1}</span></>}
            </div>
          ))}
        </div>
      )}
      <label className="field-line"><span className="eyebrow">Diameter</span>
        <select value={diameter} data-field="free-bar-diameter" onChange={(e) => set({ diameter: Number(e.target.value) })}>
          {diameterChoices(rules, catalog?.diameters ?? [], diameter).map((x) => <option key={x} value={x}>Ø{Math.round(x * 1000 * 10) / 10}</option>)}
        </select>
      </label>
      <label className="field-line"><span className="eyebrow">Steel</span>
        <select value={steel} onChange={(e) => set({ steel: e.target.value })}>
          {(steels.includes(steel) ? steels : [...steels, steel]).map((s) => <option key={s} value={s} data-no-i18n>{s}</option>)}
        </select>
      </label>
      <div className="row small">
        <span className="eyebrow">Bend radius</span>
        <LengthField style={{ width: 64 }} metres={typeof p.bendRadius === 'number' ? p.bendRadius : null} min={0.001} max={2} blank
          placeholder={d ? lengthText(d.mandrelRadius) : ''} title="Empty: the mandrel's radius of the project's rules" onCommit={(m) => set({ bendRadius: m })} />
      </div>
      {(['start', 'end'] as HookEnd[]).map((end) => (
        <label key={end} className="field-line"><span className="eyebrow">{end === 'start' ? 'Hook at the start' : 'Hook at the end'}</span>
          <select value={hookAngle(p, end)} data-field={`free-bar-hook-${end}`} onChange={(e) => {
            const angle = Number(e.target.value);
            set({ hooks: { [end]: angle > 0 ? { angle } : null } });
          }}>
            <option value={0}>None</option><option value={90}>90°</option><option value={135}>135°</option><option value={180}>180°</option>
          </select>
        </label>
      ))}
      {typeof p.host === 'string' && (
        <>
          <label className="check small"><input type="checkbox" data-field="free-bar-follow" checked={p.followHost !== false} onChange={(e) => set({ followHost: e.target.checked })} /> Follows its host</label>
          <div className="row small">
            <span className="eyebrow">Cover</span>
            <LengthField style={{ width: 64 }} metres={typeof p.cover === 'number' ? p.cover : null} min={0} max={0.2} blank placeholder="" title="Empty: the cover of the settings" onCommit={(m) => set({ cover: m })} />
            {typeof p.cover !== 'number' && <span className="muted small">from the settings</span>}
          </div>
          <AnchorsBlock node={node} anchored={d?.anchored} onSet={set} />
        </>
      )}
      <div className="row small" data-field="free-bar-own-area" title="A strand's or a special bar's own cross-section, counted in the mass and the schedules; it is still drawn at its diameter. Empty: the diameter's circle">
        <span className="eyebrow">Own area</span>
        <NumberField style={{ width: 64 }} value={typeof p.area === 'number' ? p.area : null} min={0} max={20000} suffix="mm²" placeholder={d?.area != null ? String(d.area) : ''} onCommit={(n) => set({ area: n != null && n > 0 ? n : null })} />
      </div>
      <div className="row small" data-field="free-bar-own-mass" title="Its own mass per metre, before its own area. Empty: by its area, else its diameter">
        <span className="eyebrow">Own mass</span>
        <NumberField style={{ width: 64 }} value={typeof p.massPerMetre === 'number' ? p.massPerMetre : null} min={0} max={200} suffix="kg/m" placeholder={d?.massPerMetre != null ? d.massPerMetre.toFixed(3) : ''} onCommit={(n) => set({ massPerMetre: n != null && n > 0 ? n : null })} />
      </div>
      <label className="field-line"><span className="eyebrow">Bars in the set</span>
        <NumberField style={{ width: 56 }} value={count} min={1} max={1000} integer onCommit={(n) => { if (n != null) set({ count: n }); }} />
      </label>
      {count > 1 && (
        <label className="field-line"><span className="eyebrow">Spacing</span>
          <LengthField style={{ width: 64 }} metres={typeof p.spacing === 'number' ? p.spacing : 0} min={0} max={10} onCommit={(m) => { if (m != null) set({ spacing: m }); }} />
        </label>
      )}
      {count > 1 && Array.isArray(p.path) && (
        <label className="check small" title="Each bar of the set turns with the path's direction where it stands, not only moved along it">
          <input type="checkbox" data-field="free-bar-align" checked={p.alignToPath === true} onChange={(e) => set({ alignToPath: e.target.checked })} /> Turned along the path
        </label>
      )}
      <label className="field-line"><span className="eyebrow">Mark</span>
        <NumberField style={{ width: 56 }} value={typeof p.mark === 'number' ? p.mark : null} min={1} integer onCommit={(n) => { if (n != null) set({ mark: n }); }} />
      </label>
      <MarkPrefixField node={node} command="rebar.updateBar" />
      <label className="field-line"><span className="eyebrow">Partition</span>
        <PartitionInput value={typeof p.partition === 'string' ? p.partition : ''} onCommit={(v) => set({ partition: v })} />
      </label>
      <label className="check small"><input type="checkbox" checked={p.excludeSchedule === true} onChange={(e) => set({ excludeSchedule: e.target.checked })} /> Not in the schedule</label>
      {count > 1 && <ShownBlock node={node} kind="freeSets" />}
      <LabelBlock node={node} kind={count > 1 ? 'freeSets' : 'bars'} command="rebar.updateBar" />
      <div className="eyebrow">Points</div>
      <table className="small" data-field="free-bar-points">
        <tbody>
          {pts.map((q, i) => (
            <tr key={i}>
              <td data-no-i18n>{i + 1}</td>
              {[0, 1, 2].map((k) => (
                <td key={k}>
                  <LengthField style={{ width: 62 }} noUnit metres={q[k]} title={['x', 'y', 'z'][k]} onCommit={(m) => {
                    if (m == null) return;
                    setPoints(pts.map((r, j) => (j === i ? (r.map((v, c) => (c === k ? m : v)) as P3) : r)));
                  }} />
                </td>
              ))}
              <td style={{ whiteSpace: 'nowrap' }}>
                {i + 1 < pts.length && <button className="ghost small" title="Add a point after this one, halfway to the next" aria-label="Add a point after this one, halfway to the next" onClick={() => setPoints(insertPoint(pts, i))}>+</button>}
                {pts.length > 2 && <button className="ghost small" title="Remove this point" aria-label="Remove this point" onClick={() => setPoints(removePoint(pts, i))}>−</button>}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

/** The members the bar's ends continue into (docs/plan-rebar-anchored.md): each with its embedded length, removed by ×; Pick in the view adds one. */
function AnchorsBlock({ node, anchored, onSet }: { node: NodeDto; anchored?: BarDescribed['anchored']; onSet: (args: Record<string, unknown>) => void }) {
  const nodes = useSession((s) => s.nodes);
  const ids = anchorsOf(node.props);
  const pick = () => { anchoring = node.id; activate(pickAnchorTool); };
  return (
    <div className="small" data-field="free-bar-anchors">
      <div className="row small">
        <span className="eyebrow" title="The members its ends continue into, beside its host: a point outside the host is checked against the member it lies in, with that member's cover; the bar follows its host only">Anchored into</span>
        <button type="button" className="btn small" data-action="free-bar-pick-anchor" title="Click a member in a view: the bar is anchored into it (or no longer, clicked again)" onClick={pick}>Pick in the view</button>
      </div>
      {ids.map((id) => {
        const length = anchored?.find((x) => x.host === id)?.length;
        return (
          <div key={id} className="row small" data-field="free-bar-anchor">
            <span data-no-i18n>{nodes.get(id)?.name ?? anchored?.find((x) => x.host === id)?.name ?? id}</span>
            {typeof length === 'number' && <span className="muted" data-no-i18n>{lengthText(length)}</span>}
            <button type="button" className="ghost small" title="No longer anchored into this member" aria-label="No longer anchored into this member" onClick={() => onSet({ anchorHosts: ids.filter((x) => x !== id) })}>×</button>
          </div>
        );
      })}
      {ids.length > 0 && (
        <div className="row small" data-field="free-bar-anchorage">
          <span className="eyebrow">Anchorage</span>
          <LengthField style={{ width: 64 }} metres={typeof node.props.anchorage === 'number' ? node.props.anchorage : null} min={0.05} max={5} blank placeholder=""
            title="The length the bar should have in each member it is anchored into; a shorter one is listed. Empty: not checked, only shown" onCommit={(m) => onSet({ anchorage: m })} />
        </div>
      )}
    </div>
  );
}
