/**
 * The results dialog's optimisation bands (docs/plan-fem-optimization.md §6, stage O1): every checked bar, slab and wall in its
 * band (undersized first), its governing check, its reinforcement ratio for concrete, why it is where it is, and a lock against
 * resizing; the totals on top, filters by material and storey, the colours in the view. Indicative: the resizing is the engineer's.
 */

import { Fragment, useEffect, useMemo, useRef, useState } from 'react';
import { Lock, LockOpen } from 'lucide-react';
import { execute, query, useSession } from '../../engine/session';
import { useUi } from '../../app/store';
import { runAnalysis, useResults } from './useResults';
import { ensureChecks, setColour, useChecks } from './useChecks';
import { MATERIAL_LABEL, MATERIALS, storeysOf } from './checks';
import { UtilisationBar } from './ChecksSection';
import {
  BAND_COLOUR, BAND_LABEL, BAND_TITLE, BANDS, bandTotals, changesKey, costText, effectiveChanges, formatSize, groupByBand, isBand, isEdited, isEditable, itemsFor, massText,
  parseSize, profilesByFamily, ratioText, tickedIds, totalsOver, undersizedIds, valueOf, whyParts, withEdit,
  type ApplyItem, type Band, type CheckItemDto, type OptimisationChoicesDto, type OptimisationMemberDto, type RowEdit, type SectionSet,
} from './optimisation';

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


/**
 * Applies the proposals (docs/plan-fem-optimization.md §7, O2): one undo step, then the analysis again so the bands say where
 * the elements are now. Answers the engine's refusal as it said it, or null when it went through.
 */
export async function applyProposals(items: ApplyItem[]): Promise<string | null> {
  if (items.length === 0) return null;
  const done = await execute('analysis.applyOptimisation', { items });
  if (done == null) return useSession.getState().error ?? 'The proposals could not be applied.';
  await runAnalysis(false);
  return null;
}

/** What a change says: its parameter's name (translated), the value it had and the one it gets. */
export function ChangeText({ parameter, from, to }: { parameter: string; from: string; to: string }) {
  return <span><span>{parameter === 'section' ? 'Section' : 'Material'}</span>{' '}<span data-no-i18n>{from} → {to}</span></span>;
}

const STOP = { onClick: (e: { stopPropagation(): void }) => e.stopPropagation() };

/** The proposed section and grade of a row, each one editable. */
function Editors({ m, edit, choices, onEdit }: { m: OptimisationMemberDto; edit?: RowEdit; choices?: OptimisationChoicesDto; onEdit: (parameter: 'section' | 'material', value: string) => void }) {
  const cur = m.current!;
  const set: SectionSet | null = cur.set;
  const section = valueOf(m, 'section', edit);
  const grade = valueOf(m, 'material', edit);
  const grades = set && choices ? choices.grades[set] ?? [] : [];
  const size = set === 'timber' || set === 'glulam' ? parseSize(section) : null;
  const sizeSet = set === 'timber' || set === 'glulam' ? set : null;
  const id = m.id;
  return (
    <span className="row wrap small" {...STOP}>
      {set === 'steel' && choices ? (
        <select aria-label="Section" data-testid={`optimisation-section-${id}`} value={section} onChange={(e) => onEdit('section', e.target.value)}>
          {!choices.profiles.some((p) => p.name === section) && <option value={section} data-no-i18n>{section}</option>}
          {profilesByFamily(choices.profiles).map((g) => (
            <optgroup key={g.family} label={g.family} data-no-i18n>
              {g.profiles.map((p) => <option key={p.name} value={p.name} data-no-i18n>{p.name} · {+p.mass.toFixed(1)} kg/m</option>)}
            </optgroup>
          ))}
        </select>
      ) : sizeSet ? (
        <span className="row small" data-testid={`optimisation-section-${id}`}>
          <input type="number" min={1} step={10} className="narrow" aria-label="Width (mm)" data-testid={`optimisation-width-${id}`} list={`optimisation-widths-${sizeSet}`} value={size ? size.b : ''}
            onChange={(e) => { const b = Number(e.target.value); if (b > 0) onEdit('section', formatSize(b, size?.h ?? b)); }} />
          <span data-no-i18n>×</span>
          <input type="number" min={1} step={10} className="narrow" aria-label="Depth (mm)" data-testid={`optimisation-depth-${id}`} list={`optimisation-depths-${sizeSet}`} value={size ? size.h : ''}
            onChange={(e) => { const h = Number(e.target.value); if (h > 0) onEdit('section', formatSize(size?.b ?? h, h)); }} />
          <span data-no-i18n>mm</span>
        </span>
      ) : <span data-no-i18n data-testid={`optimisation-section-${id}`}>{section}</span>}
      {grades.length > 0 && (
        <select aria-label="Grade" data-testid={`optimisation-grade-${id}`} value={grade} onChange={(e) => onEdit('material', e.target.value)}>
          {!grades.includes(grade) && <option value={grade} data-no-i18n>{grade}</option>}
          {grades.map((g) => <option key={g} value={g} data-no-i18n>{g}</option>)}
        </select>
      )}
    </span>
  );
}

