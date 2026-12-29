/**
 * Scan deviation (docs/plan-scan-to-bim.md, S0): the elements of the last check, one row each with their distances to the scan,
 * the share within the tolerance, the coverage (over the faces a scan can reach, and face by face on a small line under the
 * element's name) and the verdict, their notes folded; the project's tolerance (one undo step, the
 * check run again); Show draws a row's colour map in 3D. A row clicked selects its element. Docked at the right, as clash
 * detection, so the 3D view stays in sight.
 */

import { Fragment, useEffect, useState } from 'react';
import { ChevronDown, ChevronRight, Eye, EyeOff, RefreshCw, X } from 'lucide-react';
import { select, useUi } from '../../app/store';
import { useSession } from '../../engine/session';
import { FaceCoverageLine } from './FaceCoverageLine';
import { checkElements, formatMm, formatShare, scanOptions, setTolerance, showMap, stopMap, useScan, verdictDisplay, type ScanOptions } from './scan';
import { DialogFooter } from '../../shell/Dialog';

export function ScanDialog() {
  const { results, order, tolerance, seconds, running, map, loading } = useScan();
  const selection = useUi((s) => s.selection);
  const nodes = useSession((s) => s.nodes);
  const [opts, setOpts] = useState<ScanOptions | null>(null);
  const [open, setOpen] = useState<Set<string>>(() => new Set());
  // The project's tolerance read again after an edit (its own, an undo).
  useEffect(() => { void scanOptions().then((o) => { if (o) setOpts(o); }); }, [nodes]);
  const close = () => useUi.setState({ dialog: null });
  const rows = order.map((id) => results[id]).filter((r) => !!r);
  const tol = opts?.tolerance ?? tolerance ?? 0.02;
  const fold = (id: string) => setOpen((s) => { const n = new Set(s); if (n.has(id)) n.delete(id); else n.add(id); return n; });
  const commitTolerance = (text: string) => {
    const t = text.trim();
    if (t === '') { void setTolerance(null); return; }
    const mm = Number(t.replace(',', '.'));
    if (!Number.isFinite(mm) || mm <= 0) return;
    if (Math.abs(mm / 1000 - tol) < 1e-9) return;
    void setTolerance(mm / 1000);
  };
  const counts = { ok: rows.filter((r) => r.verdict === 'ok').length, check: rows.filter((r) => r.verdict === 'check').length, none: rows.filter((r) => r.verdict === 'none').length };
  return (
    <div className="dialog-backdrop scan-backdrop">
      <div className="dialog scan-dialog" role="dialog" aria-label="Scan deviation" data-testid="scan-dialog" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Scan deviation</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body scan-body">
          <div className="row small scan-tolerance">
            <label title="Points farther than this from an element's surface count as off it; the project's setting, one undo step">
              <span>Tolerance (mm)</span>{' '}
              <input className="num" type="number" min={opts ? opts.minTolerance * 1000 : 1} max={opts ? opts.maxTolerance * 1000 : 500} step={1}
                defaultValue={+(tol * 1000).toFixed(1)} key={tol} data-testid="scan-tolerance"
                onBlur={(e) => commitTolerance(e.target.value)} onKeyDown={(e) => { if (e.key === 'Enter') commitTolerance((e.target as HTMLInputElement).value); }} />
            </label>
            {opts && Math.abs(opts.tolerance - opts.defaultTolerance) > 1e-9 && (
              <button type="button" className="btn mini" onClick={() => void setTolerance(null)} title="Back to the default tolerance, 20 mm">Default</button>
            )}
            <span className="grow" />
            {running ? <span className="muted">Measuring…</span> : seconds != null && rows.length > 0 && <span className="muted" data-no-i18n>{seconds.toFixed(2)} s</span>}
          </div>
          {rows.length > 0 && (
            <p className="small scan-summary" data-testid="scan-summary">
              <span className="scan-verdict-ok">✓ <span data-no-i18n>{counts.ok}</span> <span>within tolerance</span></span>
              {' · '}<span className="scan-verdict-check">! <span data-no-i18n>{counts.check}</span> <span>to check</span></span>
              {' · '}<span className="scan-verdict-none">– <span data-no-i18n>{counts.none}</span> <span>without points</span></span>
            </p>
          )}
          {!running && rows.length === 0 && <p className="muted">Select elements and press Check against scan: each is measured against the point clouds shown.</p>}
          {rows.length > 0 && (
            <table className="schedule-table scan-table" data-testid="scan-table">
              <thead>
                <tr>
                  <th />
                  <th>Element</th>
                  <th title="Scanned points within the search radius">Points</th>
                  <th title="The mean distance to the surface">Mean</th>
                  <th>Median</th>
                  <th title="95 % of the points lie this close or closer"><span data-no-i18n>P95</span></th>
                  <th>Max</th>
                  <th title="The share of the points within the tolerance">Within</th>
                  <th title="The share of the faces a scan can reach with scanned points on them (faces touching other elements left out)">Coverage</th>
                  <th>Verdict</th>
                  <th />
                </tr>
              </thead>
              <tbody>
                {rows.map((r) => {
                  const v = verdictDisplay(r.verdict);
                  const shown = map?.id === r.id;
                  const folded = !open.has(r.id);
                  // Without points the engine's figures are zeros: shown as none.
                  const none = r.points === 0;
                  return (
                    <Fragment key={r.id}>
                      <tr className={selection === r.id ? 'selected' : undefined} data-scan-row={r.id} data-verdict={r.verdict} onClick={() => select(r.id)}>
                        <td>
                          {r.notes.length > 0 && (
                            <button type="button" className="icon mini" title="Notes" aria-label="Notes" aria-expanded={!folded} onClick={(e) => { e.stopPropagation(); fold(r.id); }}>
                              {folded ? <ChevronRight size={12} /> : <ChevronDown size={12} />}
                            </button>
                          )}
                        </td>
                        <td><span data-no-i18n>{r.name}</span>{!none && r.faces && r.faces.length > 0 && <><br /><FaceCoverageLine faces={r.faces} /></>}</td>
                        <td className="num" data-no-i18n>{r.points.toLocaleString()}</td>
                        <td className="num" data-no-i18n>{formatMm(none ? null : r.mean)}</td>
                        <td className="num" data-no-i18n>{formatMm(none ? null : r.median)}</td>
                        <td className="num" data-no-i18n>{formatMm(none ? null : r.p95)}</td>
                        <td className="num" data-no-i18n>{formatMm(none ? null : r.max)}</td>
                        <td className="num" data-no-i18n>{formatShare(none ? null : r.within)}</td>
                        <td className="num" data-no-i18n>{formatShare(none ? null : r.coverage)}</td>
                        <td className={v.className} title={v.label}><span aria-hidden data-no-i18n>{v.mark} </span><span>{v.label}</span></td>
                        <td>
                          <button type="button" className="btn mini" disabled={r.verdict === 'none' || loading === r.id} data-testid="scan-show" title="Colour the scanned points round the element by their distance to it, in 3D"
                            onClick={(e) => { e.stopPropagation(); if (shown) stopMap(); else void showMap(r.id); }}>
                            {shown ? <><EyeOff size={12} /> Stop</> : <><Eye size={12} /> Show</>}
                          </button>
                        </td>
                      </tr>
                      {!folded && r.notes.length > 0 && (
                        <tr className="scan-notes"><td /><td colSpan={10}><ul className="small muted">{r.notes.map((n) => <li key={n}>{n}</li>)}</ul></td></tr>
                      )}
                    </Fragment>
                  );
                })}
              </tbody>
            </table>
          )}
          <p className="muted small">Distances to the element's exact surface; inside the element is negative on the colour map. Derived on every check, never stored in the model.</p>
        </div>
        <DialogFooter>
          <button type="button" className="btn primary" data-testid="scan-recheck" disabled={running || order.length === 0} onClick={() => void checkElements(order)}><RefreshCw size={13} /> Check again</button>
          <span className="grow" />
          <button type="button" className="btn" onClick={close}>Done</button>
        </DialogFooter>
      </div>
    </div>
  );
}
