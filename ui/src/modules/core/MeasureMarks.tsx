/**
 * What Measure writes over a view (forum topic 360, decisions 1084 and 1166), the same in a plan, a section or elevation and the
 * 3D view, each giving its own projection: each placed leg's length at its middle, the angle at every corner where two legs meet
 * (inside the corner), and a closed loop held after it was measured: its outline, its legs, its angles, and its area and
 * perimeter at its centre.
 */

import { lengthText, plainAreaText } from '../../engine/unitsStore';
import { angleText, closedChain, cornerAngles, legLabels, loopCentre, outlineArea } from './measure';

type V3 = { x: number; y: number; z: number };
type S = { x: number; y: number };

/** A corner's label: a little inside the corner, along the bisector of its two legs on the screen (outside it for a re-entrant one). */
export function cornerLabelAt(v: S, a: S, b: S, degrees: number, gap = 18): S {
  const ua = Math.hypot(a.x - v.x, a.y - v.y) || 1, ub = Math.hypot(b.x - v.x, b.y - v.y) || 1;
  let dx = (a.x - v.x) / ua + (b.x - v.x) / ub, dy = (a.y - v.y) / ua + (b.y - v.y) / ub;
  let l = Math.hypot(dx, dy);
  // The legs in one line: square to them.
  if (l < 1e-6) { dx = -(b.y - v.y) / ub; dy = (b.x - v.x) / ub; l = 1; }
  const k = (degrees > 180 ? -gap : gap) / l;
  return { x: v.x + dx * k, y: v.y + dy * k };
}

/**
 * `chain`: the points in the view's coordinates (a closed loop has its first point again last); `placed`: how many of them are
 * placed (the rest is the cursor's, whose leg is not written: the live input says it); `project`: to the screen.
 */
export function MeasureMarks({ chain, placed, project, held = false }: { chain: readonly V3[]; placed: number; project: (p: V3) => S | null; held?: boolean }) {
  const legs = placed >= 2 ? legLabels(chain.slice(0, placed)) : [];
  const corners = cornerAngles(chain);
  const closed = closedChain(chain);
  const ring = closed ? chain.slice(0, -1) : chain;
  const screen = chain.map(project);
  const centre = held && closed ? project(loopCentre(chain)) : null;
  const o = held && closed ? outlineArea(ring) : null;
  return (
    <g className={`measure-marks${held ? ' held' : ''}`} data-testid={held ? 'measure-held' : undefined}>
      {held && screen.every(Boolean) && <polygon className="measure-loop" points={screen.slice(0, closed ? -1 : undefined).map((p) => `${p!.x},${p!.y}`).join(' ')} />}
      {legs.map((l, i) => { const m = project(l.at); return m && <text key={`l${i}`} x={m.x + 6} y={m.y - 6} className="measure-leg" data-testid="measure-leg">{lengthText(l.length)}</text>; })}
      {corners.map((c) => {
        const n = ring.length;
        const v = screen[c.index], a = screen[(c.index - 1 + n) % n], b = screen[(c.index + 1) % (closed ? n : chain.length)];
        if (!v || !a || !b) return null;
        const at = cornerLabelAt(v, a, b, c.degrees);
        return <text key={`a${c.index}`} x={at.x} y={at.y} textAnchor="middle" dominantBaseline="middle" className="measure-angle" data-testid="measure-angle">{angleText(c.degrees)}</text>;
      })}
      {centre && o && (
        <text x={centre.x} y={centre.y} textAnchor="middle" className="measure-area" data-testid="measure-area">
          <tspan x={centre.x} dy="-0.2em">{plainAreaText(o.area)}</tspan>
          <tspan x={centre.x} dy="1.3em" className="measure-perimeter">Σ {lengthText(o.perimeter)}</tspan>
        </text>
      )}
    </g>
  );
}
