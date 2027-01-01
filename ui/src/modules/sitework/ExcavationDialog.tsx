/**
 * Excavation from foundations (decision 5253): trenches or a pit dug for the footings selected (else every footing), house
 * by house, from the ground to the footings' underside. The values offered are indicative samples, each the excavation's own
 * and editable later in Properties.
 */

import { useState } from 'react';
import { X } from 'lucide-react';
import { backdropClose, DialogFooter } from '../../shell/Dialog';
import { notify, useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { LengthField } from '../../shell/cells';

export function ExcavationDialog() {
  const nodes = useSession((s) => s.nodes);
  const error = useSession((s) => s.error);
  const selected = useUi((s) => s.selected);
  const close = () => useUi.setState({ dialog: null });
  const footingIds = selected.filter((id) => nodes.get(id)?.type === 'IfcFooting');
  const [kind, setKind] = useState<'auto' | 'trench' | 'pit'>('auto');
  const [workingSpace, setWs] = useState<number>(0.3);
  const [slope, setSlope] = useState(0.5);
  const [shoring, setShoring] = useState(false);
  const [topsoil, setTopsoil] = useState<number | null>(0.2);
  const [swell, setSwell] = useState(1.25);
  const run = () => void execute('sitework.excavationFromFoundations', {
    ...(footingIds.length ? { footingIds } : {}), kind, workingSpace, slope, shoring, swell, ...(topsoil ? { topsoil } : {}),
  }).then((r) => {
    // The trenches or pits and the topsoil strips over them: every excavation the dig made (decision 5308).
    const made = r as { ids?: string[]; topsoilIds?: string[] } | null;
    const n = (made?.ids ?? []).length + (made?.topsoilIds ?? []).length;
    if (r) { notify(`${n} excavations dug in the execution phase: they show in views of that phase (Manage → Phases).`); close(); }
  });
  const num = (t: string, min: number) => { const v = Number(t.replace(',', '.')); return Number.isFinite(v) ? Math.max(min, v) : min; };
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog" role="dialog" aria-label="Excavation from foundations" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Excavation from foundations</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <p className="muted small">{footingIds.length ? `The ${footingIds.length} footings selected.` : 'Every footing of the project (select footings to dig only for those).'}</p>
          <dl className="fields">
            <dt>Dig as</dt>
            <dd><select data-field="excavation-kind" value={kind} onChange={(e) => setKind(e.target.value as 'auto' | 'trench' | 'pit')}>
              <option value="auto">Trenches, or one pit when they nearly touch</option>
              <option value="trench">Trenches</option>
              <option value="pit">One pit</option>
            </select></dd>
            <dt>Working space</dt><dd><LengthField metres={workingSpace} min={0} onCommit={(m) => setWs(m ?? 0)} /></dd>
            <dt>Shored (vertical sides)</dt><dd><input type="checkbox" data-field="excavation-shoring" checked={shoring} onChange={(e) => setShoring(e.target.checked)} /></dd>
            <dt>Slope (horizontal per vertical)</dt><dd><input type="number" data-field="excavation-slope" step={0.1} min={0} value={slope} disabled={shoring} onChange={(e) => setSlope(num(e.target.value, 0))} /></dd>
            <dt>Topsoil stripped first</dt><dd><LengthField metres={topsoil} min={0} blank placeholder="none" onCommit={(m) => setTopsoil(m)} /></dd>
            <dt>Swell factor</dt><dd><input type="number" data-field="excavation-swell" step={0.05} min={1} value={swell} onChange={(e) => setSwell(num(e.target.value, 1))} /></dd>
          </dl>
          <p className="muted small">Indicative sample values: set your own for the soil and the site.</p>
        </div>
        <DialogFooter mode="commit" onClose={close} error={error ?? undefined} primary={{ label: 'Dig', onClick: run }} />
      </div>
    </div>
  );
}