/** What the row would be after its changes: the engine's recheck of a hand-edited row, else the proposal's own figures. */
function Outcome({ m, edit, check, problem, pending, currency }: { m: OptimisationMemberDto; edit?: RowEdit; check?: CheckItemDto; problem?: string; pending: boolean; currency?: string | null }) {
  const edited = isEdited(edit);
  if (edited && problem) return <span className="warn-text small" data-testid={`optimisation-problem-${m.id}`}>{problem}</span>;
  if (edited) {
    if (!check) return <span className="muted small">{pending ? 'Checking…' : ''}</span>;
    return <span className="row wrap small" data-testid={`optimisation-outcome-${m.id}`} data-band={check.band}><BandBadge band={check.band} /><b data-no-i18n>η {check.utilisation.toFixed(2)}</b><span data-no-i18n>{massText(check.mass)}{check.cost != null && currency ? ` · ${costText(check.cost, currency)}` : ''}</span></span>;
  }
  const p = m.proposal;
  if (!p) return null;
  const u = p.rechecked ? p.utilisation : p.estimate;
  return (
    <span className="row wrap small" data-testid={`optimisation-outcome-${m.id}`} data-band={p.band}>
      <BandBadge band={p.band} /><b data-no-i18n title={p.why}>{p.rechecked ? '' : '≈ '}η {u.toFixed(2)}</b>
      <span data-no-i18n>{massText(p.mass)}{p.cost != null && currency ? ` · ${costText(p.cost, currency)}` : ''}</span>
    </span>
  );
}

