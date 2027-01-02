/** The results dialog's design checks (docs/plan-fem.md §12.7): the members' utilisation, the slabs' and walls' required reinforcement, the footings, the masonry walls per storey, the project's design values. Indicative: the Eurocodes' recommended values and CR 6-2013, the signed design is the engineer's. */

import { useEffect, useMemo, useState } from 'react';
import { execute, useSession } from '../../engine/session';
import { useUi } from '../../app/store';
import { useResults } from './useResults';
import { ensureChecks, setColour, useChecks } from './useChecks';
import {
  filterRows, formatArea, formatUtilisation, groupBySource, formatLength, lengthSource, lengthsTitle, LAYERS, LAYER_LABEL, MATERIAL_LABEL, MATERIALS, PROJECT_FIELDS, parseFireResistance, projectText, projectValue,
  practiceText, practiceVerdict, practicesFor, practiceScopeLines, standardsFor, standardsLine, storeysOf, summary, surfaceRows, swayRows, utilisationColour, wallRows, wallSums,
  type BestPracticeDto, type BestPracticeScopeDto, type DesignOptionsDto, type ElementRow, type SurfaceRow, type SwayDto,
} from './checks';
import { useAnalysis } from './hooks';

/** Selects an element in the model and closes the dialog so it can be seen. */
function select(id: string): void { useUi.setState({ selected: [id], selection: id, dialog: null }); }

export function UtilisationBar({ u }: { u: number | null }) {
  const w = u === null ? 0 : Math.min(1, u) * 100;
  return (
    <span className="util" data-testid="utilisation" data-u={u === null ? '' : u.toFixed(3)}>
      <span className="util-bar" aria-hidden="true"><span style={{ width: `${w}%`, background: utilisationColour(u) }} /></span>
      <b className={u !== null && u > 1 ? 'warn-text' : undefined} data-no-i18n>{formatUtilisation(u)}</b>
    </span>
  );
}

const governing = (r: ElementRow) => (r.governing ? r.governing.name : '–');

