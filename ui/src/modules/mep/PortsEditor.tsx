/**
 * Ports of the user's own (forum chat #70, points 2 and 3; decisions 2325–2326): a node type's ports, placed once on the type, or a
 * node's own, as a list — each its key, service, flow, place in the node's frame (X across, Y to its back, Z up from its bottom),
 * the way it faces, its size and whether it takes several runs. Written whole with `mep.setPorts`; a port is also placed by a click
 * on the node's face in 3D (Add port).
 */

import { Trash2 } from 'lucide-react';
import { LengthField } from '../../shell/cells';
import { services } from './network';

export interface PortJson { key: string; service: string; flow: 'in' | 'out' | 'both'; at: [number, number, number]; dir: [number, number, number]; size?: number; many?: boolean }

/** The ways a port faces, in the node's frame. */
export const DIRS: [string, [number, number, number]][] = [
  ['Up', [0, 0, 1]], ['Down', [0, 0, -1]], ['Front', [0, -1, 0]], ['Back', [0, 1, 0]], ['Left', [-1, 0, 0]], ['Right', [1, 0, 0]],
];

const dirName = (d: [number, number, number]): string => DIRS.find(([, v]) => v.every((x, i) => Math.abs(x - d[i]) < 1e-3))?.[0] ?? '';

/** A free key for a new port: p1, p2… */
export const freeKey = (ports: PortJson[]): string => { for (let i = 1; ; i++) if (!ports.some((p) => p.key === `p${i}`)) return `p${i}`; };

export function PortsEditor({ ports, service, disabled, onChange }: { ports: PortJson[]; service: string; disabled?: boolean; onChange: (ports: PortJson[]) => void }) {
  const set = (i: number, patch: Partial<PortJson>) => onChange(ports.map((p, k) => (k === i ? { ...p, ...patch } : p)));
  const at = (p: PortJson, k: number, v: number | null) => { const a = [...p.at] as [number, number, number]; a[k] = v ?? 0; return a; };
  return (
    <div data-mep-ports-editor>
      <table className="grid small">
        <thead><tr><th>Key</th><th>Service</th><th>Flow</th><th>X</th><th>Y</th><th>Z</th><th>Faces</th><th>Size</th><th title="Takes several runs, as a box takes several conduits">⧉</th><th /></tr></thead>
        <tbody>
          {ports.map((p, i) => (
            <tr key={`${p.key}-${i}`} data-port-row={p.key}>
              <td><input defaultValue={p.key} data-no-i18n size={6} disabled={disabled} onBlur={(e) => { const k = e.target.value.trim(); if (k && k !== p.key) set(i, { key: k }); }} /></td>
              <td>
                <select value={p.service} disabled={disabled} onChange={(e) => set(i, { service: e.target.value })}>
                  {services().map((s) => <option key={s.id} value={s.id}>{s.label}</option>)}
                  <option value="*">Any</option>
                </select>
              </td>
              <td>
                <select value={p.flow} disabled={disabled} onChange={(e) => set(i, { flow: e.target.value as PortJson['flow'] })}>
                  <option value="in">In</option><option value="out">Out</option><option value="both">Both</option>
                </select>
              </td>
              {[0, 1, 2].map((k) => <td key={k}><LengthField metres={p.at[k]} readOnly={disabled} onCommit={(v) => set(i, { at: at(p, k, v) })} noUnit /></td>)}
              <td>
                <select value={dirName(p.dir)} disabled={disabled} onChange={(e) => { const d = DIRS.find(([n]) => n === e.target.value); if (d) set(i, { dir: d[1] }); }}>
                  {!dirName(p.dir) && <option value="">Its face</option>}
                  {DIRS.map(([n]) => <option key={n} value={n}>{n}</option>)}
                </select>
              </td>
              <td><LengthField metres={p.size ?? null} placeholder="System" min={0} readOnly={disabled} onCommit={(v) => set(i, { size: v ?? 0 })} noUnit /></td>
              <td><input type="checkbox" checked={p.many ?? p.service === 'electrical'} disabled={disabled} onChange={(e) => set(i, { many: e.target.checked })} /></td>
              <td><button type="button" className="icon" title="Remove the port" aria-label="Remove the port" disabled={disabled} onClick={() => onChange(ports.filter((_, k) => k !== i))}><Trash2 size={12} /></button></td>
            </tr>
          ))}
        </tbody>
      </table>
      <button type="button" className="btn small" data-add-port-row disabled={disabled}
        onClick={() => onChange([...ports, { key: freeKey(ports), service, flow: 'both', at: [0, 0, 0], dir: [0, 0, 1] }])}>+ Port</button>
    </div>
  );
}
