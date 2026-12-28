/**
 * A drafted entity in the inspector, in CAD terms: a shape's layer, colour,
 * line type and pen (by layer), and the geometry of its kind, lines by their
 * ends, circles by centre and radius, polylines by their vertices, with the
 * lengths and areas that follow; a hatch by its pattern; a text by its words,
 * style, angle and place; a dimension and a tag by what they belong to.
 * Lengths in the project's unit, angles in degrees, areas in m².
 */

import { EditStyleButton } from '../core/EditStyleButton';
import { ColourField } from '../../shell/ColourField';
import { Fragment, useEffect, useState } from 'react';
import { X } from 'lucide-react';
import type { NodeDto } from '../../engine/protocol';
import { execute, query, useSession } from '../../engine/session';
import { useUi } from '../../app/store';
import type { Vec2 } from '../../platform/module';
import { splinePoints } from '../../viewport/cad/smoothCurve';
import { fromJson, hasArcs, polylineAreaOf, polylineLengthOf, toJson, type Shape } from '../../viewport/cad/shapes';
import { ROLES, roleLabel } from '../../viewport/cad/session';
import { sideLengths, withSideLength } from '../../viewport/cad/sides';
import { areaUnit, formatLength, lengthText, plainAreaText, unitLabel, useStandards } from '../../engine/unitsStore';
import { LengthCell, LengthField, NumberField } from '../../shell/cells';
import { useLayers, type DraftLayer } from '../../viewport/cad/layers';
import { useLineTypes } from '../core/lineTypes/lineTypes';
import { lineTypeNames, withCurrent } from '../core/lineTypes/lineTypeModel';
import { ptStrict } from '../../platform/vec';
import { TagFields } from './tag';
import { PlacedByHandRow } from './labelsByHand';
import { tp } from '../../viewport/cad/prompts';
import { selectionWith } from '../../shell/params';
import { CloudFields, KeyFields } from './sheetAnnotations';
import { EXT_SUPPRESS, EXT_SUPPRESS_LABELS, extSuppressAttr } from '../core/dimensionLines';
import { PatternOptions, UNITS_LABEL, effectiveUnits, scaleLabel, type HatchUnits, type PatternInfo } from '../core/hatchUnits';
import { closesShape, infillArgs, openFillArea, takesFill, type HatchField } from './draftHatch';
import { FRAME_WORDS, type WipeoutFrame } from '../../viewport/cad/wipeout';
import { edgeStep, hiddenEdgesOf, toggledEdges } from './draftEdges';
import { DEFAULT_AREA_WORDS, defaultLengthWords, measuresArgs, measuresOf, toggledSide, writesAny, type Measures } from './draftMeasures';
import { LEADER_ENDS, LEADER_END_LABELS, TEXT_ALIGNS, TEXT_ALIGN_LABELS, TEXT_ANCHORS, TEXT_ANCHOR_LABELS, TEXT_FORMATS, alignAttr, hasLeader, leaderEndAttr, alignOf, anchorAttrs, anchorOf, formatToggle, styleOptions, type StyleEntry } from './textProps';

/**
 * Who a style change goes to (a forum user's report, topic #29: a change with several selected reached only one): every
 * selected drafted shape (a layer, a colour, a role), hatch (its pattern), text (its style) or dimension (its style) with this one.
 */
const isDrafted = (n: NodeDto) => n.type === 'IfcAnnotation' && (!!n.props.shape || !!n.props.hatch);
const drafted = (node: NodeDto) => selectionWith(node, isDrafted);
const hatches = (node: NodeDto) => selectionWith(node, (n) => n.type === 'IfcAnnotation' && !!n.props.hatch);
/** The selected closed shapes with a fill of their own (or, `any`, every selected closed shape: a fill put on all of them). */
const filled = (node: NodeDto, any = false) => selectionWith(node, (n) => n.type === 'IfcAnnotation' && n.props.predefinedType === 'DRAFT' && takesFill(n.props.shape as Record<string, unknown>) && (any || !!n.props.infill));
const alike = (node: NodeDto) => selectionWith(node, (n) => n.type === 'IfcAnnotation' && n.props.predefinedType === node.props.predefinedType && !n.props.shape && !n.props.hatch);

type Layer = DraftLayer;

const deg = (rad: number) => Math.round((rad * 180) / Math.PI * 100) / 100;
/** An area in the project's area unit (decision 1131): m² to the millimetre as before, ft² in an imperial project. */
const m2 = (v: number) => (areaUnit() === 'm2' ? `${v.toFixed(3)} m²` : plainAreaText(v, areaUnit(), 3));
const polygonArea = (pts: Vec2[]) => Math.abs(pts.reduce((a, p, i) => { const q = pts[(i + 1) % pts.length]; return a + p.x * q.y - q.x * p.y; }, 0)) / 2;
const polylineLength = (pts: Vec2[], closed: boolean) => {
  let l = 0;
  for (let i = 0; i + 1 < pts.length; i++) l += Math.hypot(pts[i + 1].x - pts[i].x, pts[i + 1].y - pts[i].y);
  if (closed && pts.length > 2) l += Math.hypot(pts[0].x - pts[pts.length - 1].x, pts[0].y - pts[pts.length - 1].y);
  return l;
};

/** A length typed in the project's unit (metres in and out), committed on Enter or blur; empty keeps the value. */
const Len = ({ value, onCommit, noUnit, min }: { value: number | null; onCommit: (m: number) => void; noUnit?: boolean; min?: number }) =>
  <LengthField metres={value} noUnit={noUnit} min={min} onCommit={(m) => { if (m != null) onCommit(m); }} />;
/** A number (an angle, a scale) typed in, committed on Enter or blur; empty keeps the value. */
const Num = ({ value, onCommit, suffix }: { value: number; onCommit: (n: number) => void; suffix?: string }) =>
  <NumberField value={value} suffix={suffix} onCommit={(n) => { if (n != null) onCommit(n); }} />;

