/**
 * Drafting layers: their colour, pen width, line type, whether they show and can be edited; a new one, renaming, removing (its shapes go to layer 0).
 * Above them, the layer combinations (forum topic 488, decision 3130): named states of the layers' On and Lock, applied in one click.
 */

import { backdropClose, DialogFooter } from '../../shell/Dialog';
import { ColourField } from '../../shell/ColourField';
import { useState } from 'react';
import { Check, RefreshCw, X } from 'lucide-react';
import { useUi } from '../../app/store';
import { openStandards } from '../core/standardsTab';
import { execute } from '../../engine/session';
import { useCad } from '../../viewport/cad/session';
import { useLayerCombos, useLayers, type DraftLayer as Layer } from '../../viewport/cad/layers';
import { NumberField } from '../../shell/cells';
import { useLineTypes } from '../core/lineTypes/lineTypes';
import { lineTypeNames, withCurrent } from '../core/lineTypes/lineTypeModel';
const TYPES = ['continuous', 'dashed', 'dotted', 'dashdot', 'dashdotdot'];

export function LayersDialog() {
  const current = useCad((s) => s.layer);
  const layers = useLayers();
  const own = useLineTypes();
  const [fresh, setFresh] = useState('');
  const close = () => useUi.setState({ dialog: null });
  const set = (name: string, patch: Partial<Layer> & { newName?: string }) => void execute('drafting.setLayer', { name, ...patch });
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div data-enter="own" className="dialog wide" role="dialog" aria-label="Drafting layers" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Drafting layers</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
        <LayerCombosPart />
        <table className="layer-table">
          <thead><tr><th>Current</th><th>Name</th><th>Colour</th><th>Pen (mm)</th><th>Line</th><th>Shown</th><th>Locked</th><th>Greyed</th><th /></tr></thead>
          <tbody>
            {layers.map((l) => (
              <tr key={l.name}>
                <td><input type="radio" checked={current === l.name} onChange={() => useCad.setState({ layer: l.name })} /></td>
                <td><input defaultValue={l.name} disabled={l.name === '0'} onBlur={(e) => { const v = e.target.value.trim(); if (v && v !== l.name) set(l.name, { newName: v }); }} /></td>
                <td><ColourField value={l.color} onChange={(v) => set(l.name, { color: v })} /></td>
                <td><NumberField value={l.weight} min={0.05} max={2} onCommit={(w) => { if (w != null) set(l.name, { weight: w }); }} /></td>
                <td><select value={l.lineType} onChange={(e) => set(l.name, { lineType: e.target.value })}>{withCurrent(lineTypeNames(own, TYPES), l.lineType).map((t) => <option key={t} value={t}>{t}</option>)}</select></td>
                <td><input type="checkbox" checked={l.visible} onChange={(e) => set(l.name, { visible: e.target.checked })} /></td>
                <td><input type="checkbox" checked={l.locked} onChange={(e) => set(l.name, { locked: e.target.checked })} /></td>
                <td><input type="checkbox" data-field="layer-greyed" checked={l.greyed === true} title="Drawn in halftone (LAYERVIS Greyed)" onChange={(e) => set(l.name, { greyed: e.target.checked })} /></td>
                <td>{l.name !== '0' && <button type="button" className="icon" title="Remove (its shapes go to layer 0)" aria-label="Remove (its shapes go to layer 0)" onClick={() => void execute('drafting.removeLayer', { name: l.name })}><X size={13} /></button>}</td>
              </tr>
            ))}
          </tbody>
        </table>
        </div>
        <DialogFooter>
          <input placeholder="New layer's name" value={fresh} onChange={(e) => setFresh(e.target.value)} />
          <button type="button" disabled={!fresh.trim()} onClick={() => { set(fresh.trim(), {}); useCad.setState({ layer: fresh.trim() }); setFresh(''); }}>Add</button>
          <span className="grow" />
          <button type="button" className="btn" data-field="layers-open-standards" onClick={() => openStandards('layer')}>Drafting standards → Layers…</button>
          <button type="button" className="btn primary" onClick={close}>Done</button>
        </DialogFooter>
      </div>
    </div>
  );
}

/** The layer combinations: one click applies one (one undo step); each can be updated from the layers as they are, renamed or removed. */
function LayerCombosPart() {
  const { combos, current } = useLayerCombos();
  const [fresh, setFresh] = useState('');
  const save = () => { const name = fresh.trim(); if (!name) return; void execute('drafting.saveLayerCombo', { name }); setFresh(''); };
  return (
    <section className="layer-combos" data-field="layer-combos" aria-label="Layer combinations">
      <div className="panel-title">Layer combinations</div>
      {combos.length === 0 && <p className="muted">None yet: set the layers below, then save them as a combination.</p>}
      {combos.length > 0 && (
        <table className="layer-table">
          <tbody>
            {combos.map((c) => (
              <tr key={c.name} className={current === c.name ? 'on' : undefined}>
                <td><button type="button" className={`btn${current === c.name ? ' primary' : ''}`} data-combo={c.name} title="Show and lock the layers as this combination says"
                  onClick={() => void execute('drafting.applyLayerCombo', { name: c.name })}>{current === c.name ? <Check size={12} /> : null} Apply</button></td>
                <td><input defaultValue={c.name} aria-label="Combination's name" onBlur={(e) => { const v = e.target.value.trim(); if (v && v !== c.name) void execute('drafting.renameLayerCombo', { name: c.name, newName: v }); }} /></td>
                <td className="muted">{`${Object.values(c.layers).filter((l) => l.visible).length} / ${Object.keys(c.layers).length} shown`}</td>
                <td><button type="button" className="icon" title="Update it from the layers as they are now" aria-label="Update it from the layers as they are now" onClick={() => void execute('drafting.saveLayerCombo', { name: c.name })}><RefreshCw size={13} /></button></td>
                <td><button type="button" className="icon" title="Remove the combination (the layers stay as they are)" aria-label="Remove the combination (the layers stay as they are)" onClick={() => void execute('drafting.removeLayerCombo', { name: c.name })}><X size={13} /></button></td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
      <div className="row">
        <input placeholder="New combination's name" value={fresh} onChange={(e) => setFresh(e.target.value)} onKeyDown={(e) => { if (e.key === 'Enter') save(); }} />
        <button type="button" disabled={!fresh.trim()} onClick={save}>Save the layers as a combination</button>
      </div>
    </section>
  );
}
