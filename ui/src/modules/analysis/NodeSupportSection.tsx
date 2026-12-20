/** A placed node support's properties: its preset, the six degrees of freedom in global axes (Held, Free or Spring with k), compression only, the node it resolved to and the physical support it overrides. */

import { useEffect, useState } from 'react';
import type { NodeDto } from '../../engine/protocol';
import { execute } from '../../engine/session';
import { select } from '../../app/store';
import { DOF_NAMES, DOF_STATES, DOF_UNITS, SUPPORT_PRESETS, heldCount, kindOf, ownSupport, parseStiffness, presetOfKind, withDofState, useSupportsData, type DofState, type SupportPreset } from './nodeSupports';

function StiffnessField({ label, unit, value, test, onApply }: {
  label: string; unit: string; value: number | null; test: string; onApply: (v: number | null) => void;
}) {
  const [text, setText] = useState(value == null ? '' : String(value));
  useEffect(() => { setText(value == null ? '' : String(value)); }, [value]);
  const apply = () => {
    const v = parseStiffness(text);
    // A spring needs a positive stiffness: an emptied or invalid field goes back to the value it had.
    if (v == null) { setText(value == null ? '' : String(value)); return; }
    if (v !== value) onApply(v);
  };
  return (
    <input aria-label={label} data-testid={test} style={{ width: 84 }} value={text} placeholder="k"
      title={unit} onChange={(e) => setText(e.target.value)} onBlur={apply} onKeyDown={(e) => { if (e.key === 'Enter') apply(); }} />
  );
}

export function NodeSupportSection({ node }: { node: NodeDto }) {
  const data = useSupportsData(true);
  const placed = data?.supports.find((s) => s.id === node.id) ?? null;
  const own = ownSupport(node.props);
  // Edit the values on the entity itself: the diff updates node.props before analysis.supports requeries, so a
  // cached answer from the previous revision would otherwise restore the previous value on the next edit.
  const hasOwn = node.props.appliedCondition != null;
  const dofs = hasOwn ? own.dofs : placed?.dofs ?? own.dofs;
  const springs = hasOwn ? own.springs : placed?.springs ?? own.springs;
  const compressionOnly = hasOwn ? own.compressionOnly : placed?.compressionOnly ?? own.compressionOnly;
  const kind = kindOf(dofs, springs);
  const shownPreset: SupportPreset = presetOfKind(kind);
  const set = (args: Record<string, unknown>) => void execute('analysis.setNodeSupport', { id: node.id, ...args });
  const changePreset = (p: SupportPreset) => set({ preset: p });
  const changeDof = (i: number, state: DofState) => {
    const next = withDofState(dofs, springs, i, state);
    set({ dofs: next.dofs, springs: next.springs });
  };
  const changeK = (i: number, v: number | null) => {
    const next = springs.slice();
    next[i] = v;
    set({ dofs, springs: next.map((x, j) => (dofs[j] === 'spring' ? x : null)) });
  };
  return (
    <div data-testid="node-support-section" data-i18n-ctx="support">
      <p className="row small" data-testid="node-support-status">
        <b>Placed</b>
        <span className="muted" data-no-i18n>· {node.name}</span>
      </p>
      <label className="row small">
        <span style={{ minWidth: 52 }}>Preset</span>
        <select aria-label="Preset" data-testid="node-support-preset" value={shownPreset} onChange={(e) => changePreset(e.target.value as SupportPreset)}>
          {SUPPORT_PRESETS.map((p) => <option key={p.id} value={p.id}>{p.label}</option>)}
        </select>
      </label>
      {placed?.conflict && (
        <p className="warn-text small" data-testid="node-support-conflict">Conflict: another placed support resolves to the same node; the analysis refuses to run. Delete or move one of them.</p>
      )}
      {placed?.detached && (
        <p className="warn-text small" data-testid="node-support-detached">Detached: no analysis node is within 1 cm of its anchor; the analysis refuses to run. Move it onto a node or delete it.</p>
      )}
      {placed && !placed.detached && placed.node && (
        <p className="muted small" data-testid="node-support-node">
          <span>Node</span> <span data-no-i18n>{placed.node}{placed.nodeAt ? ` · (${placed.nodeAt.map((x) => Math.round(x * 1000) / 1000).join(', ')}) m` : ''}</span>
        </p>
      )}
      {placed?.overrides && (
        <p className="small" data-testid="node-support-overrides">
          <span>Overrides</span> <span data-no-i18n>{placed.overrides}</span>
        </p>
      )}
      <table className="standards-table" data-testid="node-support-dofs">
        <thead><tr><th>DOF</th><th>State</th><th>Stiffness</th></tr></thead>
        <tbody>
          {DOF_NAMES.map((name, i) => (
            <tr key={name}>
              <td data-no-i18n>{name}</td>
              <td>
                <select aria-label={name} data-testid={`node-support-${name}-state`} value={dofs[i]} onChange={(e) => changeDof(i, e.target.value as DofState)}>
                  {DOF_STATES.map((s) => <option key={s.id} value={s.id}>{s.label}</option>)}
                </select>
              </td>
              <td>
                {dofs[i] === 'spring'
                  ? <StiffnessField label={name} unit={DOF_UNITS[i]!} value={springs[i] ?? null} test={`node-support-${name}-k`} onApply={(v) => changeK(i, v)} />
                  : <span className="muted small">—</span>}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
      <p className="small" data-testid="node-support-held">{heldCount(dofs)} of 6 held</p>
      <label className="row small" title="A support that would pull lifts off the node, free there: each combination is solved again without it">
        <input type="checkbox" data-testid="node-support-compression-only" checked={compressionOnly}
          onChange={(e) => set({ compressionOnly: e.target.checked })} />
        <span>Compression only (lifts)</span>
      </label>
      <div className="row">
        <button type="button" className="btn mini" data-testid="node-support-delete" onClick={() => void execute('element.delete', { ids: [node.id] }).then(() => select(null))}>Remove support</button>
      </div>
      <p className="muted small">A placed support owns the node&apos;s six degrees of freedom in global axes; derived ground springs (Winkler, piles) stay under it. Indicative: the engineer&apos;s own to give.</p>
    </div>
  );
}
