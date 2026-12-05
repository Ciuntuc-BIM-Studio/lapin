/**
 * An area in the inspector (decision 1192): its scheme, its type (the scheme's types offered), and, found from the walls,
 * the face it follows; a plan view's area scheme, which makes it that scheme's area plan.
 */

import { LayoutDashboard } from 'lucide-react';
import { useUi } from '../../app/store';
import { execute } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { useAreaSchemes } from './areas';

const FACE_LABEL: Record<string, string> = { outside: 'Outside face', centre: 'Centreline', inside: 'Inside face' };

export function AreaSection({ node }: { node: NodeDto }) {
  const s = useAreaSchemes();
  const scheme = s?.schemes.find((x) => x.id === node.props.scheme);
  const type = typeof node.props.areaType === 'string' ? node.props.areaType : '';
  return (
    <dl className="fields">
      <dt>Area scheme</dt>
      <dd className="row">{scheme?.name ?? '—'}
        <button type="button" className="icon mini" title="Area schemes…" onClick={() => useUi.setState({ dialog: 'areaSchemes' })}><LayoutDashboard size={12} /></button>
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
        <button type="button" className="icon mini" title="Area schemes…" onClick={() => useUi.setState({ dialog: 'areaSchemes' })}><LayoutDashboard size={12} /></button>
      </dd>
    </dl>
  );
}
