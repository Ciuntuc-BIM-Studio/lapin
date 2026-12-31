/** A node or a run in the inspector: its system, its role and ports (open or connected), a run's ends. */

import { toolForRole } from './placeRole';
import { useEffect, useState } from 'react';
import { CirclePlus, Plus, Settings2, SquarePen, Trash2, Unlink } from 'lucide-react';
import { setTool, useUi } from '../../app/store';
import { useScope } from '../../platform/scope';
import { execute, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { available, describeEnd, isRun, networkQuery, roleOf, serviceLabel, systemsOf, type NetworkPort, type NetworkSystem } from './network';
import { joinTargets } from './gas';
import { mepHooks } from './hooks';
import { setMep } from './prefs';
import { editSystem } from './edit';
import { roles, templates } from './network';
import { isCarrier } from './carriers/carriers';
import { DeviceRows, DeviceTypeRow } from './devices';
import { FrameRows } from './frames';
import { ElectricalRows } from './electrical';
import { PlumbingRows } from './plumbing';
import { AirRows } from './ventilation';
import { HeatRows } from './heating';

export function MepSection({ node }: { node: NodeDto }) {
  const version = useSession((s) => s.version);
  const nodes = useSession((s) => s.nodes);
  const systemId = typeof node.props.systemId === 'string' ? node.props.systemId : null;
  const system = systemId ? nodes.get(systemId) : undefined;
  const [net, setNet] = useState<NetworkSystem | null>(null);
  useEffect(() => {
    let live = true;
    if (!systemId) { setNet(null); return; }
    void networkQuery(systemId).then((r) => { if (live) setNet(r?.[0] ?? null); });
    return () => { live = false; };
  }, [systemId, version]);
  const run = isRun(node);
  const scope = useScope((s) => s.scope);
  const editing = !!systemId && scope?.id === systemId;
  const service = system ? String(system.props.service) : null;
  const adds = service ? (templates().find((t) => t.service === service)?.endpoints ?? []) : [];
  // "+ Radiator": the system opens for editing and the tool places one, joined to the network where it is clicked.
  const add = (roleId: string) => { if (!systemId) return; if (!editing) editSystem(systemId); setMep({ systemId }); setTool(toolForRole(roleId)); };
  const role = run ? null : roleOf(node);
  const me = run ? net?.runs.find((r) => r.id === node.id) : null;
  const ports = run ? [] : net?.nodes.find((n) => n.id === node.id)?.ports ?? [];
  // A node with an open port of another service joins that service's system by a run of its own (a heating system's gas boiler to the gas).
  const joins = run || !service ? [] : joinTargets(ports, service, systemsOf(nodes).map((s) => ({ id: s.id, name: s.name, service: String(s.props.service) })));
  return (
    <div className="layers">
      <dl className="fields">
        <dt>System</dt>
        <dd>
          <span className="row">
            <span>{system ? `${system.name} · ${serviceLabel(String(system.props.service))}` : '—'}</span>
            <button type="button" className="icon" title="Systems…" aria-label="Systems…" onClick={() => { if (systemId) setMep({ systemId }); useUi.setState({ dialog: 'mepSystems' }); }}><Settings2 size={14} /></button>
          </span>
        </dd>
        {role && <><dt>Role</dt><dd>{role.label}{role.duty != null && role.dutyUnit ? <span className="muted"> · {Number(node.props.duty ?? role.duty)} {role.dutyUnit}</span> : null}</dd></>}
        {!run && <DeviceTypeRow node={node} />}
        {!run && <DeviceRows node={node} />}
        {!run && <FrameRows node={node} />}
        {service === 'electrical' && <ElectricalRows node={node} />}
        {service !== 'electrical' && <PlumbingRows node={node} />}
        {(service === 'supplyAir' || service === 'extractAir') && <AirRows node={node} />}
        {service === 'heating' && <HeatRows node={node} />}
        {!run && ports.length > 0 && (
          <>
            <dt>Ports</dt>
            <dd>
              <ul className="plain">
                {ports.map((p) => (
                  <li key={p.key} data-port={p.key}>{p.key} <span className="muted">· {serviceLabel(p.service)} · {p.flow} · </span>{portState(p)}{p.many && <span className="muted" title="This port takes several runs, as a box takes several conduits"> · ⧉</span>}
                    {/* A port of the user's own (decisions 2325–2326): taken out here, from the node or from its type. */}
                    {p.source && p.source !== 'role' && (
                      <button type="button" className="icon mini" title={p.source === 'type' ? "Remove the port from the node's type (every node of it)" : 'Remove the port'} aria-label={p.source === 'type' ? "Remove the port from the node's type (every node of it)" : 'Remove the port'} disabled={!node.editable}
                        onClick={() => void execute('mep.removePort', { id: node.id, key: p.key })}><Trash2 size={11} /></button>
                    )}
                  </li>
                ))}
              </ul>
              <button type="button" className="btn small" data-mep-add-port disabled={!node.editable} title="Click a face of the node in 3D where the port goes: on its type when it has one, else on the node"
                onClick={() => setTool('mep.addPort')}><CirclePlus size={13} /> Add port</button>
            </dd>
          </>
        )}
        {run && me && (['start', 'end'] as const).map((end) => {
          const on = me[end];
          // An end on a node: the node's ports it may move to (free, or one taking several runs), its own among them (decision 2322).
          const choices = on && 'nodeId' in on ? (net?.nodes.find((n) => n.id === on.nodeId)?.ports ?? []).filter((p) => p.key === on.port || ((p.service === '*' || p.service === service) && available(p))) : [];
          return (
            <EndRow key={end} label={end === 'start' ? 'Start' : 'End'} text={describeEnd(on, nodes)} open={!on} disabled={!node.editable}
              port={on && 'nodeId' in on ? on.port : null} ports={choices}
              onPort={(port) => { if (on && 'nodeId' in on) void execute('mep.connect', { runId: node.id, end, to: { nodeId: on.nodeId, port } }); }}
              onDisconnect={() => void execute('mep.disconnect', { runId: node.id, end })} />
          );
        })}
        {run && node.type === 'IfcCableSegment' && (
          <>
            <dt>Carrier</dt>
            <dd>
              <select value={typeof node.props.carrier === 'string' ? node.props.carrier : ''} data-field="cable-carrier" disabled={!node.editable} title="The tray, trunking or conduit the cable lies in (its fill is shown on the carrier)"
                onChange={(e) => void execute('mep.setCableCarrier', { ids: [node.id], carrierId: e.target.value || null })}>
                <option value="">(none)</option>
                {[...nodes.values()].filter(isCarrier).sort((a, b) => a.name.localeCompare(b.name)).map((c) => <option key={c.id} value={c.id} data-no-i18n>{c.name}</option>)}
              </select>
            </dd>
          </>
        )}
      </dl>
      {systemId && (
        <div className="row" style={{ flexWrap: 'wrap', gap: 4, marginTop: 6 }}>
          {!editing && <button type="button" className="btn small" disabled={!node.editable} onClick={() => editSystem(systemId)}><SquarePen size={13} /> Edit system</button>}
          {run && mepHooks.runActions && <mepHooks.runActions node={node} />}
          {joins.map((s) => <button type="button" key={s.id} className="btn small" data-join-system={s.id} disabled={!node.editable} title="Joined to this system by a run of its own" onClick={() => void execute('mep.joinSystem', { systemId: s.id, nodeId: node.id })}><Plus size={13} /> {s.name}</button>)}
          {adds.map((r) => <button type="button" key={r} className="btn small" disabled={!node.editable} title={`Place a ${(roles().find((x) => x.id === r)?.label ?? r).toLowerCase()}, joined to the system where you click`} onClick={() => add(r)}><Plus size={13} /> {roles().find((x) => x.id === r)?.label ?? r}</button>)}
        </div>
      )}
      <p className="muted small">Nodes and runs take the system's defaults unless a value is set on them.</p>
    </div>
  );
}

/** A port's state in the list: open, connected, and how many runs when it takes several. */
function portState(p: NetworkPort) {
  const n = p.runs?.length ?? (p.taken ? 1 : 0);
  if (n === 0) return 'open';
  return <>connected{n > 1 && <span className="muted" data-no-i18n> ×{n}</span>}</>;
}

function EndRow({ label, text, open, disabled, port, ports, onPort, onDisconnect }: {
  label: string; text: string; open: boolean; disabled: boolean; port: string | null; ports: NetworkPort[]; onPort: (key: string) => void; onDisconnect: () => void;
}) {
  return (
    <>
      <dt>{label}</dt>
      <dd>
        <span className="row">
          <span className={open ? 'muted' : ''}>{text}</span>
          {port != null && ports.length > 1 && (
            <select value={port} data-field="run-port" disabled={disabled} title="The port of the node this end is on: another free one moves it there"
              onChange={(e) => onPort(e.target.value)}>
              {ports.map((p) => <option key={p.key} value={p.key} data-no-i18n>{p.key}</option>)}
            </select>
          )}
          {!open && <button type="button" className="icon" title="Disconnect" aria-label="Disconnect" disabled={disabled} onClick={onDisconnect}><Unlink size={13} /></button>}
        </span>
      </dd>
    </>
  );
}