function Point({ label, p, onCommit }: { label: string; p: Vec2; onCommit?: (q: Vec2) => void }) {
  return (
    <>
      <dt>{label}</dt>
      <dd className="pair">
        {onCommit
          ? <><Len noUnit value={p.x} onCommit={(x) => onCommit({ x, y: p.y })} /><Len value={p.y} onCommit={(y) => onCommit({ x: p.x, y })} /></>
          : <span className="num">{formatLength(p.x)} · {formatLength(p.y)} {unitLabel()}</span>}
      </dd>
    </>
  );
}

const Row = ({ label, value }: { label: string; value: string }) => <><dt>{label}</dt><dd><span className="num">{value}</span></dd></>;

/** A measure's box: ticked, the engine writes it on the drawing (forum topic 490). */
const Written = ({ on, what, onChange }: { on: boolean; what: string; onChange: (v: boolean) => void }) =>
  <input type="checkbox" data-measure={what} checked={on} title="Write it on the drawing" onChange={(e) => onChange(e.target.checked)} />;

const isPolyline = (n: NodeDto) => n.type === 'IfcAnnotation' && (n.props.shape as { type?: string } | undefined)?.type === 'polyline';
const polylines = (node: NodeDto) => selectionWith(node, isPolyline);
const closedPolylines = (node: NodeDto) => selectionWith(node, (n) => isPolyline(n) && (n.props.shape as { closed?: boolean }).closed === true);

/** The style and words the measures written on the drawing take (forum topic 490): empty, the standards'. */
function MeasureStyleFields({ node, ms, closed }: { node: NodeDto; ms: Measures; closed: boolean }) {
  const styles = useStyleBook();
  const write = (patch: Parameters<typeof measuresArgs>[1]) => void execute('drafting.updateDraft', measuresArgs([node.id], patch));
  return (
    <>
      <dt title="The dimension style the measures on the drawing are written in: its text style, unit, precision and gap; default: the standard one">Measures style</dt>
      <dd className="pair"><StylePick list={styles.dimStyles} value={ms.dimStyle} field="measuresDimStyle" onPick={(id) => write({ dimStyle: id })} /><EditStyleButton tab="dim" styleId={ms.dimStyle} /></dd>
      {ms.length && <><dt title="The words around the length written on the drawing; {value} is the length. Empty: P = {value} on a closed polyline, L = {value} on an open one">Length words</dt>
        <dd><Words value={ms.lengthText} placeholder={defaultLengthWords(closed)} field="measures-length-text" onCommit={(t) => write({ lengthText: t })} /></dd></>}
      {ms.area && <><dt title="The words around the area written on the drawing; {value} is the area. Empty: A = {value}">Area words</dt>
        <dd><Words value={ms.areaText} placeholder={DEFAULT_AREA_WORDS} field="measures-area-text" onCommit={(t) => write({ areaText: t })} /></dd></>}
    </>
  );
}

/** Words typed in, committed on Enter or blur; empty: the standards'. */
function Words({ value, placeholder, field, onCommit }: { value: string | null; placeholder: string; field: string; onCommit: (t: string | null) => void }) {
  const [v, setV] = useState(value ?? '');
  useEffect(() => setV(value ?? ''), [value]);
  const commit = () => { const t = v.trim() ? v : null; if (t !== value) onCommit(t); };
  return <input className="cell" data-field={field} data-no-i18n value={v} placeholder={placeholder} onChange={(e) => setV(e.target.value)} onBlur={commit} onKeyDown={(e) => { if (e.key === 'Enter') commit(); }} />;
}

