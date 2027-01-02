/** An element's design checks in its properties (docs/plan-fem.md §12.7): each check with its clause, utilisation, combination and values, the notes, the reinforcement required; and the element's own design values (buckling, unrestrained length, service class, span system), each change one analysis.setDesign. Indicative. */

import { Fragment, useEffect, useState } from 'react';
import type { NodeDto } from '../../engine/protocol';
import { execute, query } from '../../engine/session';
import { selectionWith } from '../../shell/params';
import { useResults } from './useResults';
import { useAnalysis } from './hooks';
import { Field, UtilisationBar } from './ChecksSection';
import {
  barReinforcementText, checksOf, footingReinforcementText, formatArea, formatLength, lengthSource, LAYERS, LAYER_LABEL, ownDesign, parseDesignValue, parseFireResistance, parseRibValue, SYSTEM_LABEL, valuesText, JOINT_LABEL, parseJointWidth,
  type AskedChecks, type BarReinforcementDto, type DesignOptionsDto, type RibKey, type ElementCheckDto, type ElementChecksDto, type FootingReinforcementDto, type LengthAxisDto, type LengthsDto, type ReinforcementLayersDto,
} from './checks';
import { BAR_CLASSES } from './results';
import { VirtualFrames } from './VirtualFrames';
import { ensureChecks, useChecks } from './useChecks';
import { applyProposals, BandBadge, ChangeText, toggleLock, Why } from './OptimisationSection';
import { costText, effectiveChanges, massText } from './optimisation';

const SURFACE_CLASSES = ['IfcSlab', 'IfcWall', 'IfcWallStandardCase'] as const;

/**
 * What analysis.check says of an element, asked again for every run (the checks are derived, never kept). The answer carries the
 * id it was asked for: this component keeps its instance when the selection moves to another element, and until that element's
 * answer comes the last one must not stand in for it.
 */
function useElementChecks(id: string): { data: ElementChecksDto | null; asked: boolean } {
  const run = useResults((s) => s.run);
  const stale = useResults((s) => s.stale);
  const [state, set] = useState<AskedChecks>({ id, data: null, asked: false });
  useEffect(() => {
    if (!run?.ok || stale) { set({ id, data: null, asked: false }); return; }
    let live = true;
    void query<ElementChecksDto>('analysis.check', { id }).then((data) => { if (live) set({ id, data, asked: true }); });
    return () => { live = false; };
  }, [id, run, stale]);
  return checksOf(state, id);
}

export function ChecksProps({ node }: { node: NodeDto }) {
  const isBar = (BAR_CLASSES as readonly string[]).includes(node.type);
  const run = useResults((s) => s.run);
  const stale = useResults((s) => s.stale);
  const { data, asked } = useElementChecks(node.id);
  const all: ElementCheckDto[] = data ? [...data.members, ...data.surfaces, ...data.walls, ...(data.footings ?? [])] : [];
  return (
    <>
      <div data-testid="element-checks">
        {!run?.ok || stale ? (
          <p className="muted small">Run the analysis to check this element.</p>
        ) : !asked ? (
          <p className="muted small">Checking…</p>
        ) : all.length === 0 ? (
          <p className="muted small" data-testid="element-checks-none">This element is not checked: a bar of steel, concrete or timber, a concrete slab or wall, or a masonry wall, carried by the analysis.</p>
        ) : all.map((m) => <Member key={m.id} m={m} />)}
        {run?.ok && !stale && asked && all.length > 0 && <ElementBand id={node.id} />}
        <p className="muted small">Indicative: the Eurocodes&apos; recommended values and CR 6-2013; the checks are yours to verify.</p>
      </div>
      {isBar && <DesignFields node={node} />}
      {/* The fire resistance is a concrete slab's or wall's: a wall the run checks as masonry has none. */}
      {(SURFACE_CLASSES as readonly string[]).includes(node.type) && !(data && data.walls.length > 0 && data.surfaces.length === 0) && <SurfaceFields node={node} />}
      {node.type === 'IfcSlab' && <RibFields node={node} />}
    </>
  );
}

