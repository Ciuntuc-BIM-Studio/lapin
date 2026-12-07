/**
 * Device types… (forum topic 329, S3, decision 1507): the project's light, switch and outlet types — a new one from a kind,
 * a duplicate — each with its mounting, size, default height, flush box, gangs, power and, optionally, a symbol of the
 * user's own (Drafting → Save as symbol) drawing it on plans instead of its set's.
 */

import { useEffect, useState } from 'react';
import { Copy, Plus, X } from 'lucide-react';
import { useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { backdropClose } from '../../shell/Dialog';
import { LengthField } from '../../shell/cells';
import { listSymbols } from '../core/symbols/symbols';
import { create } from 'zustand';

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
  useEffect(() => {
    let live = true;
    void listSymbols(false).then((l) => { if (live) setSymbols(l.items.filter((s) => !s.builtin).map((s) => ({ id: s.id, name: s.name }))); });
    return () => { live = false; };
  }, [version]);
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
        <header className="dialog-head"><span className="panel-title">Device types</span><button type="button" className="icon" onClick={close} title="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <div className="row" style={{ gap: 6, flexWrap: 'wrap' }}>
            <select data-field="device-type" value={chosen?.id ?? ''} onChange={(e) => useDeviceTypesDialog.setState({ typeId: e.target.value })}>
              {types.map((t) => <option key={t.id} value={t.id} data-no-i18n>{t.name}</option>)}
            </select>
            {chosen && <button type="button" className="btn small" onClick={() => void execute('mep.duplicateDeviceType', { id: chosen.id }).then(made)}><Copy size={13} /> Duplicate</button>}
            <select value={kind} data-field="device-kind" title="The kind of a new type" onChange={(e) => setKind(e.target.value)}>
              {deviceKinds().map((k) => <option key={k.key} value={k.key}>{k.label}</option>)}
            </select>
            <button type="button" className="btn small" data-new-device-type onClick={() => void execute('mep.createDeviceType', { kind }).then(made)}><Plus size={13} /> New type</button>
          </div>
          {chosen && (
            <dl className="fields" data-device-type={chosen.id}>
              <dt>Name</dt>
              <dd><input defaultValue={chosen.name} key={chosen.id} data-no-i18n style={{ width: '100%' }} onBlur={(e) => { if (e.target.value.trim() && e.target.value !== chosen.name) void execute('mep.updateDeviceType', { id: chosen.id, name: e.target.value }); }} /></dd>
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
          <p className="muted small">A device's own value wins over its type's. Lapin's types are indicative.</p>
        </div>
      </div>
    </div>
  );
}
