/**
 * The stair configurator: the project's stair types, one being edited on
 * three tabs (the shape, the rules, the construction with the finish and the
 * railing), a preview in plan and in section worked out by the engine for a
 * height to try, and the checks against the rules. Lengths in the project's unit.
 * Ramps are made here too (decision 252): a type of kind "ramp" climbs by its
 * slope, in flights no longer than its longest run, with landings between.
 */

import { ColourField } from '../../shell/ColourField';
import { Fragment, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { List, Plus, Trash2, X } from 'lucide-react';
import { useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { ofClass, relatedOf } from '../../engine/model';
import { formatLength, lengthText } from '../../engine/unitsStore';
import { LengthField, NumberField } from '../../shell/cells';
import { MaterialPicker } from '../core/MaterialPicker';
import { PendingDialog } from '../core/PendingDialog';
import { ChecksList, percent, type StairNumbers } from './StairSection';
import { DrawingLayer } from '../../viewport/DrawingLayer';
import type { DrawingDto } from '../../viewport/drawing';
import { deleteType } from '../core/deleteType';
import { SaveTypeToLibrary } from '../core/SaveTypeToLibrary';
import { TypeListActions, endsOf } from '../../shell/TypeListActions';
import { TypeMarkField } from '../core/MarkField';
import { TypeParamsBlock, useNewTypeDraft } from '../../shell/TypeParamsBlock';
import { typeToEdit } from '../../shell/typeToEdit';
import { ActionBar, DialogFrame, FrameGroup, FrameTabs, PreviewPane } from '../../shell/DialogFrame';
import { useDialogFrames, useFrameState, withTab } from '../../shell/dialogFrameState';
import { STAIR_TABS, stairSummaries } from './typeFrameTabs';
import { roundSize as roundSizeOf } from './stairRound';

interface Rules { set: string; riserMin: number; riserMax: number; riserTarget: number; treadMin: number; treadMax: number; treadTarget: number; stepMin: number; stepMax: number; minWidth: number; maxRisers: number; headroom: number; maxSlope: number; minRisers?: number;
  /** In-app report #323: a round stair's least tread on its inner side (0: not checked), measured this far in from the inner edge. */
  innerTreadMin?: number; innerTreadAt?: number }
interface Spec {
  kind: string; name: string; shape: string; turn: string; winders: number; width: number; gap: number; landingLength: number;
  /** A U turned by winders (report #109): the second corner's winders (null: as the first's) and the straight treads between the corners. */
  windersEnd?: number | null; between?: number;
  /** A four-flight stair turned by winders (a user's question, 24.12.2026): the second corner's winders (null: as the first's); windersEnd is its third's. */
  windersMid?: number | null;
  rules: Rules;
  construction: { kind: string; waist: number; landingThickness: number; concrete: string; landingBeamWidth?: number | null; landingBeamDepth?: number | null; footingDepth?: number | null; footingWidth?: number; smoothSoffit?: boolean };
  /** topTread (report #220): one more tread at the top, flush with the upper floor; the risers the same. */
  /**
   * Report #213: nosingOnFinish models the nosing on the tread finish; riserThickness and riserMaterial a riser finish; bed (and
   * bedMaterial) the mortar or adhesive under and behind the finishes. The concrete is set back by them, the finished steps the same.
   */
  finish: { treadThickness: number; treadMaterial: string; nosing: number; topTread?: boolean; nosingOnFinish?: boolean; riserThickness?: number; riserMaterial?: string | null; bed?: number; bedMaterial?: string | null };
  railing: { sides: string; height: number; barSize: number; postSize: number; postSpacing: number; style?: string; profile?: string; balusterSpacing?: number; inset?: number; extension?: number; color?: string | null };
  slope: number;
  /** A rise of its own (entrance steps); null: up to the storey above. Climbed from below the storey's level up to it, or from the level up. */
  rise?: number | null; riseFrom?: string;
  /** A ramp's longest flight before a landing (0: no limit). */
  maxRun?: number;
  /** A spiral's or curved stair's inner radius, the degrees it turns through (null: as the risers and tread make it), a split stair's side flights' width. */
  innerRadius?: number; sweep?: number | null; sideWidth?: number | null;
  /** In-app report #323: a spiral with or without its pole; a round stair sized by its inner radius and width, its outer radius and width, or both radii. */
  pole?: boolean; radiusBy?: 'inner' | 'outer' | 'both'; outerRadius?: number;
  /** What a plan writes on it (report #46), and how it draws the part over the plan's cut and the break line (report #143). */
  symbols?: Symbols | null;
  landingWidth?: number; landingRiser?: number | null;
  /** How a plan of the storey above draws the flight from the lower storey (forum topic 501); null: continuous (a type saved before). */
  lowerFlight?: LowerFlight | null;
}
type LowerFlight = 'continuous' | 'dashed' | 'halftone';
/**
 * numbersAboveCut (report #219): false numbers only the steps under the plan's cut. upText, downText (forum topic 501): the type's
 * own words by the arrow; empty, the project's drawing language's (UP and DN in English, SUBE and BAJA in Spanish).
 */
interface Symbols { numbers: boolean; label: boolean; up: boolean; aboveCut?: 'dashed' | 'hidden' | 'whole'; break?: 'zigzag' | 'double'; numbersAboveCut?: boolean; upText?: string | null; downText?: string | null }
const SYMBOLS: Symbols = { numbers: false, label: false, up: true, aboveCut: 'dashed', break: 'zigzag', numbersAboveCut: true };
interface Defaults { spec: Spec; ramp?: Spec; rampShapes?: string[]; rules: Record<string, Rules>; shapes: string[]; turns: string[]; sides: string[]; constructions?: string[]; railingStyles?: string[]; library?: { key: string; spec: Spec }[] }

const SHAPES: Record<string, string> = { straight: 'Straight', 'straight-landing': 'Straight with landing', l: 'L shape', u: 'U shape (dog-leg with no gap)', spiral: 'Spiral', curved: 'Curved', split: 'Split (bifurcated)', square: 'Four flights (square well)' };
const RAMP_SHAPES: Record<string, string> = { straight: 'Straight', 'straight-landing': 'Straight, with landings', l: 'L shape', u: 'Switchback (back and forth)' };
const RAMP_CONSTRUCTIONS: Record<string, string> = { rc: 'A sloping slab of reinforced concrete', solid: 'Solid, cast on the ground' };
const CONSTRUCTIONS: Record<string, string> = { rc: 'Waist slab under the steps', solid: 'Solid, cast on the ground', treads: 'Open treads (cantilevered, floating)', stringers: 'Treads on stringers' };
const RAILINGS: Record<string, string> = { bar: 'Posts and a handrail', balusters: 'Balusters', glass: 'Glass panels', cable: 'Cables', panel: 'Solid balustrade' };

/** A field of the editor in its tab and group: the old layout shows a tab's fields in order (`head` before the field, a heading of its own), the new frame by group. */
interface Frag { key: string; tab: 'shape' | 'rules' | 'construction'; group: string; when?: boolean; head?: ReactNode; node: ReactNode }

/** A labelled length (the shared field: the project's unit, one commit on blur or Enter). */
function Mm({ label, value, onChange, field }: { label: string; value: number; onChange: (m: number) => void; step?: number; field?: string }) {
  return (
    <label className="field-line" data-field={field}><span className="eyebrow">{label}</span>
      <LengthField metres={value} onCommit={(m) => { if (m != null) onChange(m); }} />
    </label>
  );
}

/** A labelled whole number (risers, winders): the shared field. */
function Count({ label, value, min, max, after, onChange }: { label: string; value: number; min: number; max: number; after?: string; onChange: (n: number) => void }) {
  return (
    <label className="field-line"><span className="eyebrow">{label}</span>
      <NumberField value={value} integer min={min} max={max} onCommit={(n) => { if (n != null) onChange(n); }} />{after && <span className="muted small"> {after}</span>}
    </label>
  );
}

/** A view's drawing fitted into a box, as the generator made it: pens with their widths, dashes and hatches at the view's scale. */
function Drawn({ drawing, width, label }: { drawing: DrawingDto | null; width: number; label: string }) {
  const pad = 12;
  const b = drawing?.bounds ?? [0, 0, 1, 1];
  const bw = Math.max(b[2] - b[0], 0.5), bh = Math.max(b[3] - b[1], 0.5);
  const k = (width - 2 * pad) / bw;
  const height = Math.max(120, Math.round(bh * k + 2 * pad));
  const toScreen = (p: { x: number; y: number }) => ({ x: pad + (p.x - b[0]) * k, y: height - pad - (p.y - b[1]) * k });
  return (
    <svg viewBox={`0 0 ${width} ${height}`} width={width} height={height} aria-label={label}>
      {drawing && drawing.pens.length > 0 ? <DrawingLayer drawing={drawing} toScreen={toScreen} pxPerMetre={k} /> : <text x={width / 2} y={height / 2} textAnchor="middle" fontSize={11} fill="#888">{label}…</text>}
    </svg>
  );
}

/** The project's rules for a stair set (docs/plan-user-extensibility.md §5.4): the rule pack in use, over Lapin's. */
const projectRules = (set: string) => query<Omit<Rules, 'set'>>('architecture.stairRules', { set }).then((r) => (r ? { ...r, set } as Rules : null));

export function StairTypesDialog() {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const info = useSession((s) => s.info);
  const error = useSession((s) => s.error);
  const model = useMemo(() => ({ nodes, relations }), [nodes, relations]);
  const types = [...ofClass(model, 'IfcStairType'), ...ofClass(model, 'IfcRampType')];
  const defaults = info?.catalogs['architecture.stairDefaults'] as unknown as Defaults | undefined;
  const [editing, setEditing] = useState<string | null>(typeToEdit('stairTypes') ?? types[0]?.id ?? null);
  const [spec, setSpec] = useState<Spec | null>(null);
  const [tab, setTab] = useState<'shape' | 'rules' | 'construction'>('shape');
  const [height, setHeight] = useState(3.0);
  const [preview, setPreview] = useState<StairNumbers | null>(null);
  const [drawn, setDrawn] = useState<{ plan: DrawingDto; section: DrawingDto } | null>(null);
  // Bumped by New stair type (or New ramp type), so the editor reloads the default even when no type was picked.
  const [freshTick, setFreshTick] = useState(0);
  const [freshKind, setFreshKind] = useState<'stair' | 'ramp'>('stair');
  // A new type's mark and parameters (issues #146, #147), sent with it by Create type.
  const draft = useNewTypeDraft();
  // The new dialog frame (View → Interface…, off by default).
  const frameOn = useDialogFrames((s) => s.newFrame);
  const [fs, updateFs] = useFrameState('stairTypes');
  const modelRef = useRef(model);
  modelRef.current = model;

  useEffect(() => {
    const t = editing ? modelRef.current.nodes.get(editing) : undefined;
    const s = (t?.props.spec as unknown as Spec | undefined) ?? (freshKind === 'ramp' ? defaults?.ramp : defaults?.spec) ?? null;
    setSpec(s ? structuredClone(s) : null);
    // A new type starts from the project's rules for its set (the rule pack in use), not the catalog's.
    if (!t && s) {
      let live = true;
      void projectRules(s.rules.set).then((r) => { if (live && r) setSpec((cur) => (cur && cur.rules.set === r.set ? { ...cur, rules: r } : cur)); });
      return () => { live = false; };
    }
  }, [editing, defaults, freshTick, freshKind]);

  useEffect(() => {
    if (!spec) return;
    let live = true;
    void query<StairNumbers>('architecture.stairPreview', { spec, height }).then((p) => { if (live) setPreview(p); });
    // The drawings take a moment (a session of their own): asked for once the spec has settled.
    const t = setTimeout(() => {
      void query<{ plan: DrawingDto; section: DrawingDto }>('architecture.stairDrawing', { spec, height }).then((d) => { if (live) setDrawn(d); });
    }, 250);
    return () => { live = false; clearTimeout(t); };
  }, [spec, height]);

  if (!spec || !defaults) return <PendingDialog title="Stair types" />;
  const set = (patch: Partial<Spec>) => setSpec({ ...spec, ...patch });
  const close = () => useUi.setState({ dialog: null });
  const fresh = (kind: 'stair' | 'ramp') => { setEditing(null); setFreshKind(kind); setFreshTick((n) => n + 1); };
  const ramp = spec.kind === 'ramp';
  const round = spec.shape === 'spiral' || spec.shape === 'curved';
  const radiusBy = spec.radiusBy ?? 'inner';
  const roundSize = roundSizeOf(spec);
  const placeWith = (id: string) => useUi.setState(ramp ? { rampTypeId: id } : { stairTypeId: id });
  const save = async () => {
    if (editing) await execute('architecture.updateStairType', { id: editing, spec });
    else {
      const r = await execute('architecture.createStairType', { spec, ...draft.args() }) as { id?: string } | null;
      if (r?.id) { draft.reset(); setEditing(r.id); placeWith(r.id); }
    }
  };

  const W = 480;
  // Every field of the editor in the tab and group where the new frame puts it; the old layout shows each tab's fields in this order.
  const frags: Frag[] = [
    { key: 'shape-ramp', tab: 'shape', group: 'shape', when: ramp, node: (<>
                <label className="field-line"><span className="eyebrow">Shape</span>
                  <select data-field="ramp-shape" value={spec.shape} onChange={(e) => set({ shape: e.target.value })}>{(defaults.rampShapes ?? Object.keys(RAMP_SHAPES)).map((s) => <option key={s} value={s}>{RAMP_SHAPES[s] ?? s}</option>)}</select>
                </label>
                <Mm label="Width" value={spec.width} onChange={(v) => set({ width: Math.max(0.5, v) })} />
                {spec.shape === 'u' && <Mm label="Gap between flights" value={spec.gap} onChange={(v) => set({ gap: Math.max(0, v) })} />}
                <label className="field-line"><span className="eyebrow">Slope</span>
                  <NumberField testId="ramp-type-slope" value={Math.round(spec.slope * 1000) / 10} min={0.5} max={50} suffix="%" onCommit={(n) => { if (n != null) set({ slope: n / 100 }); }} />
                </label>
                <p className="muted small">{`1 : ${Math.round(1 / spec.slope)}`} · {'the run in plan is the height over the slope'}</p>
                <Mm label="Longest flight" value={spec.maxRun ?? 9} onChange={(v) => set({ maxRun: Math.max(0, v) })} />
                <p className="muted small">Longer, the ramp is split into flights with landings between (0: no limit).</p>
                {spec.shape !== 'straight' && spec.shape !== 'l' && <Mm label="Landing length" value={spec.landingLength} onChange={(v) => set({ landingLength: Math.max(0, v) })} />}
</>) },
    { key: 'shape', tab: 'shape', group: 'shape', when: !ramp, node: (<>
                <label className="field-line"><span className="eyebrow">Shape</span>
                  <select value={spec.shape} onChange={(e) => set({ shape: e.target.value })}>{defaults.shapes.map((s) => <option key={s} value={s}>{SHAPES[s] ?? s}</option>)}</select>
                </label>
                {(spec.shape === 'l' || spec.shape === 'u' || spec.shape === 'square') && <>
                  <label className="field-line"><span className="eyebrow">{spec.shape === 'square' ? 'Corners made as' : 'Turn made as'}</span>
                    <select value={spec.turn} onChange={(e) => set({ turn: e.target.value })}>{defaults.turns.map((t) => <option key={t} value={t}>{t}</option>)}</select>
                  </label>
                  {spec.turn === 'winders' && spec.shape === 'l' && <Count label="Winders per quarter turn" min={1} max={6} value={spec.winders} onChange={(winders) => set({ winders })} />}
                  {spec.turn === 'winders' && spec.shape === 'u' && <>
                    <Count label="Winders at the first corner" min={1} max={6} value={spec.winders} onChange={(winders) => set({ winders })} />
                    <Count label="Winders at the second corner" min={1} max={6} value={spec.windersEnd ?? spec.winders} onChange={(windersEnd) => set({ windersEnd })} />
                    <Count label="Straight treads between the corners" min={0} max={12} value={spec.between ?? 0} onChange={(between) => set({ between })} />
                    {((spec.between ?? 0) > 0 || (spec.windersEnd ?? spec.winders) !== spec.winders) && <p className="muted small">Each corner turns on its own; the well between the flights is as wide as the straight treads.</p>}
                  </>}
                  {spec.turn === 'winders' && spec.shape === 'square' && <>
                    <Count label="Winders at the first corner" min={1} max={6} value={spec.winders} onChange={(winders) => set({ winders })} />
                    <Count label="Winders at the second corner" min={1} max={6} value={spec.windersMid ?? spec.winders} onChange={(windersMid) => set({ windersMid })} />
                    <Count label="Winders at the third corner" min={1} max={6} value={spec.windersEnd ?? spec.winders} onChange={(windersEnd) => set({ windersEnd })} />
                  </>}
                </>}
                {spec.shape === 'square' && <>
                  <Mm label="Least side of the well" value={spec.gap} onChange={(v) => set({ gap: Math.max(0, v) })} />
                  <p className="muted small">Four flights round the well, the risers split evenly. Each side of the well is as long as the flights along it, and at least this; a shorter flight starts past its corner. Each corner is a square as wide as the stair.</p>
                </>}
                {(spec.shape === 'split' || (spec.shape === 'u' && !(spec.turn === 'winders' && ((spec.between ?? 0) > 0 || (spec.windersEnd ?? spec.winders) !== spec.winders)))) && <Mm label="Gap between flights" value={spec.gap} onChange={(v) => set({ gap: Math.max(0, v) })} />}
                {!(round && radiusBy === 'both') && <Mm label={spec.shape === 'split' ? 'Width of the main flight' : 'Width'} value={spec.width} onChange={(v) => set({ width: Math.max(0.5, v) })} />}
                {spec.shape === 'split' && <Mm label="Width of the side flights" value={spec.sideWidth ?? Math.max(spec.rules.minWidth, Math.round(spec.width * 0.6 / 0.05) * 0.05)} onChange={(v) => set({ sideWidth: Math.max(0.5, v) })} />}
                {(spec.shape === 'spiral' || spec.shape === 'curved') && <>
                  {/* In-app report #323: sized by the inner radius and the width, the outer radius and the width, or both radii; the third worked out. */}
                  <label className="field-line"><span className="eyebrow">Sized by</span>
                    <select data-field="stair-radius-by" value={radiusBy} onChange={(e) => {
                      const by = e.target.value as 'inner' | 'outer' | 'both';
                      set({ radiusBy: by, outerRadius: by === 'inner' ? spec.outerRadius ?? 0 : spec.outerRadius && spec.outerRadius > 0 ? spec.outerRadius : roundSize.inner + roundSize.width });
                    }}>
                      <option value="inner">Inner radius and width</option><option value="outer">Outer radius and width</option><option value="both">Inner and outer radius</option>
                    </select>
                  </label>
                  {radiusBy !== 'outer' && <Mm field="stair-inner-radius" label="Inner radius" value={spec.innerRadius ?? 0.1} onChange={(v) => set({ innerRadius: Math.max(0.03, v) })} />}
                  {radiusBy !== 'inner' && <Mm field="stair-outer-radius" label="Outer radius" value={spec.outerRadius ?? roundSize.inner + roundSize.width} onChange={(v) => set({ outerRadius: Math.max(0.1, v) })} />}
                  <p className="muted small" data-field="stair-round-derived">
                    {radiusBy === 'inner' ? <>{'Outer radius'}: {formatLength(roundSize.inner + roundSize.width)}</>
                      : radiusBy === 'outer' ? <>{'Inner radius'}: {formatLength(roundSize.inner)}</>
                      : <>{'Width'}: {formatLength(roundSize.width)}</>}
                  </p>
                  {spec.shape === 'spiral' && (
                    <label className="row small">
                      <input type="checkbox" data-field="stair-pole" checked={spec.pole ?? true} onChange={(e) => set({ pole: e.target.checked })} />
                      Round a pole
                    </label>
                  )}
                  <label className="field-line"><span className="eyebrow">Turns through (°)</span>
                    <NumberField testId="sweep" placeholder="as the tread makes it" value={spec.sweep ?? null} blank min={1} onCommit={(n) => set({ sweep: n })} /></label>
                  <p className="muted small">Empty: as the risers and the tread make it. Given: the tread follows from it.</p>
                </>}
                {spec.shape !== 'straight' && spec.shape !== 'spiral' && spec.shape !== 'curved' && spec.shape !== 'square' && <Mm label="Landing length" value={spec.landingLength} onChange={(v) => set({ landingLength: Math.max(0, v) })} />}
                {spec.shape === 'l' && spec.turn !== 'winders' && <Mm label="Landing width" value={spec.landingWidth ?? 0} onChange={(v) => set({ landingWidth: Math.max(0, v) })} />}
                {spec.shape !== 'straight' && spec.shape !== 'spiral' && spec.shape !== 'curved' && (
                  <label className="field-line"><span className="eyebrow">Landing after step</span>
                    <NumberField testId="landing-riser" placeholder="halfway" value={spec.landingRiser ?? null} blank integer min={1} max={60} onCommit={(n) => set({ landingRiser: n })} /></label>
                )}
                {spec.shape !== 'straight' && spec.shape !== 'spiral' && spec.shape !== 'curved' && spec.shape !== 'square' && spec.landingLength === 0 && <p className="muted small">Landing length 0: as the width.</p>}
</>) },
    { key: 'plan', tab: 'shape', group: 'plan', when: !ramp, head: (<>
                <p className="eyebrow">In plan</p>
</>), node: (<>
                {(['numbers', 'label', 'up'] as const).map((k) => (
                  <label key={k} className="row small">
                    <input type="checkbox" data-field={`symbols-${k}`} checked={(spec.symbols ?? SYMBOLS)[k]}
                      onChange={(e) => set({ symbols: { ...SYMBOLS, ...spec.symbols, [k]: e.target.checked } })} />
                    {k === 'numbers' ? 'Number the steps' : k === 'label' ? 'Label: risers, riser and tread, width' : '"UP" at the foot of the arrow'}
                  </label>
                ))}
                {/* Forum topic 501: the words by the arrow follow the drawing language unless the type gives its own (a local notation). */}
                {(spec.symbols ?? SYMBOLS).up && (['upText', 'downText'] as const).map((k) => (
                  <label key={k} className="field-line" title="Empty: the word of the project's drawing language (Manage → Drafting standards → Drawing language)">
                    <span className="eyebrow">{k === 'upText' ? 'Word for up' : 'Word for down'}</span>
                    <input type="text" data-field={`symbols-${k}`} placeholder="as the drawing language" value={spec.symbols?.[k] ?? ''}
                      onChange={(e) => set({ symbols: { ...SYMBOLS, ...spec.symbols, [k]: e.target.value.trim() === '' ? null : e.target.value } })} />
                  </label>
                ))}
                {/* Report #143: a plan cuts the stair at its cut plane, with a break line; what lies over the cut is dashed, left out, or the stair drawn whole. */}
                <label className="field-line"><span className="eyebrow">Over the cut plane</span>
                  <select data-field="symbols-above-cut" value={spec.symbols?.aboveCut ?? 'dashed'} onChange={(e) => set({ symbols: { ...SYMBOLS, ...spec.symbols, aboveCut: e.target.value as Symbols['aboveCut'] } })}>
                    <option value="dashed">Dashed</option><option value="hidden">Not drawn</option><option value="whole">Whole stair, no cut</option>
                  </select>
                </label>
                {/* Report #219: the steps over the cut drawn (dashed) but not numbered. */}
                {(spec.symbols ?? SYMBOLS).numbers && (spec.symbols?.aboveCut ?? 'dashed') === 'dashed' && (
                  <label className="row small">
                    <input type="checkbox" data-field="symbols-numbers-above-cut" checked={spec.symbols?.numbersAboveCut ?? true}
                      onChange={(e) => set({ symbols: { ...SYMBOLS, ...spec.symbols, numbersAboveCut: e.target.checked } })} />
                    Number the steps over the cut plane too
                  </label>
                )}
                {(spec.symbols?.aboveCut ?? 'dashed') !== 'whole' && <label className="field-line"><span className="eyebrow">Break line</span>
                  <select data-field="symbols-break" value={spec.symbols?.break ?? 'zigzag'} onChange={(e) => set({ symbols: { ...SYMBOLS, ...spec.symbols, break: e.target.value as Symbols['break'] } })}>
                    <option value="zigzag">Zigzag</option><option value="double">Two parallel lines</option>
                  </select>
                </label>}
                {/* Forum topic 501: in a plan of the storey above, the flight coming up from below the break; every stair type at once by the button. */}
                <label className="field-line" title="In a plan of the storey above: the part of the stair under its own storey's cut, before the break line"><span className="eyebrow">Flight from the lower storey in upper plans</span>
                  <select data-field="stair-lower-flight" value={spec.lowerFlight ?? 'continuous'} onChange={(e) => set({ lowerFlight: e.target.value as LowerFlight })}>
                    <option value="continuous">Continuous</option><option value="dashed">Dashed</option><option value="halftone">Halftone</option>
                  </select>
                </label>
                <button type="button" className="small" data-testid="stair-lower-flight-all" title="Sets this choice on every stair type of the project (one undo step)"
                  onClick={() => void execute('architecture.setStairLowerFlight', { style: spec.lowerFlight ?? 'continuous' })}>Apply to all stair types</button>
</>) },
    { key: 'climbs', tab: 'shape', group: 'climbs', head: (<>
                <p className="eyebrow">Climbs</p>
</>), node: (<>
                <label className="field-line"><span className="eyebrow">Up to</span>
                  <select data-field="stair-climbs" value={spec.rise == null ? 'storey' : 'own'} onChange={(e) => set({ rise: e.target.value === 'own' ? (spec.rise ?? 0.45) : null })}>
                    <option value="storey">The storey above</option><option value="own">A height of its own</option>
                  </select>
                </label>
                {spec.rise != null && <>
                  <Mm label="Rise" value={spec.rise} onChange={(v) => set({ rise: Math.max(0.01, v) })} />
                  <label className="field-line"><span className="eyebrow">Starts</span>
                    <select data-field="stair-rise-from" value={spec.riseFrom ?? 'below'} onChange={(e) => set({ riseFrom: e.target.value })}>
                      <option value="below">Up to its storey's level, from below (an entrance)</option>
                      <option value="level">From its storey's level up (a terrace, a platform)</option>
                    </select>
                  </label>
                  <p className="muted small">Each one placed may climb another height: its Rise in the properties.</p>
                </>}
</>) },
    { key: 'rules-ramp', tab: 'rules', group: 'ruleset', when: ramp, node: (<>
                <label className="field-line"><span className="eyebrow">Rule set</span>
                  <select value={spec.rules.set} onChange={(e) => { const next = e.target.value; void projectRules(next).then((r) => set({ rules: r ?? structuredClone(defaults.rules[next] ?? spec.rules) })); }}>
                    <option value="ramp">ramp</option><option value="public">public</option><option value="residential">residential</option>
                  </select>
                </label>
                <label className="field-line"><span className="eyebrow">Steepest slope</span>
                  <NumberField value={Math.round(spec.rules.maxSlope * 1000) / 10} min={0.5} max={50} suffix="%" onCommit={(n) => { if (n != null) set({ rules: { ...spec.rules, maxSlope: n / 100 } }); }} />
                </label>
                <Mm label="Minimum width" value={spec.rules.minWidth} onChange={(v) => set({ rules: { ...spec.rules, minWidth: v } })} />
                <Mm label="Headroom" value={spec.rules.headroom} onChange={(v) => set({ rules: { ...spec.rules, headroom: v } })} />
</>) },
    { key: 'ruleset', tab: 'rules', group: 'ruleset', when: !ramp, node: (<>
                <label className="field-line"><span className="eyebrow">Rule set</span>
                  <select value={spec.rules.set} onChange={(e) => { const next = e.target.value; void projectRules(next).then((r) => set({ rules: r ?? structuredClone(defaults.rules[next] ?? spec.rules) })); }}>
                    <option value="residential">residential</option><option value="public">public</option><option value="entrance">entrance steps</option>
                  </select>
                </label>
</>) },
    { key: 'proportions', tab: 'rules', group: 'proportions', when: !ramp, node: (<>
                <p className="eyebrow">Riser · min, target, max</p>
                <div className="row">
                  <Mm label="min" value={spec.rules.riserMin} onChange={(v) => set({ rules: { ...spec.rules, riserMin: v } })} />
                  <Mm label="target" value={spec.rules.riserTarget} onChange={(v) => set({ rules: { ...spec.rules, riserTarget: v } })} />
                  <Mm label="max" value={spec.rules.riserMax} onChange={(v) => set({ rules: { ...spec.rules, riserMax: v } })} />
                </div>
                <p className="eyebrow">Tread · min, target, max</p>
                <div className="row">
                  <Mm label="min" value={spec.rules.treadMin} onChange={(v) => set({ rules: { ...spec.rules, treadMin: v } })} />
                  <Mm label="target" value={spec.rules.treadTarget} onChange={(v) => set({ rules: { ...spec.rules, treadTarget: v } })} />
                  <Mm label="max" value={spec.rules.treadMax} onChange={(v) => set({ rules: { ...spec.rules, treadMax: v } })} />
                </div>
                <p className="eyebrow">Step rule 2h + b</p>
                <div className="row">
                  <Mm label="min" value={spec.rules.stepMin} onChange={(v) => set({ rules: { ...spec.rules, stepMin: v } })} />
                  <Mm label="max" value={spec.rules.stepMax} onChange={(v) => set({ rules: { ...spec.rules, stepMax: v } })} />
                </div>
</>) },
    { key: 'limits', tab: 'rules', group: 'limits', when: !ramp, node: (<>
                <Mm label="Minimum width" value={spec.rules.minWidth} onChange={(v) => set({ rules: { ...spec.rules, minWidth: v } })} />
                <Count label="Risers in a flight" min={1} max={30} after="at least" value={spec.rules.minRisers ?? 3} onChange={(minRisers) => set({ rules: { ...spec.rules, minRisers } })} />
                <Count label="Risers in a flight" min={1} max={30} after="at most" value={spec.rules.maxRisers} onChange={(maxRisers) => set({ rules: { ...spec.rules, maxRisers } })} />
                <Mm label="Headroom" value={spec.rules.headroom} onChange={(v) => set({ rules: { ...spec.rules, headroom: v } })} />
                {round && <>
                  {/* In-app report #323: the least tread on the inner side, where the regulations measure it. */}
                  <Mm field="stair-inner-tread-min" label="Least tread on the inner side" value={spec.rules.innerTreadMin ?? 0} onChange={(v) => set({ rules: { ...spec.rules, innerTreadMin: Math.max(0, v) } })} />
                  <Mm field="stair-inner-tread-at" label="Measured in from the inner edge" value={spec.rules.innerTreadAt ?? 0} onChange={(v) => set({ rules: { ...spec.rules, innerTreadAt: Math.max(0, v) } })} />
                  <p className="muted small">0: not checked. Measured on the inner edge, or as far in from it as your regulations say.</p>
                </>}
</>) },
    { key: 'structure', tab: 'construction', group: 'structure', node: (<>
                <p className="eyebrow">{spec.construction.kind === 'treads' || spec.construction.kind === 'stringers' ? 'Open treads' : 'Reinforced concrete, monolithic'}</p>
                <label className="field-line"><span className="eyebrow">Built as</span>
                  <select value={spec.construction.kind} onChange={(e) => set({ construction: { ...spec.construction, kind: e.target.value } })}>
                    {ramp
                      ? Object.entries(RAMP_CONSTRUCTIONS).map(([k, label]) => <option key={k} value={k}>{label}</option>)
                      : (defaults.constructions ?? ['rc']).map((k) => <option key={k} value={k}>{CONSTRUCTIONS[k] ?? k}</option>)}
                  </select>
                </label>
                {spec.construction.kind !== 'solid' && <Mm label={ramp ? 'Slab thickness' : spec.construction.kind === 'treads' || spec.construction.kind === 'stringers' ? 'Tread thickness' : 'Waist'} value={spec.construction.waist} onChange={(v) => set({ construction: { ...spec.construction, waist: Math.max(0.05, v) } })} />}
                <Mm label="Landing slab" value={spec.construction.landingThickness} onChange={(v) => set({ construction: { ...spec.construction, landingThickness: Math.max(0.05, v) } })} />
                <label className="field-line"><span className="eyebrow">Concrete</span><MaterialPicker value={spec.construction.concrete} onChange={(concrete) => set({ construction: { ...spec.construction, concrete } })} /></label>
                {!ramp && (spec.construction.kind === 'rc' || spec.construction.kind === 'treads' || spec.construction.kind === 'stringers') && <>
                  <label className="row small" title="The first flight's foot on a footing of its own, a strip under its first tread, flush with the first riser (exported as an IfcFooting)">
                    <input type="checkbox" data-field="stair-footing" checked={(spec.construction.footingDepth ?? 0) > 0} onChange={(e) => set({ construction: { ...spec.construction, footingDepth: e.target.checked ? 0.5 : null } })} />
                    Footing under the first flight
                  </label>
                  {(spec.construction.footingDepth ?? 0) > 0 && <>
                    <Mm label="Footing depth" value={spec.construction.footingDepth ?? 0.5} onChange={(v) => set({ construction: { ...spec.construction, footingDepth: Math.max(0.1, v) } })} />
                    <Mm label="Footing width" value={spec.construction.footingWidth ?? 0.3} onChange={(v) => set({ construction: { ...spec.construction, footingWidth: Math.max(0.1, v) } })} />
                  </>}
                </>}
                {/* In-app report #323: a round stair's waist slab smooth underneath, one helix, instead of stepped under each tread. */}
                {!ramp && round && spec.construction.kind === 'rc' && (
                  <label className="row small">
                    <input type="checkbox" data-field="stair-smooth-soffit" checked={spec.construction.smoothSoffit ?? false} onChange={(e) => set({ construction: { ...spec.construction, smoothSoffit: e.target.checked } })} />
                    Smooth underside (a helical slab)
                  </label>
                )}
</>) },
    { key: 'finish', tab: 'construction', group: 'finish', node: (<>
                <p className="eyebrow">{ramp ? 'Finish' : 'Tread finish'}</p>
                <Mm label="Thickness" value={spec.finish.treadThickness} onChange={(v) => set({ finish: { ...spec.finish, treadThickness: Math.max(0, v) } })} />
                <label className="field-line"><span className="eyebrow">Material</span><MaterialPicker value={spec.finish.treadMaterial} onChange={(treadMaterial) => set({ finish: { ...spec.finish, treadMaterial } })} /></label>
                {!ramp && <Mm label="Nosing" value={spec.finish.nosing} onChange={(v) => set({ finish: { ...spec.finish, nosing: Math.max(0, v) } })} />}
                {/* Report #213: the nosing built on the tread finish, a riser finish, and the bed under the finishes; the concrete set back by them. */}
                {!ramp && spec.shape !== 'spiral' && spec.shape !== 'curved' && (
                  <label className="row small" title="The tread finish runs past the riser line by the nosing, its depth the going plus the nosing; off, the nosing is only a property">
                    <input type="checkbox" data-field="stair-nosing-on-finish" checked={spec.finish.nosingOnFinish ?? false} onChange={(e) => set({ finish: { ...spec.finish, nosingOnFinish: e.target.checked } })} />
                    Model the nosing on the tread finish
                  </label>
                )}
                {!ramp && (spec.construction.kind === 'rc' || spec.construction.kind === 'solid') && spec.shape !== 'spiral' && spec.shape !== 'curved' && <>
                  <p className="eyebrow">Riser finish</p>
                  <Mm label="Thickness" field="stair-riser-thickness" value={spec.finish.riserThickness ?? 0} onChange={(v) => set({ finish: { ...spec.finish, riserThickness: Math.min(0.1, Math.max(0, v)) } })} />
                  {(spec.finish.riserThickness ?? 0) > 0 && <label className="field-line"><span className="eyebrow">Material</span><MaterialPicker value={spec.finish.riserMaterial || spec.finish.treadMaterial} onChange={(riserMaterial) => set({ finish: { ...spec.finish, riserMaterial } })} /></label>}
                </>}
                {!ramp && <>
                  <p className="eyebrow" title="Mortar or adhesive under the tread finish and behind the riser finish; the concrete steps are set back by it and by the finishes, so the finished steps keep their riser and going">Bedding (mortar or adhesive)</p>
                  <Mm label="Thickness" field="stair-bed" value={spec.finish.bed ?? 0} onChange={(v) => set({ finish: { ...spec.finish, bed: Math.min(0.1, Math.max(0, v)) } })} />
                  {(spec.finish.bed ?? 0) > 0 && <label className="field-line"><span className="eyebrow">Material</span><MaterialPicker value={spec.finish.bedMaterial || 'Mortar'} onChange={(bedMaterial) => set({ finish: { ...spec.finish, bedMaterial } })} /></label>}
                </>}
                {/* Report #220: the last tread at the upper floor's level, as the other treads, where its build-up cannot carry the last riser. */}
                {!ramp && spec.shape !== 'spiral' && spec.shape !== 'curved' && (
                  <label className="row small" title="One more tread past the last riser, its top at the upper floor's level, as the other treads are; the risers stay the same, the stair one tread longer">
                    <input type="checkbox" data-field="stair-top-tread" checked={spec.finish.topTread ?? false} onChange={(e) => set({ finish: { ...spec.finish, topTread: e.target.checked } })} />
                    Top tread at the upper floor
                  </label>
                )}
</>) },
    { key: 'railing', tab: 'construction', group: 'railing', head: (<>
                <p className="eyebrow">Railing</p>
</>), node: (<>
                <label className="field-line"><span className="eyebrow">Sides</span>
                  <select value={spec.railing.sides} onChange={(e) => set({ railing: { ...spec.railing, sides: e.target.value } })}>{defaults.sides.map((s) => <option key={s} value={s}>{s}</option>)}</select>
                </label>
                <label className="field-line"><span className="eyebrow">Design</span>
                  <select data-field="railing-style" value={spec.railing.style ?? 'bar'} onChange={(e) => set({ railing: { ...spec.railing, style: e.target.value } })}>
                    {(defaults.railingStyles ?? ['bar']).map((k) => <option key={k} value={k}>{RAILINGS[k] ?? k}</option>)}
                  </select>
                </label>
                <label className="field-line"><span className="eyebrow">Handrail</span>
                  <select value={spec.railing.profile ?? 'square'} onChange={(e) => set({ railing: { ...spec.railing, profile: e.target.value } })}>
                    <option value="square">Square</option><option value="round">Round</option>
                  </select>
                </label>
                <Mm label="Height" value={spec.railing.height} onChange={(v) => set({ railing: { ...spec.railing, height: Math.max(0.3, v) } })} />
                <Mm label="Bar" value={spec.railing.barSize} onChange={(v) => set({ railing: { ...spec.railing, barSize: Math.max(0.01, v) } })} />
                <Mm label="Post" value={spec.railing.postSize} onChange={(v) => set({ railing: { ...spec.railing, postSize: Math.max(0.01, v) } })} />
                {(spec.railing.style ?? 'bar') !== 'panel' && (spec.railing.style ?? 'bar') !== 'balusters' && <Mm label="Post spacing" value={spec.railing.postSpacing} onChange={(v) => set({ railing: { ...spec.railing, postSpacing: Math.max(0.3, v) } })} />}
                {spec.railing.style === 'balusters' && <Mm label="Baluster spacing" value={spec.railing.balusterSpacing ?? 0.11} onChange={(v) => set({ railing: { ...spec.railing, balusterSpacing: Math.max(0.05, v) } })} />}
                <Mm label="In from the edge" value={spec.railing.inset ?? 0.05} onChange={(v) => set({ railing: { ...spec.railing, inset: Math.max(0, v) } })} />
                <Mm label="Runs on past the ends" value={spec.railing.extension ?? 0} onChange={(v) => set({ railing: { ...spec.railing, extension: Math.max(0, v) } })} />
                <label className="field-line"><span className="eyebrow">Colour</span><ColourField value={spec.railing.color ?? '#4a4a4a'} onChange={(v) => set({ railing: { ...spec.railing, color: v } })} /></label>
</>) },
  ];

  const typeList = (
    <ul className="type-list">
      {types.map((t) => (
        <li key={t.id}>
          <button type="button" className={`tree-item${editing === t.id ? ' on' : ''}`} onClick={() => setEditing(t.id)}>
            {t.name}<span className="muted small"> · {relatedOf(model, t.id, 'IfcRelDefinesByType').length}</span>
          </button>
        </li>
      ))}
      <li><button type="button" className="tree-item" onClick={() => fresh('stair')}><Plus size={12} /> New stair type</button></li>
      <li><button type="button" className="tree-item" data-action="new-ramp-type" onClick={() => fresh('ramp')}><Plus size={12} /> New ramp type</button></li>
      {(defaults.library ?? []).filter((l) => !types.some((t) => t.props.library === l.key)).map((l) => (
        <li key={l.key}>
          <button type="button" className="tree-item" title="Add this ready-made type to the project"
            onClick={() => void execute('architecture.stairTypeFromLibrary', { key: l.key }).then((r) => { const id = (r as { id?: string } | null)?.id; if (id) setEditing(id); })}>
            <Plus size={12} /> {l.spec.name} <span className="muted small">· library</span>
          </button>
        </li>
      ))}
    </ul>
  );
  if (frameOn) {
    const summaries = stairSummaries({ ...spec, symbols: spec.symbols ?? SYMBOLS }, { shape: ramp ? RAMP_SHAPES[spec.shape] ?? spec.shape : SHAPES[spec.shape] ?? spec.shape, built: (ramp ? RAMP_CONSTRUCTIONS : CONSTRUCTIONS)[spec.construction.kind] ?? spec.construction.kind, railing: RAILINGS[spec.railing.style ?? 'bar'] ?? 'bar', storey: 'The storey above' });
    const tabs = STAIR_TABS.map((def) => ({ id: def.id, label: def.label, content: (
      <>
        {def.groups.map((g) => {
          const items = def.id === 'data' ? [] : frags.filter((f) => f.tab === def.id && f.group === g.id && (f.when ?? true));
          if (def.id !== 'data' && items.length === 0) return null;
          return (
            <FrameGroup key={g.id} id={`stairTypes.${g.id}`} title={g.title} summary={summaries[g.id]} defaultCollapsed={g.collapsed}>
              {def.id === 'data'
                ? (g.id === 'identity' ? <TypeMarkField typeId={editing} draft={draft} /> : <TypeParamsBlock typeClass={ramp ? 'IfcRampType' : 'IfcStairType'} typeId={editing} draft={draft} />)
                : items.map((f) => <Fragment key={f.key}>{f.node}</Fragment>)}
            </FrameGroup>
          );
        })}
      </>
    ) }));
    const PW = 340;
    const caption = preview && (preview.kind === 'ramp'
      ? <p className="small caption"><b>{percent(preview.slope ?? 0)}</b> · {preview.flights.map((x) => lengthText(x)).join(' + ')} · run {lengthText(preview.run)} · {preview.predefinedType}</p>
      : <p className="small caption"><b>{preview.risers}</b> risers · <b>{formatLength(preview.riserHeight)}</b> / <b>{lengthText(preview.tread)}</b> · 2h+b {lengthText(preview.step)} · {preview.flights.join(' + ')} {preview.winders ? `+ ${preview.winders} winders` : ''} · run {lengthText(preview.run)} · {preview.predefinedType}</p>);
    return (
      <DialogFrame id="stairTypes" title="Stair and ramp types" onClose={close}
        rail={[{ id: 'types', label: 'Types', icon: <List size={15} /> }]} browser={() => typeList}
        centre={(<>
          <div className="dframe-head-fields">
            <label className="field-line"><span className="eyebrow">Type name</span><input value={spec.name} onChange={(e) => set({ name: e.target.value })} /></label>
            <TypeListActions id={editing} onDuplicated={setEditing} {...endsOf(types.filter((x) => x.type === (editing ? model.nodes.get(editing)?.type : '')), editing)} />
          </div>
          <FrameTabs id="stairTypes" label="Settings" tabs={tabs} active={fs.tab} onSelect={(t) => updateFs((x) => withTab(x, t))} />
        </>)}
        preview={(
          <>
            {spec.rise != null
              ? <p className="small caption">Preview at its own rise of <b>{formatLength(spec.rise)}</b></p>
              : <label className="field-line"><span className="eyebrow">Preview at a height of</span><LengthField metres={height} min={0.3} onCommit={(m) => { if (m != null) setHeight(m); }} /></label>}
            <PreviewPane id="stairTypes" label="Views" active={fs.view} onSelect={(view) => updateFs((x) => ({ ...x, view }))} views={[
              { id: 'plan', label: 'Plan', content: <Drawn drawing={drawn?.plan ?? null} width={PW} label="Plan" /> },
              { id: 'section', label: 'Section', content: <Drawn drawing={drawn?.section ?? null} width={PW} label="Section along the first flight" /> },
            ]}>
              {caption}
              {preview && <ChecksList checks={preview.checks} />}
            </PreviewPane>
          </>
        )}
        footer={(
          <ActionBar status={error}>
            {editing && <SaveTypeToLibrary ids={[editing]} />}
            {editing && <button type="button" className="btn" title="Delete the type (refused while stairs or ramps use it)" onClick={() => void deleteType(editing).then((ok) => { if (ok) setEditing(null); })}><Trash2 size={14} />Delete</button>}
            {editing && <button type="button" className="btn" onClick={() => placeWith(editing)}>Place with it</button>}
            <button type="button" className="btn primary" onClick={() => void save()}>{editing ? 'Save type' : 'Create type'}</button>
          </ActionBar>
        )} />
    );
  }

  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Stair types">
      <div className="dialog wide">
        <header className="dialog-head">
          <span className="panel-title">Stair and ramp types</span>
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body split">
          <ul className="type-list">
            {types.map((t) => (
              <li key={t.id}>
                <button type="button" className={`tree-item${editing === t.id ? ' on' : ''}`} onClick={() => setEditing(t.id)}>
                  {t.name}<span className="muted small"> · {relatedOf(model, t.id, 'IfcRelDefinesByType').length}</span>
                </button>
              </li>
            ))}
            <li><button type="button" className="tree-item" onClick={() => fresh('stair')}><Plus size={12} /> New stair type</button></li>
            <li><button type="button" className="tree-item" data-action="new-ramp-type" onClick={() => fresh('ramp')}><Plus size={12} /> New ramp type</button></li>
            {/* Ready-made types the project has no copy of yet: Entrance steps. */}
            {(defaults.library ?? []).filter((l) => !types.some((t) => t.props.library === l.key)).map((l) => (
              <li key={l.key}>
                <button type="button" className="tree-item" title="Add this ready-made type to the project"
                  onClick={() => void execute('architecture.stairTypeFromLibrary', { key: l.key }).then((r) => { const id = (r as { id?: string } | null)?.id; if (id) setEditing(id); })}>
                  <Plus size={12} /> {l.spec.name} <span className="muted small">· library</span>
                </button>
              </li>
            ))}
          </ul>
          <div className="joinery-edit">
            <div className="joinery-form">
              <label className="field-line"><span className="eyebrow">Type name</span><input value={spec.name} onChange={(e) => set({ name: e.target.value })} /></label>
              {/* The type's mark (forum topic 177), as a door's or window's type has it. */}
              <TypeMarkField typeId={editing} draft={draft} />
              {/* Duplicate, and the type's place in its list (forum #71): stairs and ramps each their own. */}
              <TypeListActions id={editing} onDuplicated={setEditing} {...endsOf(types.filter((x) => x.type === (editing ? model.nodes.get(editing)?.type : '')), editing)} />
              <div className="tabs-row small stair-tabs">
                {(['shape', 'rules', 'construction'] as const).map((t) => (
                  <button type="button" key={t} className={`tab${tab === t ? ' on' : ''}`} onClick={() => setTab(t)}>{t === 'shape' ? 'Shape' : t === 'rules' ? 'Rules' : 'Construction'}</button>
                ))}
              </div>
              {frags.filter((f) => f.tab === tab && (f.when ?? true)).map((f) => <Fragment key={f.key}>{f.head}{f.node}</Fragment>)}
            </div>
            <div className="joinery-preview stair-preview">
              {spec.rise != null
                ? <p className="small caption">Preview at its own rise of <b>{formatLength(spec.rise)}</b></p>
                : <label className="field-line"><span className="eyebrow">Preview at a height of</span><LengthField metres={height} min={0.3} onCommit={(m) => { if (m != null) setHeight(m); }} /></label>}
              <Drawn drawing={drawn?.plan ?? null} width={W} label="Plan" />
              <Drawn drawing={drawn?.section ?? null} width={W} label="Section along the first flight" />
              {preview && preview.kind === 'ramp' && (
                <p className="small caption">
                  <b>{percent(preview.slope ?? 0)}</b> · {preview.flights.map((x) => lengthText(x)).join(' + ')} · run {lengthText(preview.run)} · {preview.predefinedType}
                </p>
              )}
              {preview && preview.kind !== 'ramp' && (
                <p className="small caption">
                  <b>{preview.risers}</b> risers · <b>{formatLength(preview.riserHeight)}</b> / <b>{lengthText(preview.tread)}</b> · 2h+b {lengthText(preview.step)}
                  · {preview.flights.join(' + ')} {preview.winders ? `+ ${preview.winders} winders` : ''} · run {lengthText(preview.run)} · {preview.predefinedType}
                </p>
              )}
              {preview && <ChecksList checks={preview.checks} />}
              <TypeParamsBlock typeClass={ramp ? 'IfcRampType' : 'IfcStairType'} typeId={editing} draft={draft} />
            </div>
            <div className="row joinery-actions">
              <span className="grow" />
              {editing && <SaveTypeToLibrary ids={[editing]} />}
              {editing && <button type="button" className="btn" title="Delete the type (refused while stairs or ramps use it)" onClick={() => void deleteType(editing).then((ok) => { if (ok) setEditing(null); })}>Delete</button>}
              {editing && <button type="button" className="btn" onClick={() => placeWith(editing)}>Place with it</button>}
              <button type="button" className="btn primary" onClick={() => void save()}>{editing ? 'Save type' : 'Create type'}</button>
            </div>
            {error && <p className="error-text" role="alert">{error}</p>}
          </div>
        </div>
      </div>
    </div>
  );
}
