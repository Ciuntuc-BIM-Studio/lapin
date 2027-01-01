/**
 * Interactive 3D ViewCube (docs/plan-ux-game-like.md, P7):
 * a compact CSS 3D orientation cube synced live to `useCamera()`, with
 * one-click animated transitions to Top, Front, Back, Left, Right and ISO,
 * plus a quick Perspective / Orthographic toggle. A Flow extra, off by default;
 * it sits left of the key plan (or its button) so both stay reachable.
 */

import { useRef } from 'react';
import { POLE, STANDARD, usePaneCamera } from './camera';
import { playSound } from '../app/sounds';
import { usePrefs } from '../app/prefs';
import { Docked } from '../shell/OverlayDock';

/** Converts camera azimuth & pitch (radians) into CSS rotateX / rotateZ degrees for the cube. */
export function cubeTransform(azimuth: number, pitch: number): string {
  const rx = Math.round(90 + (pitch * 180) / Math.PI);
  const rz = Math.round(((azimuth - Math.PI / 2) * 180) / Math.PI);
  return `rotateX(${rx}deg) rotateZ(${rz}deg)`;
}

type V3 = [number, number, number];

export interface CubeFace { key: 'top' | 'bottom' | 'front' | 'back' | 'right' | 'left'; label: string; points: string; cx: number; cy: number; depth: number; facing: boolean }

/**
 * The six faces projected by hand (orthographic, same rotation as `cubeTransform`), back to front.
 * Drawn as SVG polygons because CSS `preserve-3d` is dropped by some desktop webviews (WebKitGTK),
 * which flattened the CSS cube to its top face only (GitHub #203). Faces turned away are kept
 * (dimmed, clickable) so every view stays reachable, as before.
 */
export function cubeFaces(azimuth: number, pitch: number, half = 19, cx = 26, cy = 26): CubeFace[] {
  const rx = ((90 + (pitch * 180) / Math.PI) * Math.PI) / 180;
  const rz = (((azimuth - Math.PI / 2) * 180) / Math.PI) * (Math.PI / 180);
  // CSS rotateX(rx) rotateZ(rz): the point is turned about Z first, then about X.
  const rot = ([x, y, z]: V3): V3 => {
    const x1 = x * Math.cos(rz) - y * Math.sin(rz);
    const y1 = x * Math.sin(rz) + y * Math.cos(rz);
    return [x1, y1 * Math.cos(rx) - z * Math.sin(rx), y1 * Math.sin(rx) + z * Math.cos(rx)];
  };
  const defs: { key: CubeFace['key']; label: string; n: V3; u: V3; v: V3 }[] = [
    { key: 'top', label: 'TOP', n: [0, 0, 1], u: [1, 0, 0], v: [0, 1, 0] },
    { key: 'bottom', label: 'BTM', n: [0, 0, -1], u: [1, 0, 0], v: [0, 1, 0] },
    { key: 'front', label: 'S', n: [0, 1, 0], u: [1, 0, 0], v: [0, 0, 1] },
    { key: 'back', label: 'N', n: [0, -1, 0], u: [1, 0, 0], v: [0, 0, 1] },
    { key: 'right', label: 'E', n: [1, 0, 0], u: [0, 1, 0], v: [0, 0, 1] },
    { key: 'left', label: 'W', n: [-1, 0, 0], u: [0, 1, 0], v: [0, 0, 1] },
  ];
  const faces = defs.map((d) => {
    const corner = (su: number, sv: number): V3 => rot([0, 1, 2].map((i) => (d.n[i] + su * d.u[i] + sv * d.v[i]) * half) as V3);
    const pts = [corner(-1, -1), corner(1, -1), corner(1, 1), corner(-1, 1)];
    const c = rot(d.n.map((q) => q * half) as V3);
    return {
      key: d.key, label: d.label,
      points: pts.map((p) => `${(cx + p[0]).toFixed(2)},${(cy + p[1]).toFixed(2)}`).join(' '),
      cx: cx + c[0], cy: cy + c[1], depth: c[2], facing: c[2] > 0.05,
    };
  });
  return faces.sort((a, b) => a.depth - b.depth);
}

/** A part of a facing face that turns the view to look along `dir`: its middle (the face), a band by an edge (45°) or a corner (iso). */
export interface CubeHotspot { key: string; face: CubeFace['key']; points: string; dir: V3; kind: 'face' | 'edge' | 'corner' }

