/**
 * Foundations under walls (decision 5253): a strip foundation under each wall selected (else every wall of the active storey),
 * on the centre of the wall's load-bearing core, the cores' corners met, the top at the wall's base, on the storey chosen
 * (by default the one under the walls'). Run again, each wall's foundation is moved under it, keeping its id.
 */

import { useState } from 'react';
import { X } from 'lucide-react';
import { backdropClose, DialogFooter } from '../../shell/Dialog';
import { notify, useUi } from '../../app/store';
import { activeStorey, execute, useSession } from '../../engine/session';

export function FoundationsUnderWallsDialog() {
  const nodes = useSession((s) => s.nodes);
  const error = useSession((s) => s.error);
  const selected = useUi((s) => s.selected);
  const close = () => useUi.setState({ dialog: null });
  const wallIds = selected.filter((id) => nodes.get(id)?.type === 'IfcWall');
  const storey = activeStorey();
  const storeys = [...nodes.values()].filter((n) => n.type === 'IfcBuildingStorey');
  const types = [...nodes.values()].filter((n) => n.type === 'IfcFootingType' && n.props.kind === 'strip');
  const [foundationStoreyId, setStorey] = useState('');
  const [typeId, setType] = useState('');
  const run = () => void execute('structure.footingsUnderWalls', {
    ...(wallIds.length ? { wallIds } : storey ? { storeyId: storey.id } : {}),
    ...(foundationStoreyId ? { foundationStoreyId } : {}), ...(typeId ? { typeId } : {}),
  }).then((r) => {
    const n = ((r as { ids?: string[] } | null)?.ids ?? []).length;
    if (r) { notify(`${n} strip foundations placed under the walls, on their cores.`); close(); }
  });
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog" role="dialog" aria-label="Foundations under walls" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Foundations under walls</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <p className="muted small">{wallIds.length ? `The ${wallIds.length} walls selected.` : 'Every wall of the active storey (select walls to found only those).'}</p>
          <dl className="fields">
            <dt>On the storey</dt>
            <dd><select data-field="foundation-storey" value={foundationStoreyId} onChange={(e) => setStorey(e.target.value)}>
              <option value="">The one under the walls'</option>
              {storeys.map((s) => <option key={s.id} value={s.id} data-no-i18n>{s.name}</option>)}
            </select></dd>
            <dt>Type</dt>
            <dd><select data-field="foundation-type" value={typeId} onChange={(e) => setType(e.target.value)}>
              <option value="">The project's first strip foundation type</option>
              {types.map((t) => <option key={t.id} value={t.id} data-no-i18n>{t.name}</option>)}
            </select></dd>
          </dl>
          <p className="muted small">Each foundation is centred under its wall's core, its top at the wall's base; run again after moving walls.</p>
        </div>
        <DialogFooter mode="commit" onClose={close} error={error ?? undefined} primary={{ label: 'Place', onClick: run }} />
      </div>
    </div>
  );
}
