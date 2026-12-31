/**
 * Device types… (forum topic 329, S3, decision 1507): the project's light, switch and outlet types — a new one from a kind,
 * a duplicate — each with its mounting, size, default height, flush box, gangs, power and, optionally, a symbol of the
 * user's own (Drafting → Save as symbol) drawing it on plans instead of its set's.
 */

import { useEffect, useState } from 'react';
import { Copy, Plus, Puzzle, Trash2, X } from 'lucide-react';
import { useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { roles } from './network';
import { PortsEditor, type PortJson } from './PortsEditor';
import { backdropClose } from '../../shell/Dialog';
import { LengthField } from '../../shell/cells';
import { listSymbols } from '../core/symbols/symbols';
import { create } from 'zustand';
import type { NodeDto } from '../../engine/protocol';
import { confirmAction, phrase } from '../../shell/prompts';

export interface DeviceKindInfo { key: string; label: string; role: string; mounting: string; spec: Record<string, unknown> }
export const deviceKinds = (): DeviceKindInfo[] => (useSession.getState().info?.catalogs['mep.deviceKinds'] as unknown as DeviceKindInfo[] | undefined) ?? [];
export const TYPE_CLASS = 'LapinDeviceType';

/** The type the dialog shows (set by Edit type from a device). */
export const useDeviceTypesDialog = create<{ typeId: string | null }>(() => ({ typeId: null }));

export function DeviceTypesDialog() {
  const nodes = useSession((s) => s.nodes);
  const version = useSession((s) => s.version);
  const typeId = useDeviceTypesDialog((s) => s.typeId);
  const [symbols, setSymbols] = useState<{ id: string; name: string }[]>([]);
  const [kind, setKind] = useState('socket');
  const [role, setRole] = useState('panel');
  const [parts, setParts] = useState<{ id: string; name: string }[]>([]);
  const [partId, setPartId] = useState('');
  useEffect(() => {
    let live = true;
    void listSymbols(false).then((l) => { if (live) setSymbols(l.items.filter((s) => !s.builtin).map((s) => ({ id: s.id, name: s.name }))); });
    // The Parts editor's parts (Studio): one becomes a node's body (decision 2324). Without Studio, none.
    void query<{ parts: { id: string; name: string; def: unknown }[] }>('studio.parts', {}).then((r) => { if (live) setParts((r?.parts ?? []).filter((x) => x.def).map((x) => ({ id: x.id, name: x.name }))); }).catch(() => { if (live) setParts([]); });
    return () => { live = false; };
  }, [version]);
  const nodeRoles = roles().filter((r) => r.kind !== 'rise');
  const types = [...nodes.values()].filter((n) => n.type === TYPE_CLASS).sort((a, b) => a.name.localeCompare(b.name));
  const chosen = types.find((t) => t.id === typeId) ?? types[0];
  const spec = (chosen?.props.spec ?? {}) as Record<string, unknown>;
  const close = () => useUi.setState({ dialog: null });
  const set = (patch: Record<string, unknown>) => { if (chosen) void execute('mep.updateDeviceType', { id: chosen.id, spec: patch }); };
  const made = (r: unknown) => { const id = (r as { id?: string } | null)?.id; if (id) useDeviceTypesDialog.setState({ typeId: id }); };
  const num = (k: string) => (typeof spec[k] === 'number' ? (spec[k] as number) : null);
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog wide" role="dialog" aria-label="Device types" data-dialog="mep-device-types" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Device types</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <div className="row" style={{ gap: 6, flexWrap: 'wrap' }}>
            <select data-field="device-type" value={chosen?.id ?? ''} onChange={(e) => useDeviceTypesDialog.setState({ typeId: e.target.value })}>
              {types.map((t) => <option key={t.id} value={t.id} data-no-i18n>{t.name}</option>)}
            </select>
            {chosen && <button type="button" className="btn small" onClick={() => void execute('mep.duplicateDeviceType', { id: chosen.id }).then(made)}><Copy size={13} /> Duplicate</button>}
            {chosen && <DeleteType type={chosen} types={types} />}
            <select value={kind} data-field="device-kind" title="The kind of a new type" onChange={(e) => setKind(e.target.value)}>
              {deviceKinds().map((k) => <option key={k.key} value={k.key}>{k.label}</option>)}
            </select>
            {kind === 'node' && (
              <select value={role} data-field="device-role" title="What the node is: its IFC class and its part in its system" onChange={(e) => setRole(e.target.value)}>
                {nodeRoles.map((r) => <option key={r.id} value={r.id}>{r.label}</option>)}
              </select>
            )}
            <button type="button" className="btn small" data-new-device-type onClick={() => void execute('mep.createDeviceType', kind === 'node' ? { kind, spec: { role } } : { kind }).then(made)}><Plus size={13} /> New type</button>
          </div>
          {parts.length > 0 && (
            <div className="row" style={{ gap: 6, flexWrap: 'wrap', marginTop: 6 }} data-node-from-part>
              <span className="muted small">From a part</span>
              <select value={partId} data-field="device-part-source" title="A part made in the Parts editor: its body, the node's" onChange={(e) => setPartId(e.target.value)}>
                <option value="">Part…</option>
                {parts.map((p) => <option key={p.id} value={p.id} data-no-i18n>{p.name}</option>)}
              </select>
              <select value={role} data-field="device-part-role" title="What the node is: its IFC class and its part in its system" onChange={(e) => setRole(e.target.value)}>
                {nodeRoles.map((r) => <option key={r.id} value={r.id}>{r.label}</option>)}
              </select>
              <button type="button" className="btn small" disabled={!partId} data-node-type-from-part onClick={() => void execute('mep.deviceTypeFromPart', { partId, role }).then(made)}><Puzzle size={13} /> New node type</button>
            </div>
          )}
          {chosen && (
            <dl className="fields" data-device-type={chosen.id}>
              <dt>Type name</dt>
              <dd><input defaultValue={chosen.name} key={chosen.id} data-no-i18n style={{ width: '100%' }} onBlur={(e) => { if (e.target.value.trim() && e.target.value !== chosen.name) void execute('mep.updateDeviceType', { id: chosen.id, name: e.target.value }); }} /></dd>
              {spec.kind === 'node' && <><dt>Role</dt><dd>{roles().find((r) => r.id === spec.role)?.label ?? String(spec.role ?? '')}</dd></>}
              <dt title="A part made in the Parts editor drawn as the body; none: the kind's">Body</dt>
              <dd>
                <select value={String(spec.part ?? '')} data-field="device-part" onChange={(e) => set({ part: e.target.value || null })}>
                  <option value="">The kind's</option>
                  {parts.map((p) => <option key={p.id} value={p.id} data-no-i18n>{p.name}</option>)}
                </select>
              </dd>
              <dt>Mounted on</dt>
              <dd>
                <select value={String(spec.mounting ?? 'wall')} onChange={(e) => set({ mounting: e.target.value })}>
                  <option value="wall">Wall</option><option value="ceiling">Ceiling</option><option value="floor">Floor</option>
                </select>
              </dd>
              <dt>Width</dt><dd><LengthField metres={num('width')} min={0.005} onCommit={(v) => { if (v != null) set({ width: v }); }} /></dd>
              <dt>Depth</dt><dd><LengthField metres={num('depth')} min={0.005} onCommit={(v) => { if (v != null) set({ depth: v }); }} /></dd>
              <dt>Height</dt><dd><LengthField metres={num('height')} min={0.005} onCommit={(v) => { if (v != null) set({ height: v }); }} /></dd>
              <dt>Mounting height</dt><dd><LengthField metres={num('mount')} onCommit={(v) => { if (v != null) set({ mount: v }); }} /></dd>
              <dt>Height from</dt>
              <dd>
                <select value={String(spec.mountFrom ?? 'floor')} onChange={(e) => set({ mountFrom: e.target.value })}>
                  <option value="floor">Finished floor</option><option value="level">Storey level</option>
                </select>
              </dd>
              <dt>Flush box</dt><dd><input type="checkbox" checked={spec.recess === true} onChange={(e) => set({ recess: e.target.checked })} /></dd>
              <dt>Gangs</dt><dd><input type="number" min={1} max={4} value={Number(spec.gangs ?? 1)} onChange={(e) => set({ gangs: Math.max(1, Math.min(4, Number(e.target.value) || 1)) })} /></dd>
              <dt>Power (W)</dt><dd><input type="number" min={0} value={Number(spec.power ?? 0)} onChange={(e) => set({ power: Math.max(0, Number(e.target.value) || 0) })} /></dd>
              <dt title="A symbol of your own (Drafting → Save as symbol) drawing this type on plans; none: the project's MEP symbols">Symbol</dt>
              <dd>
                <select value={String(spec.symbol ?? '')} data-field="device-symbol" onChange={(e) => set({ symbol: e.target.value || null })}>
                  <option value="">MEP symbols</option>
                  {symbols.map((s) => <option key={s.id} value={s.id} data-no-i18n>{s.name}</option>)}
                </select>
              </dd>
            </dl>
          )}
          {chosen && <TypePorts type={chosen.id} spec={spec} />}
          <p className="muted small">A device's own value wins over its type's. Lapin's types are indicative. A port is also placed by a click on a device's face in 3D (MEP → Add port).</p>
        </div>
      </div>
    </div>
  );
}

