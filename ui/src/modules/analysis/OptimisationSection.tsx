/**
 * The results dialog's optimisation bands (docs/plan-fem-optimization.md §6, stage O1): every checked bar, slab and wall in its
 * band (undersized first), its governing check, its reinforcement ratio for concrete, why it is where it is, and a lock against
 * resizing; the totals on top, filters by material and storey, the colours in the view. Indicative: the resizing is the engineer's.
 */

import { Fragment, useEffect, useMemo, useState } from 'react';
import { Lock, LockOpen } from 'lucide-react';
import { execute, useSession } from '../../engine/session';
import { useUi } from '../../app/store';
import { runAnalysis, useResults } from './useResults';
import { ensureChecks, setColour, useChecks } from './useChecks';
import { MATERIAL_LABEL, MATERIALS, storeysOf } from './checks';
import { UtilisationBar } from './ChecksSection';
import { BAND_COLOUR, BAND_LABEL, BAND_TITLE, BANDS, bandTotals, groupByBand, isBand, ratioText, whyParts, type Band, type OptimisationMemberDto } from './optimisation';

function select(id: string): void { useUi.setState({ selected: [id], selection: id, dialog: null }); }

export function BandBadge({ band }: { band: string }) {
  const b: Band = isBand(band) ? band : 'unverified';
  return <span className="band-badge" data-testid="band" data-band={b} title={BAND_TITLE[b]}><span className="band-swatch" style={{ background: BAND_COLOUR[b] }} /><span>{BAND_LABEL[b]}</span></span>;
}

/** Why the element is in its band: the phrase (translated) and its numbers. */
export function Why({ m }: { m: OptimisationMemberDto }) {
  const { phrase, detail } = whyParts(m);
  return <span title={m.why}>{phrase && <span>{phrase}</span>}{phrase && detail ? ' · ' : ''}{detail && <span data-no-i18n>{detail}</span>}</span>;
}

/** Locks (or frees) an element against resizing: one undo step, then the analysis again so the table says it. */
export async function toggleLock(sourceId: string, locked: boolean): Promise<void> {
  await execute('analysis.setDesign', { ids: [sourceId], optimisationLock: locked ? null : true });
  await runAnalysis(false);
}

