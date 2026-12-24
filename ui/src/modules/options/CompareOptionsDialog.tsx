/**
 * Compare options (docs/plan-design-options.md, O4): one set's options side by side, worked out by the engine on every ask
 * (`options.compare`): each option's own elements by kind (count, length, area, volume), its rooms' area, and the estimate of
 * its elements when the edition has the cost module and the project an estimate. Nothing is stored.
 */

import { useEffect, useState } from 'react';
import { X } from 'lucide-react';
import { useUi } from '../../app/store';
import { query, useSession } from '../../engine/session';
import { compareRows, useCompareSet, type CompareOptionDto } from './model';

interface CompareDto { setId: string; name: string; options: CompareOptionDto[] }

const n = (v: number, d = 2) => (Math.abs(v) < 1e-9 ? '' : v.toFixed(d));

export function CompareOptionsDialog() {
  const setId = useCompareSet((s) => s.setId);
  const nodes = useSession((s) => s.nodes);
  const [data, setData] = useState<CompareDto | null>(null);
  const close = () => useUi.setState({ dialog: 'designOptions' });
  useEffect(() => {
    let live = true;
    if (setId) void query<CompareDto>('options.compare', { setId }).then((r) => { if (live) setData(r ?? null); });
    return () => { live = false; };
  }, [setId, nodes]);
  const rows = data ? compareRows(data.options) : [];
  const estimates = data?.options.some((o) => o.estimate) ?? false;
  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Compare options">
      <div className="dialog wide" data-testid="options-compare">
        <header className="dialog-head">
          <span className="panel-title">Compare options{data ? <span data-no-i18n> · {data.name}</span> : null}</span>
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body">
          {!data && <p className="muted">Working out the options…</p>}
          {data && (
            <table className="standards-table options-compare">
              <thead>
                <tr><th />{data.options.map((o) => <th key={o.id} colSpan={4} data-no-i18n>{o.name}{o.primary ? ' ★' : ''}</th>)}</tr>
                <tr><th>Kind</th>{data.options.map((o) => (
                  <th key={o.id} colSpan={4}><span>Count</span> · <span>Length (m)</span> · <span>Area (m²)</span> · <span>Volume (m³)</span></th>
                ))}</tr>
              </thead>
              <tbody>
                {rows.map((r) => (
                  <tr key={r.class} data-class={r.class}>
                    <td>{r.label}</td>
                    {r.cells.map((c, i) => [
                      <td key={`${i}c`} data-no-i18n>{c?.count ?? ''}</td>,
                      <td key={`${i}l`} data-no-i18n>{c ? n(c.length) : ''}</td>,
                      <td key={`${i}a`} data-no-i18n>{c ? n(c.area) : ''}</td>,
                      <td key={`${i}v`} data-no-i18n>{c ? n(c.volume, 3) : ''}</td>,
                    ])}
                  </tr>
                ))}
                <tr>
                  <td>Rooms (m²)</td>
                  {data.options.map((o) => <td key={o.id} colSpan={4} data-no-i18n>{o.rooms.length ? `${o.rooms.length} · ${n(o.roomArea)}` : ''}</td>)}
                </tr>
                {estimates && (
                  <tr>
                    <td>Estimate</td>
                    {data.options.map((o) => <td key={o.id} colSpan={4} data-no-i18n>{o.estimate ? `${o.estimate.total.toFixed(2)} ${o.estimate.currency}` : ''}</td>)}
                  </tr>
                )}
              </tbody>
            </table>
          )}
          {data && <p className="muted">Each option's own elements; the main model is the same in every option. Worked out from the model as it is now.</p>}
        </div>
      </div>
    </div>
  );
}