/** The element's optimisation band (docs/plan-fem-optimization.md §6): the band, why, and the lock against resizing. */
function ElementBand({ id }: { id: string }) {
  const optimisation = useChecks((s) => s.optimisation);
  const run = useResults((s) => s.run);
  useEffect(() => { void ensureChecks(); }, [run]);
  const m = optimisation?.members.find((x) => x.sourceId === id);
  const [applying, setApplying] = useState(false);
  const [problem, setProblem] = useState<string | null>(null);
  if (!m) return null;
  const p = m.proposal;
  const changes = p ? effectiveChanges(m) : [];
  const apply = async () => {
    setApplying(true); setProblem(null);
    const failed = await applyProposals([{ id: m.sourceId, changes }]);
    setApplying(false);
    if (failed) setProblem(failed);
  };
  return (
    <dl className="fields wrap-labels" data-testid="element-band" data-band={m.band}>
      <dt title="The element's optimisation band: undersized over 1, tight, economic, oversized under the project's limit; concrete by its reinforcement ratio too">Optimisation band</dt>
      <dd><BandBadge band={m.band} /></dd>
      <dt>Why</dt>
      <dd className="small"><Why m={m} /></dd>
      {p && changes.length > 0 && (
        <>
          <dt title="What the engine would change to bring the element into its economic band; nothing changes until you apply it">Proposal</dt>
          <dd className="small" data-testid="element-proposal">
            {p.changes.map((c) => <div key={c.parameter}><ChangeText parameter={c.parameter} from={c.from} to={c.to} /></div>)}
            <div className="row wrap"><BandBadge band={p.band} /><b data-no-i18n>{p.rechecked ? '' : '≈ '}η {(p.rechecked ? p.utilisation : p.estimate).toFixed(2)}</b>
              <span data-no-i18n>{m.current ? `${massText(m.current.mass)} → ` : ''}{massText(p.mass)}{p.cost != null && optimisation?.currency ? ` · ${costText(m.current?.cost, optimisation.currency)} → ${costText(p.cost, optimisation.currency)}` : ''}</span></div>
            <div className="row"><button type="button" className="btn mini" data-testid="element-proposal-apply" disabled={applying || m.locked} onClick={() => void apply()}>Apply proposal</button></div>
            {problem && <div className="warn-text" role="alert">{problem}</div>}
          </dd>
        </>
      )}
      {!p && m.noProposal && (
        <>
          <dt>Proposal</dt>
          <dd className="small muted" data-testid="element-no-proposal" title={m.noProposal.reason}>{m.noProposal.why}</dd>
        </>
      )}
      <dt title="A locked element is classed but never proposed for resizing">Lock</dt>
      <dd>
        <label className="row small">
          <input type="checkbox" data-testid="element-band-lock" checked={m.locked} onChange={() => void toggleLock(m.sourceId, m.locked)} />Locked against resizing
        </label>
      </dd>
    </dl>
  );
}

