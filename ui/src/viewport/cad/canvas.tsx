/** The overlay a 2D view draws for drafting: the snap, the guides, the running command's preview and a move's trace (the aim itself is in aim.ts). */

import { useEffect } from 'react';
import { t } from '../../i18n';
import type { Vec2 } from '../../platform/module';
import type { SnapMode } from './snaps';
import { overrideLabel } from './snapOverride';
import { compoundLabel, compoundMiddle, compoundPrompt } from './snapCompound';
import { polylines, type Shape } from './shapes';
import { movedShape, useCad } from './session';
import type { Aimed } from './aim';
import { livePoint, useLive } from '../liveInput';
import { traceClass, traceState, useTrace } from '../moveTrace';
import { usePrefs } from '../../app/prefs';
import { projectPointName, useLocation } from '../../app/location';
import { askPreview, shownPreview, useCommandPreview } from './commandPreview';

type ToScreen = (p: Vec2) => { x: number; y: number };
const pointsOf = (s: Shape, toScreen: ToScreen) => polylines(s).map((pl) => pl.map((p) => { const q = toScreen(p); return `${q.x.toFixed(1)},${q.y.toFixed(1)}`; }).join(' '));

/**
 * A move's trace (decision 165): the ghost of what is moved where it was, the
 * dashed line from the base point to the moved point, the base marker; the
 * line and the marker in the aim's colour.
 */
function MoveTrace({ aimed, to, toScreen }: { aimed: Aimed; to: Vec2; toScreen: ToScreen }) {
  const trace = useTrace((s) => s.trace);
  if (!trace) return null;
  const { base } = trace;
  const cls = traceClass(traceState(aimed));
  const a = toScreen(base), b = toScreen(to);
  const d = { x: to.x - base.x, y: to.y - base.y };
  return (
    <g className={`move-trace ${cls}`} aria-label="Move trace">
      {trace.ghost.flatMap((s, i) => pointsOf(s, toScreen).map((pts, j) => <polyline key={`g${i}:${j}`} className="move-ghost" points={pts} />))}
      {trace.carry && trace.ghost.flatMap((s, i) => pointsOf(movedShape(s, d), toScreen).map((pts, j) => <polyline key={`m${i}:${j}`} className="cad-preview" points={pts} />))}
      <line className="move-vector" x1={a.x} y1={a.y} x2={b.x} y2={b.y} />
      <g className="move-base">
        <circle cx={a.x} cy={a.y} r={5} />
        <path d={`M${a.x - 9},${a.y}H${a.x + 9}M${a.x},${a.y - 9}V${a.y + 9}`} />
      </g>
      <circle className="move-end" cx={b.x} cy={b.y} r={2.5} />
    </g>
  );
}

const GLYPH: Record<SnapMode, (x: number, y: number) => JSX.Element> = {
  endpoint: (x, y) => <rect x={x - 5} y={y - 5} width={10} height={10} />,
  midpoint: (x, y) => <path d={`M${x},${y - 6}L${x + 6},${y + 5}L${x - 6},${y + 5}Z`} />,
  intersection: (x, y) => <path d={`M${x - 5},${y - 5}L${x + 5},${y + 5}M${x + 5},${y - 5}L${x - 5},${y + 5}`} />,
  center: (x, y) => <circle cx={x} cy={y} r={5} />,
  quadrant: (x, y) => <path d={`M${x},${y - 6}L${x + 6},${y}L${x},${y + 6}L${x - 6},${y}Z`} />,
  perpendicular: (x, y) => <path d={`M${x - 5},${y + 5}H${x + 5}M${x - 3},${y + 5}V${y - 5}`} />,
  nearest: (x, y) => <path d={`M${x - 5},${y - 5}H${x + 5}L${x - 5},${y + 5}H${x + 5}Z`} />,
  // Forum topic 151: a circle with the line touching it on top (as CAD marks a tangent), and an axis' dash-dot through a small circle.
  tangent: (x, y) => <g><circle cx={x} cy={y} r={5} /><path d={`M${x - 7},${y - 5}H${x + 7}`} /></g>,
  // The grid axis: a diamond on a dash-dot line.
  gridAxis: (x, y) => <g><path d={`M${x},${y - 5}L${x + 5},${y}L${x},${y + 5}L${x - 5},${y}Z`} /><path d={`M${x - 11},${y}H${x - 7}M${x + 7},${y}H${x + 11}`} /></g>,
  // Division: two ticks across a line with a dot between; Distance: a dimension's end ticks with an arrow.
  division: (x, y) => <g><path d={`M${x - 6},${y - 4}V${y + 4}M${x + 6},${y - 4}V${y + 4}M${x - 6},${y}H${x + 6}`} /><circle cx={x} cy={y} r={2} /></g>,
  distance: (x, y) => <g><path d={`M${x - 7},${y - 5}V${y + 5}M${x - 7},${y}H${x + 5}M${x + 1},${y - 4}L${x + 5},${y}L${x + 1},${y + 4}`} /></g>,
  // Extension (issue #189): a short run of dots past an end, the point on it.
  extension: (x, y) => <g><circle cx={x} cy={y} r={1.5} /><path d={`M${x - 12},${y}H${x - 10}M${x - 7},${y}H${x - 5}M${x + 5},${y}H${x + 7}M${x + 10},${y}H${x + 12}`} /></g>,
  // Origin (GitHub #230): a circle quartered by a cross, as the plans mark the project base point.
  origin: (x, y) => <g><circle cx={x} cy={y} r={5} /><path d={`M${x - 8},${y}H${x + 8}M${x},${y - 8}V${y + 8}`} /></g>,
  // Host (docs/plan-hosting.md H1): a short host line under a square, the element's place on it.
  host: (x, y) => <g><rect x={x - 4} y={y - 4} width={8} height={8} /><path d={`M${x - 11},${y + 7}H${x + 11}`} /></g>,
  wallAxis: (x, y) => <g><circle cx={x} cy={y} r={3.5} /><path d={`M${x - 11},${y}H${x - 6}M${x - 4},${y}H${x - 3}M${x + 3},${y}H${x + 4}M${x + 6},${y}H${x + 11}`} /></g>,
};