export function ChecksSection() {
  const run = useResults((s) => s.run);
  const stale = useResults((s) => s.stale);
  const { checks, loading, error, colour, colourBy } = useChecks();
  const nodes = useSession((s) => s.nodes);
  const [material, setMaterial] = useState('');
  const [storey, setStorey] = useState('');
  useEffect(() => { void ensureChecks(); }, [run, stale]);

  const members = useMemo(() => groupBySource(checks?.members ?? []), [checks]);
  const slabs = useMemo(() => surfaceRows(checks?.surfaces ?? []), [checks]);
  const footings = useMemo(() => groupBySource(checks?.footings ?? []), [checks]);
  const names = useMemo(() => new Map([...nodes.values()].filter((n) => n.type === 'IfcBuildingStorey').map((n) => [n.id, n.name ?? n.id] as const)), [nodes]);
  const storeys = storeysOf([...members, ...slabs, ...footings], names);
  const shownMembers = filterRows(members, material, storey);
  const shownSlabs = filterRows(slabs, material, storey);
  const shownFootings = filterRows(footings, material, storey);
  const sum = summary([...shownMembers, ...shownFootings]);
  // The practice table follows the filters above it: a practice of a bar they hide is hidden with it.
  const shownIds = useMemo(() => new Set([...shownMembers.map((r) => r.sourceId), ...shownSlabs.map((r) => r.sourceId), ...shownFootings.map((r) => r.sourceId)]), [shownMembers, shownSlabs, shownFootings]);
  const shownPractices = useMemo(() => practicesFor(checks?.bestPractices ?? [], shownIds), [checks, shownIds]);

  if (!run?.ok) return null;
  return (
    <section className="checks" data-testid="analysis-checks">
      <div className="row between">
        <span className="eyebrow">Checks</span>
        <label className="row small" title="Colour the bars, slabs and walls in the view by their utilisation, from green to red">
          <input type="checkbox" data-testid="checks-colour" checked={colour && colourBy === 'utilisation'} onChange={(e) => { setColour(e.target.checked, 'utilisation'); if (e.target.checked) useResults.setState({ show: true }); }} />Colour the model by utilisation
        </label>
      </div>
      <p className="warn-text small" role="note" data-testid="checks-indicative">Indicative results: the Eurocodes&apos; recommended values and CR 6-2013, not the national annexes&apos;. The checks, the loads and the design values are yours to verify before you rely on them.</p>
      {(checks?.notices ?? []).map((n) => <p key={n} className="warn-text small" role="note" data-testid="checks-notice">{n}</p>)}
      {stale && <p className="warn-text small" role="status">The model has changed since this run: the checks are out of date.</p>}
      {loading && !checks && <p className="muted small">Checking…</p>}
      {error && !checks && <p className="muted small">{error}</p>}
      {checks && (
        <>
          {standardsLine(checks.standards) && (
            <p className="small" data-testid="checks-standards">
              <span>Concrete</span>: <b data-no-i18n>{standardsLine(checks.standards)!.concrete}</b> · <span>Steel</span>: <b data-no-i18n>{standardsLine(checks.standards)!.steel}</b>
            </p>
          )}
          <div className="row wrap">
            <label className="row small"><span>Material</span>
              <select aria-label="Material" data-testid="checks-material" value={material} onChange={(e) => setMaterial(e.target.value)}>
                <option value="">All</option>
                {MATERIALS.map((m) => <option key={m} value={m}>{MATERIAL_LABEL[m]}</option>)}
              </select>
            </label>
            <label className="row small"><span>Storey</span>
              <select aria-label="Storey" data-testid="checks-storey" value={storey} onChange={(e) => setStorey(e.target.value)}>
                <option value="">All</option>
                {storeys.map((s) => <option key={s.id} value={s.id} data-no-i18n>{s.name}</option>)}
              </select>
            </label>
            <span className="muted small" data-testid="checks-summary"><span>Checked</span> <b data-no-i18n>{sum.checked}</b>{sum.over > 0 && <> · <span className="warn-text"><span>over 1</span> <b data-no-i18n>{sum.over}</b></span></>}{sum.worst !== null && <> · <span>worst</span> <b data-no-i18n>{formatUtilisation(sum.worst)}</b></>}</span>
          </div>
          {shownMembers.length > 0 ? (
            <div className="seismic-scroll">
              <table className="standards-table" data-testid="checks-members">
                <thead><tr><th>Element</th><th>Material</th><th title="The most loaded check divided by its resistance: more than 1 fails">Utilisation</th><th title="The design standard the element was checked by">Standard</th><th title="The buckling lengths used about the strong and the weak axis, in metres; hover for k·L, the length from αcr and why">Lcr,y / Lcr,z (m)</th><th>Governing check</th><th>Clause</th><th title="The combination that gives the governing check">Governing combination</th></tr></thead>
                <tbody>
                  {shownMembers.map((r) => (
                    <tr key={r.sourceId} className="clickable" data-testid="checks-member-row" data-id={r.sourceId} onClick={() => select(r.sourceId)}>
                      <td data-no-i18n>{r.name}{r.pieces > 1 ? ` ×${r.pieces}` : ''}</td>
                      <td title={MATERIAL_LABEL[r.material] ?? r.material}><span data-no-i18n>{r.grade || r.material}</span></td>
                      <td><UtilisationBar u={r.utilisation} /></td>
                      <td data-no-i18n data-testid="checks-member-standard">{r.standard ?? ''}</td>
                      <td title={r.lengths ? lengthsTitle(r.lengths) : undefined} data-testid="checks-lcr" data-source={r.lengths ? `${r.lengths.y.source}/${r.lengths.z.source}` : ''} data-no-i18n>
                        {r.lengths ? <>{formatLength(r.lengths.y.used)} <small className="muted">{lengthSource(r.lengths.y)}</small> / {formatLength(r.lengths.z.used)} <small className="muted">{lengthSource(r.lengths.z)}</small></> : '–'}
                      </td>
                      <td>{governing(r) === '–' ? '–' : <span data-no-i18n>{governing(r)}</span>}</td>
                      <td data-no-i18n>{r.governing?.clause ?? ''}</td>
                      <td data-no-i18n>{r.governing?.combinationName ?? ''}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          ) : <p className="muted small">No bar is checked here: steel, concrete and timber bars with a section and a material are.</p>}
          {shownSlabs.length > 0 && <Surfaces rows={shownSlabs} />}
          {shownFootings.length > 0 && <Footings rows={shownFootings} />}
          {(!material || material === 'concrete') && <GlobalSecondOrder rows={checks.globalSecondOrder ?? []} />}
          <MasonryWalls storey={storey} />
          <BestPractices rules={checks.bestPracticeRules ?? 0} rows={shownPractices} total={(checks.bestPractices ?? []).length} scope={checks.bestPracticeScope ?? []} />
          {checks.notes.map((n, i) => <p key={i} className="muted small">{n}</p>)}
        </>
      )}
      <DesignValues />
    </section>
  );
}

function Surfaces({ rows }: { rows: SurfaceRow[] }) {
  return (
    <>
      <span className="eyebrow">Slabs and walls</span>
      <div className="seismic-scroll">
        <table className="standards-table" data-testid="checks-surfaces">
          <thead>
            <tr>
              <th>Element</th><th>Utilisation</th><th>Governing check</th>
              {LAYERS.map((l) => <th key={l} title="The reinforcement required in this layer, the largest over the element (cm²/m)">{LAYER_LABEL[l]} (cm²/m)</th>)}
            </tr>
          </thead>
          <tbody>
            {rows.map((r) => (
              <tr key={r.sourceId} className="clickable" data-testid="checks-surface-row" onClick={() => select(r.sourceId)}>
                <td data-no-i18n>{r.name}</td><td><UtilisationBar u={r.utilisation} /></td><td data-no-i18n>{governing(r)}</td>
                {LAYERS.map((l) => <td key={l} data-no-i18n>{formatArea(r.layers?.[l])}</td>)}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  );
}

/** The pad and strip footings (EN 1992-1-1 9.8.2): the utilisation of each, its governing check and combination; its bars are in its properties. */
function Footings({ rows }: { rows: ElementRow[] }) {
  return (
    <>
      <span className="eyebrow">Footings</span>
      <div className="seismic-scroll">
        <table className="standards-table" data-testid="checks-footings">
          <thead><tr><th>Element</th><th>Utilisation</th><th>Governing check</th><th>Clause</th><th title="The combination that gives the governing check">Governing combination</th></tr></thead>
          <tbody>
            {rows.map((r) => (
              <tr key={r.sourceId} className="clickable" data-testid="checks-footing-row" data-id={r.sourceId} onClick={() => select(r.sourceId)}>
                <td data-no-i18n>{r.name}{r.pieces > 1 ? ` ×${r.pieces}` : ''}</td>
                <td><UtilisationBar u={r.utilisation} /></td>
                <td data-no-i18n>{governing(r)}</td>
                <td data-no-i18n>{r.governing?.clause ?? ''}</td>
                <td data-no-i18n>{r.governing?.combinationName ?? ''}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  );
}

/** EN 1992-1-1 5.8.3.3: the building's vertical load against eq. (5.18)'s limit along X and Y; a verdict on the whole building, so the storey filter leaves it. */
export function GlobalSecondOrder({ rows }: { rows: SwayDto[] }) {
  if (rows.length === 0) return null;
  const notes = [...new Set(rows.flatMap((r) => (r.note ? [r.note] : [])))];
  return (
    <div data-testid="checks-global-second-order">
      <span className="eyebrow"><span>Global second-order effects</span> · <span data-no-i18n>{rows[0].clause}</span></span>
      <div className="seismic-scroll">
        <table className="standards-table">
          <thead>
            <tr>
              <th>Direction</th>
              <th title="The building's total vertical load: the largest of the ultimate combinations"><span data-no-i18n>FV,Ed (kN)</span></th>
              <th title="The load up to which global second-order effects may be ignored (eq. 5.18, k1)"><span data-no-i18n>FV,lim (kN)</span></th>
              <th title="The same limit with k2, for walls verified uncracked at the ultimate limit state"><span data-no-i18n>FV,lim k2 (kN)</span></th>
              <th title="The number of storeys above the building's foot"><span data-no-i18n>ns</span></th>
              <th title="The height from the lowest wall or column foot to the top"><span data-no-i18n>L (m)</span></th>
              <th title="The walls' stiffness, Ecm/γcE times their uncracked second moment of area: the smallest of the storeys"><span data-no-i18n>ΣEcdIc (MN·m²)</span></th>
              <th>Utilisation</th><th>Second-order effects</th>
            </tr>
          </thead>
          <tbody>
            {swayRows(rows).map((r) => (
              <tr key={r.direction} data-testid="checks-sway-row" data-direction={r.direction}>
                <td data-no-i18n>{r.direction}</td>
                {[r.load, r.limit, r.limitUncracked, r.storeys, r.height, r.stiffness].map((v, i) => <td key={i} data-no-i18n>{v}</td>)}
                <td><UtilisationBar u={r.utilisation} /></td>
                <td className={r.verdict === 'May be ignored' ? undefined : 'warn-text'}>{r.verdict}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {notes.map((n) => <p key={n} className="muted small">{n}</p>)}
    </div>
  );
}

/**
 * The project's best practices (docs/plan-fem.md §12.12): the practices its rule pack lists, each beside the element it was read
 * from, pass or fail. Advisory only: they never change the design or the utilisation above, and a project that lists none sees
 * nothing here. Under the table, whatever the rows say, what each practice reads and what it does not read yet (issue #185).
 */
export function BestPractices({ rules, rows, total, scope }: { rules: number; rows: BestPracticeDto[]; total: number; scope: BestPracticeScopeDto[] }) {
  const scopeLines = practiceScopeLines(scope);
  if (rules === 0) return null;
  return (
    <div data-testid="checks-best-practices-block">
      <span className="eyebrow">Project best practices</span>
      {rows.length === 0
        ? <p className="muted small" data-testid="checks-best-practices-empty">{total > 0
          ? 'The filters above hide every element these practices read.'
          : rules === 1
            ? 'The project lists a best practice, and no element here gives the value it reads.'
            : `The project lists ${rules} best practices, and no element here gives the value it reads.`}</p>
        : (
          <div className="seismic-scroll">
            <table className="standards-table" data-testid="checks-best-practices">
              <thead>
                <tr>
                  <th>Element</th><th>Practice</th><th title="The value the design gives against the limit the practice keeps">Value / limit</th>
                  <th>Result</th><th>Asked by</th><th title="The combination the value was read from">Combination</th>
                </tr>
              </thead>
              <tbody>
                {rows.map((r, i) => (
                  <tr key={`${r.key}:${r.elementId}:${i}`} className="clickable" data-testid="checks-best-practice-row" data-ok={r.ok} onClick={() => select(r.elementId)}>
                    <td data-no-i18n>{r.elementName}</td>
                    <td data-no-i18n>{r.name}</td>
                    {r.value == null
                      ? <td className="muted" title="As,min sets this element's bars, not the lever arm: there is no arm to read">{practiceText(r)}</td>
                      : <td data-no-i18n>{practiceText(r)}</td>}
                    <td className={r.ok == null ? 'muted' : r.ok ? 'ok-text' : 'warn-text'} data-testid="checks-best-practice-result"><b>{practiceVerdict(r.ok)}</b></td>
                    <td data-no-i18n>{r.source ?? '–'}</td>
                    <td data-no-i18n>{r.combinationName ?? '–'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      <p className="muted small">Advisory: a best practice is the project&apos;s own, not a norm&apos;s, and it changes neither the checks nor the reinforcement.</p>
      {scopeLines.length > 0 && (
        <div data-testid="checks-best-practice-scope">
          {scopeLines.map((line) => <p key={line} className="muted small">{line}</p>)}
          <p className="muted small">A Pass covers the rows listed and nothing else.</p>
        </div>
      )}
    </div>
  );
}

/** The masonry designer's main table: each wall of a storey with its forces and resistances, and the sums per direction. */
function MasonryWalls({ storey }: { storey: string }) {
  const walls = useChecks((s) => s.walls);
  const list = (walls?.storeys ?? []).filter((s) => s.walls.length > 0 && (!storey || s.id === storey));
  if (list.length === 0) return null;
  return (
    <>
      <span className="eyebrow">Masonry walls</span>
      {list.map((st) => {
        const rows = wallRows(st);
        const sums = wallSums(st);
        return (
          <div key={st.id} data-testid="checks-walls-storey">
            <p className="small"><b data-no-i18n>{st.name}</b></p>
            <div className="seismic-scroll">
              <table className="standards-table" data-testid="checks-walls">
                <thead>
                  <tr>
                    <th>Wall</th><th title="The wall's direction in plan, X or Y (±30°)">Dir.</th><th>L (m)</th><th>t (m)</th>
                    <th title="The axial force at the foot, kN (compression negative); hover a value for its combination">N (kN)</th><th title="The shear force, kN">V (kN)</th><th title="The bending moment in the plane, kN·m">M (kN·m)</th>
                    <th title="The resistance to the axial force, kN">NRd (kN)</th><th title="The resistance to shear, kN">VRd (kN)</th><th title="The resistance to bending in the plane, kN·m">MRd (kN·m)</th>
                    <th>Utilisation</th><th>Governing check</th>
                  </tr>
                </thead>
                <tbody>
                  {rows.map((r) => (
                    <tr key={r.id} className="clickable" data-testid="checks-wall-row" onClick={() => select(r.sourceId)}>
                      <td data-no-i18n>{r.name}</td><td data-no-i18n>{r.direction}</td><td data-no-i18n>{r.length}</td><td data-no-i18n>{r.thickness}</td>
                      <td title={r.nTitle} data-no-i18n>{r.N}</td><td title={r.vTitle} data-no-i18n>{r.V}</td><td title={r.mTitle} data-no-i18n>{r.M}</td>
                      <td data-no-i18n>{r.NRd}</td><td data-no-i18n>{r.VRd}</td><td data-no-i18n>{r.MRd}</td>
                      <td><UtilisationBar u={r.utilisation} /></td><td data-no-i18n>{r.governing}</td>
                    </tr>
                  ))}
                </tbody>
                {sums.length > 0 && (
                  <tfoot>
                    {sums.map((s) => (
                      <tr key={s.direction} data-testid="checks-wall-sum">
                        <td colSpan={2}><span>Sum, direction</span> <b data-no-i18n>{s.direction}</b></td>
                        <td colSpan={2} className="muted" data-no-i18n>{s.walls} · {s.area} m²</td>
                        <td /><td data-no-i18n>ΣV = {s.V}</td><td />
                        <td /><td data-no-i18n>ΣVRd = {s.VRd}</td><td /><td colSpan={2} />
                      </tr>
                    ))}
                  </tfoot>
                )}
              </table>
            </div>
          </div>
        );
      })}
    </>
  );
}

/** The project's design values: the concrete cover (or its derivation from EN 1992-1-1 4.4.1), bars, exposure class and fyk, the masonry's fvk0 and γM, the timber's service class. Empty is the default again. */
function DesignValues() {
  const o = useAnalysis<DesignOptionsDto>('analysis.designOptions');
  if (!o) return null;
  const own = o.project ?? {};
  const set = (key: string, v: number | string | null) => void execute('analysis.setDesign', { [key]: v });
  return (
    <details className="small" data-testid="checks-design-values">
      <summary>Design values of the project</summary>
      <div className="row design-fields">
        {PROJECT_FIELDS.map((f) => (
          <Field key={f.key} label={f.label} title={f.title} test={`design-${f.key}`} value={projectText(own[f.key] as number | undefined, f.scale)}
            placeholder={projectText(o.defaults[f.key], f.scale)} onApply={(text) => { const v = f.key === 'fireResistance' ? parseFireResistance(text) : projectValue(text, f.scale); if (v !== undefined) set(f.key, v); return v !== undefined; }} />
        ))}
        <label className="row small" title="The timber's service class (EN 1995-1-1 2.3.1.3): 1 dry, 2 humid, 3 outdoors; an element can have its own">
          <span>Timber service class</span>
          <select aria-label="Timber service class" data-testid="design-serviceClass" value={(own.serviceClass as number | undefined) ?? ''} onChange={(e) => set('serviceClass', e.target.value === '' ? null : Number(e.target.value))}>
            <option value="">Default</option>
            {[1, 2, 3].map((c) => <option key={c} value={c} data-no-i18n>{c}</option>)}
          </select>
        </label>
        <label className="row small" title="Where the concrete checks take fyk from: the fyk field above, or the steel the project's bars take (Rebar settings, else the rules' default), as Manage → Rules → Reinforcement gives it">
          <span>fyk from</span>
          <select aria-label="fyk from" data-testid="design-fykFrom" value={(own.fykFrom as string | undefined) ?? ''} onChange={(e) => set('fykFrom', e.target.value === '' ? null : e.target.value)}>
            <option value="">Default (the fyk field)</option>
            <option value="setting">The fyk field</option>
            <option value="steel">The bars' steel</option>
          </select>
          {own.fykFrom === 'steel' && <span className="muted" data-no-i18n>{o.steel}: {o.steelFyk != null ? `${Math.round(o.steelFyk / 1e6)} MPa` : '—'}</span>}
        </label>
        <label className="row small" title="Where the concrete checks take the cover to the stirrups from: the Cover field above, or EN 1992-1-1 4.4.1's cnom = cmin + Δcdev worked out from the exposure class, the strength, the bar and the working life (rounded up to 5 mm; fire resistance is not read). The run's notes give the working">
          <span>Cover from</span>
          <select aria-label="Cover from" data-testid="design-coverFrom" value={(own.coverFrom as string | undefined) ?? ''} onChange={(e) => set('coverFrom', e.target.value === '' ? null : e.target.value)}>
            <option value="">Default (the Cover field)</option>
            <option value="setting">The Cover field</option>
            <option value="design">The design (EN 1992-1-1 4.4.1)</option>
          </select>
        </label>
        <label className="row small" title="The execution control that sets the allowance for deviation Δcdev when the cover comes from the design (4.4.1.3): the recommended 10 mm normally, 5 mm in situ under a quality system that measures the cover, 0 for precast with accurate measurement where members out of tolerance are rejected; the concrete NDP profile can give other values">
          <span>Execution control</span>
          <select aria-label="Execution control" data-testid="design-coverControl" value={(own.coverControl as string | undefined) ?? ''} onChange={(e) => set('coverControl', e.target.value === '' ? null : e.target.value)}>
            <option value="">Default (normal control)</option>
            <option value="normal">Normal control</option>
            <option value="inSitu">In situ, cover measured</option>
            <option value="precast">Precast, measured, out-of-tolerance rejected</option>
          </select>
        </label>
        <label className="row small" title="The concrete's quality control (EN 1992-1-1 Table 4.3N): special quality control of the production takes the structural class one lower">
          <span>Concrete quality control</span>
          <select aria-label="Concrete quality control" data-testid="design-concreteQuality" value={(own.concreteQuality as string | undefined) ?? ''} onChange={(e) => set('concreteQuality', e.target.value === '' ? null : e.target.value)}>
            <option value="">Default (normal control)</option>
            <option value="normal">Normal control</option>
            <option value="special">Special control</option>
          </select>
        </label>
        <label className="row small" title="The standard the concrete bars are checked by: the Eurocode (EN 1992-1-1), or ACI 318-25 (beams: flexure, shear, the torsion threshold; columns and slabs not yet)">
          <span>Concrete standard</span>
          <select aria-label="Concrete standard" data-testid="design-concreteStandard" value={(own.concreteStandard as string | undefined) ?? ''} onChange={(e) => set('concreteStandard', e.target.value === '' ? null : e.target.value)}>
            <option value="">Default (EN 1992-1-1)</option>
            {standardsFor(o, 'concrete').map((s) => <option key={s.key} value={s.key} title={s.edition} data-no-i18n>{s.label}</option>)}
          </select>
        </label>
        <label className="row small" title="The standard the steel bars are checked by: the Eurocode (EN 1993-1-1), or AISC 360-22 LRFD (I shapes and HSS: tension, compression, flexure with lateral-torsional buckling, shear, combined forces)">
          <span>Steel standard</span>
          <select aria-label="Steel standard" data-testid="design-steelStandard" value={(own.steelStandard as string | undefined) ?? ''} onChange={(e) => set('steelStandard', e.target.value === '' ? null : e.target.value)}>
            <option value="">Default (EN 1993-1-1)</option>
            {standardsFor(o, 'steel').map((s) => <option key={s.key} value={s.key} title={s.edition} data-no-i18n>{s.label}</option>)}
          </select>
        </label>
        <label className="row small" title="The interaction factors of members in bending and compression (EN 1993-1-1 6.3.3): Annex A (method 1, the Romanian national annex's) or Annex B (method 2)">
          <span>Steel interaction</span>
          <select aria-label="Steel interaction" data-testid="design-steelInteraction" value={(own.steelInteraction as string | undefined) ?? ''} onChange={(e) => set('steelInteraction', e.target.value === '' ? null : e.target.value)}>
            <option value="">Default (Annex A)</option>
            <option value="A">Annex A (method 1)</option>
            <option value="B">Annex B (method 2)</option>
          </select>
        </label>
        <label className="row small" title="Where the design checks take the buckling lengths of steel and timber bars from: the k·L you give, or the lowest buckling mode of the model (αcr, EN 1993-1-1 5.2.2), never shorter than k·L; an element can have its own">
          <span>Buckling lengths</span>
          <select aria-label="Buckling lengths" data-testid="design-bucklingLengths" value={(own.bucklingLengths as string | undefined) ?? ''} onChange={(e) => set('bucklingLengths', e.target.value === '' ? null : e.target.value)}>
            <option value="">Default (k from the user)</option>
            <option value="k">k from the user</option>
            <option value="alpha">From αcr</option>
          </select>
        </label>
        <label className="row small" title="An EN 1992-1-1 concrete column with no free end takes, about each axis with no k or length given, its effective length from what restrains its ends (EN 1992-1-1 5.8.3.2): braced (eq. 5.15) or unbraced (eq. 5.16); auto finds it from the model's walls and braces; an element can have its own">
          <span>Bracing</span>
          <select aria-label="Bracing" data-testid="design-bracing" value={(own.bracing as string | undefined) ?? ''} onChange={(e) => set('bracing', e.target.value === '' ? null : e.target.value)}>
            <option value="">Default (auto)</option>
            <option value="auto">Auto (from walls and braces)</option>
            <option value="braced">Braced</option>
            <option value="unbraced">Unbraced</option>
          </select>
        </label>
        <label className="row small" title="The concrete's exposure class (EN 1992-1-1 Table 4.1, Table 7.1N): the crack-width limit wmax the concrete checks read (XC2, 0.3 mm, by default)">
          <span>Exposure class</span>
          <select aria-label="Exposure class" data-testid="design-exposureClass" value={(own.exposureClass as string | undefined) ?? ''} onChange={(e) => set('exposureClass', e.target.value === '' ? null : e.target.value)}>
            <option value="">{`Default (${o.defaults.exposureClass ?? 'XC2'})`}</option>
            {(o.exposureClass ?? []).map((x) => <option key={x} value={x} data-no-i18n>{x}</option>)}
          </select>
        </label>
        <label className="row small" title="EN 1992-1-1's nationally determined parameters the concrete checks take: the recommended profile, or one the project's rule pack lists (Manage → Rules → Concrete NDPs)">
          <span>Concrete NDPs</span>
          <select aria-label="Concrete NDP profile" data-testid="design-concreteNdp" value={(own.concreteNdp as string | undefined) ?? ''} onChange={(e) => set('concreteNdp', e.target.value === '' ? null : e.target.value)}>
            <option value="">{`Default (${o.concreteNdpFallback ?? o.defaults.concreteNdp})`}</option>
            {(o.concreteNdp ?? []).map((n) => <option key={n} value={n} data-no-i18n>{n}</option>)}
          </select>
        </label>
        <label className="row small" title="EN 1993-1-1's nationally determined parameters the steel checks take (γM0, γM1, γM2, λ̄LT,0, β): the recommended profile, or one the project's rule pack lists (Manage → Rules → Steel NDPs)">
          <span>Steel NDPs</span>
          <select aria-label="Steel NDP profile" data-testid="design-steelNdp" value={(own.steelNdp as string | undefined) ?? ''} onChange={(e) => set('steelNdp', e.target.value === '' ? null : e.target.value)}>
            <option value="">{`Default (${o.steelNdpFallback ?? o.defaults.steelNdp ?? 'recommended'})`}</option>
            {(o.steelNdp ?? []).map((n) => <option key={n} value={n} data-no-i18n>{n}</option>)}
          </select>
        </label>
        <label className="row small" title="EN 1995-1-1's nationally determined parameters the timber checks take (γM, kcr, the deflection limits, snow's duration): the recommended profile, or one the project's rule pack lists (Manage → Rules → Timber NDPs)">
          <span>Timber NDPs</span>
          <select aria-label="Timber NDP profile" data-testid="design-timberNdp" value={(own.timberNdp as string | undefined) ?? ''} onChange={(e) => set('timberNdp', e.target.value === '' ? null : e.target.value)}>
            <option value="">{`Default (${o.timberNdpFallback ?? o.defaults.timberNdp ?? 'recommended'})`}</option>
            {(o.timberNdp ?? []).map((n) => <option key={n} value={n} data-no-i18n>{n}</option>)}
          </select>
        </label>
        <label className="row small" title="The snow's load duration for timber's kmod (EN 1995-1-1 Table 2.2): short-term, or medium-term for a mountain site">
          <span>Snow on timber</span>
          <select aria-label="Snow on timber" data-testid="design-snowDuration" value={(own.snowDuration as string | undefined) ?? ''} onChange={(e) => set('snowDuration', e.target.value === '' ? null : e.target.value)}>
            <option value="">Default (short-term)</option>
            <option value="short">Short-term</option>
            <option value="medium">Medium-term</option>
          </select>
        </label>
      </div>
      <p className="muted">An empty field takes the default. Each change is one undo step; run the analysis again to check with it.</p>
    </details>
  );
}

/** A number typed in a field: applied on Enter or leaving it, put back when it does not read. */
export function Field({ label, title, test, value, placeholder, onApply, width = 64, inGrid = false }: {
  label: string; title: string; test: string; value: string; placeholder?: string; width?: number; onApply: (text: string) => boolean;
  /** The label and the input as a row of a `dl.fields` (a long label has the panel's width, not a flex row's). */
  inGrid?: boolean;
}) {
  const [text, setText] = useState(value);
  useEffect(() => setText(value), [value]);
  const apply = () => { if (text.trim() === value.trim()) return; if (!onApply(text)) setText(value); };
  const input = (
    <input aria-label={label} data-testid={test} style={inGrid ? undefined : { width }} value={text} placeholder={placeholder} onChange={(e) => setText(e.target.value)} onBlur={apply} onKeyDown={(e) => { if (e.key === 'Enter') apply(); }} />
  );
  if (inGrid) return (<><dt title={title}>{label}</dt><dd>{input}</dd></>);
  return (
    <label className="row small" title={title}>
      <span>{label}</span>
      {input}
    </label>
  );
}