/** How many devices are of a type. */
export const typeUses = (relations: Iterable<{ class: string; relating: string; related: string[] }>, typeId: string): number => {
  let n = 0;
  for (const r of relations) if (r.class === 'IfcRelDefinesByType' && r.relating === typeId) n += r.related.length;
  return n;
};

/** The role a type's devices are (a custom node's own, else its kind's). */
export const roleOfType = (t: NodeDto): string | undefined => {
  const spec = (t.props.spec ?? {}) as Record<string, unknown>;
  return spec.kind === 'node' ? String(spec.role ?? '') : deviceKinds().find((k) => k.key === spec.kind)?.role;
};

/**
 * Delete a type made by mistake (forum topic 451, item 3): one nothing uses goes after a confirmation; one in use asks for a type
 * of its role to take its devices, then goes, one undo step.
 */
function DeleteType({ type, types }: { type: NodeDto; types: NodeDto[] }) {
  const relations = useSession((s) => s.relations);
  const used = typeUses(relations.values(), type.id);
  const role = roleOfType(type);
  const others = types.filter((x) => x.id !== type.id && roleOfType(x) === role);
  const [asking, setAsking] = useState(false);
  const [into, setInto] = useState('');
  useEffect(() => { setAsking(false); setInto(''); }, [type.id]);
  const gone = () => useDeviceTypesDialog.setState({ typeId: null });
  const remove = async () => {
    if (used > 0) { setAsking(true); return; }
    if (!(await confirmAction('Delete the type „{name}”? Undo brings it back.', { name: type.name }))) return;
    await execute('mep.deleteDeviceType', { id: type.id });
    if (!useSession.getState().error) gone();
  };
  const replace = async () => {
    if (!into) return;
    await execute('mep.deleteDeviceType', { id: type.id, replaceWith: into });
    if (!useSession.getState().error) { setAsking(false); useDeviceTypesDialog.setState({ typeId: into }); }
  };
  return (
    <>
      <button type="button" className="btn small" data-delete-device-type title="Delete the type: one in use asks for a type to take its devices" onClick={() => void remove()}><Trash2 size={13} /> Delete</button>
      {asking && (
        <span className="row" style={{ gap: 6 }} data-replace-device-type>
          <span className="muted small">{phrase('Used by {n} devices. Replace with', { n: used })}</span>
          <select value={into} data-field="device-type-replace" onChange={(e) => setInto(e.target.value)}>
            <option value="">A type of the same role…</option>
            {others.map((x) => <option key={x.id} value={x.id} data-no-i18n>{x.name}</option>)}
          </select>
          <button type="button" className="btn small" disabled={!into} data-confirm-replace onClick={() => void replace()}>Replace and delete</button>
          <button type="button" className="btn small" onClick={() => setAsking(false)}>Cancel</button>
          {others.length === 0 && <span className="muted small">No other type of its role: make one (New type or Duplicate) first.</span>}
        </span>
      )}
    </>
  );
}