/** A snap's glyph at (x, y), `k` times its usual size. */
function Glyph({ mode, x, y, k }: { mode: SnapMode; x: number; y: number; k: number }) {
  return k === 1 ? GLYPH[mode](x, y) : <g transform={`translate(${x} ${y}) scale(${k}) translate(${-x} ${-y})`}>{GLYPH[mode](x, y)}</g>;
}

/** What the marker says beside it: the snap's name (a wall axis's in two words). */
const TIP: Partial<Record<SnapMode, string>> = { wallAxis: 'wall axis', gridAxis: 'grid axis' };

/** Whether the cursor (screen) is on the point a click closes what is drawn on (within 8 px): its marker says "Close" (forum topic 373). */
const onClosePoint = (cursor: Vec2, close: Vec2 | null | undefined): boolean => !!close && Math.hypot(cursor.x - close.x, cursor.y - close.y) < 8;

/** The snap marker, the guides and the running command's preview, in screen coordinates; `closeAt`: where a click closes the chain or outline. */
export function CadOverlay({ aimed, toScreen, closeAt }: { aimed: Aimed | null; toScreen: ToScreen; closeAt?: Vec2 | null }) {
  const step = useCad((s) => s.step);
  const override = useCad((s) => s.snapOverride);
  const compound = useCad((s) => s.snapCompound);
  const live = useLive();
  // The marker's size (Grid and snaps → Snap markers, forum topic 403): its glyph scaled round the point, its lines kept as thick.
  const k = usePrefs((p) => p.snapLook.markerSize);
  // A pick takes what is under the pointer itself (session.feed), not the snapped point: what it lights and previews too.
  const picking = step?.want === 'pick' && !step.snap;
  const at = aimed ? (picking ? aimed.raw ?? aimed.point : aimed.point) : null;
  // The click's result in halftone, worked out by the engine (forum topic 421, decision 1792).
  const outcome = at && step?.outcome ? step.outcome(at) : null;
  const outcomeKey = outcome ? JSON.stringify(outcome) : null;
  useEffect(() => { askPreview(outcomeKey ? (JSON.parse(outcomeKey) as typeof outcome) : null); }, [outcomeKey]);
  useEffect(() => () => askPreview(null), []);
  const result = useCommandPreview(shownPreview);
  if (!aimed || !at) return null;
  const c = toScreen(aimed.point);
  const typed = live.owner && (live.len || live.ang || live.rel) ? livePoint({ ...live, cursor: aimed.point }) : null;
  const to = typed ?? aimed.point;
  const preview = step?.preview ? step.preview(picking ? at : to) : [];
  const labels = step?.labels ? step.labels(to) : [];
  // What a click takes, lit with what it is (ALIGN, decision 1791).
  const lit = step?.highlight ? step.highlight(at) : null;
  const litAt = toScreen(at);
  const cue = aimed.guides.find((g) => g.cue)?.cue;
  return (
    <g className="cad-overlay">
      {outcomeKey && result && (
        <g className="cad-result-preview" data-testid="command-preview">
          {result.before.flatMap((s, i) => pointsOf(s, toScreen).map((pts, j) => <polyline key={`b${i}:${j}`} className="cad-result-was" points={pts} />))}
          {result.after.flatMap((s, i) => pointsOf(s, toScreen).map((pts, j) => <polyline key={`a${i}:${j}`} className="cad-result" points={pts} />))}
        </g>
      )}
      {lit && (
        <g data-testid="pick-highlight" data-kind={lit.label}>
          {lit.others?.flatMap((s, i) => pointsOf(s, toScreen).map((pts, j) => <polyline key={`o${i}:${j}`} className="cad-pick-line cad-pick-other" points={pts} />))}
          {lit.shapes.flatMap((s, i) => pointsOf(s, toScreen).map((pts, j) => <polyline key={`h${i}:${j}`} className="cad-pick-line" points={pts} />))}
          {lit.label && <text className="cad-preview-text" x={litAt.x + 12} y={litAt.y + 22}>{t(lit.label)}</text>}
        </g>
      )}
      <MoveTrace aimed={aimed} to={to} toScreen={toScreen} />
      {aimed.guides.map((g, i) => {
        const a = toScreen(g.from), b = toScreen(g.to);
        // An arc's Extension (issue #189): dotted round its circle, from the end acquired to the point.
        if (g.pts) return <g key={i}><polyline className="cad-guide cad-guide-extension" points={g.pts.map((p) => { const q = toScreen(p); return `${q.x.toFixed(1)},${q.y.toFixed(1)}`; }).join(' ')} /><path className="cad-acquired" d={`M${a.x - 3},${a.y}H${a.x + 3}M${a.x},${a.y - 3}V${a.y + 3}`} /></g>;
        if (g.kind === 'extension') return <g key={i}><line className="cad-guide cad-guide-extension" x1={a.x} y1={a.y} x2={b.x} y2={b.y} /><path className="cad-acquired" d={`M${a.x - 3},${a.y}H${a.x + 3}M${a.x},${a.y - 3}V${a.y + 3}`} /></g>;
        const len = Math.hypot(b.x - a.x, b.y - a.y) || 1;
        const ex = { x: b.x + ((b.x - a.x) / len) * 40, y: b.y + ((b.y - a.y) / len) * 40 };
        return <g key={i}><line className="cad-guide" x1={a.x} y1={a.y} x2={ex.x} y2={ex.y} /><path className="cad-acquired" d={`M${a.x - 3},${a.y}H${a.x + 3}M${a.x},${a.y - 3}V${a.y + 3}`} /></g>;
      })}
      {preview.flatMap((s, i) => pointsOf(s, toScreen).map((pts, j) => <polyline key={`${i}:${j}`} className="cad-preview" points={pts} />))}
      {labels.map((l, i) => { const q = toScreen(l.at); return <text key={`t${i}`} className="cad-preview-text" x={q.x} y={q.y - 4} textAnchor="middle">{l.text}</text>; })}
      {cue && !aimed.mode && <text className="cad-preview-text cad-hv-cue" data-testid="hv-cue" x={c.x + 9} y={c.y - 9}>{cue}</text>}
      {!aimed.mode && (aimed.lock === 'parallel' || aimed.lock === 'tangent') && <text className="cad-preview-text" x={c.x + 9} y={c.y - 9}>{t(aimed.lock === 'parallel' ? 'Parallel' : 'Tangent')}</text>}
      {compound && compound.pts.map((q, i) => { const s = toScreen(q); return <path key={`cp${i}`} className="cad-acquired" data-testid="snap-compound-point" d={`M${s.x - 5},${s.y}H${s.x + 5}M${s.x},${s.y - 5}V${s.y + 5}`} />; })}
      {compound && (() => { const m = compoundMiddle(compound, aimed.point); if (!m) return null; const s = toScreen(m); return <path className="cad-acquired" data-testid="snap-compound-middle" d={`M${s.x - 4},${s.y - 4}L${s.x + 4},${s.y + 4}M${s.x - 4},${s.y + 4}L${s.x + 4},${s.y - 4}`} />; })()}
      {compound && <text className="cad-preview-text cad-snap-override" data-testid="snap-compound" x={c.x + 9} y={c.y + 22}>{`${t(compoundLabel(compound.kind))}: ${t(compoundPrompt(compound))} · ${t('Esc cancels')}`}</text>}
      {override && <text className="cad-preview-text cad-snap-override" data-testid="snap-override" x={c.x + 9} y={c.y + 22}>{`${t('Snap')}: ${t(overrideLabel(override))} · ${t('Esc cancels')}`}</text>}
      {closeAt && onClosePoint(c, toScreen(closeAt))
        ? <g className="cad-snap cad-snap-close" data-testid="snap-close"><Glyph mode="endpoint" x={c.x} y={c.y} k={k} /><text x={c.x + 9 * k} y={c.y - 9 * k}>{t('Close')}</text></g>
        : aimed.named ? <g className="cad-snap cad-snap-port" data-testid="snap-port"><circle cx={c.x} cy={c.y} r={6 * k} /><circle cx={c.x} cy={c.y} r={2 * k} /><path d={`M${c.x - 10 * k},${c.y}H${c.x - 6 * k}M${c.x + 6 * k},${c.y}H${c.x + 10 * k}M${c.x},${c.y - 10 * k}V${c.y - 6 * k}M${c.x},${c.y + 6 * k}V${c.y + 10 * k}`} /><text x={c.x + 11 * k} y={c.y - 11 * k} data-no-i18n>{aimed.named}</text></g>
        : aimed.mode && <g className="cad-snap"><Glyph mode={aimed.mode} x={c.x} y={c.y} k={k} /><text x={c.x + 9 * k} y={c.y - 9 * k}>{aimed.mode === 'origin' ? projectPointName(aimed.point, useLocation.getState().loc) : aimed.reason ? t(aimed.reason) : TIP[aimed.mode] ?? aimed.mode}</text></g>}
    </g>
  );
}
