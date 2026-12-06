/**
 * An escalator or a moving walkway in Properties (above its fields): its style, the storeys it climbs between, its
 * profile along its length as the engine builds it, its sizes and capacity, and what EN 115-1 says of it. Its fields
 * (inclination, widths, flat steps, direction, balustrade, truss and pit) follow below as the engine lists them.
 */

import { useEffect, useState } from 'react';
import { AlertTriangle, SquareDashed } from 'lucide-react';
import type { NodeDto } from '../../engine/protocol';
import { execute, query, useSession } from '../../engine/session';
import { relatingOf } from '../../engine/model';
import { groupStyles } from './elevator';
import { profilePath, type EscalatorPreview, type EscalatorStyle } from './escalator';

export function EscalatorSection({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const info = useSession((s) => s.info);
  const [preview, setPreview] = useState<EscalatorPreview | null>(null);
  useEffect(() => {
    let live = true;
    void query<EscalatorPreview>('transport.previewEscalator', { id: node.id }).then((p) => { if (live) setPreview(p); });
    return () => { live = false; };
  }, [node]);
  const storeys = [...nodes.values()].filter((n) => n.type === 'IfcBuildingStorey').sort((a, b) => Number(a.props.elevation ?? 0) - Number(b.props.elevation ?? 0));
  const bottom = relatingOf({ nodes, relations }, node.id, 'IfcRelContainedInSpatialStructure')?.id;
  const top = (node.props.topStoreyId as string | undefined) ?? '';
  const styles = (info?.catalogs['transport.escalatorStyles'] as unknown as EscalatorStyle[] | undefined) ?? [];
  const styleId = node.props.style as string | undefined;
  const walkway = node.props.conveyor === 'walkway';
  const horizontal = walkway && Number(node.props.inclination ?? 0) < 0.5;
  const update = (args: Record<string, unknown>) => void execute('transport.updateEscalator', { id: node.id, ...args });
  const p = preview?.profile;
  const box = p ? [-0.5, -(p.rise + p.handrail + 0.5), p.length + 1, p.rise + p.handrail + p.pit + 1] : null;
  return (
    <div data-testid="escalator-section" data-i18n-ctx="transport">
      <dl className="fields">
        <dt>Style</dt>
        <dd>
          <select value={styleId ?? ''} data-field="escalator-style" onChange={(e) => update({ style: e.target.value })}>
            {!styles.some((s) => s.id === styleId) && <option value="">—</option>}
            {groupStyles(styles).map(([g, list]) => <optgroup key={g} label={g}>{list.map((s) => <option key={s.id} value={s.id}>{s.label}</option>)}</optgroup>)}
          </select>
        </dd>
        <dt>Lower storey</dt>
        <dd>
          <select value={bottom ?? ''} data-field="escalator-bottom" onChange={(e) => update({ bottomStoreyId: e.target.value })}>
            {storeys.map((s) => <option key={s.id} value={s.id} data-no-i18n>{s.name}</option>)}
          </select>
        </dd>
        {!horizontal && (
          <>
            <dt>Upper storey</dt>
            <dd>
              <select value={top} data-field="escalator-top" onChange={(e) => update({ attrs: { topStoreyId: e.target.value || null } })}>
                <option value="">None: its own rise</option>
                {storeys.map((s) => <option key={s.id} value={s.id} data-no-i18n>{s.name}</option>)}
              </select>
            </dd>
          </>
        )}
        {preview?.summary?.map(([k, v]) => (
          <span key={k} style={{ display: 'contents' }}><dt>{k}</dt><dd data-no-i18n>{v}</dd></span>
        ))}
      </dl>
      {p && box && (
        <svg className="escalator-profile pad" data-testid="escalator-profile" viewBox={box.join(' ')} style={{ width: '100%', maxHeight: 120 }}
          role="img" aria-label="Profile along its length">
          <path d={profilePath(p.truss, true)} fill="var(--panel-2, #dde1e5)" stroke="currentColor" strokeWidth={0.03} />
          <path d={profilePath(p.steps, true)} fill="var(--accent, #6b7c8f)" stroke="currentColor" strokeWidth={0.02} />
          <path d={profilePath(p.balustrade, false)} fill="none" stroke="currentColor" strokeWidth={0.06} />
        </svg>
      )}
      {preview?.problem && <p className="small pad warn" data-no-i18n><AlertTriangle size={12} /> {preview.problem}</p>}
      {preview?.checks && preview.checks.length > 0 && (
        <ul className="elevator-checks small pad" data-no-i18n>
          {preview.checks.map((c) => <li key={c}><AlertTriangle size={12} /> {c}</li>)}
        </ul>
      )}
      <p className="muted small pad">Indicative values: the maker's data and EN 115-1 decide.</p>
      <div className="row pad" style={{ gap: 6 }}>
        <button type="button" className="btn small" title="Open the floors for its pit and over its steps again (a floor drawn after it)"
          onClick={() => void execute('transport.syncOpenings', { ids: [node.id] })}><SquareDashed size={13} /> Floor openings</button>
      </div>
    </div>
  );
}