function ShapeFields({ node, shape }: { node: NodeDto; shape: Shape }) {
  const set = (s: Shape) => void execute('drafting.updateDraft', { id: node.id, shape: toJson(s) });
  switch (shape.type) {
    case 'line': {
      const d = { x: shape.b.x - shape.a.x, y: shape.b.y - shape.a.y };
      return (
        <>
          <Point label="Start" p={shape.a} onCommit={(a) => set({ ...shape, a })} />
          <Point label="End" p={shape.b} onCommit={(b) => set({ ...shape, b })} />
          <Row label="Length" value={lengthText(Math.hypot(d.x, d.y))} />
          <Row label="Angle" value={`${deg(Math.atan2(d.y, d.x))}°`} />
        </>
      );
    }
    case 'polyline': {
      // Each measure's box writes it on the drawing, live (forum topic 490, decisions 3170–3173); the length and the area go to
      // every selected polyline (the area to the closed ones), a side to this one.
      const ms = measuresOf(node.props);
      const write = (patch: Parameters<typeof measuresArgs>[1], ids = [node.id]) => void execute('drafting.updateDraft', measuresArgs(ids, patch));
      const sides = shape.pts.length <= 24 && !hasArcs(shape) ? sideLengths(shape.pts, shape.closed) : [];
      return (
        <>
          <Row label="Vertices" value={String(shape.pts.length)} />
          <dt>Closed</dt><dd><input type="checkbox" checked={shape.closed} onChange={(e) => set({ ...shape, closed: e.target.checked })} /></dd>
          {/* Arc sides measured as arcs (forum topic 344, decision 998). */}
          {hasArcs(shape) && <Row label="Arc sides" value={String(shape.bulges!.filter((b, i) => Math.abs(b) > 1e-12 && (shape.closed || i < shape.pts.length - 1)).length)} />}
          <dt title="Tick a length, the area or a side below to write it on the drawing, live, in the drafting standards' dimension style">On the drawing</dt>
          <dd className="row" data-field="draft-measures">
            {sides.length > 0 && <button type="button" className="link" data-action="draft-measures-sides" onClick={() => write({ sides: sides.map((_, i) => i) })}>all sides</button>}
            {writesAny(ms) && <button type="button" className="link" data-action="draft-measures-none" onClick={() => void execute('drafting.updateDraft', { ids: [node.id], measures: null })}>none</button>}
          </dd>
          <dt>Length</dt>
          <dd className="pair"><span className="num">{lengthText(hasArcs(shape) ? polylineLengthOf(shape) : polylineLength(shape.pts, shape.closed))}</span>
            <Written on={ms.length} what="length" onChange={(v) => write({ length: v }, polylines(node))} /></dd>
          {shape.closed && (shape.pts.length > 2 || hasArcs(shape)) && <>
            <dt>Area</dt>
            <dd className="pair"><span className="num">{m2(hasArcs(shape) ? polylineAreaOf(shape) : polygonArea(shape.pts))}</span>
              <Written on={ms.area} what="area" onChange={(v) => write({ area: v }, closedPolylines(node))} /></dd>
          </>}
          {/* Each side's length, typed: its end moves along it and the vertices after it follow, up to the next side running the same way (a Studio solid on it follows). Not with arc sides. */}
          {sides.map((l, i) => (
            <Fragment key={i}>
              <dt title="Type a length: the side's end moves along it, the sides after it follow up to the next one running the same way">Side {i + 1}</dt>
              <dd className="pair" style={{ flexWrap: 'nowrap' }}><Len value={l} onCommit={(v) => { const next = withSideLength(shape.pts, shape.closed, i, v); if (next) set({ ...shape, pts: next }); }} />
                <Written on={ms.sides.includes(i)} what={`side-${i}`} onChange={() => write({ sides: toggledSide(ms.sides, i) })} /></dd>
            </Fragment>
          ))}
          {writesAny(ms) && <MeasureStyleFields node={node} ms={ms} closed={shape.closed} />}
        </>
      );
    }
    case 'spline': {
      const chords = splinePoints(shape.pts, shape.closed);
      return (
        <>
          <Row label="Points" value={String(shape.pts.length)} />
          <dt>Closed</dt><dd><input type="checkbox" checked={shape.closed} disabled={shape.pts.length < 3} onChange={(e) => set({ ...shape, closed: e.target.checked })} /></dd>
          <Row label="Length" value={lengthText(polylineLength(chords, false))} />
          {shape.closed && <Row label="Area" value={m2(polygonArea(chords))} />}
        </>
      );
    }
    case 'circle':
      return (
        <>
          <Point label="Centre" p={shape.c} onCommit={(c) => set({ ...shape, c })} />
          <dt>Radius</dt><dd><Len value={shape.r} min={1e-6} onCommit={(r) => set({ ...shape, r })} /></dd>
          <Row label="Diameter" value={lengthText(2 * shape.r)} />
          <Row label="Circumference" value={lengthText(2 * Math.PI * shape.r)} />
          <Row label="Area" value={m2(Math.PI * shape.r * shape.r)} />
        </>
      );
    case 'arc': {
      let sweep = (shape.end - shape.start) % (2 * Math.PI);
      if (sweep <= 0) sweep += 2 * Math.PI;
      return (
        <>
          <Point label="Centre" p={shape.c} onCommit={(c) => set({ ...shape, c })} />
          <dt>Radius</dt><dd><Len value={shape.r} min={1e-6} onCommit={(r) => set({ ...shape, r })} /></dd>
          <dt>Start angle</dt><dd><Num value={deg(shape.start)} onCommit={(a) => set({ ...shape, start: (a * Math.PI) / 180 })} suffix="°" /></dd>
          <dt>End angle</dt><dd><Num value={deg(shape.end)} onCommit={(a) => set({ ...shape, end: (a * Math.PI) / 180 })} suffix="°" /></dd>
          <Row label="Length" value={lengthText(shape.r * sweep)} />
        </>
      );
    }
  }
}

/**
 * A wipeout's fields (in-app report #310): Wipeout (unticked: the fill it had before comes back), its frame (by the project's
 * WIPEOUTFRAME, or Always on: shown and printed whatever that says), and WIPEOUTFRAME itself, for every wipeout of the project.
 */
function WipeoutFields({ node, infill }: { node: NodeDto; infill: Record<string, unknown> }) {
  const ids = selectionWith(node, (n) => n.type === 'IfcAnnotation' && n.props.predefinedType === 'DRAFT' && (n.props.infill as Record<string, unknown> | undefined)?.wipeout === true);
  const [global, setGlobal] = useState<WipeoutFrame | null>(null);
  const version = useSession((s) => s.version);
  useEffect(() => { void query<{ value?: number }>('drafting.wipeoutFrame').then((r) => setGlobal(r?.value === 0 || r?.value === 1 || r?.value === 2 ? r.value : null)); }, [version]);
  const always = infill.frame === 'on';
  return (
    <>
      <dt title="The shape masks what lies under it with the paper colour (the view's background, the sheet's paper); DXF writes a WIPEOUT">Wipeout</dt>
      <dd><input type="checkbox" data-field="draft-wipeout" checked onChange={() => void execute('drafting.updateDraft', { ids, infill: { wipeout: false } })} /></dd>
      <dt title="By global: as WIPEOUTFRAME says. Always on: the frame shows and prints whatever WIPEOUTFRAME says">Frame</dt>
      <dd><select data-field="draft-wipeout-frame" value={always ? 'on' : 'global'} onChange={(e) => void execute('drafting.updateDraft', { ids, infill: { frame: e.target.value === 'on' ? 'on' : null } })}>
        <option value="global">By global</option>
        <option value="on">Always on</option>
      </select></dd>
      <dt title="Every wipeout's frame in the project: Off (hidden, not printed; shown while selected), On (shown and printed), Display only (shown, not printed)">WIPEOUTFRAME</dt>
      <dd><select data-field="draft-wipeoutframe" value={global ?? 1} onChange={(e) => void execute('drafting.setWipeoutFrame', { value: Number(e.target.value) })}>
        {([0, 1, 2] as const).map((v) => <option key={v} value={v}>{FRAME_WORDS[v]}</option>)}
      </select></dd>
    </>
  );
}

