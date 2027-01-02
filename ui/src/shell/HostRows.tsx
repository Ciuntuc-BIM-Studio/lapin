/**
 * The one host relation in Properties (docs/plan-hosting.md §2, H4): what an element is hosted by and how (on a wall's face, in its
 * thickness, under a ceiling, on a floor, in a room), with Change side, Detach and Pick host (host.flipSide, host.detach, host.set),
 * each one undo step. An element let go by its host says so on its Why line (element.why: "Unhosted: was on W12").
 */

import { ArrowLeftRight, Link, Unlink } from 'lucide-react';
import type { NodeDto } from '../engine/protocol';
import { execute, useSession } from '../engine/session';
import { useUi } from '../app/store';

export type HostModeName = 'free' | 'inside' | 'at' | 'room';

/** The mode an element's keys say (the engine's Hosts.ModeOf for the keys it carries; a door's or window's opening is read elsewhere). */
export function hostModeOf(node: NodeDto, host: NodeDto | undefined): HostModeName {
  if (typeof node.props.host !== 'string' || !host) return 'free';
  if (host.type === 'IfcSpace') return 'room';
  return node.props.hostFace === 'inside' ? 'inside' : 'at';
}

/** How it sits on its host, in a few words. */
export function hostHow(node: NodeDto, mode: HostModeName): string {
  if (mode === 'room') return 'in the room';
  const face = String(node.props.hostFace ?? '');
  return face === 'left' || face === 'right' ? 'wall face' : face === 'inside' ? 'in the wall' : face === 'under' ? 'under' : face === 'top' ? 'on top' : '';
}

export function HostRows({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const hostId = typeof node.props.host === 'string' ? node.props.host : null;
  const host = hostId ? nodes.get(hostId) : undefined;
  const mode = hostModeOf(node, host);
  const face = String(node.props.hostFace ?? '');
  const ids = [node.id];
  return (
    <>
      <dt>Host</dt>
      <dd>
        <span className="row" data-host-row data-host-mode={mode} style={{ flexWrap: 'wrap', gap: 4, minWidth: 0 }}>
          {host ? <button type="button" className="link" data-no-i18n onClick={() => useUi.setState({ selected: [host.id], selection: host.id })}>{host.name}</button> : <span className="muted">Free</span>}
          {host && <span className="muted small">{hostHow(node, mode)}</span>}
          {host && (face === 'left' || face === 'right') && (
            <button type="button" className="icon" data-action="host-flip" title="Change side" aria-label="Change side" disabled={!node.editable} onClick={() => void execute('host.flipSide', { ids })}><ArrowLeftRight size={13} /></button>
          )}
          {host
            ? <button type="button" className="icon" data-action="host-detach" title="Detach: free where it stands" aria-label="Detach" disabled={!node.editable} onClick={() => void execute('host.detach', { ids })}><Unlink size={13} /></button>
            : <button type="button" className="icon" data-action="host-pick" title="Pick host: the wall it is on or the room it stands in" aria-label="Pick host" disabled={!node.editable} onClick={() => void execute('host.set', { ids, host: 'auto' })}><Link size={13} /></button>}
        </span>
      </dd>
    </>
  );
}

