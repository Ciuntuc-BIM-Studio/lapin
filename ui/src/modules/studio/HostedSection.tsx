/**
 * Properties → Hosted on (docs/plan-unified-modelling.md §4.3, stage U4, decision 3802): where a drafted shape, a Studio solid,
 * a reference plane or a linked element is hosted, with Let go (DISSOCIATE: `studio.dissociate`) and Host on… (REHOST: a face
 * clicked in 3D or a plane by name). Each one undo step.
 */

import { Link2, Unlink } from 'lucide-react';
import type { NodeDto } from '../../engine/protocol';
import { useSession } from '../../engine/session';
import { useUi } from '../../app/store';
import { startCommand } from '../../viewport/cad/session';
import { hostingOf, hostTargets, letGo } from '../../viewport/hosting';

export const showsHosting = (node: NodeDto): boolean => !!hostingOf(node, useSession.getState().nodes);

export function HostedSection({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const h = hostingOf(node, nodes);
  if (!h) return null;
  const where = h.kind === 'plane'
    ? (h.host ? `${h.host.name}${h.host.face ? `, ${h.host.face.toLowerCase()}` : ''}` : null)
    : h.kind === 'sketch' ? (h.free ? null : h.plane.name) : h.target;
  const canLetGo = h.kind === 'plane' ? !!h.host : h.kind === 'sketch' ? !h.free : true;
  const hostOn = () => {
    const ids = hostTargets(node.id);
    useUi.setState({ selected: ids, selection: node.id });
    void startCommand('REHOST');
  };
  return (
    <dl className="fields" data-hosting={h.kind}>
      <dt title="What it follows: a plane moved carries what is drawn on it; a plane on an element's face follows the element">Hosted on</dt>
      <dd data-testid="hosted-on">{where ? <span data-no-i18n>{where}</span> : <span className="muted">Free (a plane of its own)</span>}</dd>
      {h.kind === 'plane' && h.lost && <dd className="muted small" data-testid="host-lost">Its face is not found: the plane stays where it was.</dd>}
      <dt />
      <dd>
        {canLetGo && (
          <button type="button" data-i18n-ctx="hosting" data-hosting-action="let-go" title="It stays where it is and stops following (DISSOCIATE)" onClick={() => void letGo(hostTargets(node.id))}>
            <Unlink size={13} /> Let go
          </button>
        )}
        {h.kind !== 'element' && (
          <button type="button" data-hosting-action="host-on" title="Host it on a face clicked in the 3D view, or on a plane by its name (REHOST)" onClick={hostOn}>
            <Link2 size={13} /> Host on…
          </button>
        )}
      </dd>
    </dl>
  );
}