/** A type's ports (decision 2325): its own list, edited, or its role's until it takes its own. */
function TypePorts({ type, spec }: { type: string; spec: Record<string, unknown> }) {
  const role = roles().find((r) => r.id === (spec.kind === 'node' ? spec.role : deviceKinds().find((k) => k.key === spec.kind)?.role));
  const own = Array.isArray(spec.ports) ? (spec.ports as unknown as PortJson[]) : null;
  const service = role?.services.find((x) => x !== '*') ?? 'electrical';
  const write = (ports: PortJson[] | null) => void execute('mep.setPorts', { id: type, ports });
  const fromRole = (): PortJson[] => (role?.ports ?? []).map((p) => ({ key: p.key, service: p.service, flow: p.flow, at: p.at ?? [0, 0, 0], dir: p.dir ?? [0, 0, 1], size: p.size ?? 0, many: p.many ?? false }));
  return (
    <div style={{ marginTop: 8 }} data-type-ports={type}>
      <div className="row" style={{ gap: 6 }}>
        <span className="panel-title">Ports</span>
        {own
          ? <button type="button" className="btn small" title="Back to the role's ports; the runs on a port gone let go of it" onClick={() => write(null)}>The role's</button>
          : <button type="button" className="btn small" data-own-ports title="This type's own ports, starting from its role's" onClick={() => write(fromRole())}>Own ports</button>}
      </div>
      {own ? <PortsEditor ports={own} service={service} onChange={write} /> : <p className="muted small"><span>The role's</span> <span data-no-i18n>· {(role?.ports ?? []).map((p) => p.key).join(', ')}</span></p>}
    </div>
  );
}
