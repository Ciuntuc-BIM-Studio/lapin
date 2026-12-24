/**
 * An area in the inspector (decision 1192): its scheme, its type (the scheme's types offered), and, found from the walls,
 * the face it follows; a plan view's area scheme, which makes it that scheme's area plan. Stage 3 (docs/plan-area-plans.md):
 * the face by wall role, its group (its building, worked out, or typed), its adjustments (regions added or taken out over the
 * automatic outline) with its automatic and final areas and Reset to automatic; a wall's area role.
 */

import { useEffect, useState } from 'react';
import { LayoutDashboard, RotateCcw, SquareMinus, SquarePlus } from 'lucide-react';
import { useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { activate } from '../../platform/modules';
import { areaText as area } from '../../engine/unitsStore';
import { t, useLang } from '../../i18n';
import { useAreaInfo, useAreaSchemes } from './areas';
import { areaAdd, areaSubtract } from './areaTools';

const FACE_LABEL: Record<string, string> = { outside: 'Outside face', centre: 'Centreline', inside: 'Inside face', scheme: 'By wall role' };
const ROLE_LABEL: Record<string, string> = { external: 'External', internal: 'Internal', party: 'Party or boundary', site: 'Site (fence, retaining wall)' };

/** An area's group: worked out from the building it stands in, or typed (a garage, a phase); the scheme's and the buildings' offered. */
function AreaGroupField({ node }: { node: NodeDto }) {
  const info = useAreaInfo(node.id);
  useLang((x) => x.lang);
  if (!info) return null;
  const own = info.groupDerived ? '' : info.group ?? '';
  return (
    <>
      <dt title="The group the area counts in (a building, a garage, a phase): worked out from the building it stands in, or typed. Schedules subtotal by group and formulas read Group.counted">Group</dt>
      <dd>
        <input key={node.id + own} list={`area-groups-${node.id}`} defaultValue={own} placeholder={info.groupDerived ? `${t('Automatic')} (${info.group ?? t('none')})` : ''}
          onBlur={(e) => { const v = e.target.value.trim(); if (v !== own) void execute('architecture.updateArea', { id: node.id, group: v || null }); }} />
        <datalist id={`area-groups-${node.id}`}>{info.groups.map((g) => <option key={g} value={g} />)}</datalist>
      </dd>
      <dt title="Regions added to the area or taken out of it over its automatic outline; they stay when the walls move">Adjustments</dt>
      <dd className="row">
        {info.adjusted
          ? <span className={info.flagged ? 'error-text' : 'muted small'} title={info.flagged ? 'An adjustment no longer touches the outline (the walls moved under it): check it, or reset the area to automatic' : undefined}>
              {area(info.automatic ?? 0)} {(info.final ?? 0) - (info.automatic ?? 0) >= 0 ? '+' : '−'} {area(Math.abs((info.final ?? 0) - (info.automatic ?? 0)))} = {area(info.final ?? 0)}
            </span>
          : <span className="muted small">none</span>}
        <button type="button" className="icon mini" title="Add a region to the area: draw it over or against its outline" aria-label="Add a region to the area: draw it over or against its outline" onClick={() => activate(areaAdd)}><SquarePlus size={12} /></button>
        <button type="button" className="icon mini" title="Take a region out of the area: draw it over the area" aria-label="Take a region out of the area: draw it over the area" onClick={() => activate(areaSubtract)}><SquareMinus size={12} /></button>
        {info.adjusted && <button type="button" className="icon mini" title="Reset to automatic: drop the regions added and taken out" aria-label="Reset to automatic: drop the regions added and taken out" onClick={() => void execute('architecture.resetArea', { id: node.id })}><RotateCcw size={12} /></button>}
      </dd>
    </>
  );
}

export function AreaSection({ node }: { node: NodeDto }) {
  const s = useAreaSchemes();
  const scheme = s?.schemes.find((x) => x.id === node.props.scheme);
  const type = typeof node.props.areaType === 'string' ? node.props.areaType : '';
  return (
    <dl className="fields">
      <dt>Area scheme</dt>
      <dd className="row">{scheme?.name ?? '—'}
        <button type="button" className="icon mini" title="Area schemes…" aria-label="Area schemes…" onClick={() => useUi.setState({ dialog: 'areaSchemes' })}><LayoutDashboard size={12} /></button>
      </dd>
      <dt title="The scheme's type the area is of: how it counts, how the area plans fill it">Area type</dt>
      <dd>
        <select value={type} onChange={(e) => void execute('architecture.updateArea', { id: node.id, areaType: e.target.value })}>
          {scheme && !scheme.types.some((t) => t.name === type) && <option value={type}>{type}</option>}
          {scheme?.types.map((t) => <option key={t.name} value={t.name}>{t.name}</option>)}
        </select>
      </dd>
      {node.props.auto === true && (
        <>
          <dt title="Which face of the walls round its point the area's outline follows">Wall face</dt>
          <dd>
            <select value={typeof node.props.face === 'string' ? node.props.face : 'outside'} onChange={(e) => void execute('architecture.updateArea', { id: node.id, face: e.target.value })}>
              {(s?.faces ?? ['outside', 'centre', 'inside']).map((f) => <option key={f} value={f}>{FACE_LABEL[f] ?? f}</option>)}
            </select>
          </dd>
        </>
      )}
      <AreaGroupField node={node} />
    </dl>
  );
}

/** A plan view's area scheme in its properties: none (an ordinary plan), or the scheme it is the area plan of. */
export function AreaViewSection({ node }: { node: NodeDto }) {
  const s = useAreaSchemes(node.id);
  if (node.props.kind !== 'plan' || !s) return null;
  return (
    <dl className="fields">
      <dt title="The area scheme this plan shows the areas of: an area plan; none, an ordinary plan">Area plan of</dt>
      <dd className="row">
        <select value={s.viewScheme ?? ''} onChange={(e) => void execute('element.update', { id: node.id, attrs: { areaScheme: e.target.value || null } })}>
          <option value="">none</option>
          {s.schemes.map((x) => <option key={x.id} value={x.id}>{x.name}</option>)}
        </select>
        <button type="button" className="icon mini" title="Area schemes…" aria-label="Area schemes…" onClick={() => useUi.setState({ dialog: 'areaSchemes' })}><LayoutDashboard size={12} /></button>
      </dd>
    </dl>
  );
}

/** A wall's role for area plans: worked out from its place (shown as Automatic (external)), its type's, or set on it. */
export function WallAreaRoleSection({ node }: { node: NodeDto }) {
  const nodes = useSession((x) => x.nodes);
  const [r, setR] = useState<{ role: string; derived: boolean; own: string | null; typeRole: string | null } | null>(null);
  useEffect(() => {
    let live = true;
    void query<{ role: string; derived: boolean; own: string | null; typeRole: string | null }>('architecture.wallAreaRole', { id: node.id }).then((x) => { if (live) setR(x); });
    return () => { live = false; };
  }, [node.id, nodes]);
  useLang((x) => x.lang);
  if (!r) return null;
  const auto = r.typeRole ? `${t('From its type')} (${t(ROLE_LABEL[r.typeRole] ?? r.typeRole)})` : `${t('Automatic')} (${t(ROLE_LABEL[r.role] ?? r.role)})`;
  return (
    <dl className="fields">
      <dt title="How area plans measure this wall: each area scheme maps a role to a face (façades to the outside face, party walls to the centreline); site walls such as fences close no area">Area role</dt>
      <dd>
        <select value={r.own ?? ''} onChange={(e) => void execute('element.update', { id: node.id, attrs: { areaRole: e.target.value || null } })}>
          <option value="">{auto}</option>
          {Object.entries(ROLE_LABEL).map(([k, label]) => <option key={k} value={k}>{label}</option>)}
        </select>
      </dd>
    </dl>
  );
}