export function OptimisationSection() {
  const run = useResults((s) => s.run);
  const stale = useResults((s) => s.stale);
  const { optimisation, loading, colour, colourBy } = useChecks();
  const nodes = useSession((s) => s.nodes);
  const [material, setMaterial] = useState('');
  const [storey, setStorey] = useState('');
  const [ticks, setTicks] = useState<Record<string, boolean>>({});
  const [edits, setEdits] = useState<Record<string, RowEdit>>({});
  const [checks, setChecks] = useState<Record<string, { key: string; item?: CheckItemDto; problem?: string }>>({});
  const [applying, setApplying] = useState(false);
  const [applyError, setApplyError] = useState<string | null>(null);
  const asked = useRef(0);
  useEffect(() => { void ensureChecks(); }, [run, stale]);
  const names = useMemo(() => new Map([...nodes.values()].filter((n) => n.type === 'IfcBuildingStorey').map((n) => [n.id, n.name ?? n.id] as const)), [nodes]);
  const rows = optimisation?.members ?? [];
  const storeys = storeysOf(rows, names);
  const groups = groupByBand(rows, material, storey);
  const totals = bandTotals(groups.flatMap((g) => g.rows));
  const proposing = optimisation?.proposals === true;
  const currency = optimisation?.currency ?? null;
  const chosen = useMemo(() => tickedIds(rows, ticks), [rows, ticks]);
  const checkItems = useMemo(() => Object.fromEntries(Object.entries(checks).map(([k, v]) => [k, v.item])), [checks]);
  const sums = totalsOver(rows, chosen, edits, checkItems);
  const selectedItems = itemsFor(rows, chosen, edits);
  const undersized = undersizedIds(rows, edits);
  const undersizedItems = itemsFor(rows, undersized, edits);

  // A new run: the rows are other ones, so the user's ticks and edits go.
  useEffect(() => { setTicks({}); setEdits({}); setChecks({}); setApplyError(null); }, [optimisation]);

  // Every edited row is rechecked by the engine on a copy (the model untouched), a moment after the last edit; an older answer is ignored.
  const editKey = JSON.stringify(edits);
  useEffect(() => {
    const byId = new Map(rows.map((m) => [m.id, m]));
    const todo = Object.entries(edits).filter(([id, e]) => isEdited(e) && byId.has(id)).map(([id]) => ({ id, sourceId: byId.get(id)!.sourceId, changes: effectiveChanges(byId.get(id)!, edits[id]) }))
      .filter((it) => it.changes.length > 0 && checks[it.id]?.key !== changesKey(it.changes));
    if (todo.length === 0) return;
    const mine = ++asked.current;
    const timer = setTimeout(async () => {
      const r = await query<{ items?: CheckItemDto[]; problem?: string }>('analysis.optimisationCheck', { items: todo.map((it) => ({ id: it.sourceId, changes: it.changes })) });
      if (mine !== asked.current) return;
      setChecks((c) => {
        const next = { ...c };
        for (const it of todo) {
          const key = changesKey(it.changes);
          const item = r?.items?.find((x) => x.id === it.sourceId);
          next[it.id] = item ? { key, item } : { key, problem: r?.problem ?? 'The engine could not recheck this row.' };
        }
        return next;
      });
    }, 400);
    return () => clearTimeout(timer);
  // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [editKey, rows]);

  const edit = (m: OptimisationMemberDto, parameter: 'section' | 'material', value: string) => {
    setEdits((all) => {
      const e = withEdit(m, all[m.id], parameter, value);
      const next = { ...all };
      if (Object.keys(e).length === 0) delete next[m.id]; else next[m.id] = e;
      return next;
    });
    setChecks((c) => { const n = { ...c }; delete n[m.id]; return n; });
    setTicks((t) => ({ ...t, [m.id]: true }));
  };
  const apply = async (items: ApplyItem[]) => {
    setApplying(true); setApplyError(null);
    const problem = await applyProposals(items);
    setApplying(false);
    if (problem) setApplyError(problem);
  };

  if (!run?.ok) return null;
  return (
    <section className="checks" data-testid="analysis-optimisation">
      <div className="row between">
        <span className="eyebrow">Optimisation</span>
        <label className="row small" title="Colour the bars, slabs and walls in the view by their band: red undersized, orange tight, green economic, blue oversized">
          <input type="checkbox" data-testid="optimisation-colour" checked={colour && colourBy === 'bands'} onChange={(e) => { setColour(e.target.checked, 'bands'); if (e.target.checked) useResults.setState({ show: true }); }} />Colour the model by band
        </label>
      </div>
      <p className="warn-text small" role="note" data-testid="optimisation-indicative">Indicative: the bands are an office&apos;s practice, and the resizing is the engineer&apos;s. A proposal is an estimate until it is rechecked, and nothing changes until you apply it.</p>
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
          {proposing && (
            <div className="optimisation-apply" data-testid="optimisation-proposals">
              <p className="row wrap small" data-testid="optimisation-proposal-totals" data-count={sums.count}>
                <span>Selected</span> <b data-no-i18n>{sums.count}</b>
                <span>Mass</span> <span data-no-i18n data-testid="optimisation-mass">{massText(sums.before.mass)} → {massText(sums.after.mass)}</span>
                {currency && sums.before.cost != null && <><span>Cost</span> <span data-no-i18n data-testid="optimisation-cost">{costText(sums.before.cost, currency)} → {costText(sums.after.cost, currency)}</span></>}
              </p>
              <div className="row wrap">
                <button type="button" className="btn" data-testid="optimisation-apply-selected" disabled={applying || selectedItems.length === 0} onClick={() => void apply(selectedItems)}>Apply selected</button>
                <button type="button" className="btn" data-testid="optimisation-apply-undersized" disabled={applying || undersizedItems.length === 0} title="Every undersized element with a proposal, ticked or not" onClick={() => void apply(undersizedItems)}>Apply all undersized</button>
                {applying && <span className="muted small">Applying…</span>}
              </div>
              {applyError && <p className="warn-text small" role="alert" data-testid="optimisation-apply-error">{applyError}</p>}
            </div>
          )}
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
          {proposing && optimisation.choices && (['timber', 'glulam'] as const).map((k) => (
            <Fragment key={k}>
              <datalist id={`optimisation-widths-${k}`}>{optimisation.choices!.sizes[k].widths.map((w) => <option key={w} value={Math.round(w * 1000)} />)}</datalist>
              <datalist id={`optimisation-depths-${k}`}>{optimisation.choices!.sizes[k].depths.map((h) => <option key={h} value={Math.round(h * 1000)} />)}</datalist>
            </Fragment>
          ))}
          {groups.length === 0 ? <p className="muted small">Nothing is checked here.</p> : (
            <div className="seismic-scroll">
              <table className="standards-table" data-testid="optimisation-members">
                <thead><tr>{proposing && <th title="Ticked rows are applied by Apply selected">Apply</th>}<th>Element</th><th>Type</th><th>Material</th><th title="The most loaded check divided by its resistance: more than 1 fails">Utilisation</th><th>Governing check</th><th title="Concrete: the reinforcement the checks ask for over the section, against its kind's economic band">Reinforcement ratio</th><th>Why</th>{proposing && <th>Now</th>}{proposing && <th title="The proposed section and grade: change any of them and the engine checks the row again">Proposed</th>}<th title="A locked element is classed but never proposed for resizing">Lock</th></tr></thead>
                <tbody>
                  {groups.map((g) => (
                    <Fragment key={g.band}>
                      <tr className="band-head" data-testid="optimisation-band" data-band={g.band}><td colSpan={proposing ? 11 : 8}><BandBadge band={g.band} /> <span className="muted" data-no-i18n>({g.rows.length})</span></td></tr>
                      {g.rows.map((r) => (
                        <tr key={r.sourceId} className="clickable" data-testid="optimisation-row" data-id={r.sourceId} data-band={r.band} onClick={() => select(r.sourceId)}>
                          {proposing && (
                            <td {...STOP}>
                              <input type="checkbox" aria-label="Apply this proposal" data-testid={`optimisation-tick-${r.id}`} checked={chosen.has(r.id)} disabled={r.locked || (!r.proposal && !isEdited(edits[r.id]))}
                                onChange={(e) => setTicks((t) => ({ ...t, [r.id]: e.target.checked }))} />
                            </td>
                          )}
                          <td data-no-i18n>{r.name}{r.pieces && r.pieces > 1 ? ` ×${r.pieces}` : ''}</td>
                          <td data-no-i18n>{r.typeName ?? ''}</td>
                          <td title={MATERIAL_LABEL[r.material] ?? r.material}><span data-no-i18n>{r.grade || r.material}</span></td>
                          <td><UtilisationBar u={r.band === 'unverified' ? null : r.utilisation} /></td>
                          <td data-no-i18n>{r.governing?.name ?? '–'}</td>
                          <td data-no-i18n>{ratioText(r.ratio) || '–'}</td>
                          <td className="small"><Why m={r} /></td>
                          {proposing && (
                            <td className="small" data-testid={`optimisation-now-${r.id}`}>
                              {r.current ? <span data-no-i18n>{r.current.section}{r.current.grade ? ` · ${r.current.grade}` : ''} · {massText(r.current.mass)}{r.current.cost != null && currency ? ` · ${costText(r.current.cost, currency)}` : ''}</span> : '–'}
                            </td>
                          )}
                          {proposing && (
                            <td className="small" {...STOP}>
                              {r.noProposal && !isEdited(edits[r.id]) && !isEditable(r) ? <span className="muted" data-testid={`optimisation-noproposal-${r.id}`} title={r.noProposal.reason}>{r.noProposal.why}</span> : (
                                <>
                                  {isEditable(r) && <Editors m={r} edit={edits[r.id]} choices={optimisation.choices} onEdit={(p, v) => edit(r, p, v)} />}
                                  {r.noProposal && !isEdited(edits[r.id]) && <div className="muted" data-testid={`optimisation-noproposal-${r.id}`} title={r.noProposal.reason}>{r.noProposal.why}</div>}
                                  <Outcome m={r} edit={edits[r.id]} check={checks[r.id]?.item} problem={checks[r.id]?.problem} pending={isEdited(edits[r.id]) && !checks[r.id]} currency={currency} />
                                </>
                              )}
                            </td>
                          )}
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