export function OptimisationSection() {
  const run = useResults((s) => s.run);
  const stale = useResults((s) => s.stale);
  const { optimisation, loading, colour, colourBy } = useChecks();
  const nodes = useSession((s) => s.nodes);
  const [material, setMaterial] = useState('');
  const [storey, setStorey] = useState('');
  useEffect(() => { void ensureChecks(); }, [run, stale]);
  const names = useMemo(() => new Map([...nodes.values()].filter((n) => n.type === 'IfcBuildingStorey').map((n) => [n.id, n.name ?? n.id] as const)), [nodes]);
  const rows = optimisation?.members ?? [];
  const storeys = storeysOf(rows, names);
  const groups = groupByBand(rows, material, storey);
  const totals = bandTotals(groups.flatMap((g) => g.rows));

  if (!run?.ok) return null;
  return (
    <section className="checks" data-testid="analysis-optimisation">
      <div className="row between">
        <span className="eyebrow">Optimisation</span>
        <label className="row small" title="Colour the bars, slabs and walls in the view by their band: red undersized, orange tight, green economic, blue oversized">
          <input type="checkbox" data-testid="optimisation-colour" checked={colour && colourBy === 'bands'} onChange={(e) => { setColour(e.target.checked, 'bands'); if (e.target.checked) useResults.setState({ show: true }); }} />Colour the model by band
        </label>
      </div>
      <p className="warn-text small" role="note" data-testid="optimisation-indicative">Indicative: the bands are an office&apos;s practice, and the resizing is the engineer&apos;s. Proposals of sections come in a later stage.</p>
      {stale && <p className="warn-text small" role="status">The model has changed since this run: the bands are out of date.</p>}
      {loading && !optimisation && <p className="muted small">Checking…</p>}
      {optimisation && (
        <>
          <p className="row small optimisation-totals" data-testid="optimisation-totals">
            {BANDS.map((b) => totals[b] > 0 || b !== 'unverified' ? (
              <span key={b} className="band-badge" data-band={b} title={BAND_TITLE[b]}><span className="band-swatch" style={{ background: BAND_COLOUR[b] }} /><span>{BAND_LABEL[b]}</span> <b data-no-i18n>{totals[b]}</b></span>
            ) : null)}
          </p>
          <p className="muted small" data-testid="optimisation-limits">
            <span>Oversized under</span> <b data-no-i18n>{optimisation.bands.low.toFixed(2)}</b> · <span>tight over</span> <b data-no-i18n>{optimisation.bands.high.toFixed(2)}</b> · <span>undersized over</span> <b data-no-i18n>1.00</b>
            {Object.entries(optimisation.bands.reinforcement).length > 0 && <> · <span>Concrete reinforcement</span> <span data-no-i18n>{Object.entries(optimisation.bands.reinforcement).map(([k, r]) => `${k} ${+r.min.toFixed(2)}–${+r.max.toFixed(2)} %`).join(', ')}</span></>}
          </p>
          <div className="row wrap">
            <label className="row small"><span>Material</span>
              <select aria-label="Material" data-testid="optimisation-material" value={material} onChange={(e) => setMaterial(e.target.value)}>
                <option value="">All</option>
                {MATERIALS.map((m) => <option key={m} value={m}>{MATERIAL_LABEL[m]}</option>)}
              </select>
            </label>
            <label className="row small"><span>Storey</span>
              <select aria-label="Storey" data-testid="optimisation-storey" value={storey} onChange={(e) => setStorey(e.target.value)}>
                <option value="">All</option>
                {storeys.map((s) => <option key={s.id} value={s.id} data-no-i18n>{s.name}</option>)}
              </select>
            </label>
          </div>
          {groups.length === 0 ? <p className="muted small">Nothing is checked here.</p> : (
            <div className="seismic-scroll">
              <table className="standards-table" data-testid="optimisation-members">
                <thead><tr><th>Element</th><th>Type</th><th>Material</th><th title="The most loaded check divided by its resistance: more than 1 fails">Utilisation</th><th>Governing check</th><th title="Concrete: the reinforcement the checks ask for over the section, against its kind's economic band">Reinforcement ratio</th><th>Why</th><th title="A locked element is classed but never proposed for resizing">Lock</th></tr></thead>
                <tbody>
                  {groups.map((g) => (
                    <Fragment key={g.band}>
                      <tr className="band-head" data-testid="optimisation-band" data-band={g.band}><td colSpan={8}><BandBadge band={g.band} /> <span className="muted" data-no-i18n>({g.rows.length})</span></td></tr>
                      {g.rows.map((r) => (
                        <tr key={r.sourceId} className="clickable" data-testid="optimisation-row" data-id={r.sourceId} data-band={r.band} onClick={() => select(r.sourceId)}>
                          <td data-no-i18n>{r.name}{r.pieces && r.pieces > 1 ? ` ×${r.pieces}` : ''}</td>
                          <td data-no-i18n>{r.typeName ?? ''}</td>
                          <td title={MATERIAL_LABEL[r.material] ?? r.material}><span data-no-i18n>{r.grade || r.material}</span></td>
                          <td><UtilisationBar u={r.band === 'unverified' ? null : r.utilisation} /></td>
                          <td data-no-i18n>{r.governing?.name ?? '–'}</td>
                          <td data-no-i18n>{ratioText(r.ratio) || '–'}</td>
                          <td className="small"><Why m={r} /></td>
                          <td>
                            <button type="button" className="icon mini" data-testid="optimisation-lock" aria-pressed={r.locked} aria-label="Lock against resizing" title={r.locked ? 'Locked against resizing: click to free it' : 'Lock against resizing'}
                              onClick={(e) => { e.stopPropagation(); void toggleLock(r.sourceId, r.locked); }}>
                              {r.locked ? <Lock size={12} /> : <LockOpen size={12} />}
                            </button>
                          </td>
                        </tr>
                      ))}
                    </Fragment>
                  ))}
                </tbody>
              </table>
            </div>
          )}
          {optimisation.notes.map((n, i) => <p key={i} className="muted small">{n}</p>)}
        </>
      )}
    </section>
  );
}