/**
 * A drafted hatch: its pattern, its size (on paper, the same at every scale, or real, following the view's scale: report #157;
 * changed, the engine turns the scale by the view's so it looks as it did), scale and angle, and where its pattern starts
 * (the origin; empty: the view's).
 */
function HatchFields({ node, hatch, field = 'hatch' }: { node: NodeDto; hatch: Record<string, unknown>; field?: HatchField }) {
  useStandards((s) => s.units);
  const [patterns, setPatterns] = useState<PatternInfo[]>([]);
  useEffect(() => { void query<PatternInfo[]>('hatch.list').then((r) => r && setPatterns(r)); }, []);
  const loops = Array.isArray(hatch.loops) ? (hatch.loops as unknown[][]).map((l) => l.map(ptStrict).filter((p): p is Vec2 => !!p)) : [];
  const area = loops.length ? loops.reduce((a, l, i) => a + (i === 0 ? 1 : -1) * polygonArea(l), 0) : null;
  // The origin goes to this one alone; the rest to every selected hatch (or every selected filled shape) like it.
  const like = field === 'hatch' ? hatches(node) : filled(node);
  const set = (patch: Record<string, unknown>) => void execute('drafting.updateDraft', { ids: patch.origin !== undefined ? [node.id] : like, [field]: patch });
  const pattern = String(hatch.pattern ?? 'SOLID');
  const origin = ptStrict(hatch.origin);
  const bg = typeof hatch.background === 'string' ? hatch.background : null;
  const own = hatch.units === 'paper' || hatch.units === 'model' ? (hatch.units as HatchUnits) : undefined;
  const units = effectiveUnits(own, patterns.find((p) => p.name === pattern));
  return (
    <>
      <dt>Pattern</dt>
      <dd className="pair">
        <select data-field={`draft-${field}-pattern`} value={pattern} onChange={(e) => set({ pattern: e.target.value })}><PatternOptions patterns={patterns} current={pattern} /></select>
        {field === 'infill' && <button type="button" className="link" data-testid="draft-infill-remove" onClick={() => void execute('drafting.updateDraft', infillArgs(like, null))}>remove</button>}
      </dd>
      <dt title="Pattern's own: as the pattern says. Drafting: the spacing is paper millimetres, the same on every scale. Real size: it is the real object's millimetres, so it follows the view's scale">Units</dt>
      <dd><select data-field="draft-hatch-units" value={own ?? ''} onChange={(e) => set({ units: e.target.value || null })}>
        <option value="">pattern's own</option>
        <option value="paper">{UNITS_LABEL.paper}</option>
        <option value="model">{UNITS_LABEL.model}</option>
      </select></dd>
      <dt>{scaleLabel(units)}</dt><dd><Num value={Number(hatch.scale ?? 1)} onCommit={(s) => { if (s > 0) set({ scale: s }); }} /></dd>
      <dt>Angle</dt><dd><Num value={Number(hatch.angle ?? 0)} onCommit={(a) => set({ angle: a })} suffix="°" /></dd>
      {/* A solid fill's own colour (decision 1124), else a hatch's opaque background. */}
      {pattern.toUpperCase() === 'SOLID'
        ? <dt title="The fill's own colour; none: the line's">Fill colour</dt>
        : <dt title="Opaque background fill behind the hatch lines (transparent when off)">Background</dt>}
      <dd className="row">
        {bg ? (
          <>
            <ColourField value={bg} onChange={(v) => set({ background: v })} />
            <button type="button" className="icon mini" title={pattern.toUpperCase() === 'SOLID' ? "The line's colour" : 'Transparent background'} aria-label={pattern.toUpperCase() === 'SOLID' ? "The line's colour" : 'Transparent background'} onClick={() => set({ background: null })}><X size={10} /></button>
          </>
        ) : pattern.toUpperCase() === 'SOLID' ? (
          <button type="button" className="btn small" onClick={() => set({ background: '#ffffff' })}>Own colour</button>
        ) : (
          <button type="button" className="btn small" onClick={() => set({ background: '#ffffff' })}>Mask</button>
        )}
      </dd>
      {/* Its fill's opacity (in-app report #257, decision 2180), each shape its own: the colour and the outline kept; empty or 100: opaque. */}
      {(pattern.toUpperCase() === 'SOLID' || bg) && (
        <><dt title="Opacity of the fill colour, 0–100 %; empty: opaque">Fill opacity</dt>
          <dd><NumberField className="narrow" testId={`draft-${field}-opacity`} title="Opacity of the fill colour, 0–100 %; empty: opaque" min={0} max={100} suffix="%" placeholder="100"
            value={typeof hatch.fillOpacity === 'number' ? hatch.fillOpacity : null}
            onCommit={(v) => set({ fillOpacity: v == null || v >= 100 ? null : v })} /></dd></>
      )}
      <dt title="Where the pattern starts; empty: the view's origin">Origin</dt>
      <dd className="pair" data-field={`draft-${field}-origin`}>
        <Len noUnit value={origin?.x ?? null} onCommit={(x) => set({ origin: [x, origin?.y ?? 0] })} />
        <Len value={origin?.y ?? null} onCommit={(y) => set({ origin: [origin?.x ?? 0, y] })} />
        {origin && <button type="button" className="link" onClick={() => set({ origin: null })}>view's</button>}
      </dd>
      {area != null && <Row label="Area" value={m2(Math.abs(area))} />}
    </>
  );
}

/** A polyline's sides, each a toggle: pressed, it is drawn; let up, hidden (the fill stays). Up to 48 sides; more, the grips' right-click. */
function EdgeFields({ node, sides }: { node: NodeDto; sides: number }) {
  const hidden = hiddenEdgesOf(node.props);
  if (sides < 1) return null;
  const run = (next: number[]) => { const st = edgeStep(node.id, next); void execute(st.command, st.args); };
  return (
    <>
      <dt title="Each side drawn or hidden; the fill stays. Also: right-click a side's middle grip">Edges</dt>
      <dd className="row wrap" data-field="draft-edges" style={{ gap: 2 }}>
        {sides <= 48 && Array.from({ length: sides }, (_, i) => {
          const shown = !hidden.includes(i);
          return <button key={i} type="button" className={`cad-toggle${shown ? ' on' : ''}`} aria-pressed={shown} data-edge={i}
            title={shown ? 'Drawn: click to hide this side' : 'Hidden: click to show this side'} onClick={() => run(toggledEdges(hidden, i))} data-no-i18n>{i + 1}</button>;
        })}
        {hidden.length > 0 && <button type="button" className="link" data-action="draft-edges-all" onClick={() => run([])}>show all</button>}
      </dd>
    </>
  );
}

function Drafted({ node }: { node: NodeDto }) {
  const layers = useLayers();
  const layerName = typeof node.props.layer === 'string' ? node.props.layer : '0';
  const layer = layers.find((l) => l.name === layerName);
  const own = typeof node.props.color === 'string' ? node.props.color : null;
  // Its own line type and pen over its layer's (issue #89, decision 715); none: by layer.
  const lineTypes = useLineTypes();
  const ownType = typeof node.props.lineType === 'string' ? node.props.lineType : null;
  const ownWeight = typeof node.props.weight === 'number' ? node.props.weight : null;
  const shape = node.props.shape && typeof node.props.shape === 'object' ? fromJson(node.props.shape as Record<string, unknown>) : null;
  const hatch = node.props.hatch && typeof node.props.hatch === 'object' ? (node.props.hatch as Record<string, unknown>) : null;
  const infill = node.props.infill && typeof node.props.infill === 'object' ? (node.props.infill as Record<string, unknown>) : null;
  const kind = hatch ? 'Hatch' : shape ? { line: 'Line', polyline: 'Polyline', circle: 'Circle', arc: 'Arc', ellipse: 'Ellipse', spline: 'Spline' }[shape.type] : 'Shape';
  return (
    <dl className="fields">
      <Row label="Kind" value={kind} />
      <dt data-i18n-ctx="cad">Layer</dt>
      <dd><select value={layerName} onChange={(e) => void execute('drafting.updateDraft', { ids: drafted(node), layer: e.target.value })}>
        {(layers.length ? layers : [{ name: layerName } as Layer]).map((l) => <option key={l.name} value={l.name}>{l.name}</option>)}
      </select></dd>
      <dt>Colour</dt>
      <dd className="pair">
        <ColourField value={own ?? layer?.color ?? '#18181b'} onChange={(v) => void execute('drafting.updateDraft', { ids: drafted(node), color: v })} />
        {own
          ? <button type="button" className="link" onClick={() => void execute('drafting.updateDraft', { ids: drafted(node), color: null })}>by layer</button>
          : <span className="muted small">by layer</span>}
      </dd>
      <dt title="What it is for: Studio's operations find their profile, path, rail or axis by it; construction lines are never printed">Role</dt>
      <dd><select value={typeof node.props.role === 'string' ? node.props.role : ''} onChange={(e) => void execute('drafting.updateDraft', { ids: drafted(node), role: e.target.value || null })}>
        <option value="">none</option>
        {ROLES.map((r) => <option key={r} value={r}>{roleLabel(r)}</option>)}
      </select></dd>
      {!hatch && <>
        <dt>Line type</dt>
        <dd className="pair">
          <select data-field="draft-line-type" value={ownType ?? ''} onChange={(e) => void execute('drafting.updateDraft', { ids: drafted(node), lineType: e.target.value || null })}>
            <option value="">by layer</option>
            {withCurrent(lineTypeNames(lineTypes), ownType).map((t) => <option key={t} value={t}>{t}</option>)}
          </select>
          {!ownType && layer && <span className="muted small" data-no-i18n>{layer.lineType}</span>}
        </dd>
        <dt>Pen</dt>
        <dd className="pair" data-field="draft-pen">
          <NumberField value={ownWeight ?? layer?.weight ?? 0.25} suffix="mm" min={0.05} max={2}
            onCommit={(w) => { if (w != null && w !== ownWeight) void execute('drafting.updateDraft', { ids: drafted(node), weight: w }); }} />
          {ownWeight != null
            ? <button type="button" className="link" onClick={() => void execute('drafting.updateDraft', { ids: drafted(node), weight: null })}>by layer</button>
            : <span className="muted small">by layer</span>}
        </dd>
      </>}
      {/* A closed shape may be drawn as a revision cloud (decision 620). */}
      {!hatch && shape && (shape.type === 'circle' || (shape.type === 'polyline' && shape.closed)) && <CloudFields node={node} ids={drafted(node)} />}
      {/* A closed shape's own fill or hatch (in-app report #216, decision 1054): one object with its outline. */}
      {/* A wipeout (in-app report #310): the paper's colour over what is under it, its frame by WIPEOUTFRAME or always on. */}
      {!hatch && shape && infill?.wipeout === true && <WipeoutFields node={node} infill={infill} />}
      {!hatch && shape && infill?.wipeout !== true && takesFill(node.props.shape as Record<string, unknown>) && (infill
        ? <><dt title="The shape's own fill or hatch: it moves and reshapes with the outline; DXF writes a polyline and a HATCH">Fill</dt><dd className="muted small">{shape.type === 'polyline' && !shape.closed ? 'closed back to its start' : 'with its outline'}</dd><HatchFields node={node} hatch={infill} field="infill" />
          {openFillArea(node.props.shape as Record<string, unknown>) != null && <Row label="Fill area" value={m2(openFillArea(node.props.shape as Record<string, unknown>)!)} />}</>
        : <><dt title="Fill the shape with a colour or a hatch pattern, kept with its outline as one object">Fill</dt>
          <dd><select data-field="draft-infill" value="" onChange={(e) => { if (e.target.value) void execute('drafting.updateDraft', e.target.value === 'WIPEOUT' ? { ids: filled(node, true), infill: { wipeout: true } } : infillArgs(filled(node, true), e.target.value)); }}>
            <option value="">none</option>
            <option value="SOLID">solid</option>
            <option value="LINES45">hatch</option>
            {closesShape(node.props.shape as Record<string, unknown>) && <option value="WIPEOUT">wipeout</option>}
          </select></dd></>)}
      {/* A polyline's sides hidden one by one (in-app report #226, decision 1124); its fill stays whole. */}
      {!hatch && shape?.type === 'polyline' && <EdgeFields node={node} sides={shape.closed ? shape.pts.length : shape.pts.length - 1} />}
      {hatch ? <HatchFields node={node} hatch={hatch} /> : shape ? <ShapeFields node={node} shape={shape} /> : null}
    </dl>
  );
}

/** The project's text and dimension styles (Manage → Drafting standards), read again when the model changes. */
function useStyleBook(): { textStyles: StyleEntry[]; dimStyles: StyleEntry[] } {
  const version = useSession((s) => s.version);
  const [book, setBook] = useState<{ textStyles: StyleEntry[]; dimStyles: StyleEntry[] }>({ textStyles: [], dimStyles: [] });
  useEffect(() => {
    let live = true;
    void query<{ textStyles?: StyleEntry[]; dimStyles?: StyleEntry[] }>('standards.get').then((b) => {
      if (live && b) setBook({ textStyles: b.textStyles ?? [], dimStyles: b.dimStyles ?? [] });
    });
    return () => { live = false; };
  }, [version]);
  return book;
}

/** A style picked by name and kept by its id; "default" (none) takes the standard one. */
function StylePick({ list, value, field, onPick }: { list: StyleEntry[]; value: unknown; field: string; onPick: (id: string | null) => void }) {
  const o = styleOptions(list, value);
  return (
    <select className="cell" data-field={field} value={o.value} onChange={(e) => onPick(e.target.value || null)}>
      <option value="">default</option>
      {o.options.map((s) => <option key={s.id} value={s.id} data-no-i18n>{s.label}</option>)}
    </select>
  );
}

function TextFields({ node }: { node: NodeDto }) {
  const set = (attrs: Record<string, unknown>) => void execute('element.update', { ids: 'text' in attrs ? [node.id] : alike(node), attrs });
  const at = ptStrict(node.props.at);
  const text = typeof node.props.text === 'string' ? node.props.text : '';
  const [body, setBody] = useState(text);
  useEffect(() => setBody(text), [text]);
  const styles = useStyleBook();
  const modelScale = typeof node.props.modelScale === 'number' && node.props.modelScale > 0 ? node.props.modelScale : null;
  return (
    <dl className="fields">
      <dt>Text</dt>
      <dd><textarea rows={2} value={body} onChange={(e) => setBody(e.target.value)} onBlur={() => { if (body.trim() && body !== text) set({ text: body }); }} /></dd>
      {/* The project's text styles by name, kept by id (forum topic 148: a name typed found no style). */}
      <dt>Text style</dt><dd className="pair"><StylePick list={styles.textStyles} value={node.props.textStyle} field="textStyle" onPick={(id) => set({ textStyle: id })} /><EditStyleButton tab="text" styleId={node.props.textStyle} /></dd>
      <dt title="Without a width, of its point; with one, in its box">Alignment</dt>
      <dd><select className="cell" data-field="align" value={alignOf(node.props.align)} onChange={(e) => set({ align: alignAttr(e.target.value) })}>
        {TEXT_ALIGNS.map((a) => <option key={a} value={a}>{TEXT_ALIGN_LABELS[a]}</option>)}
      </select></dd>
      {/* Where its point is on its box: nine anchors (GitHub issue 95); the one chosen again comes off. */}
      <dt title="Which point of the text's box stands on its point; none: its first line's baseline">Anchor</dt>
      <dd><div className="text-anchors" data-field="text-anchor" role="group" style={{ display: 'grid', gridTemplateColumns: 'repeat(3, 18px)', gap: 2 }}>
        {TEXT_ANCHORS.map((a) => (
          <button key={a} type="button" className="icon mini" title={TEXT_ANCHOR_LABELS[a]} aria-pressed={anchorOf(node.props.anchor) === a} data-anchor={a}
            style={{ width: 18, height: 18, padding: 0, display: 'grid', placeItems: 'center' }} onClick={() => set(anchorAttrs(node.props.anchor, a))}>
            <span style={{ width: 6, height: 6, borderRadius: 1, background: anchorOf(node.props.anchor) === a ? 'currentColor' : 'transparent', border: '1px solid currentColor' }} />
          </button>
        ))}
      </div></dd>
      {/* Its own formatting over its style's: bold, italic, and lines along its words. */}
      <dt>Format</dt>
      <dd className="row" data-field="text-format">
        {TEXT_FORMATS.map((f) => (
          <button key={f.key} type="button" className="icon mini" title={f.label} aria-pressed={node.props[f.key] === true} data-format={f.key}
            style={{ fontWeight: f.key === 'bold' ? 700 : 400, fontStyle: f.key === 'italic' ? 'italic' : undefined, textDecoration: f.key === 'underline' ? 'underline' : f.key === 'overline' ? 'overline' : f.key === 'strike' ? 'line-through' : undefined,
              outline: node.props[f.key] === true ? '1px solid currentColor' : undefined }}
            onClick={() => set(formatToggle(node.props, f.key))}><span data-no-i18n>{f.letter}</span></button>
        ))}
      </dd>
      <dt title="On the paper; empty: the text style's">Text height</dt>
      <dd><NumberField value={typeof node.props.textHeight === 'number' ? node.props.textHeight : null} blank placeholder="by style" suffix="mm" min={0.5} max={50}
        onCommit={(h) => set({ textHeight: h })} /></dd>
      {/* On the paper (annotative: the same printed height at any scale) or in the model (in-app report #377). */}
      <dt title="On the paper (annotative), a text keeps its printed height whatever the view's scale; in the model, it grows and shrinks with the drawing, as at the scale it was set at">Size</dt>
      <dd className="row">
        <select className="cell" data-field="text-size" value={modelScale ? 'model' : 'paper'}
          onChange={(e) => void execute('drafting.setTextSize', { ids: alike(node), size: e.target.value })}>
          <option value="paper">on the paper (annotative)</option>
          <option value="model">in the model</option>
        </select>
        {modelScale && <span className="muted small" data-field="text-size-scale">{tp('as at 1:{0}', String(modelScale))}</span>}
      </dd>
      <dt>Angle</dt><dd><Num value={typeof node.props.angle === 'number' ? node.props.angle : 0} onCommit={(a) => set({ angle: a })} suffix="°" /></dd>
      <dt title="Wrap lines at this width; empty: no wrapping">Width</dt><dd data-field="text-width"><LengthCell metres={typeof node.props.width === 'number' ? node.props.width : null} placeholder="auto" onCommit={(w) => set({ width: w && w > 0 ? w : null })} /></dd>
      {/* Its box's frame and background mask (GitHub issue 95), with the margin round its lines. */}
      <dt>Border</dt>
      <dd className="row">
        <input type="checkbox" data-field="text-frame" checked={node.props.frame === true} onChange={(e) => set({ frame: e.target.checked ? true : null })} />
        {node.props.frame === true && (
          <>
            <ColourField value={typeof node.props.frameColor === 'string' ? node.props.frameColor : '#000000'} onChange={(v) => set({ frameColor: v })} />
            <NumberField value={typeof node.props.frameWeight === 'number' ? node.props.frameWeight : null} placeholder="0.25" suffix="mm" min={0.05} max={2}
              onCommit={(w) => set({ frameWeight: w })} />
          </>
        )}
      </dd>
      <dt title="An opaque fill behind the text: it hides the lines under it">Background</dt>
      <dd className="row">
        {typeof node.props.background === 'string' && node.props.background ? (
          <>
            <ColourField value={node.props.background} onChange={(v) => set({ background: v })} />
            <button type="button" className="icon mini" title="Transparent background" aria-label="Transparent background" onClick={() => set({ background: null })}><X size={10} /></button>
          </>
        ) : <button type="button" className="btn small" data-testid="text-mask" onClick={() => set({ background: '#ffffff' })}>Mask</button>}
      </dd>
      {(node.props.frame === true || (typeof node.props.background === 'string' && node.props.background)) && (
        <><dt title="Round the lines, inside the frame or background, on the paper">Margin</dt>
        <dd><NumberField value={typeof node.props.margin === 'number' ? node.props.margin : null} placeholder="1" suffix="mm" min={0} max={50}
          onCommit={(m) => set({ margin: m })} /></dd></>
      )}
      {at && <Point label="Position" p={at} />}
      <PlacedByHandRow node={node} />
      {/* A leader note's arrow (decision 620): taken off, the text stays. */}
      {hasLeader(node.props) && (
        <><dt>Leader</dt><dd><button type="button" className="link" data-testid="text-leader-remove" onClick={() => void execute('element.update', { ids: [node.id], attrs: { leader: null } })}>remove</button></dd>
        {/* How it ends (forum topic 560, decision 3870): its own over its text style's; empty, as the style says. */}
        <dt title="How the leader ends at the point it shows; empty: as its text style says (Manage → Drafting standards → Text)">Leader end</dt>
        <dd><select className="cell" data-field="leaderEnd" value={leaderEndAttr(String(node.props.leaderEnd ?? '')) ?? ''}
          onChange={(e) => void execute('element.update', { ids: selectionWith(node, (n) => n.type === 'IfcAnnotation' && hasLeader(n.props)), attrs: { leaderEnd: leaderEndAttr(e.target.value) } })}>
          <option value="">as the style</option>
          {LEADER_ENDS.map((x) => <option key={x} value={x}>{LEADER_END_LABELS[x]}</option>)}
        </select></dd></>
      )}
    </dl>
  );
}

function DimensionFields({ node }: { node: NodeDto }) {
  // A string's points (pts); an older dimension's two ends (a, b).
  const pts = Array.isArray(node.props.pts) ? (node.props.pts as unknown[]).map(ptStrict).filter((p): p is NonNullable<ReturnType<typeof ptStrict>> => !!p) : [ptStrict(node.props.a), ptStrict(node.props.b)].filter((p): p is NonNullable<ReturnType<typeof ptStrict>> => !!p);
  const a = pts[0], b = pts[pts.length - 1], at = ptStrict(node.props.at);
  const styles = useStyleBook();
  return (
    <dl className="fields">
      <Row label="Kind" value={ptStrict(node.props.dir) ? 'Linear' : 'Aligned'} />
      {/* The project's dimension styles by name, kept by id (as a text's style, forum topic 148). */}
      {/* Its style edited in Manage → Drafting standards → Dimensions, opened on it (forum topic 173). */}
      <dt>Dimension style</dt><dd className="pair"><StylePick list={styles.dimStyles} value={node.props.dimStyle} field="dimStyle" onPick={(id) => void execute('element.update', { ids: alike(node), attrs: { dimStyle: id } })} /><EditStyleButton tab="dim" styleId={node.props.dimStyle} /></dd>
      {/* Its own text height on the paper (decision 271); empty: the dimension style's. */}
      <dt title="On the paper; empty: the dimension style's">Text height</dt>
      <dd><NumberField value={typeof node.props.textHeight === 'number' ? node.props.textHeight : null} blank placeholder="by style" suffix="mm" min={0.5} max={50}
        onCommit={(h) => void execute('element.update', { ids: alike(node), attrs: { textHeight: h } })} /></dd>
      {/* Its own extension lines left out (issue #66): empty, as its dimension style says. */}
      <dt title="Leave out its first extension line, its last, or both; empty: as its dimension style says">Extension lines off</dt>
      <dd><select data-field="extSuppress" value={typeof node.props.extSuppress === 'string' ? node.props.extSuppress : ''}
        onChange={(e) => void execute('element.update', { ids: alike(node), attrs: { extSuppress: extSuppressAttr(e.target.value) } })}>
        <option value="">as the style</option>
        {EXT_SUPPRESS.map((x) => <option key={x} value={x}>{EXT_SUPPRESS_LABELS[x]}</option>)}
      </select></dd>
      {pts.length > 2 && <Row label="Points" value={String(pts.length)} />}
      {a && <Point label="Start" p={a} />}
      {b && <Point label="End" p={b} />}
      {a && b && <Row label="Length" value={lengthText(Math.hypot(b.x - a.x, b.y - a.y))} />}
      {at && <Point label="Position" p={at} />}
    </dl>
  );
}

/** The plans an annotation can go to: every plan view (floor, site, location, ceiling), and each storey's own plan where it has no floor plan view. */
function planTargets(nodes: Map<string, NodeDto>): { id: string; name: string }[] {
  const all = [...nodes.values()];
  const views = all.filter((n) => n.type === 'LapinView' && (n.props.kind ?? 'plan') === 'plan');
  const storeys = all.filter((n) => n.type === 'IfcBuildingStorey')
    .sort((a, b) => (Number(a.props.elevation) || 0) - (Number(b.props.elevation) || 0));
  const own = storeys.filter((st) => !views.some((v) => v.props.storeyId === st.id && !v.props.site)).map((st) => ({ id: `plan:${st.id}`, name: st.name }));
  return [...own, ...views.map((v) => ({ id: v.id, name: v.name }))];
}

/**
 * The plan an annotation is on, and where to move or copy it (decision 274): plans share their coordinates, so it keeps
 * its place; a dimension's points hold on what the new plan cuts. The selection goes with it.
 */
function ViewFields({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const viewId = typeof node.props.viewId === 'string' ? node.props.viewId : null;
  const targets = planTargets(nodes);
  if (!viewId || !targets.some((t) => t.id === viewId)) return null;
  const ids = () => { const sel = useUi.getState().selected; return sel.includes(node.id) ? sel : [node.id]; };
  const send = (target: string, copy: boolean) => { if (target && (copy || target !== viewId)) void execute('drafting.toView', { ids: ids(), viewId: target, ...(copy ? { copy } : {}) }); };
  return (
    <dl className="fields">
      <dt title="Moves the selection to another plan, where it is">View</dt>
      <dd><select className="cell" value={viewId} onChange={(e) => send(e.target.value, false)}>
        {targets.map((t) => <option key={t.id} value={t.id}>{t.name}</option>)}
      </select></dd>
      <dt title="Copies the selection to another plan, where it is">Copy to</dt>
      <dd><select className="cell" value="" onChange={(e) => send(e.target.value, true)}>
        <option value="">—</option>
        {targets.map((t) => <option key={t.id} value={t.id}>{t.name}</option>)}
      </select></dd>
    </dl>
  );
}

/**
 * The DXF import a drafted entity came in with (decision 382): its file, and whether its drawing is shown in 3D on the
 * view's plane, the whole import at once (a link's is in Manage → Links).
 */
function DxfImportFields({ node }: { node: NodeDto }) {
  const id = typeof node.props.dxfImport === 'string' ? node.props.dxfImport : null;
  const record = useSession((s) => {
    if (!id) return null;
    for (const n of s.nodes.values()) if (n.type === 'IfcProject') { const all = n.props.dxfImports as Record<string, { file?: string; in3d?: boolean }> | undefined; return all?.[id] ?? null; }
    return null;
  });
  if (!id || !record) return null;
  return (
    <dl className="fields">
      <dt title="The DXF file this came in with">DXF import</dt><dd><span data-no-i18n>{record.file ?? ''}</span></dd>
      <dt title="The import's whole drawing on its view's plane in the 3D view (View → DXF in 3D shows or hides every import)">In 3D</dt>
      <dd><input type="checkbox" data-testid="dxf-import-in3d" checked={record.in3d !== false} onChange={(e) => void execute('drafting.setUnderlay3d', { id, shown: e.target.checked })} /></dd>
    </dl>
  );
}

function Fields({ node }: { node: NodeDto }) {
  switch (node.props.predefinedType) {
    case 'DRAFT': return <Drafted node={node} />;
    case 'TEXT': return <TextFields node={node} />;
    case 'DIMENSION': return <DimensionFields node={node} />;
    case 'TAG': return <TagFields node={node} />;
    case 'SHEETLEGEND': case 'SCALEBAR': case 'NORTHARROW': return <KeyFields node={node} />;
    default: return null;
  }
}

export function DraftSection({ node }: { node: NodeDto }) {
  return <><Fields node={node} /><DxfImportFields node={node} /><ViewFields node={node} /></>;
}