const CUBE_DEFS: { face: CubeFace['key']; n: V3; u: V3; v: V3 }[] = [
  { face: 'top', n: [0, 0, 1], u: [1, 0, 0], v: [0, 1, 0] }, { face: 'bottom', n: [0, 0, -1], u: [1, 0, 0], v: [0, 1, 0] },
  { face: 'front', n: [0, 1, 0], u: [1, 0, 0], v: [0, 0, 1] }, { face: 'back', n: [0, -1, 0], u: [1, 0, 0], v: [0, 0, 1] },
  { face: 'right', n: [1, 0, 0], u: [0, 1, 0], v: [0, 0, 1] }, { face: 'left', n: [-1, 0, 0], u: [0, 1, 0], v: [0, 0, 1] },
];

/**
 * The facing faces split three by three, as view cubes are (forum topic 638): the middle looks straight at the face,
 * a band along an edge looks at that edge (45° between its two faces) and a corner square looks at that corner (an iso
 * view). A band is offered on both faces it touches and gives the same view from either.
 */
export function cubeHotspots(azimuth: number, pitch: number, half = 19, cx = 26, cy = 26, band = 0.6): CubeHotspot[] {
  const rx = ((90 + (pitch * 180) / Math.PI) * Math.PI) / 180;
  const rz = azimuth - Math.PI / 2;
  const rot = ([x, y, z]: V3): V3 => {
    const x1 = x * Math.cos(rz) - y * Math.sin(rz);
    const y1 = x * Math.sin(rz) + y * Math.cos(rz);
    return [x1, y1 * Math.cos(rx) - z * Math.sin(rx), y1 * Math.sin(rx) + z * Math.cos(rx)];
  };
  const spans: [number, number, number][] = [[-1, -band, -1], [-band, band, 0], [band, 1, 1]];
  const out: CubeHotspot[] = [];
  for (const d of CUBE_DEFS) {
    if (rot(d.n)[2] <= 0.05) continue;
    for (const [u0, u1, i] of spans) for (const [v0, v1, j] of spans) {
      const at = (su: number, sv: number): V3 => rot([0, 1, 2].map((k) => (d.n[k] + su * d.u[k] + sv * d.v[k]) * half) as V3);
      const pts = [at(u0, v0), at(u1, v0), at(u1, v1), at(u0, v1)];
      const dir = [0, 1, 2].map((k) => d.n[k] + i * d.u[k] + j * d.v[k]) as V3;
      const kind = i && j ? 'corner' : i || j ? 'edge' : 'face';
      out.push({ key: dir.join(','), face: d.face, points: pts.map((p) => `${(cx + p[0]).toFixed(2)},${(cy + p[1]).toFixed(2)}`).join(' '), dir, kind });
    }
  }
  return out;
}

/**
 * The pose that looks along a cube direction (from outside the cube toward its middle): a face straight on, an edge at
 * 45°, a corner as a true isometric view. Straight up or down keeps the plan's own azimuth.
 */
export function cubePose(dir: V3): { azimuth: number; pitch: number } {
  const [x, y, z] = dir;
  const flat = Math.hypot(x, y);
  if (flat < 1e-9) return z >= 0 ? { azimuth: Math.PI / 2, pitch: -Math.PI / 2 + POLE } : { azimuth: Math.PI / 2, pitch: Math.PI / 2 - POLE };
  const pitch = Math.max(-Math.PI / 2 + POLE, Math.min(Math.PI / 2 - POLE, -Math.atan2(z, flat)));
  return { azimuth: Math.atan2(y, -x), pitch };
}