function Member({ m }: { m: ElementCheckDto }) {
  const lines = m.checks ?? [];
  return (
    <div className="check-member" data-testid="element-check-member">
      <p className="row between small">
        <b data-no-i18n>{m.name}{m.grade ? ` · ${m.grade}` : ''}</b>
        <UtilisationBar u={m.done === false ? null : m.utilisation} />
      </p>
      {lines.length > 0 && (
        <table className="standards-table" data-testid="element-check-lines">
          <thead><tr><th>Check</th><th>Clause</th><th>Utilisation</th><th title="The combination that governs this check">Combination</th></tr></thead>
          <tbody>
            {lines.map((c) => (
              <tr key={`${c.key}|${c.name}`} data-ok={String(c.ok)} className={c.ok ? undefined : 'warn-text'}>
                <td title={c.note || undefined}>
                  <details className="check-line">
                    <summary data-no-i18n>{c.name}</summary>
                    <p className="muted small values" data-no-i18n>{valuesText(c.values)}{c.x != null && c.x > 0 ? ` · x = ${+c.x.toFixed(2)} m` : ''}{c.note ? ` · ${c.note}` : ''}</p>
                  </details>
                </td>
                <td data-no-i18n>{c.clause}</td>
                <td><UtilisationBar u={c.done === false ? null : c.utilisation} /></td>
                <td data-no-i18n>{c.combinationName || c.combination || ''}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
      {(m.notes ?? []).map((n, i) => <p key={i} className="muted small">{n}</p>)}
      {m.reinforcement && <Reinforcement r={m.reinforcement} kind={m.kind} />}
      {m.frames && <VirtualFrames f={m.frames} />}
    </div>
  );
}

function Reinforcement({ r, kind }: { r: BarReinforcementDto | ReinforcementLayersDto | FootingReinforcementDto; kind: string }) {
  const rows = 'asxBottom' in r
    ? LAYERS.map((l) => ({ label: LAYER_LABEL[l], value: `${formatArea(r[l])} cm²/m`, title: undefined }))
    : 'barsL' in r ? footingReinforcementText(r, kind) : barReinforcementText(r).map((x) => ({ ...x, title: undefined }));
  if (rows.length === 0) return null;
  // A footing's bars read "10 bars · 19.6 cm² required": the words are the interface's, so its text is left to the translator.
  const words = 'barsL' in r;
  return (
    <dl className="fields" data-testid="element-reinforcement">
      <dt className="eyebrow">Reinforcement required</dt><dd />
      {rows.map((x) => <Fragment key={x.label}><dt title={x.title}>{x.label}</dt><dd data-no-i18n={words ? undefined : true}>{x.value}</dd></Fragment>)}
    </dl>
  );
}

const JOINT_TITLE = "A concrete beam's joint with concrete cast at another time (EN 1992-1-1 6.2.5): with a surface chosen, the shear across it is checked and the stirrups it needs are counted";

/** The bar's own design values: empty is the default again. */
function DesignFields({ node }: { node: NodeDto }) {
  const own = ownDesign(node.props.analysisDesign);
  const ids = selectionWith(node, (n) => (BAR_CLASSES as readonly string[]).includes(n.type));
  const o = useAnalysis<DesignOptionsDto>('analysis.designOptions');
  const set = (key: string, v: number | string | null) => void execute('analysis.setDesign', { ids, [key]: v });
  const num = (key: 'ky' | 'kz' | 'lcrY' | 'lcrZ' | 'llt' | 'cb' | 'fireResistance' | 'timberInst' | 'timberFin', label: string, title: string) => (
    <Field key={key} label={label} title={title} test={`design-own-${key}`} value={own[key] === undefined ? '' : String(own[key])}
      onApply={(text) => { const v = key === 'fireResistance' ? parseFireResistance(text) : parseDesignValue(text); if (v === undefined) return false; set(key, v); return true; }} />
  );
  return (
    <>
      <dl className="fields" data-testid="design-values">
        <dt className="eyebrow">Design values</dt><dd />
      </dl>
      <div className="row design-fields">
        {num('ky', 'ky', 'The buckling length factor about the strong axis (0.3 to 10): the buckling length is this times the bar\'s length; empty: 0.7 to 2.0 by how its ends are held, or for an EN 1992-1-1 concrete column from what restrains them')}
        {num('kz', 'kz', 'The buckling length factor about the weak axis (0.3 to 10); empty: as for ky')}
        {num('lcrY', 'Lcr,y (m)', 'The buckling length about the strong axis, in metres: instead of the factor')}
        {num('lcrZ', 'Lcr,z (m)', 'The buckling length about the weak axis, in metres: instead of the factor')}
        {num('llt', 'LLT (m)', 'The laterally unrestrained length of a beam, in metres (0: restrained); empty: what the slab it carries gives')}
        {num('cb', 'Cb', 'AISC 360-22 only: the lateral-torsional buckling modification factor Cb (1 to 3); empty: by F1-1 from the moment diagram')}
        {num('fireResistance', 'Fire resistance R (min)', "The fire resistance R, in minutes, this concrete beam or column must hold (30, 60, 90, 120, 180 or 240; 0: not checked; rectangular sections, EN 1992-1-1); empty: the project's")}
        {num('timberInst', 'Timber deflection inst. L/', "The timber bar's instantaneous deflection limit as the span over this number (100 to 1000; a cantilever's span is twice its length); empty: the project's")}
        {num('timberFin', 'Timber deflection final L/', "The timber bar's final deflection limit as the span over this number (100 to 1000; a cantilever's span is twice its length); empty: the project's")}
        <label className="row small" title="Where the buckling lengths come from: the k·L above, or the lowest buckling mode of the model (αcr), never shorter than k·L; empty: the project's">
          <span>Buckling lengths</span>
          <select aria-label="Buckling lengths" data-testid="design-own-bucklingLengths" value={own.bucklingLengths ?? ''} onChange={(e) => set('bucklingLengths', e.target.value === '' ? null : e.target.value)}>
            <option value="">The project&apos;s</option>
            <option value="k">k from the user</option>
            <option value="alpha">From αcr</option>
          </select>
        </label>
        <label className="row small" title="An EN 1992-1-1 concrete column with no free end takes, about each axis with no k or length given, its effective length from what restrains its ends (EN 1992-1-1 5.8.3.2): braced (eq. 5.15) or unbraced (eq. 5.16); auto finds it from the model's walls and braces; empty: the project's">
          <span>Bracing</span>
          <select aria-label="Bracing" data-testid="design-own-bracing" value={own.bracing ?? ''} onChange={(e) => set('bracing', e.target.value === '' ? null : e.target.value)}>
            <option value="">The project&apos;s</option>
            <option value="auto">Auto (from walls and braces)</option>
            <option value="braced">Braced</option>
            <option value="unbraced">Unbraced</option>
          </select>
        </label>
        <label className="row small" title="The timber's service class (EN 1995-1-1 2.3.1.3): 1 dry, 2 humid, 3 outdoors; empty: the project's">
          <span>Service class</span>
          <select aria-label="Service class" data-testid="design-own-serviceClass" value={own.serviceClass ?? ''} onChange={(e) => set('serviceClass', e.target.value === '' ? null : Number(e.target.value))}>
            <option value="">Default</option>
            {[1, 2, 3].map((c) => <option key={c} value={c} data-no-i18n>{c}</option>)}
          </select>
        </label>
        <label className="row small" title="The concrete beam's span/depth system (EN 1992-1-1 Table 7.4N), for the deflection check">
          <span>Span system</span>
          <select aria-label="Span system" data-testid="design-own-system" value={own.system ?? ''} onChange={(e) => set('system', e.target.value === '' ? null : e.target.value)}>
            <option value="">Default</option>
            {(o?.systems ?? Object.keys(SYSTEM_LABEL)).map((s) => <option key={s} value={s}>{SYSTEM_LABEL[s] ?? s}</option>)}
          </select>
        </label>
        <label className="row small" title="Whether it carries partitions liable to be damaged by its deflection (EN 1992-1-1 7.4.2(2)): a span over 7 m (8.5 m for a flat slab) then takes a lower span/depth limit; empty: none">
          <span>Carries partitions</span>
          <select aria-label="Carries partitions" data-testid="design-own-partitions" value={own.partitions ?? ''} onChange={(e) => set('partitions', e.target.value === '' ? null : e.target.value)}>
            <option value="">Default</option>
            <option value="yes">Partitions on it</option>
            <option value="no">No partitions</option>
          </select>
        </label>
      </div>
      {(node.type === 'IfcBeam' || node.type === 'IfcMember') && (
        <dl className="fields wrap-labels" data-testid="joint-values">
          <dt title={JOINT_TITLE}>Joint surface</dt>
          <dd>
            <select aria-label="Joint surface" title={JOINT_TITLE} data-testid="design-own-jointSurface" value={own.jointSurface ?? ''} onChange={(e) => set('jointSurface', e.target.value === '' ? null : e.target.value)}>
              <option value="">No joint</option>
              {Object.entries(JOINT_LABEL).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
            </select>
          </dd>
          {own.jointSurface && (
            <Field inGrid label="Joint width (m)" title="The width of that joint, in metres (0.05 to 3); empty: the web's width" test="design-own-jointWidth"
              value={own.jointWidth === undefined ? '' : String(own.jointWidth)} onApply={(text) => { const v = parseJointWidth(text); if (v === undefined) return false; set('jointWidth', v); return true; }} />
          )}
        </dl>
      )}
      <p className="muted small">An empty field takes the default. Each change is one undo step; run the analysis again to check with it.</p>
      <BucklingLengths node={node} />
    </>
  );
}

/** A concrete slab's or wall's own fire resistance: empty is the project's. */
function SurfaceFields({ node }: { node: NodeDto }) {
  const own = ownDesign(node.props.analysisDesign);
  const ids = selectionWith(node, (n) => (SURFACE_CLASSES as readonly string[]).includes(n.type));
  return (
    <>
      <dl className="fields" data-testid="surface-design-values">
        <dt className="eyebrow">Design values</dt><dd />
      </dl>
      <div className="row wrap">
        <Field label="Fire resistance R (min)" title="The fire resistance R, in minutes, this concrete slab or wall must hold (30, 60, 90, 120, 180 or 240; 0: not checked; EN 1992-1-1); empty: the project's"
          test="design-own-fireResistance" value={own.fireResistance === undefined ? '' : String(own.fireResistance)}
          onApply={(text) => { const v = parseFireResistance(text); if (v === undefined) return false; void execute('analysis.setDesign', { ids, fireResistance: v }); return true; }} />
      </div>
    </>
  );
}

/**
 * A slab's ribs (EN 1992-1-1 5.3.1(6), docs/plan-fem.md §12.3): spacing, width and flange together make it a ribbed floor
 * whose checks are the ribs'; a joist-and-block floor type gives them itself, and a value typed here wins over the type's.
 * Ribs both ways make it a two-way (waffle) floor: a second way across the first, with its own spacing, width and span.
 */
function RibFields({ node }: { node: NodeDto }) {
  const own = ownDesign(node.props.analysisDesign);
  const ids = selectionWith(node, (n) => n.type === 'IfcSlab');
  const o = useAnalysis<DesignOptionsDto>('analysis.designOptions');
  const set = (key: string, v: number | string | null) => void execute('analysis.setDesign', { ids, [key]: v });
  const num = (key: RibKey, label: string, test: string) => (
    <Field key={key} inGrid label={label} title={label} test={test} value={own[key] === undefined ? '' : String(own[key])}
      onApply={(text) => { const v = parseRibValue(key, text); if (v === undefined) return false; set(key, v); return true; }} />
  );
  return (
    <>
      <p className="eyebrow">Ribbed or waffle slab</p>
      <dl className="fields wrap-labels" data-testid="rib-values">
        <dt title="Rib directions">Rib directions</dt>
        <dd>
          <select aria-label="Rib directions" data-testid="design-own-ribWays" value={own.ribWays === 'two' ? 'two' : ''} onChange={(e) => set('ribWays', e.target.value === '' ? null : e.target.value)}>
            <option value="">One way</option>
            <option value="two">Both ways (waffle)</option>
          </select>
        </dd>
        {num('ribSpacing', 'Rib axis spacing (m)', 'design-own-ribSpacing')}
        {num('ribWidth', 'Rib width (m)', 'design-own-ribWidth')}
        {num('ribFlange', 'Flange thickness (m)', 'design-own-ribFlange')}
        {num('ribAngle', 'Rib angle (°)', 'design-own-ribAngle')}
        {num('ribSpan', 'Rib span (m)', 'design-own-ribSpan')}
        {own.ribWays === 'two' && num('ribSpacing2', 'Second way: rib axis spacing (m)', 'design-own-ribSpacing2')}
        {own.ribWays === 'two' && num('ribWidth2', 'Second way: rib width (m)', 'design-own-ribWidth2')}
        {own.ribWays === 'two' && num('ribSpan2', 'Second way: rib span (m)', 'design-own-ribSpan2')}
        {own.ribWays !== 'two' && num('ribTransverse', "Cross ribs' clear spacing (m)", 'design-own-ribTransverse')}
        <dt title="Blocks between the ribs">Blocks between the ribs</dt>
        <dd>
          <select aria-label="Blocks between the ribs" data-testid="design-own-ribBlocks" value={own.ribBlocks ?? ''} onChange={(e) => set('ribBlocks', e.target.value === '' ? null : e.target.value)}>
            <option value="">Default</option>
            <option value="yes">Permanent blocks</option>
            <option value="no">No permanent blocks</option>
          </select>
        </dd>
        <dt title="Span system">Span system</dt>
        <dd>
          <select aria-label="Span system" data-testid="design-own-system" value={own.system ?? ''} onChange={(e) => set('system', e.target.value === '' ? null : e.target.value)}>
            <option value="">Default</option>
            {(o?.systems ?? Object.keys(SYSTEM_LABEL)).map((s) => <option key={s} value={s}>{SYSTEM_LABEL[s] ?? s}</option>)}
          </select>
        </dd>
      </dl>
      <p className="muted small">Spacing, width and flange together make this a ribbed floor, checked as its ribs are: the width must be under the spacing and the flange under the slab&apos;s depth, and the ribs must run along x or along y (0°, 90° or 180°). A beam-and-block floor gives them itself; a value here wins. Empty: the floor type&apos;s, else a solid slab.</p>
      {own.ribWays !== 'two' && <p className="muted small">The cross ribs&apos; clear spacing is optional: empty, that condition is not verified.</p>}
      <p className="muted small">Empty rib span: the outline&apos;s whole extent along the ribs. Empty span system: simply supported, K = 1.0 (Table 7.4N).</p>
      {own.ribWays === 'two' && (
        <p className="muted small">Ribs in both directions (a waffle floor): a second way of ribs runs across the first under the same flange, with the first way&apos;s spacing and width unless its own are given. Each way is checked as one-way ribs are, from Wood–Armer&apos;s moments, and the other way&apos;s ribs are its cross ribs. The first way runs along x unless the angle says 90°; the ribs along y lie one bar above those along x, and the deflection is read on the shorter span (the longer for a flat slab).</p>
      )}
    </>
  );
}

/** What analysis.check says of the bar's buckling lengths: k·L, the one from αcr and which is used. */
function BucklingLengths({ node }: { node: NodeDto }) {
  const run = useResults((s) => s.run);
  const stale = useResults((s) => s.stale);
  const { data } = useElementChecks(node.id);
  const l = data?.members.find((m) => m.lengths)?.lengths;
  if (!run?.ok || stale || !l) return null;
  return (
    <div className="small" data-testid="design-lengths" data-source={`${l.y.source}/${l.z.source}`}>
      <span className="eyebrow">Buckling lengths</span>
      <AxisLengths name="Strong axis (y-y)" a={l.y} l={l} />
      <AxisLengths name="Weak axis (z-z)" a={l.z} l={l} />
      {l.informative && <p className="muted">αcr lengths are shown only (concrete: EN 1992-1-1 5.8.3.2)</p>}
    </div>
  );
}

export function AxisLengths({ name, a, l }: { name: string; a: LengthAxisDto; l: LengthsDto }) {
  const hasAlpha = a.alpha != null && Number.isFinite(a.alpha);
  return (
    <div data-testid="design-lengths-axis">
      <b>{name}</b>
      <dl className="fields">
        <dt>k·L</dt><dd data-no-i18n>{formatLength(a.kL)} m</dd>
        <dt>From αcr</dt><dd data-no-i18n>{hasAlpha ? `${formatLength(a.alpha)} m (αcr = ${a.alphaCr != null ? +a.alphaCr.toFixed(2) : '–'}${a.mode != null ? `, mode ${a.mode}` : ''})` : '–'}</dd>
        <dt>Used</dt><dd data-no-i18n>{l.informative && a.source !== 'restraints' ? '–' : `${formatLength(a.used)} m (${lengthSource(a)})`}</dd>
      </dl>
      {a.how && <p className="muted" data-no-i18n>{a.how}</p>}
    </div>
  );
}
