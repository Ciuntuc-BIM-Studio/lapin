/**
 * A parcel's setbacks in the terrain's inspector (forum topic 384, decision 1168): a distance for the front, the sides and
 * the rear; each edge of the parcel its role, a distance of its own and a label of its own; the distance labels on the lines
 * or not. The setback lines are drawn by the engine in every plan, shown or hidden by Visibility / Graphics' Setback lines.
 */

import { useEffect, useState } from 'react';
import type { NodeDto } from '../../engine/protocol';
import { execute, query, useSession } from '../../engine/session';
import { formatLength, lengthText, parseLength } from '../../engine/unitsStore';
import { ROLE_LABELS, SETBACK_ROLES, edgeArgs, guessRoles, roleArgs, type SetbackRole, type Setbacks } from './setbacks';

/** A distance typed in the project's units, sent when the field is left (empty: none). */
function DistanceInput({ value, placeholder, disabled, onSet, testId }: { value: number | null; placeholder?: string; disabled?: boolean; onSet: (m: number | null) => void; testId?: string }) {
  const shown = value == null ? '' : formatLength(value);
  const [text, setText] = useState(shown);
  useEffect(() => setText(shown), [shown]);
  const commit = () => {
    if (text.trim() === shown) return;
    if (!text.trim()) { onSet(null); return; }
    const m = parseLength(text);
    if (m == null || m < 0) { setText(shown); return; }
    onSet(m);
  };
  return <input type="text" className="small-input" size={6} value={text} placeholder={placeholder} disabled={disabled} data-testid={testId}
    onChange={(e) => setText(e.target.value)} onBlur={commit} onKeyDown={(e) => { if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); }} />;
}

export function SetbacksSection({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const [data, setData] = useState<Setbacks | null>(null);
  const [front, setFront] = useState(0);
  useEffect(() => {
    let live = true;
    void query<Setbacks>('civil.setbacks', { id: node.id }).then((r) => { if (live) setData(r ?? null); }).catch(() => { if (live) setData(null); });
    return () => { live = false; };
  }, [node.id, nodes]);
  if (!data || data.edges.length === 0) return null;
  const run = (args: Record<string, unknown>) => void execute('civil.setSetbacks', args);
  const disabled = !node.editable;
  const points = (Array.isArray(node.props.parcel) ? node.props.parcel : []) as [number, number][];
  return (
    <div className="setbacks" data-testid="parcel-setbacks" data-i18n-ctx="setback">
      <div className="muted small">Setbacks: each edge's role takes the role's distance, unless the edge has its own.</div>
      <dl className="fields">
        {SETBACK_ROLES.map((r) => (
          <span key={r} style={{ display: 'contents' }}>
            <dt>{ROLE_LABELS[r]}</dt>
            <dd><DistanceInput value={data.roles[r] ?? null} placeholder="none" disabled={disabled} testId={`setback-role-${r}`} onSet={(m) => run(roleArgs(node.id, r, m))} /></dd>
          </span>
        ))}
      </dl>
      <div className="row small">
        Front edge{' '}
        <select value={front} disabled={disabled} onChange={(e) => setFront(Number(e.target.value))}>
          {data.edges.map((e) => <option key={e.index} value={e.index}>{e.index + 1}</option>)}
        </select>{' '}
        <button type="button" className="link small" disabled={disabled} title="Give the edges their roles from the front edge: the one opposite it the rear, the others the sides"
          onClick={() => run({ terrainId: node.id, edges: guessRoles(points, front).map((role, k) => ({ role, distance: data.edges[k]?.own ?? null, label: data.edges[k]?.label ?? null })) })}>assign roles</button>
      </div>
      <table className="layer-table">
        <thead><tr><th>Edge</th><th>Length</th><th>Role</th><th>Own distance</th><th>Label</th></tr></thead>
        <tbody>
          {data.edges.map((e) => (
            <tr key={e.index} data-testid={`setback-edge-${e.index}`}>
              <td>{e.index + 1}</td>
              <td>{lengthText(e.length)}</td>
              <td><select value={e.role ?? 'none'} disabled={disabled} onChange={(x) => run(edgeArgs(node.id, e.index, 'role', x.target.value as SetbackRole | 'none'))}>
                <option value="none">—</option>
                {SETBACK_ROLES.map((r) => <option key={r} value={r}>{ROLE_LABELS[r]}</option>)}
              </select></td>
              <td><DistanceInput value={e.own} placeholder={e.role && data.roles[e.role] != null ? formatLength(data.roles[e.role]!) : 'none'} disabled={disabled}
                onSet={(m) => run(edgeArgs(node.id, e.index, 'distance', m))} /></td>
              <td><LabelInput value={e.label} disabled={disabled} onSet={(l) => run(edgeArgs(node.id, e.index, 'label', l))} /></td>
            </tr>
          ))}
        </tbody>
      </table>
      <label className="row small"><input type="checkbox" checked={data.labels} disabled={disabled} onChange={(e) => run({ terrainId: node.id, labels: e.target.checked })} /> Distance labels on the setback lines</label>
      {data.area != null && <div className="muted small">Inside the setbacks: {data.area.toFixed(2)} m²</div>}
      {data.lines.length > 0 && <div className="muted small">Shown or hidden per view: Visibility / Graphics → Property lines, Setback lines.</div>}
    </div>
  );
}

function LabelInput({ value, disabled, onSet }: { value: string | null; disabled?: boolean; onSet: (l: string | null) => void }) {
  const [text, setText] = useState(value ?? '');
  useEffect(() => setText(value ?? ''), [value]);
  return <input type="text" className="small-input" size={12} value={text} placeholder="role's name" disabled={disabled}
    onChange={(e) => setText(e.target.value)} onBlur={() => { if (text.trim() !== (value ?? '')) onSet(text.trim() || null); }}
    onKeyDown={(e) => { if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); }} />;
}