export function ViewCube3D() {
  const azimuth = usePaneCamera((c) => c.azimuth);
  const pitch = usePaneCamera((c) => c.pitch);
  const ortho = usePaneCamera((c) => c.ortho);
  const twoPoint = usePaneCamera((c) => !!c.twoPoint);
  const api = usePaneCamera((c) => c.api);
  // A Flow extra (Preferences → General): off by default, the 3D view as it was.
  const shown = usePrefs((p) => p.viewCube);

  // Dragging the cube orbits the view (forum topic 551): the camera follows the pointer as the view's own orbit does (drag
  // right turns the model right, drag down looks more from above); a drag is not a click on the face it ends on.
  const dragRef = useRef<{ x: number; y: number; az: number; pitch: number } | null>(null);
  const dragged = useRef(false);
  // What the press began on (a face, an edge, a corner). The click is read on release here, not from the face's own
  // click: the cube captures the pointer for its drag, and Chromium (WebView2 on Windows) then sends the click to the
  // cube itself, so the faces' clicks never came (forum topic 638).
  const pressed = useRef<{ azimuth: number; pitch: number } | null>(null);

  const go = (pose: { azimuth: number; pitch: number }) => {
    playSound('click');
    api?.orbitTo(pose, true);
  };
  // Turned as the 3D mouse's buttons turn it (spaceNavButtons.ts): left is −90° of azimuth.
  const stepAzimuth = (delta: number) => go({ azimuth: azimuth + delta, pitch });
  const POSES = {
    top: STANDARD.plan, bottom: { azimuth: Math.PI / 2, pitch: Math.PI / 2 - POLE },
    front: STANDARD.S, back: STANDARD.N, right: STANDARD.E, left: STANDARD.W,
  } as const;
  const TITLES = { top: 'Top view', bottom: 'Bottom view', front: 'Front (South)', back: 'Back (North)', right: 'Right (East)', left: 'Left (West)' } as const;

  const onCubePointerDown = (e: React.PointerEvent<SVGSVGElement>) => {
    if (e.button !== 0) return;
    dragRef.current = { x: e.clientX, y: e.clientY, az: azimuth, pitch };
    dragged.current = false;
    const hit = (e.target as Element | null)?.closest?.('[data-dir],[data-face]');
    const dir = hit?.getAttribute('data-dir');
    const face = hit?.getAttribute('data-face') as keyof typeof POSES | null | undefined;
    pressed.current = dir ? cubePose(dir.split(',').map(Number) as V3) : face && POSES[face] ? POSES[face] : null;
    e.currentTarget.setPointerCapture?.(e.pointerId);
  };
  const onCubePointerMove = (e: React.PointerEvent<SVGSVGElement>) => {
    const d = dragRef.current;
    if (!d) return;
    const dx = e.clientX - d.x;
    const dy = e.clientY - d.y;
    if (!dragged.current && Math.hypot(dx, dy) < 4) return;
    dragged.current = true;
    const nextPitch = Math.max(-Math.PI / 2 + POLE, Math.min(Math.PI / 2 - POLE, d.pitch - dy * 0.012));
    api?.orbitTo({ azimuth: d.az - dx * 0.012, pitch: nextPitch }, false);
  };
  const onCubePointerUp = (e: React.PointerEvent<SVGSVGElement>) => {
    const wasDrag = dragRef.current != null && dragged.current;
    const target = dragRef.current ? pressed.current : null;
    dragRef.current = null;
    pressed.current = null;
    e.currentTarget.releasePointerCapture?.(e.pointerId);
    if (wasDrag) { e.stopPropagation(); return; }
    if (target) go(target);
  };

  if (!shown) return null;
  return (
    <Docked at="tr" order={1}>
      <div className="viewcube-host" aria-label="3D view cube" data-testid="viewcube-3d">
        <svg className="viewcube-scene" width={52} height={52} viewBox="0 0 52 52"
          onPointerDown={onCubePointerDown} onPointerMove={onCubePointerMove} onPointerUp={onCubePointerUp} onPointerCancel={() => { dragRef.current = null; pressed.current = null; }}>
          {cubeFaces(azimuth, pitch).map((f) => (
            <g key={f.key} className={`vc-face vc-${f.key}${f.facing ? ' facing' : ''}`} role="button" tabIndex={0}
              data-face={f.key} aria-label={TITLES[f.key]}
              onKeyDown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); go(POSES[f.key]); } }}>
              <title>{TITLES[f.key]}</title>
              <polygon points={f.points} />
              {f.facing && <text x={f.cx} y={f.cy} textAnchor="middle" dominantBaseline="central">{f.label}</text>}
            </g>
          ))}
          {cubeHotspots(azimuth, pitch).map((h, i) => (
            <polygon key={`${h.key}-${i}`} className={`vc-hot vc-hot-${h.kind}`} data-dir={h.key} points={h.points}>
              <title>{h.kind === 'face' ? TITLES[h.face] : h.kind === 'edge' ? 'Look at this edge (45°)' : 'Look at this corner (isometric)'}</title>
            </polygon>
          ))}
        </svg>
        <div className="viewcube-bar">
          <button type="button" className="vc-chip" data-action="viewcube-turn-left" title="Turn the view 90° left" aria-label="Turn the view 90° left" onClick={() => stepAzimuth(-Math.PI / 2)}>↶</button>
          <button type="button" className="vc-chip" data-action="viewcube-turn-right" title="Turn the view 90° right" aria-label="Turn the view 90° right" onClick={() => stepAzimuth(Math.PI / 2)}>↷</button>
          <button type="button" className="vc-chip" title="Isometric view" onClick={() => go(STANDARD.SW)}>ISO</button>
          <button type="button" className={`vc-chip${ortho ? ' on' : ''}`} title="Toggle perspective / orthographic"
            onClick={() => { playSound('click'); api?.setOrtho(!ortho); }}>{ortho ? 'ORTHO' : 'PERSP'}</button>
          {!ortho && api?.setTwoPoint && <button type="button" className={`vc-chip${twoPoint ? ' on' : ''}`} title="Two-point perspective: vertical edges stay vertical"
            onClick={() => { playSound('click'); api.setTwoPoint?.(!twoPoint); }}>2P</button>}
        </div>
      </div>
    </Docked>
  );
}
