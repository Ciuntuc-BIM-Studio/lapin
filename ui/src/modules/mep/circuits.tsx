/**
 * Electrical circuits as records of their own (forum topic 451, post 7; docs/plan-mep-circuits.md, decisions 3696–3700): a run lists
 * the circuits it carries (several, any system's), a device or a box its circuit, a circuit its own data, results, system and board;
 * MEP → Circuits… creates, renames, moves to another system and deletes them. What the engine works out (mep.electricalOf) is read
 * here; nothing is computed in the interface.
 */

import { useEffect, useState } from 'react';
import { Cable, Plus, Trash2, X } from 'lucide-react';
import type { NodeDto } from '../../engine/protocol';
import type { ToolDef } from '../../platform/module';
import { useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { Cell } from '../../shell/cells';
import { backdropClose } from '../../shell/Dialog';
import { systemsOf } from './network';
import { setMep, useMep } from './prefs';
import { t, useLang } from '../../i18n';

export const CIRCUIT_CLASS = 'IfcDistributionCircuit';

export const isCircuit = (n: NodeDto | undefined): boolean => n?.type === CIRCUIT_CLASS;

/** The project's circuit records, by name (natural order: C2 before C10). */
export const circuitsOf = (nodes: Map<string, NodeDto>): NodeDto[] =>
  [...nodes.values()].filter(isCircuit).sort((a, b) => a.name.localeCompare(b.name, undefined, { numeric: true }));

/** The circuits a run lists (as written; a deleted one left out). */
export function runCircuitIds(run: NodeDto, nodes: Map<string, NodeDto>): string[] {
  const ids = Array.isArray(run.props.circuits) ? (run.props.circuits as unknown[]).filter((x): x is string => typeof x === 'string') : [];
  return [...new Set(ids)].filter((id) => isCircuit(nodes.get(id)));
}

/** The circuits a run may take: every record it does not carry yet, those of its own system first. */
export function circuitChoices(run: NodeDto, nodes: Map<string, NodeDto>): NodeDto[] {
  const on = new Set(runCircuitIds(run, nodes));
  const system = typeof run.props.systemId === 'string' ? run.props.systemId : null;
  const free = circuitsOf(nodes).filter((c) => !on.has(c.id));
  return [...free.filter((c) => c.props.systemId === system), ...free.filter((c) => c.props.systemId !== system)];
}

/** A circuit's name with its system's when that is not the run's ("Oven · Kitchen"). */
export function circuitLabel(c: NodeDto, nodes: Map<string, NodeDto>, systemId?: string | null): string {
  const sys = typeof c.props.systemId === 'string' ? nodes.get(c.props.systemId) : undefined;
  return sys && sys.id !== systemId ? `${c.name} · ${sys.name}` : c.name;
}

/** The next free name as the engine makes it, for the placeholder: C1, C2… */
export function nextCircuitName(nodes: Map<string, NodeDto>): string {
  const taken = new Set(circuitsOf(nodes).map((c) => c.name.toLowerCase()));
  for (let i = 1; ; i++) if (!taken.has(`c${i}`)) return `C${i}`;
}

const select = (id: string) => useUi.setState({ selected: [id], selection: id });

/** One circuit on a run, as Properties lists it: its name, the current it carries here and the drop at the run's end. */
export interface RunCircuitInfo {
  circuit: { id: string; name: string; record?: boolean; current: number; dropPercent: number; ok: boolean; cableOk: boolean };
  run: { current: number; drop: number; dropAtEnd: number; length: number };
  board: string;
}

/**
 * A run's circuits in Properties: each (selected by its name; a derived one made a circuit of its own; a record taken off the run),
 * and one more added: an existing circuit, or a new one in the run's system.
 */
export function RunCircuitsRows({ node, circuits }: { node: NodeDto; circuits: RunCircuitInfo[] }) {
  useLang((s) => s.lang);
  const nodes = useSession((s) => s.nodes);
  const ro = !node.editable;
  const choices = circuitChoices(node, nodes);
  const systemId = typeof node.props.systemId === 'string' ? node.props.systemId : null;
  const add = (value: string) => {
    if (!value) return;
    if (value === '+new') void execute('mep.createCircuit', { systemId, ids: [node.id] });
    else void execute('mep.assignCircuit', { circuitId: value, ids: [node.id] });
  };
  // A circuit the run lists that the calculation does not reach from a board still shows, by its name.
  const listed = runCircuitIds(node, nodes).filter((id) => !circuits.some((c) => c.circuit.id === id));
  return (
    <>
      <dt title="The electrical circuits this run carries: each its own cable, load and voltage drop along its own runs">Circuits</dt>
      <dd data-mep-run-circuits className="wide">
        <ul className="plain">
          {circuits.map((c) => (
            <li key={c.circuit.id} className={c.circuit.ok && c.circuit.cableOk ? 'small' : 'small warn'} data-circuit={c.circuit.id}>
              <button type="button" className="link" data-no-i18n onClick={() => select(c.circuit.id)}>{c.circuit.name}</button>
              <span data-no-i18n> · {fmt1(c.run.current)} A · ΔU {fmt1(c.circuit.dropPercent, 2)} %{c.board ? ` · ${c.board}` : ''}</span>
              {c.circuit.record
                ? <button type="button" className="icon mini" title="Remove the circuit from this run" aria-label="Remove the circuit from this run" disabled={ro} onClick={() => void execute('mep.unassignCircuit', { circuitId: c.circuit.id, ids: [node.id] })}><X size={11} /></button>
                : <button type="button" className="btn small" title="This run leaves a board and starts a circuit worked out from it: make it a circuit of its own, its data and GlobalId kept" disabled={ro}
                  data-mep-make-circuit onClick={() => void execute('mep.createCircuit', { fromRunId: c.circuit.id })}>Make it a circuit</button>}
            </li>
          ))}
          {listed.map((id) => (
            <li key={id} className="small muted" data-circuit={id}>
              <button type="button" className="link" data-no-i18n onClick={() => select(id)}>{nodes.get(id)?.name ?? id}</button>
              <span data-no-i18n> · </span><span>not reached from a board</span>
              <button type="button" className="icon mini" title="Remove the circuit from this run" aria-label="Remove the circuit from this run" disabled={ro} onClick={() => void execute('mep.unassignCircuit', { circuitId: id, ids: [node.id] })}><X size={11} /></button>
            </li>
          ))}
          {circuits.length === 0 && listed.length === 0 && <li className="small muted">on no circuit</li>}
        </ul>
        <select value="" disabled={ro} data-testid="mep-run-add-circuit" onChange={(e) => add(e.target.value)} title="The run carries one more circuit">
          <option value="">Add a circuit…</option>
          {choices.map((c) => <option key={c.id} value={c.id} data-no-i18n>{circuitLabel(c, nodes, systemId)}</option>)}
          <option value="+new">New circuit</option>
        </select>
      </dd>
    </>
  );
}

/** A device's, a box's or a node's circuit in Properties: the one assigned (a box's devices take the box's), chosen or taken off. */
export function LoadCircuitRow({ node, assigned }: { node: NodeDto; assigned: string | null }) {
  const nodes = useSession((s) => s.nodes);
  const own = typeof node.props.circuitId === 'string' && isCircuit(nodes.get(node.props.circuitId)) ? node.props.circuitId : null;
  const systemId = typeof node.props.systemId === 'string' ? node.props.systemId : null;
  const circuits = circuitsOf(nodes);
  const change = (value: string) => {
    if (value === '+new') void execute('mep.createCircuit', { systemId, ids: [node.id] });
    else if (value) void execute('mep.assignCircuit', { circuitId: value, ids: [node.id] });
    else void execute('mep.unassignCircuit', { ids: [node.id] });
  };
  return (
    <>
      <dt title="The circuit this device is on: its load counts in that circuit's. Empty: the circuit whose runs alone reach it, if one does">Assigned circuit</dt>
      <dd>
        <span className="row">
          <select value={own ?? ''} disabled={!node.editable} data-testid="mep-load-circuit" onChange={(e) => change(e.target.value)}>
            <option value="">{assigned && !own ? `(${nodes.get(assigned)?.name ?? '—'})` : '—'}</option>
            {circuits.map((c) => <option key={c.id} value={c.id} data-no-i18n>{circuitLabel(c, nodes, systemId)}</option>)}
            <option value="+new">New circuit</option>
          </select>
          {own && <button type="button" className="icon mini" title="Select the circuit" aria-label="Select the circuit" onClick={() => select(own)}><Cable size={11} /></button>}
        </span>
      </dd>
    </>
  );
}

const fmt1 = (v: number, digits = 1): string => (Math.round(v * 10 ** digits) / 10 ** digits).toString();

/** A circuit's row in MEP → Circuits…: what the query says of it. */
interface CircuitRow { id: string; name: string; systemId: string | null; boardId: string | null; ownBoard: string | null; runs: string[]; devices: string[] }

/** MEP → Circuits…: every circuit record by its system; created, renamed, moved to another system, selected, deleted. */
export function CircuitsDialog() {
  useLang((s) => s.lang);
  const version = useSession((s) => s.version);
  const nodes = useSession((s) => s.nodes);
  const current = useMep((s) => s.systemId);
  const systems = systemsOf(nodes).filter((s) => s.props.service === 'electrical');
  const systemId = systems.find((s) => s.id === current)?.id ?? systems[0]?.id ?? null;
  const [rows, setRows] = useState<CircuitRow[]>([]);
  const [name, setName] = useState('');
  useEffect(() => {
    let live = true;
    void query<CircuitRow[]>('mep.circuits').then((r) => { if (live && r) setRows(r); });
    return () => { live = false; };
  }, [version]);
  const close = () => useUi.setState({ dialog: null });
  const create = async () => {
    if (!systemId) return;
    await execute('mep.createCircuit', { systemId, ...(name.trim() ? { name: name.trim() } : {}) });
    setName('');
  };
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog wide" role="dialog" aria-label="Circuits" data-dialog="mep-circuits" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Circuits</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          {systems.length === 0 && <p className="muted">The project has no electrical system yet.</p>}
          {systems.length > 0 && (
            <>
              <table className="grid">
                <thead><tr><th>Name</th><th>System</th><th>Distribution board</th><th>Runs</th><th>Devices</th><th /></tr></thead>
                <tbody>
                  {rows.map((c) => (
                    <tr key={c.id} data-circuit={c.id}>
                      <td><Cell value={c.name} onCommit={(v) => { const x = v.trim(); if (!x) return false; if (x !== c.name) void execute('mep.setCircuit', { circuitId: c.id, name: x }); }} /></td>
                      <td>
                        <select value={c.systemId ?? ''} onChange={(e) => void execute('mep.moveCircuit', { circuitId: c.id, systemId: e.target.value })} title="The electrical system the circuit belongs to">
                          {systems.map((s) => <option key={s.id} value={s.id} data-no-i18n>{s.name}</option>)}
                        </select>
                      </td>
                      <td data-no-i18n>{c.boardId ? nodes.get(c.boardId)?.name ?? '' : '—'}</td>
                      <td className="num">{c.runs.length}</td>
                      <td className="num">{c.devices.length}</td>
                      <td>
                        <span className="row">
                          <button type="button" className="btn small" onClick={() => { select(c.id); close(); }}>Select</button>
                          <button type="button" className="icon mini" title="Delete the circuit: its runs and devices let go of it" aria-label="Delete the circuit: its runs and devices let go of it" onClick={() => void execute('mep.deleteCircuit', { id: c.id })}><Trash2 size={12} /></button>
                        </span>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
              {rows.length === 0 && <p className="muted small">No circuit yet: runs leaving a board start circuits worked out from them until you make circuits of your own.</p>}
              <div className="row" style={{ marginTop: 8, gap: 6 }}>
                <input type="text" value={name} placeholder={nextCircuitName(nodes)} data-no-i18n data-testid="mep-new-circuit-name" onChange={(e) => setName(e.target.value)} />
                {systems.length > 1 && (
                  <select value={systemId ?? ''} onChange={(e) => setMep({ systemId: e.target.value })}>
                    {systems.map((s) => <option key={s.id} value={s.id} data-no-i18n>{s.name}</option>)}
                  </select>
                )}
                <button type="button" className="btn small" data-testid="mep-new-circuit" onClick={() => void create()}><Plus size={13} /> New circuit</button>
              </div>
              <p className="muted small">A system holds several circuits; a run carries several. Give runs and devices their circuits in their properties: a circuit's length is its runs', its load its devices'.</p>
            </>
          )}
        </div>
      </div>
    </div>
  );
}

export const circuitsTool: ToolDef = {
  id: 'mep.circuits', label: 'Circuits…', icon: Cable,
  tooltip: 'The electrical circuits: create, rename, move to another system, delete',
  run: () => useUi.setState({ dialog: 'mepCircuits' }),
};

/** The words a circuit's own Properties show for its board choice: its own, the one its runs reach, or none. */
export function boardText(own: string | null, reached: string | null, nodes: Map<string, NodeDto>): string {
  if (own) return nodes.get(own)?.name ?? own;
  if (reached) return `${nodes.get(reached)?.name ?? reached} (${t('by its runs')})`;
  return t('none');
}
